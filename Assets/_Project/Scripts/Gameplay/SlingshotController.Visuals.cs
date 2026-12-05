using StarForger.Core;
using StarForger.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarForger.Gameplay
{
    /// <summary>
    /// SlingshotController — 발사 궤도 레일, 도착 예고 마커(Beacon), 도착 핑, 장전 쿨타임 스케일/플래시,
    /// 장력 링, 좌·우 측면 허용각 부채꼴 가이드 및 이동 트레일 시각화 전담 partial입니다. (Zero-GC)
    /// </summary>
    public partial class SlingshotController
    {
        /// <summary>
        /// 장전 쿨타임과 대기 시각 연출을 즉시 초기화해 스테이지 시작/재시작 직후 바로 발사할 수 있게 합니다.
        /// </summary>
        public void ResetCooldownImmediate()
        {
            CacheLaunchAndReloadVisuals();

            _cooldownRemaining = 0f;
            _reloadFlashRemaining = 0f;

            if (_activeReloadVisual != null)
            {
                _activeReloadVisual.localScale = _reloadBaseScale;
            }

            if (_reloadSpriteRenderer != null)
            {
                _reloadSpriteRenderer.color = _reloadBaseColor;
            }
        }

        private void CacheLaunchAndReloadVisuals()
        {
            if (!_hasCachedBaseLaunchPosition && _launchOrigin != null)
            {
                _baseLaunchWorldPosition = _launchOrigin.position;
                _hasCachedBaseLaunchPosition = true;
            }

            if (_activeReloadVisual == null)
            {
                _activeReloadVisual = _reloadVisualTransform != null ? _reloadVisualTransform : _launchOrigin;
                if (_activeReloadVisual != null)
                {
                    _reloadBaseScale = _activeReloadVisual.localScale;
                    if (_reloadBaseScale.sqrMagnitude <= 1e-6f)
                    {
                        _reloadBaseScale = Vector3.one;
                    }

                    if (_activeReloadVisual.TryGetComponent(out _reloadSpriteRenderer))
                    {
                        _reloadBaseColor = _reloadSpriteRenderer.color;
                    }
                }
            }
        }

        private void EnsureVisualHelpersInitialized()
        {
            if (_visualHelpersInitialized)
            {
                return;
            }

            float ringStep = (Mathf.PI * 2f) / RingSegmentCount;
            for (int i = 0; i < RingSegmentCount; i++)
            {
                float rad = i * ringStep;
                _unitRingPoints[i] = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
            }

            float beaconStep = (Mathf.PI * 2f) / BeaconSegmentCount;
            for (int i = 0; i < BeaconSegmentCount; i++)
            {
                float rad = i * beaconStep;
                _unitBeaconPoints[i] = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
            }

            Material mat = GetOrCreateSharedMaterial();

            _launchRailLine = CreateHelperLine("LaunchOrbitRail", _cachedTransform, mat, sortingOrder: -2, loop: false);
            _destinationBeaconLine = CreateHelperLine("LaunchDestinationBeacon", _cachedTransform, mat, sortingOrder: 1, loop: true);
            _arrivalPingLine = CreateHelperLine("LaunchArrivalPing", _cachedTransform, mat, sortingOrder: 2, loop: true);
            _tensionRingLine = CreateHelperLine("LaunchTensionRing", _cachedTransform, mat, sortingOrder: 3, loop: true);
            _leftSectorGuideLine = CreateHelperLine("LaunchSectorGuide_Left", _cachedTransform, mat, sortingOrder: 2, loop: false);
            _rightSectorGuideLine = CreateHelperLine("LaunchSectorGuide_Right", _cachedTransform, mat, sortingOrder: 2, loop: false);

            if (_destinationBeaconLine != null) _destinationBeaconLine.positionCount = BeaconSegmentCount;
            if (_arrivalPingLine != null) _arrivalPingLine.positionCount = RingSegmentCount;
            if (_tensionRingLine != null) _tensionRingLine.positionCount = RingSegmentCount;
            if (_leftSectorGuideLine != null) _leftSectorGuideLine.positionCount = SectorGuidePointCount;
            if (_rightSectorGuideLine != null) _rightSectorGuideLine.positionCount = SectorGuidePointCount;

            if (_launchOrigin != null)
            {
                GameObject trailObj = new GameObject("LaunchMoveTrail");
                trailObj.transform.SetParent(_launchOrigin, false);
                trailObj.transform.localPosition = new Vector3(0f, 0f, 0.05f);
                trailObj.transform.localRotation = Quaternion.identity;
                trailObj.transform.localScale = Vector3.one;

                _launchMoveTrail = trailObj.AddComponent<TrailRenderer>();
                _launchMoveTrail.time = 0.26f;
                _launchMoveTrail.minVertexDistance = 0.04f;
                _launchMoveTrail.widthMultiplier = 0.10f;
                _launchMoveTrail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
                _launchMoveTrail.numCapVertices = 2;
                _launchMoveTrail.alignment = LineAlignment.TransformZ;
                _launchMoveTrail.shadowCastingMode = ShadowCastingMode.Off;
                _launchMoveTrail.receiveShadows = false;
                _launchMoveTrail.sortingOrder = -1;
                _launchMoveTrail.sharedMaterial = mat;

                Gradient trailGradient = new Gradient();
                trailGradient.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(0.55f, 0.92f, 1f, 1f), 0f),
                        new GradientColorKey(new Color(0.35f, 0.78f, 1f, 1f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.42f, 0f),
                        new GradientAlphaKey(0f, 1f)
                    });
                _launchMoveTrail.colorGradient = trailGradient;
                _launchMoveTrail.emitting = false;
                _launchMoveTrail.Clear();
            }

            _visualHelpersInitialized = true;
        }

        private static LineRenderer CreateHelperLine(
            string objectName,
            Transform parent,
            Material material,
            int sortingOrder,
            bool loop)
        {
            GameObject obj = new GameObject(objectName);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = Vector3.zero;
            obj.transform.localRotation = Quaternion.identity;
            obj.transform.localScale = Vector3.one;

            LineRenderer line = obj.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = loop;
            line.alignment = LineAlignment.TransformZ;
            line.numCapVertices = 4;
            line.numCornerVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingOrder = sortingOrder;
            line.sharedMaterial = material;
            line.enabled = false;
            return line;
        }

        private static Material GetOrCreateSharedMaterial()
        {
            if (s_sharedVisualMaterial != null)
            {
                return s_sharedVisualMaterial;
            }

            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null)
            {
                s_sharedVisualMaterial = new Material(spriteShader)
                {
                    name = "StarForger_SlingshotUX_DefaultMat"
                };
            }

            return s_sharedVisualMaterial;
        }

        private void RebuildLaunchRailVisual()
        {
            if (_launchRailLine == null)
            {
                return;
            }

            if (_launchOriginMode == LaunchOriginMode.FullOrbit || _launchOriginMode == LaunchOriginMode.EllipticalOrbit)
            {
                float railZ = _baseLaunchWorldPosition.z + 0.08f;
                float angleStep = 360f / FullOrbitRailSegmentCount;
                for (int i = 0; i < FullOrbitRailSegmentCount; i++)
                {
                    Vector3 orbitPos = CalculateLaunchWorldPosition(i * angleStep);
                    _fullOrbitRailPoints[i] = new Vector3(orbitPos.x, orbitPos.y, railZ);
                }

                Color fullOrbitColor = _launchRailColor;
                fullOrbitColor.a = _fullOrbitRailAlpha;

                _launchRailLine.loop = true;
                if (_launchRailLine.positionCount != FullOrbitRailSegmentCount)
                {
                    _launchRailLine.positionCount = FullOrbitRailSegmentCount;
                }
                _launchRailLine.SetPositions(_fullOrbitRailPoints);
                _launchRailLine.widthMultiplier = _launchRailWidth;
                _launchRailLine.startColor = fullOrbitColor;
                _launchRailLine.endColor = fullOrbitColor;
                _launchRailLine.enabled = true;
                return;
            }

            bool showRail = _launchOriginMode != LaunchOriginMode.FixedCenter && _activeArcHalfAngle > 0.01f;
            if (!showRail)
            {
                _launchRailLine.enabled = false;
                return;
            }

            float startAngle = -_activeArcHalfAngle;
            float angleSpan = _activeArcHalfAngle * 2f;
            float partialRailZ = _baseLaunchWorldPosition.z + 0.08f;

            for (int i = 0; i <= RailSegmentCount; i++)
            {
                float t = (float)i / RailSegmentCount;
                Vector3 arcPos = CalculateLaunchWorldPosition(startAngle + (angleSpan * t));
                _railPoints[i] = new Vector3(arcPos.x, arcPos.y, partialRailZ);
            }

            _launchRailLine.loop = false;
            if (_launchRailLine.positionCount != RailSegmentCount + 1)
            {
                _launchRailLine.positionCount = RailSegmentCount + 1;
            }
            _launchRailLine.SetPositions(_railPoints);
            _launchRailLine.widthMultiplier = _launchRailWidth;
            _launchRailLine.startColor = _launchRailColor;
            _launchRailLine.endColor = _launchRailColor;
            _launchRailLine.enabled = true;
        }

        private void UpdateCooldownAndReloadVisuals()
        {
            float dt = Time.deltaTime;

            if (_cooldownRemaining > 0f)
            {
                _cooldownRemaining -= dt;

                if (_cooldownRemaining <= 0f)
                {
                    _cooldownRemaining = 0f;
                    _reloadFlashRemaining = _reloadFlashDuration;

                    if (_activeReloadVisual != null)
                    {
                        _activeReloadVisual.localScale = _reloadBaseScale * _reloadCompletePunchScale;
                    }

                    if (_reloadSpriteRenderer != null)
                    {
                        _reloadSpriteRenderer.color = _reloadFlashColor;
                    }

                    TriggerArrivalPing();
                    OnReloadCompleted?.Invoke();
                }
                else
                {
                    float progress = _shotCooldown > 0f
                        ? 1f - Mathf.Clamp01(_cooldownRemaining / _shotCooldown)
                        : 1f;
                    float inv = 1f - progress;
                    float easedScale = 1f - (inv * inv);

                    if (_activeReloadVisual != null)
                    {
                        _activeReloadVisual.localScale = _reloadBaseScale * easedScale;
                    }

                    if (_reloadSpriteRenderer != null)
                    {
                        Color rechargingColor = _reloadBaseColor;
                        rechargingColor.a = _reloadBaseColor.a * (0.35f + (0.65f * easedScale));
                        _reloadSpriteRenderer.color = rechargingColor;
                    }
                }

                return;
            }

            if (_reloadFlashRemaining > 0f)
            {
                _reloadFlashRemaining -= dt;
                if (_reloadFlashRemaining <= 0f)
                {
                    _reloadFlashRemaining = 0f;
                    if (_activeReloadVisual != null)
                    {
                        _activeReloadVisual.localScale = _reloadBaseScale;
                    }

                    if (_reloadSpriteRenderer != null && !_isAiming)
                    {
                        _reloadSpriteRenderer.color = _reloadBaseColor;
                    }
                }
                else
                {
                    float t = Mathf.Clamp01(_reloadFlashRemaining / _reloadFlashDuration);
                    float scaleMult = Mathf.Lerp(1f, _reloadCompletePunchScale, t * t);

                    if (_activeReloadVisual != null)
                    {
                        _activeReloadVisual.localScale = _reloadBaseScale * scaleMult;
                    }

                    if (_reloadSpriteRenderer != null && !_isAiming)
                    {
                        _reloadSpriteRenderer.color = Color.Lerp(_reloadBaseColor, _reloadFlashColor, t);
                    }
                }
            }
        }

        private void UpdateDestinationBeaconVisual()
        {
            if (_destinationBeaconLine == null || !_destinationBeaconLine.enabled)
            {
                return;
            }

            _beaconPulseTime += Time.unscaledDeltaTime;
            float pulse = 0.5f + (0.5f * Mathf.Sin(_beaconPulseTime * 8.5f));
            float radius = Mathf.Lerp(0.20f, 0.28f, pulse);
            Vector3 targetPos = CalculateLaunchWorldPosition(_targetLaunchAngle);
            float z = targetPos.z + 0.02f;

            for (int i = 0; i < BeaconSegmentCount; i++)
            {
                Vector3 unit = _unitBeaconPoints[i];
                _beaconPoints[i] = new Vector3(
                    targetPos.x + (unit.x * radius),
                    targetPos.y + (unit.y * radius),
                    z);
            }

            if (_destinationBeaconLine.positionCount != BeaconSegmentCount)
            {
                _destinationBeaconLine.positionCount = BeaconSegmentCount;
            }
            _destinationBeaconLine.SetPositions(_beaconPoints);
            _destinationBeaconLine.widthMultiplier = Mathf.Lerp(0.025f, 0.042f, pulse);

            Color c = _destinationBeaconColor;
            c.a = Mathf.Lerp(_destinationBeaconColor.a * 0.52f, _destinationBeaconColor.a, pulse);
            _destinationBeaconLine.startColor = c;
            _destinationBeaconLine.endColor = c;
        }

        private void TriggerArrivalPing()
        {
            if (_arrivalPingLine == null || _launchOrigin == null)
            {
                return;
            }

            // 도착과 쿨타임 종료가 거의 동시에 겹칠 때 이중 재생 방지
            if (_arrivalPingElapsed >= 0f && _arrivalPingElapsed < 0.14f)
            {
                return;
            }

            _arrivalPingOrigin = LaunchPosition;
            _arrivalPingElapsed = 0f;
            _arrivalPingLine.enabled = true;
            RenderArrivalPingFrame(0f);
        }

        private void UpdateArrivalPingVisual()
        {
            if (_arrivalPingLine == null || _arrivalPingElapsed < 0f)
            {
                return;
            }

            _arrivalPingElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_arrivalPingElapsed / Mathf.Max(0.1f, _arrivalPingDuration));
            if (t >= 1f)
            {
                _arrivalPingElapsed = -1f;
                _arrivalPingLine.enabled = false;
                return;
            }

            RenderArrivalPingFrame(t);
        }

        private void RenderArrivalPingFrame(float normalizedTime)
        {
            float inv = 1f - normalizedTime;
            float easeOut = 1f - (inv * inv);
            float radius = Mathf.Lerp(0.16f, _arrivalPingMaxRadius, easeOut);
            float z = _baseLaunchWorldPosition.z - 0.01f;

            for (int i = 0; i < RingSegmentCount; i++)
            {
                Vector3 unit = _unitRingPoints[i];
                _arrivalPingPoints[i] = new Vector3(
                    _arrivalPingOrigin.x + (unit.x * radius),
                    _arrivalPingOrigin.y + (unit.y * radius),
                    z);
            }

            if (_arrivalPingLine.positionCount != RingSegmentCount)
            {
                _arrivalPingLine.positionCount = RingSegmentCount;
            }
            _arrivalPingLine.SetPositions(_arrivalPingPoints);
            _arrivalPingLine.widthMultiplier = Mathf.Lerp(0.045f, 0.014f, easeOut);

            Color c = _arrivalPingColor;
            c.a = _arrivalPingColor.a * inv;
            _arrivalPingLine.startColor = c;
            _arrivalPingLine.endColor = c;
        }

        private void UpdateTensionRingVisual(bool isVisible, float normalizedPower)
        {
            if (_tensionRingLine == null)
            {
                return;
            }

            if (!isVisible)
            {
                if (_tensionRingLine.enabled)
                {
                    _tensionRingLine.enabled = false;
                }

                if (_reloadSpriteRenderer != null && _cooldownRemaining <= 0f && _reloadFlashRemaining <= 0f)
                {
                    _reloadSpriteRenderer.color = _reloadBaseColor;
                }

                return;
            }

            Vector2 origin = LaunchPosition;
            float radius = Mathf.Lerp(_tensionRingMinRadius, _tensionRingMaxRadius, normalizedPower);
            float width = Mathf.Lerp(0.028f, 0.055f, normalizedPower);
            Color powerColor = EvaluatePowerColor(normalizedPower);
            float z = _baseLaunchWorldPosition.z - 0.02f;

            for (int i = 0; i < RingSegmentCount; i++)
            {
                Vector3 unit = _unitRingPoints[i];
                _tensionRingPoints[i] = new Vector3(
                    origin.x + (unit.x * radius),
                    origin.y + (unit.y * radius),
                    z);
            }

            if (_tensionRingLine.positionCount != RingSegmentCount)
            {
                _tensionRingLine.positionCount = RingSegmentCount;
            }
            _tensionRingLine.SetPositions(_tensionRingPoints);
            _tensionRingLine.widthMultiplier = width;
            _tensionRingLine.startColor = powerColor;
            _tensionRingLine.endColor = powerColor;

            if (!_tensionRingLine.enabled)
            {
                _tensionRingLine.enabled = true;
            }

            if (_reloadSpriteRenderer != null)
            {
                _reloadSpriteRenderer.color = powerColor;
            }
        }

        private void ShowDestinationBeacon()
        {
            if (_destinationBeaconLine == null)
            {
                return;
            }

            _beaconPulseTime = 0f;
            _destinationBeaconLine.enabled = true;
            UpdateDestinationBeaconVisual();
        }

        private void HideDestinationBeacon()
        {
            if (_destinationBeaconLine != null && _destinationBeaconLine.enabled)
            {
                _destinationBeaconLine.enabled = false;
            }
        }

        private void HideTransientVisuals()
        {
            HideDestinationBeacon();
            UpdateTensionRingVisual(false, 0f);
            UpdateSectorGuideVisuals(false);
            _arrivalPingElapsed = -1f;
            if (_arrivalPingLine != null)
            {
                _arrivalPingLine.enabled = false;
            }
        }

        private void UpdateSectorGuideVisuals(bool isVisible)
        {
            if (_leftSectorGuideLine == null || _rightSectorGuideLine == null)
            {
                return;
            }

            bool shouldShow = isVisible && _restrictDirectStarLaunch && _minAngleFromStarDirDeg > 0.1f;
            if (!shouldShow)
            {
                if (_leftSectorGuideLine.enabled) _leftSectorGuideLine.enabled = false;
                if (_rightSectorGuideLine.enabled) _rightSectorGuideLine.enabled = false;
                return;
            }

            Vector2 origin = LaunchPosition;
            Vector2 toStar = ResolveOrbitCenter2D() - origin;
            if (toStar.sqrMagnitude <= 1e-6f)
            {
                if (_leftSectorGuideLine.enabled) _leftSectorGuideLine.enabled = false;
                if (_rightSectorGuideLine.enabled) _rightSectorGuideLine.enabled = false;
                return;
            }

            Vector2 toStarDir = toStar.normalized;
            float minDeg = Mathf.Clamp(_minAngleFromStarDirDeg, 0f, 80f);
            float maxDeg = Mathf.Clamp(_maxAngleFromStarDirDeg, minDeg + 5f, 165f);
            float z = _baseLaunchWorldPosition.z - 0.015f;

            bool highlightLeft = _isLaunchAngleClamped && _clampedSideSign > 0;
            bool highlightRight = _isLaunchAngleClamped && _clampedSideSign < 0;

            RenderSingleSectorGuide(_leftSectorGuideLine, _leftSectorPoints, origin, toStarDir, minDeg, maxDeg, 1f, z, highlightLeft);
            RenderSingleSectorGuide(_rightSectorGuideLine, _rightSectorPoints, origin, toStarDir, minDeg, maxDeg, -1f, z, highlightRight);
        }

        private void RenderSingleSectorGuide(
            LineRenderer line,
            Vector3[] buffer,
            Vector2 origin,
            Vector2 toStarDir,
            float minDeg,
            float maxDeg,
            float sideSign,
            float z,
            bool isHighlighted)
        {
            Vector3 origin3 = new Vector3(origin.x, origin.y, z);
            buffer[0] = origin3;

            float span = maxDeg - minDeg;
            for (int i = 0; i <= SectorArcSegmentCount; i++)
            {
                float t = (float)i / SectorArcSegmentCount;
                float angleDeg = sideSign * (minDeg + (span * t));
                Vector2 dir = GravitySimulator.RotateVector2(toStarDir, angleDeg);
                buffer[1 + i] = new Vector3(
                    origin.x + (dir.x * _sectorGuideLength),
                    origin.y + (dir.y * _sectorGuideLength),
                    z);
            }

            buffer[SectorGuidePointCount - 1] = origin3;

            Color guideColor = isHighlighted ? _sectorGuideClampedColor : _sectorGuideNormalColor;
            float width = isHighlighted ? 0.036f : 0.022f;

            if (line.positionCount != SectorGuidePointCount)
            {
                line.positionCount = SectorGuidePointCount;
            }
            line.SetPositions(buffer);
            line.widthMultiplier = width;
            line.startColor = guideColor;
            line.endColor = guideColor;
            if (!line.enabled)
            {
                line.enabled = true;
            }
        }

        private void SetMoveTrailEmitting(bool isEmitting, bool clearExisting)
        {
            if (_launchMoveTrail == null)
            {
                return;
            }

            if (clearExisting)
            {
                _launchMoveTrail.emitting = false;
                _launchMoveTrail.Clear();
            }

            if (_launchMoveTrail.emitting != isEmitting)
            {
                _launchMoveTrail.emitting = isEmitting;
            }
        }
    }
}
