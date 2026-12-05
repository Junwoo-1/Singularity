using StarForger.Data;
using UnityEngine;

namespace StarForger.Gameplay
{
    /// <summary>
    /// SlingshotController — 동적 발사대 궤도 설정 및 운동학(FixedCenter / ShiftOnShot / PendulumOrbit / FullOrbit / EllipticalOrbit) 전담 partial입니다.
    /// </summary>
    public partial class SlingshotController
    {
        /// <summary>
        /// 스테이지 설정에 맞춰 동적 발사대 모드, 이동 각도 범위, 호 기준 중심(TargetStar) 및 하단 레일을 초기화합니다.
        /// </summary>
        public void ConfigureLaunchOrigin(LaunchOriginMode mode, float arcHalfAngle, Transform arcCenter = null)
        {
            ConfigureLaunchOrigin(
                mode,
                arcHalfAngle,
                arcCenter,
                useFixedCenterPos: false,
                fixedCenterPos: Vector2.zero,
                orbitDirectionSign: 1,
                customFullOrbitSpeedDeg: 0f,
                orbitEccentricity: 0f,
                orbitTiltDeg: 0f);
        }

        /// <summary>
        /// 스테이지 설정에 맞춰 동적 발사대 모드(FullOrbit / EllipticalOrbit 포함), 고정 무게중심(쌍성계 대응), 공전 방향·속도·타원 이심률·기울기를 초기화합니다.
        /// </summary>
        public void ConfigureLaunchOrigin(
            LaunchOriginMode mode,
            float arcHalfAngle,
            Transform arcCenter,
            bool useFixedCenterPos,
            Vector2 fixedCenterPos,
            int orbitDirectionSign = 1,
            float customFullOrbitSpeedDeg = 0f,
            float orbitEccentricity = 0f,
            float orbitTiltDeg = 0f)
        {
            CacheLaunchAndReloadVisuals();
            EnsureVisualHelpersInitialized();

            _launchOriginMode = mode;
            _activeArcHalfAngle = Mathf.Clamp(arcHalfAngle > 0f ? arcHalfAngle : _launchArcHalfAngle, 0f, 65f);
            _arcCenterTransform = arcCenter;
            _useFixedOrbitCenterPosition = useFixedCenterPos;
            _fixedOrbitCenterPosition = fixedCenterPos;
            _fullOrbitDirectionSign = orbitDirectionSign >= 0 ? 1 : -1;
            _activeFullOrbitSpeedDeg = customFullOrbitSpeedDeg > 0.1f
                ? Mathf.Clamp(customFullOrbitSpeedDeg, 8f, 30f)
                : _fullOrbitAngularSpeed;

            if (_hasCachedBaseLaunchPosition)
            {
                Vector2 centerPos = ResolveOrbitCenter2D();
                Vector2 basePos = _baseLaunchWorldPosition;
                float computedRadius = Vector2.Distance(centerPos, basePos);
                if (computedRadius > 1.5f)
                {
                    _launchArcRadius = computedRadius;
                }
            }

            // EllipticalOrbit 타원 반장축(a), 반단축(b = a * sqrt(1 - e^2)), 초점 오프셋 계산
            float baseRadius = EffectiveOrbitRadius;
            if (mode == LaunchOriginMode.EllipticalOrbit)
            {
                _activeOrbitEccentricity = Mathf.Clamp(orbitEccentricity > 0.01f ? orbitEccentricity : 0.32f, 0.15f, 0.45f);
                _activeOrbitTiltDeg = Mathf.Repeat(orbitTiltDeg, 180f);

                float sqrtOneMinusE2 = Mathf.Sqrt(Mathf.Max(0.25f, 1f - (_activeOrbitEccentricity * _activeOrbitEccentricity)));
                _activeEllipseSemiMajor = Mathf.Min(baseRadius / sqrtOneMinusE2, 7.55f);
                _activeEllipseSemiMinor = _activeEllipseSemiMajor * sqrtOneMinusE2;
                // 근일점이 최외곽 행성(<=4.46)과 겹치지 않고 원일점이 항성 중력 반경(>=10.5) 안쪽에 머물도록 초점 오프셋 보정
                _activeEllipseFocusShift = _activeEllipseSemiMajor * _activeOrbitEccentricity * 0.54f;
            }
            else
            {
                _activeOrbitEccentricity = 0f;
                _activeOrbitTiltDeg = 0f;
                _activeEllipseSemiMajor = baseRadius;
                _activeEllipseSemiMinor = baseRadius;
                _activeEllipseFocusShift = 0f;
            }

            _currentLaunchAngle = 0f;
            _shiftStartAngle = 0f;
            _targetLaunchAngle = 0f;
            _shiftSlideElapsed = 0f;
            _isSlidingToNextShot = false;
            _pendulumPhase = 0f;

            SetMoveTrailEmitting(false, clearExisting: true);
            ApplyLaunchOriginAngle(0f);
            SetMoveTrailEmitting(false, clearExisting: true);

            RebuildLaunchRailVisual();
            HideTransientVisuals();
            ResetCooldownImmediate();
        }

        private void UpdateDynamicLaunchOrigin()
        {
            bool isClosedOrbit = _launchOriginMode == LaunchOriginMode.FullOrbit || _launchOriginMode == LaunchOriginMode.EllipticalOrbit;
            if (_launchOrigin == null
                || _launchOriginMode == LaunchOriginMode.FixedCenter
                || (!isClosedOrbit && _activeArcHalfAngle <= 0.01f))
            {
                SetMoveTrailEmitting(false, clearExisting: false);
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_launchOriginMode == LaunchOriginMode.FullOrbit)
            {
                // 조준 중에도 멈추지 않고 우아한 속도로 360° 원형 공전 유지
                SetMoveTrailEmitting(true, clearExisting: false);
                _currentLaunchAngle = Mathf.Repeat(_currentLaunchAngle + (_fullOrbitDirectionSign * _activeFullOrbitSpeedDeg * dt), 360f);
                ApplyLaunchOriginAngle(_currentLaunchAngle);
                return;
            }

            if (_launchOriginMode == LaunchOriginMode.EllipticalOrbit)
            {
                // 타원 궤도 케플러식 속도 변조: 근일점(최대 1.25x) 소폭 가속, 원일점(최소 0.80x) 소폭 감속 (조준 중 연속 공전)
                SetMoveTrailEmitting(true, clearExisting: false);
                Vector2 center = ResolveOrbitCenter2D();
                float currentDist = Vector2.Distance(LaunchPosition, center);
                float keplerFactor = Mathf.Clamp(_activeEllipseSemiMajor / Mathf.Max(1f, currentDist), MinKeplerSpeedFactor, MaxKeplerSpeedFactor);
                _currentLaunchAngle = Mathf.Repeat(_currentLaunchAngle + (_fullOrbitDirectionSign * _activeFullOrbitSpeedDeg * keplerFactor * dt), 360f);
                ApplyLaunchOriginAngle(_currentLaunchAngle);
                return;
            }

            if (_launchOriginMode == LaunchOriginMode.ShiftOnShot)
            {
                if (!_isSlidingToNextShot)
                {
                    SetMoveTrailEmitting(false, clearExisting: false);
                    return;
                }

                SetMoveTrailEmitting(true, clearExisting: false);
                _shiftSlideElapsed += dt;
                float duration = Mathf.Max(0.15f, _shiftSlideDuration);
                float rawT = Mathf.Clamp01(_shiftSlideElapsed / duration);

                // SmoothStep (EaseInOut): 출발과 도착이 부드럽게 감속되어 시선이 자연스럽게 따라감
                float smoothT = rawT * rawT * (3f - (2f * rawT));
                _currentLaunchAngle = Mathf.Lerp(_shiftStartAngle, _targetLaunchAngle, smoothT);
                ApplyLaunchOriginAngle(_currentLaunchAngle);

                if (rawT >= 1f)
                {
                    _currentLaunchAngle = _targetLaunchAngle;
                    ApplyLaunchOriginAngle(_currentLaunchAngle);
                    _isSlidingToNextShot = false;
                    SetMoveTrailEmitting(false, clearExisting: false);
                    HideDestinationBeacon();
                    TriggerArrivalPing();
                }
            }
            else if (_launchOriginMode == LaunchOriginMode.PendulumOrbit)
            {
                float speedScale;
                if (_isAiming)
                {
                    speedScale = _continuePendulumWhileAiming
                        ? (_pendulumAimSpeedMultiplier > 0.01f ? _pendulumAimSpeedMultiplier : 1f)
                        : _pendulumAimSpeedMultiplier;
                }
                else
                {
                    speedScale = 1f;
                }

                if (speedScale > 0f)
                {
                    SetMoveTrailEmitting(true, clearExisting: false);
                    _pendulumPhase += _pendulumSpeed * speedScale * dt;
                    _currentLaunchAngle = Mathf.Sin(_pendulumPhase) * _activeArcHalfAngle;
                    ApplyLaunchOriginAngle(_currentLaunchAngle);
                }
                else
                {
                    SetMoveTrailEmitting(false, clearExisting: false);
                }
            }
        }

        private void AdvanceShiftOnShotTarget()
        {
            if (_launchOriginMode != LaunchOriginMode.ShiftOnShot || _activeArcHalfAngle <= 0.01f)
            {
                return;
            }

            float halfAngle = _activeArcHalfAngle;
            float minDelta = _minShiftAngleDelta > 0.01f
                ? Mathf.Min(_minShiftAngleDelta, halfAngle * 1.45f)
                : (halfAngle * DefaultMinShiftDeltaRatio);

            float current = _currentLaunchAngle;
            float selectedAngle = current;
            bool found = false;

            // 호 범위 [-halfAngle, +halfAngle] 내에서 최소 minDelta 이상 떨어진 랜덤 지점 샘플링 (최대 10회, Zero-GC)
            for (int attempt = 0; attempt < MaxRandomShiftSampleAttempts; attempt++)
            {
                float candidate = UnityEngine.Random.Range(-halfAngle, halfAngle);
                if (Mathf.Abs(candidate - current) >= minDelta)
                {
                    selectedAngle = candidate;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                float leftUpper = current - minDelta;
                float rightLower = current + minDelta;
                bool leftValid = leftUpper >= -halfAngle;
                bool rightValid = rightLower <= halfAngle;

                if (leftValid && rightValid)
                {
                    selectedAngle = UnityEngine.Random.value < 0.5f
                        ? UnityEngine.Random.Range(-halfAngle, leftUpper)
                        : UnityEngine.Random.Range(rightLower, halfAngle);
                }
                else if (leftValid)
                {
                    selectedAngle = UnityEngine.Random.Range(-halfAngle, leftUpper);
                }
                else if (rightValid)
                {
                    selectedAngle = UnityEngine.Random.Range(rightLower, halfAngle);
                }
                else
                {
                    selectedAngle = current >= 0f ? -halfAngle : halfAngle;
                }
            }

            _shiftStartAngle = current;
            _targetLaunchAngle = Mathf.Clamp(selectedAngle, -halfAngle, halfAngle);
            _shiftSlideElapsed = 0f;
            _isSlidingToNextShot = true;

            ShowDestinationBeacon();
        }

        private void ApplyLaunchOriginAngle(float angleDegrees)
        {
            if (_launchOrigin == null)
            {
                return;
            }

            _launchOrigin.position = CalculateLaunchWorldPosition(angleDegrees);
        }

        private Vector2 ResolveOrbitCenter2D()
        {
            if (_useFixedOrbitCenterPosition)
            {
                return _fixedOrbitCenterPosition;
            }

            if (_arcCenterTransform != null)
            {
                Vector3 pos = _arcCenterTransform.position;
                return new Vector2(pos.x, pos.y);
            }

            if (_hasCachedBaseLaunchPosition)
            {
                return new Vector2(_baseLaunchWorldPosition.x, _baseLaunchWorldPosition.y + _launchArcRadius);
            }

            return new Vector2(0f, 1.6f);
        }

        private Vector3 CalculateLaunchWorldPosition(float angleDegrees)
        {
            if (_launchOriginMode == LaunchOriginMode.EllipticalOrbit)
            {
                Vector2 centerPos = ResolveOrbitCenter2D();
                float rad = angleDegrees * Mathf.Deg2Rad;
                float localX = _activeEllipseSemiMinor * Mathf.Sin(rad);
                float localY = -(_activeEllipseSemiMajor * Mathf.Cos(rad)) + _activeEllipseFocusShift;

                float tiltRad = _activeOrbitTiltDeg * Mathf.Deg2Rad;
                float cosT = Mathf.Cos(tiltRad);
                float sinT = Mathf.Sin(tiltRad);
                float rotX = (localX * cosT) - (localY * sinT);
                float rotY = (localX * sinT) + (localY * cosT);

                return new Vector3(centerPos.x + rotX, centerPos.y + rotY, _baseLaunchWorldPosition.z);
            }

            float activeRadius = EffectiveOrbitRadius;
            if (_useFixedOrbitCenterPosition || _arcCenterTransform != null)
            {
                Vector2 centerPos = ResolveOrbitCenter2D();
                if (_launchOriginMode != LaunchOriginMode.FullOrbit && Mathf.Approximately(angleDegrees, 0f) && _hasCachedBaseLaunchPosition)
                {
                    return _baseLaunchWorldPosition;
                }

                float rad = angleDegrees * Mathf.Deg2Rad;
                float x = centerPos.x + (Mathf.Sin(rad) * activeRadius);
                float y = centerPos.y - (Mathf.Cos(rad) * activeRadius);
                return new Vector3(x, y, _baseLaunchWorldPosition.z);
            }

            if (_hasCachedBaseLaunchPosition)
            {
                if (_launchOriginMode != LaunchOriginMode.FullOrbit && Mathf.Approximately(angleDegrees, 0f))
                {
                    return _baseLaunchWorldPosition;
                }

                float rad = angleDegrees * Mathf.Deg2Rad;
                float x = _baseLaunchWorldPosition.x + (Mathf.Sin(rad) * activeRadius);
                float y = (_baseLaunchWorldPosition.y + activeRadius) - (Mathf.Cos(rad) * activeRadius);
                return new Vector3(x, y, _baseLaunchWorldPosition.z);
            }

            return _launchOrigin != null ? _launchOrigin.position : Vector3.zero;
        }
    }
}
