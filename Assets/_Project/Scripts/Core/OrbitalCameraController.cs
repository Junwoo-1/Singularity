using StarForger.Data;
using StarForger.Gameplay;
using UnityEngine;

namespace StarForger.Core
{
    /// <summary>
    /// 2단 카메라 리그(CameraRig 부모 + Main Camera 자식)에서 궤도 이동 및 Z축 회전을 전담하는 컨트롤러입니다.
    /// 일반 모드에서는 (0, 0, Z) / 회전 0°로 부드럽게 정렬하며,
    /// FullOrbit 모드에서는 LaunchOrigin 공전 각도 θ에 맞춰 항성이 항상 화면 중상단, 발사대가 중하단에 유지되도록 회전합니다.
    /// (카메라 쉐이크는 자식 Main Camera의 localPosition에서만 수행되어 충돌하지 않습니다.)
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class OrbitalCameraController : MonoBehaviour
    {
        [Header("시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("현재 발사대 모드 및 실시간 공전 각도를 조회할 SlingshotController")]
        [SerializeField] private SlingshotController _slingshotController = null;

        [Tooltip("스테이지 전환 시 카메라를 즉시 정렬할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Tooltip("자식 Main Camera Transform (비워 두면 자식 또는 Camera.main에서 자동 탐색)")]
        [SerializeField] private Transform _childCameraTransform = null;

        [Header("궤도 카메라 정렬 설정")]
        [Tooltip("일반 모드(FixedCenter / ShiftOnShot / PendulumOrbit) 기준 카메라 리그 중심 X/Y 좌표")]
        [SerializeField] private Vector2 _neutralRigXY = Vector2.zero;

        [Tooltip("항성(또는 쌍성계 무게중심)으로부터 카메라 중심이 발사대 방향으로 내려오는 기본 오프셋 거리 (기본 1.6 = 항성 중상단 유지)")]
        [SerializeField, Min(0f)] private float _starScreenOffsetY = 1.6f;

        [Tooltip("타원 궤도 거리 보정의 기준이 되는 표준 발사대-항성 거리 (기본 6.8)")]
        [SerializeField, Min(2f)] private float _referenceLaunchDistance = 6.8f;

        [Tooltip("EllipticalOrbit 거리 변화에 따라 카메라 오프셋을 부드럽게 이동시키는 비율 (0.5~0.65 권장)")]
        [SerializeField, Range(0f, 1f)] private float _ellipticalOffsetCompensation = 0.56f;

        [Tooltip("EllipticalOrbit 원일점에서 상·하단 HUD 잘림을 방지하는 미세 줌아웃 계수 (초과 거리당 배율)")]
        [SerializeField, Range(0f, 0.15f)] private float _ellipticalZoomCompensation = 0.065f;

        [Tooltip("EllipticalOrbit 원일점 미세 줌아웃 최대 추가 배율 (0.16 = 최대 1.16x)")]
        [SerializeField, Range(0f, 0.30f)] private float _maxEllipticalZoomBoost = 0.16f;

        [Tooltip("타원 궤도 오프셋·줌 보정 SmoothDamp 시간(초)")]
        [SerializeField, Min(0.05f)] private float _framingSmoothTime = 0.22f;

        [Tooltip("일반 모드 복귀 시 위치/회전 보간 속도 (높을수록 빠르게 복귀)")]
        [SerializeField, Min(0.5f)] private float _returnLerpSpeed = 8f;

        [Tooltip("FullOrbit / EllipticalOrbit 모드에서 공전 각도를 따라가는 보간 속도 (0 이하이면 1:1 즉시 동기화)")]
        [SerializeField, Min(0f)] private float _orbitFollowLerpSpeed = 14f;

        private Transform _cachedTransform;
        private CameraViewportFitter _viewportFitter;
        private float _baseRigZ = -10f;
        private bool _hasCachedRigZ;
        private Vector2 _activeOrbitCenter = new Vector2(0f, 1.6f);
        private float _currentRigAngleDeg;
        private float _currentStarOffsetY = 1.6f;
        private float _starOffsetVelocity;
        private float _currentWidthMultiplier = 1f;
        private float _widthMultiplierVelocity;
        private bool _isFullOrbitActive;

        /// <summary>현재 궤도 회전 카메라가 FullOrbit 추적 중인지 여부</summary>
        public bool IsFullOrbitActive => _isFullOrbitActive;

        /// <summary>현재 CameraRig의 Z축 회전 각도(도 단위)</summary>
        public float CurrentCameraAngleDegrees => _currentRigAngleDeg;

        private void Awake()
        {
            _cachedTransform = transform;
            _currentStarOffsetY = _starScreenOffsetY;
            _currentWidthMultiplier = 1f;
            CacheInitialRigTransform();
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();
            if (_gameManager != null)
            {
                _gameManager.OnStageLoaded += HandleStageLoaded;
            }
        }

        private void OnDisable()
        {
            if (_gameManager != null)
            {
                _gameManager.OnStageLoaded -= HandleStageLoaded;
            }
        }

        private void LateUpdate()
        {
            if (_cachedTransform == null)
            {
                _cachedTransform = transform;
            }

            LaunchOriginMode currentMode = _slingshotController != null
                ? _slingshotController.CurrentLaunchOriginMode
                : LaunchOriginMode.FixedCenter;
            bool shouldOrbit = IsOrbitalMode(currentMode);
            _isFullOrbitActive = shouldOrbit;

            float dt = Time.deltaTime;

            if (shouldOrbit)
            {
                _activeOrbitCenter = _slingshotController.OrbitCenterPosition;
                Vector2 launchPos = _slingshotController.LaunchPosition;
                Vector2 centerToLaunch = launchPos - _activeOrbitCenter;
                float currentDist = centerToLaunch.magnitude;

                // 항성에서 실제 발사대를 향하는 방향에 정확히 일치하는 회전각 (타원 궤도에서도 항상 항성=중상단, 발사대=중하단 정렬)
                float targetAngle = currentDist > 0.05f
                    ? Mathf.Atan2(centerToLaunch.x, -centerToLaunch.y) * Mathf.Rad2Deg
                    : _slingshotController.CurrentLaunchAngle;

                float targetOffsetY = _starScreenOffsetY;
                float targetWidthMult = 1f;
                if (currentMode == LaunchOriginMode.EllipticalOrbit && currentDist > 0.5f)
                {
                    ComputeEllipticalFraming(currentDist, out targetOffsetY, out targetWidthMult);
                }

                if (dt > 0f)
                {
                    if (_orbitFollowLerpSpeed > 0f)
                    {
                        float t = 1f - Mathf.Exp(-_orbitFollowLerpSpeed * dt);
                        _currentRigAngleDeg = Mathf.LerpAngle(_currentRigAngleDeg, targetAngle, t);
                    }
                    else
                    {
                        _currentRigAngleDeg = targetAngle;
                    }

                    _currentStarOffsetY = Mathf.SmoothDamp(_currentStarOffsetY, targetOffsetY, ref _starOffsetVelocity, _framingSmoothTime, Mathf.Infinity, dt);
                    _currentWidthMultiplier = Mathf.SmoothDamp(_currentWidthMultiplier, targetWidthMult, ref _widthMultiplierVelocity, _framingSmoothTime, Mathf.Infinity, dt);
                }
                else
                {
                    _currentRigAngleDeg = targetAngle;
                    _currentStarOffsetY = targetOffsetY;
                    _currentWidthMultiplier = targetWidthMult;
                }

                ApplyOrbitalTransform(_activeOrbitCenter, _currentRigAngleDeg, _currentStarOffsetY);
                ApplyViewportWidthMultiplier(_currentWidthMultiplier);
                return;
            }

            // 일반 모드: 위치 (_neutralRigXY, _baseRigZ), Z 회전 0°, 기본 줌(1.0)으로 부드럽게 복귀
            Vector3 targetNeutralPos = new Vector3(_neutralRigXY.x, _neutralRigXY.y, _baseRigZ);
            if (dt > 0f)
            {
                float t = 1f - Mathf.Exp(-_returnLerpSpeed * dt);
                _currentRigAngleDeg = Mathf.LerpAngle(_currentRigAngleDeg, 0f, t);
                if (Mathf.Abs(Mathf.DeltaAngle(_currentRigAngleDeg, 0f)) < 0.01f)
                {
                    _currentRigAngleDeg = 0f;
                }

                _currentStarOffsetY = Mathf.SmoothDamp(_currentStarOffsetY, _starScreenOffsetY, ref _starOffsetVelocity, _framingSmoothTime, Mathf.Infinity, dt);
                _currentWidthMultiplier = Mathf.SmoothDamp(_currentWidthMultiplier, 1f, ref _widthMultiplierVelocity, _framingSmoothTime, Mathf.Infinity, dt);

                Vector3 currentPos = _cachedTransform.position;
                Vector3 nextPos = Vector3.Lerp(currentPos, targetNeutralPos, t);
                if ((nextPos - targetNeutralPos).sqrMagnitude < 1e-6f)
                {
                    nextPos = targetNeutralPos;
                }

                _cachedTransform.position = nextPos;
                _cachedTransform.rotation = Quaternion.Euler(0f, 0f, _currentRigAngleDeg);
            }
            else
            {
                _currentRigAngleDeg = 0f;
                _currentStarOffsetY = _starScreenOffsetY;
                _currentWidthMultiplier = 1f;
                _cachedTransform.position = targetNeutralPos;
                _cachedTransform.rotation = Quaternion.identity;
            }

            ApplyViewportWidthMultiplier(_currentWidthMultiplier);
        }

        /// <summary>
        /// 스테이지 전환 직후 현재 발사대 모드(FullOrbit / EllipticalOrbit 포함)와 위치에 맞춰 CameraRig를 즉시 정렬합니다.
        /// </summary>
        public void SnapToCurrentModeImmediate(Vector2 orbitCenter, LaunchOriginMode mode, float launchAngleDeg)
        {
            if (_cachedTransform == null)
            {
                _cachedTransform = transform;
            }

            CacheInitialRigTransform();
            ResolveReferences();
            _activeOrbitCenter = orbitCenter;
            _isFullOrbitActive = IsOrbitalMode(mode);
            _starOffsetVelocity = 0f;
            _widthMultiplierVelocity = 0f;

            if (_isFullOrbitActive)
            {
                float targetAngle = launchAngleDeg;
                float targetOffsetY = _starScreenOffsetY;
                float targetWidthMult = 1f;

                if (_slingshotController != null)
                {
                    Vector2 centerToLaunch = _slingshotController.LaunchPosition - orbitCenter;
                    float dist = centerToLaunch.magnitude;
                    if (dist > 0.05f)
                    {
                        targetAngle = Mathf.Atan2(centerToLaunch.x, -centerToLaunch.y) * Mathf.Rad2Deg;
                    }

                    if (mode == LaunchOriginMode.EllipticalOrbit && dist > 0.5f)
                    {
                        ComputeEllipticalFraming(dist, out targetOffsetY, out targetWidthMult);
                    }
                }

                _currentRigAngleDeg = targetAngle;
                _currentStarOffsetY = targetOffsetY;
                _currentWidthMultiplier = targetWidthMult;
                ApplyOrbitalTransform(_activeOrbitCenter, _currentRigAngleDeg, _currentStarOffsetY);
                ApplyViewportWidthMultiplier(_currentWidthMultiplier);
            }
            else
            {
                _currentRigAngleDeg = 0f;
                _currentStarOffsetY = _starScreenOffsetY;
                _currentWidthMultiplier = 1f;
                _cachedTransform.position = new Vector3(_neutralRigXY.x, _neutralRigXY.y, _baseRigZ);
                _cachedTransform.rotation = Quaternion.identity;
                ApplyViewportWidthMultiplier(1f);
            }
        }

        private static bool IsOrbitalMode(LaunchOriginMode mode)
        {
            return mode == LaunchOriginMode.FullOrbit || mode == LaunchOriginMode.EllipticalOrbit;
        }

        private void ComputeEllipticalFraming(float currentDistance, out float targetOffsetY, out float targetWidthMultiplier)
        {
            float deltaDist = currentDistance - _referenceLaunchDistance;
            targetOffsetY = Mathf.Clamp(_starScreenOffsetY + (deltaDist * _ellipticalOffsetCompensation), 1.0f, 3.35f);

            float excessDist = Mathf.Max(0f, currentDistance - (_referenceLaunchDistance + 0.35f));
            targetWidthMultiplier = 1f + Mathf.Clamp(excessDist * _ellipticalZoomCompensation, 0f, _maxEllipticalZoomBoost);
        }

        private void ApplyViewportWidthMultiplier(float widthMultiplier)
        {
            if (_viewportFitter != null)
            {
                _viewportFitter.SetDynamicWidthMultiplier(widthMultiplier);
            }
        }

        private void ApplyOrbitalTransform(Vector2 orbitCenter, float angleDegrees, float starOffsetY)
        {
            // LaunchOrigin 방향 (sin(θ), -cos(θ))으로 starOffsetY 만큼 CameraRig 중심을 배치하고 Z = θ 회전하면
            // 원형·타원 궤도 어디에서든 항성은 화면 중상단, 발사대는 화면 중하단 중앙축에 일관 정렬된다.
            float rad = angleDegrees * Mathf.Deg2Rad;
            float offsetX = Mathf.Sin(rad) * starOffsetY;
            float offsetY = -Mathf.Cos(rad) * starOffsetY;

            _cachedTransform.position = new Vector3(
                orbitCenter.x + offsetX,
                orbitCenter.y + offsetY,
                _baseRigZ);
            _cachedTransform.rotation = Quaternion.Euler(0f, 0f, angleDegrees);
        }

        private void CacheInitialRigTransform()
        {
            if (_hasCachedRigZ || _cachedTransform == null)
            {
                return;
            }

            Vector3 pos = _cachedTransform.position;
            _baseRigZ = pos.z;

            // Main Camera가 자식으로 붙어 있고 Rig가 z=0에 있으면 카메라의 Z가 -10을 담당하므로 그대로 존중
            if (_childCameraTransform == null)
            {
                Camera childCam = GetComponentInChildren<Camera>(true);
                if (childCam != null)
                {
                    _childCameraTransform = childCam.transform;
                }
            }

            _hasCachedRigZ = true;
        }

        private void ResolveReferences()
        {
            if (_slingshotController == null)
            {
                _slingshotController = FindFirstObjectByType<SlingshotController>();
            }

            if (_gameManager == null)
            {
                _gameManager = FindFirstObjectByType<GameManager>();
            }

            if (_childCameraTransform == null)
            {
                Camera childCam = GetComponentInChildren<Camera>(true);
                if (childCam != null)
                {
                    _childCameraTransform = childCam.transform;
                }
                else
                {
                    Camera mainCam = Camera.main;
                    if (mainCam != null)
                    {
                        _childCameraTransform = mainCam.transform;
                    }
                }
            }

            if (_viewportFitter == null && _childCameraTransform != null)
            {
                _viewportFitter = _childCameraTransform.GetComponent<CameraViewportFitter>();
            }
        }

        private void HandleStageLoaded(StarStageData stageData, int _)
        {
            LaunchOriginMode mode = stageData != null
                ? stageData.launchOriginMode
                : (_slingshotController != null ? _slingshotController.CurrentLaunchOriginMode : LaunchOriginMode.FixedCenter);

            Vector2 center = _slingshotController != null ? _slingshotController.OrbitCenterPosition : _activeOrbitCenter;
            float angle = _slingshotController != null ? _slingshotController.CurrentLaunchAngle : 0f;
            SnapToCurrentModeImmediate(center, mode, angle);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _starScreenOffsetY = Mathf.Max(0f, _starScreenOffsetY);
            _referenceLaunchDistance = Mathf.Max(2f, _referenceLaunchDistance);
            _framingSmoothTime = Mathf.Max(0.05f, _framingSmoothTime);
            _returnLerpSpeed = Mathf.Max(0.5f, _returnLerpSpeed);
            _orbitFollowLerpSpeed = Mathf.Max(0f, _orbitFollowLerpSpeed);
        }
#endif
    }
}
