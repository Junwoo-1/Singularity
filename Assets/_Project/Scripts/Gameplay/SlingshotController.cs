using System;
using System.Collections.Generic;
using StarForger.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace StarForger.Gameplay
{
    /// <summary>
    /// 화면 어디든 터치/클릭 후 드래그하는 상대 좌표 가상 슬링샷 입력을 처리하며,
    /// 단일 진실 공급원(CalculateLaunchVelocity) 기반 비선형 발사력 커브·장력 색상 피드백,
    /// 연타 방지 장전 쿨타임 연출, 동적 발사대 시선 유도 UX(궤도 레일·도착 예고 마커·이동 트레일·도착 핑)를 통합 제어합니다.
    /// </summary>
    public class SlingshotController : MonoBehaviour
    {
        private const int RailSegmentCount = 32;
        private const int FullOrbitRailSegmentCount = 72;
        private const int RingSegmentCount = 32;
        private const int BeaconSegmentCount = 24;
        private const int SectorArcSegmentCount = 10;
        private const int SectorGuidePointCount = SectorArcSegmentCount + 3;
        private const float MinKeplerSpeedFactor = 0.80f;
        private const float MaxKeplerSpeedFactor = 1.25f;
        private const float DefaultMinShiftDeltaRatio = 0.75f;
        private const int MaxRandomShiftSampleAttempts = 10;

        private static Material s_sharedVisualMaterial;

        [Header("발사 기준 및 조작 설정")]
        [Tooltip("발사체와 궤적 예측선이 시작될 기준 Transform")]
        [SerializeField] private Transform _launchOrigin = null;

        [Tooltip("이 거리(월드 단위) 미만으로 드래그 후 손을 떼면 발사가 취소됩니다.")]
        [SerializeField, Min(0.01f)] private float _minDragDistance = 0.35f;

        [Tooltip("최대 파워로 인정되는 물리적 드래그 거리 상한선 (월드 단위, 넉넉한 미세 조작 여유)")]
        [SerializeField, Min(0.1f)] private float _maxDragDistance = 4.6f;

        [Tooltip("최대 드래그 거리와 곱해져 최대 발사 속도를 결정하는 계수 (4.6 * 2.95 ≈ 13.57 u/s)")]
        [SerializeField, Min(0.1f)] private float _launchForceMultiplier = 2.95f;

        [Tooltip("최소 유효 드래그 직후 적용되는 저에너지 발사 속도 하한 (약한 샷이 항성으로 낙하하도록 튜닝)")]
        [SerializeField, Min(0.5f)] private float _minLaunchSpeed = 2.4f;

        [Tooltip("정규화 당김 비율(0~1)에 적용할 비선형 거듭제곱 지수 (> 1이면 약~중간 힘 구간을 정밀하게 세분화)")]
        [SerializeField, Range(1f, 2.5f)] private float _dragPowerExponent = 1.35f;

        [Header("당김 세기(장력) 시각 피드백")]
        [Tooltip("약한 당김(t=0) 시 장력 링 및 발사대 인디케이터 색상 (하늘색)")]
        [SerializeField] private Color _weakPowerColor = new Color(0.27f, 0.82f, 1.00f, 1f);

        [Tooltip("중간 당김(t=0.5) 시 장력 링 및 발사대 인디케이터 색상 (노란색)")]
        [SerializeField] private Color _midPowerColor = new Color(1.00f, 0.88f, 0.24f, 1f);

        [Tooltip("최대 당김(t=1) 시 장력 링 및 발사대 인디케이터 색상 (주황/붉은색)")]
        [SerializeField] private Color _maxPowerColor = new Color(1.00f, 0.34f, 0.18f, 1f);

        [Tooltip("조준 중 발사 원점 주변 장력 링의 최소 반지름 (월드 단위)")]
        [SerializeField, Min(0.05f)] private float _tensionRingMinRadius = 0.22f;

        [Tooltip("최대 파워 조준 시 발사 원점 주변 장력 링의 최대 반지름 (월드 단위)")]
        [SerializeField, Min(0.1f)] private float _tensionRingMaxRadius = 0.56f;

        [Header("연타 방지 발사 쿨타임 & 장전 연출")]
        [Tooltip("1회 발사 후 다음 발사를 허용하기까지 대기하는 장전 쿨타임(초)")]
        [SerializeField, Min(0f)] private float _shotCooldown = 0.65f;

        [Tooltip("장전 진행률(0→1) 스케일 연출을 표시할 대기 운석/발사대 시각 Transform (비워 두면 _launchOrigin 사용)")]
        [SerializeField] private Transform _reloadVisualTransform = null;

        [Tooltip("장전 완료 순간 대기 인디케이터가 튀어오르는 펀치 스케일 배수")]
        [SerializeField, Min(1f)] private float _reloadCompletePunchScale = 1.32f;

        [Tooltip("장전 완료 시 반짝임 연출 지속 시간(초)")]
        [SerializeField, Min(0.05f)] private float _reloadFlashDuration = 0.18f;

        [Tooltip("장전 완료 순간 일시적으로 적용할 밝은 하이라이트 색상")]
        [SerializeField] private Color _reloadFlashColor = new Color(0.65f, 0.96f, 1f, 1f);

        [Header("동적 발사대 (Dynamic Launch Origin) & 시선 유도 UX 설정")]
        [Tooltip("동적 발사대가 하단 중앙(0도) 기준으로 이동할 기본 최대 각도 범위 (도 단위)")]
        [SerializeField, Range(0f, 65f)] private float _launchArcHalfAngle = 32f;

        [Tooltip("레거시/폴백용 슬라이드 속도 파라미터 (기존 Inspector 호환 유지)")]
        [SerializeField, Min(0.5f)] private float _launchSlideSpeed = 7.5f;

        [Tooltip("ShiftOnShot 모드에서 SmoothStep으로 다음 지점까지 미끄러지는 이동 시간 (초, 쿨타임과 유사한 0.55~0.65 권장)")]
        [SerializeField, Min(0.15f)] private float _shiftSlideDuration = 0.62f;

        [Tooltip("ShiftOnShot 랜덤 재배치 시 현재 각도와 보장할 최소 이동 각도 차이 (0 이하면 _launchArcHalfAngle × 0.75 자동 적용)")]
        [SerializeField, Min(0f)] private float _minShiftAngleDelta = 0f;

        [Tooltip("PendulumOrbit 모드에서 하단 호를 왕복하는 편안한 각속도 (라디안/초)")]
        [SerializeField, Min(0.1f)] private float _pendulumSpeed = 0.48f;

        [Tooltip("체크 시 PendulumOrbit 모드에서 드래그 조준 중에도 발사대가 멈추지 않고 호를 따라 계속 왕복 이동합니다.")]
        [SerializeField] private bool _continuePendulumWhileAiming = true;

        [Tooltip("PendulumOrbit 모드에서 플레이어가 조준 드래그 중일 때의 이동 속도 배율 (기본 1 = 조준 중에도 동일 속도로 실시간 왕복)")]
        [SerializeField, Range(0f, 1f)] private float _pendulumAimSpeedMultiplier = 1f;

        [Tooltip("FullOrbit 모드에서 중심 별 주위를 360° 공전할 궤도 반지름 (0 이하면 기본 발사대-항성 간 거리 자동 사용)")]
        [SerializeField, Min(0f)] private float _fullOrbitRadius = 0f;

        [Tooltip("FullOrbit 모드 공전 각속도 (도/초, 멀미 방지를 위해 14 ~ 20°/초 권장)")]
        [SerializeField, Range(8f, 35f)] private float _fullOrbitAngularSpeed = 16f;

        [Tooltip("FullOrbit / EllipticalOrbit 모드에서 표시할 360° 닫힌 궤도 레일의 은은한 투명도 (기본 0.12)")]
        [SerializeField, Range(0.02f, 0.5f)] private float _fullOrbitRailAlpha = 0.12f;

        [Header("좌·우 측면 발사각 제한 (중력 커브 슈팅 정체성)")]
        [Tooltip("체크 시 항성 정면 직사를 차단하고 좌·우 허용 측면 섹터로 발사 방향을 클램핑합니다.")]
        [SerializeField] private bool _restrictDirectStarLaunch = true;

        [Tooltip("항성 정면 방향(0°) 기준 좌·우 금지 반각 (도 단위, 기본 32° — 이 안쪽은 정면 직사 불가)")]
        [SerializeField, Range(0f, 75f)] private float _minAngleFromStarDirDeg = 32f;

        [Tooltip("항성 정면 방향(0°) 기준 좌·우 최대 허용 각도 (도 단위, 기본 105° — 수평축 기준 -15° ~ +58° 섹터 형성)")]
        [SerializeField, Range(45f, 150f)] private float _maxAngleFromStarDirDeg = 105f;

        [Tooltip("금지 구역 중앙(0°) 근처에서 좌/우 경계 떨림을 방지하는 히스테리시스 여유 각도 (도 단위, 기본 3°)")]
        [SerializeField, Range(0f, 12f)] private float _angleClampHysteresisDeg = 3f;

        [Tooltip("조준 중 발사 원점에 표시할 좌·우 허용 섹터 가이드 반지름 길이 (월드 단위)")]
        [SerializeField, Min(0.4f)] private float _sectorGuideLength = 1.45f;

        [Tooltip("평상시 좌·우 허용 섹터 가이드 색상 (은은한 반투명 시안)")]
        [SerializeField] private Color _sectorGuideNormalColor = new Color(0.45f, 0.90f, 1.00f, 0.34f);

        [Tooltip("금지된 중앙 구역으로 당겨 클램핑이 작동 중일 때 해당 측 경계 가이드 강조 색상 (주황-앰버)")]
        [SerializeField] private Color _sectorGuideClampedColor = new Color(1.00f, 0.62f, 0.18f, 0.88f);

        [Tooltip("동적 발사대 모드에서 화면 하단에 표시할 은은한 발사 궤도 레일 색상 (alpha ≈ 0.15)")]
        [SerializeField] private Color _launchRailColor = new Color(0.75f, 0.92f, 1f, 0.15f);

        [Tooltip("발사 궤도 레일의 선 두께 (월드 단위)")]
        [SerializeField, Min(0.005f)] private float _launchRailWidth = 0.03f;

        [Tooltip("ShiftOnShot 이동 시 다음 도착 지점을 먼저 안내하는 예고 링(Target Beacon) 색상")]
        [SerializeField] private Color _destinationBeaconColor = new Color(0.55f, 0.92f, 1f, 0.65f);

        [Tooltip("발사대 도착 및 장전 완료 순간 퍼지는 도착 핑(Arrival Ping) 링 색상")]
        [SerializeField] private Color _arrivalPingColor = new Color(0.68f, 0.96f, 1f, 0.82f);

        [Tooltip("도착 핑 링이 퍼지며 사라지는 지속 시간 (초)")]
        [SerializeField, Min(0.1f)] private float _arrivalPingDuration = 0.34f;

        [Tooltip("도착 핑 링의 최대 확장 반지름 (월드 단위)")]
        [SerializeField, Min(0.2f)] private float _arrivalPingMaxRadius = 0.72f;

        [Header("카메라 참조 (선택)")]
        [Tooltip("비워 두면 Awake에서 Camera.main을 자동으로 캐싱합니다.")]
        [SerializeField] private Camera _mainCamera;

        private readonly List<RaycastResult> _uiRaycastResults = new List<RaycastResult>(8);
        private readonly Vector3[] _railPoints = new Vector3[RailSegmentCount + 1];
        private readonly Vector3[] _fullOrbitRailPoints = new Vector3[FullOrbitRailSegmentCount];
        private readonly Vector3[] _unitRingPoints = new Vector3[RingSegmentCount];
        private readonly Vector3[] _unitBeaconPoints = new Vector3[BeaconSegmentCount];
        private readonly Vector3[] _tensionRingPoints = new Vector3[RingSegmentCount];
        private readonly Vector3[] _arrivalPingPoints = new Vector3[RingSegmentCount];
        private readonly Vector3[] _beaconPoints = new Vector3[BeaconSegmentCount];
        private readonly Vector3[] _leftSectorPoints = new Vector3[SectorGuidePointCount];
        private readonly Vector3[] _rightSectorPoints = new Vector3[SectorGuidePointCount];

        private Transform _cachedTransform;
        private Transform _cameraTransform;
        private Transform _arcCenterTransform;
        private bool _useFixedOrbitCenterPosition;
        private Vector2 _fixedOrbitCenterPosition;
        private int _fullOrbitDirectionSign = 1;
        private float _activeFullOrbitSpeedDeg = 16f;
        private float _activeOrbitEccentricity;
        private float _activeOrbitTiltDeg;
        private float _activeEllipseSemiMajor = 6.8f;
        private float _activeEllipseSemiMinor = 6.8f;
        private float _activeEllipseFocusShift;
        private int _lastAllowedSideSign = 1;
        private bool _isLaunchAngleClamped;
        private int _clampedSideSign;
        private Transform _activeReloadVisual;
        private SpriteRenderer _reloadSpriteRenderer;
        private Vector3 _reloadBaseScale = Vector3.one;
        private Color _reloadBaseColor = Color.white;
        private Vector3 _baseLaunchWorldPosition;
        private float _launchArcRadius = 6.8f;
        private bool _hasCachedBaseLaunchPosition;

        private LineRenderer _launchRailLine;
        private LineRenderer _destinationBeaconLine;
        private LineRenderer _arrivalPingLine;
        private LineRenderer _tensionRingLine;
        private LineRenderer _leftSectorGuideLine;
        private LineRenderer _rightSectorGuideLine;
        private TrailRenderer _launchMoveTrail;
        private bool _visualHelpersInitialized;

        private LaunchOriginMode _launchOriginMode = LaunchOriginMode.FixedCenter;
        private float _activeArcHalfAngle;
        private float _currentLaunchAngle;
        private float _shiftStartAngle;
        private float _targetLaunchAngle;
        private float _shiftSlideElapsed;
        private bool _isSlidingToNextShot;
        private float _pendulumPhase;
        private int _shiftSideSign = 1;
        private int _shiftStepIndex;

        private float _cooldownRemaining;
        private float _reloadFlashRemaining;
        private float _arrivalPingElapsed = -1f;
        private Vector2 _arrivalPingOrigin;
        private float _beaconPulseTime;

        private PointerEventData _pointerEventData;
        private EventSystem _cachedEventSystem;
        private bool _inputEnabled = true;
        private bool _isAiming;
        private bool _hasValidDrag;
        private bool _hasReachedMaxTension;
        private Vector2 _dragStartScreenPos;
        private Vector2 _currentPointerScreenPos;
        private Vector2 _currentLaunchVelocity;
        private float _currentNormalizedPower;

        /// <summary>조준이 시작되었을 때 호출됩니다.</summary>
        public event Action OnAimStarted;

        /// <summary>드래그 거리가 최대 파워(_maxDragDistance)에 도달한 순간 1회 호출됩니다.</summary>
        public event Action OnMaxTensionReached;

        /// <summary>조준 중 매 프레임 계산된 발사 속도 벡터를 전달합니다. 최소 드래그 거리 미만이면 Vector2.zero가 전달됩니다.</summary>
        public event Action<Vector2> OnAimUpdated;

        /// <summary>최소 드래그 거리 미만에서 손을 떼거나 조준이 중단되어 발사가 취소되었을 때 호출됩니다.</summary>
        public event Action OnAimCancelled;

        /// <summary>유효한 드래그 후 손을 떼어 발사가 확정되었을 때 최종 발사 속도 벡터를 전달합니다.</summary>
        public event Action<Vector2> OnLaunched;

        /// <summary>발사 후 장전 쿨타임이 완료되어 다음 발사가 가능해진 순간 호출됩니다.</summary>
        public event Action OnReloadCompleted;

        /// <summary>발사 기준점 Transform</summary>
        public Transform LaunchOrigin => _launchOrigin;

        /// <summary>발사 시작 2D 월드 좌표 (_launchOrigin의 실시간 position 참조)</summary>
        public Vector2 LaunchPosition
        {
            get
            {
                if (_launchOrigin != null)
                {
                    Vector3 originPos = _launchOrigin.position;
                    return new Vector2(originPos.x, originPos.y);
                }

                if (_cachedTransform == null)
                {
                    _cachedTransform = transform;
                }

                Vector3 selfPos = _cachedTransform.position;
                return new Vector2(selfPos.x, selfPos.y);
            }
        }

        /// <summary>현재 조준 드래그 중인지 여부</summary>
        public bool IsAiming => _isAiming;

        /// <summary>현재 정규화된 당김 세기 (0 ~ 1)</summary>
        public float CurrentNormalizedPower => _currentNormalizedPower;

        /// <summary>현재 설정된 최대 발사 속도 (월드 단위/초)</summary>
        public float MaxLaunchSpeed => Mathf.Max(_minLaunchSpeed, _maxDragDistance * _launchForceMultiplier);

        /// <summary>현재 발사 후 장전 쿨타임 대기 중인지 여부</summary>
        public bool IsOnCooldown => _cooldownRemaining > 0f;

        /// <summary>현재 장전 완료 진행률 (0 = 발사 직후, 1 = 장전 완료)</summary>
        public float CooldownProgress => _shotCooldown > 0f
            ? 1f - Mathf.Clamp01(_cooldownRemaining / _shotCooldown)
            : 1f;

        /// <summary>현재 활성화된 동적 발사대 모드</summary>
        public LaunchOriginMode CurrentLaunchOriginMode => _launchOriginMode;

        /// <summary>현재 발사대의 공전 각도 (도 단위, 0° = 항성 하단 중앙, 반시계 방향 증가)</summary>
        public float CurrentLaunchAngle => _currentLaunchAngle;

        /// <summary>현재 발사대 공전 기준 중심 2D 월드 좌표 (항성 또는 쌍성계 무게중심)</summary>
        public Vector2 OrbitCenterPosition => ResolveOrbitCenter2D();

        /// <summary>현재 발사대에 적용 중인 공전 반지름 (월드 단위)</summary>
        public float EffectiveOrbitRadius => ((_launchOriginMode == LaunchOriginMode.FullOrbit || _launchOriginMode == LaunchOriginMode.EllipticalOrbit) && _fullOrbitRadius > 0.1f)
            ? _fullOrbitRadius
            : _launchArcRadius;

        /// <summary>현재 조준 방향이 좌·우 측면 발사각 제한에 의해 경계각으로 클램핑 중인지 여부</summary>
        public bool IsLaunchAngleClamped => _isLaunchAngleClamped;

        /// <summary>슬링샷 입력 허용 여부 (비활성화 시 진행 중인 조준은 자동 취소됨)</summary>
        public bool InputEnabled
        {
            get => _inputEnabled;
            set
            {
                if (_inputEnabled == value)
                {
                    return;
                }

                _inputEnabled = value;
                if (!_inputEnabled && _isAiming)
                {
                    CancelAim();
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticMaterials()
        {
            s_sharedVisualMaterial = null;
        }

        private void Awake()
        {
            _cachedTransform = transform;
            CacheLaunchAndReloadVisuals();
            EnsureVisualHelpersInitialized();

            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
            }

            if (_mainCamera != null)
            {
                _cameraTransform = _mainCamera.transform;
            }
            else
            {
                Debug.LogError($"[{nameof(SlingshotController)}] 메인 카메라를 찾을 수 없습니다. MainCamera 태그 또는 _mainCamera 필드를 확인하세요.", this);
            }

            if (_launchOrigin == null)
            {
                Debug.LogWarning($"[{nameof(SlingshotController)}] _launchOrigin이 할당되지 않아 현재 오브젝트 위치를 발사 기준점으로 사용합니다.", this);
            }
        }

        private void OnDisable()
        {
            if (_isAiming)
            {
                CancelAim();
            }

            HideTransientVisuals();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && _isAiming)
            {
                CancelAim();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && _isAiming)
            {
                CancelAim();
            }
        }

        private void Update()
        {
            UpdateCooldownAndReloadVisuals();
            UpdateDynamicLaunchOrigin();
            UpdateDestinationBeaconVisual();
            UpdateArrivalPingVisual();

            if (!_inputEnabled || _mainCamera == null)
            {
                return;
            }

            Pointer pointer = Pointer.current;
            if (pointer == null)
            {
                if (_isAiming)
                {
                    CancelAim();
                }
                return;
            }

            Vector2 pointerScreenPos = pointer.position.ReadValue();

            if (!_isAiming)
            {
                // 발사 장전 쿨타임 중에는 새 조준 시작을 차단해 광클/연타 돌파 방지
                if (_cooldownRemaining > 0f)
                {
                    return;
                }

                if (pointer.press.wasPressedThisFrame)
                {
                    // HUD 버튼(도감/설정/업그레이드 등) 위에서의 터치 시작은 슬링샷 조준으로 처리하지 않음
                    if (IsPointerOverUI(pointerScreenPos))
                    {
                        return;
                    }

                    BeginAim(pointerScreenPos);
                    UpdateAim(pointerScreenPos);

                    // 단일 프레임 내 초고속 클릭(Press+Release) 예외 처리
                    if (pointer.press.wasReleasedThisFrame)
                    {
                        EndAim();
                    }
                }

                return;
            }

            UpdateAim(pointerScreenPos);

            if (pointer.press.wasReleasedThisFrame || !pointer.press.isPressed)
            {
                EndAim();
            }
        }

        /// <summary>
        /// [단일 진실 공급원] 드래그 당김 벡터를 최종 발사 속도(Vector2)로 변환합니다.
        /// 최대 힘 제한과 거듭제곱 세분화 커브(_dragPowerExponent)를 적용합니다.
        /// </summary>
        public Vector2 CalculateLaunchVelocity(Vector2 pullVector)
        {
            return CalculateLaunchVelocity(pullVector, out _);
        }

        /// <summary>
        /// [단일 진실 공급원] 드래그 당김 벡터를 최종 발사 속도(Vector2)와 정규화 파워(0~1)로 변환합니다.
        /// 좌·우 측면 발사각 제한(중앙 직사 금지 클램핑)을 단일 처리해 TrajectoryPredictor와 실제 발사체가 100% 동일한 결과를 공유합니다.
        /// </summary>
        public Vector2 CalculateLaunchVelocity(Vector2 pullVector, out float normalizedPower)
        {
            _isLaunchAngleClamped = false;
            _clampedSideSign = 0;

            float dragDistance = pullVector.magnitude;
            if (dragDistance < _minDragDistance)
            {
                normalizedPower = 0f;
                return Vector2.zero;
            }

            float clampedDistance = Mathf.Min(dragDistance, _maxDragDistance);
            float dragRange = Mathf.Max(0.01f, _maxDragDistance - _minDragDistance);
            normalizedPower = Mathf.Clamp01((clampedDistance - _minDragDistance) / dragRange);

            float curvedT = Mathf.Pow(normalizedPower, _dragPowerExponent);
            float launchSpeed = Mathf.Lerp(_minLaunchSpeed, MaxLaunchSpeed, curvedT);
            Vector2 launchDirection = pullVector / dragDistance;

            if (_restrictDirectStarLaunch && _minAngleFromStarDirDeg > 0.1f)
            {
                launchDirection = ClampLaunchDirectionToSideSectors(launchDirection);
            }

            return launchDirection * launchSpeed;
        }

        private Vector2 ClampLaunchDirectionToSideSectors(Vector2 rawDirection)
        {
            Vector2 toStar = ResolveOrbitCenter2D() - LaunchPosition;
            if (toStar.sqrMagnitude <= 1e-6f)
            {
                return rawDirection;
            }

            Vector2 toStarDir = toStar.normalized;
            float signedAngle = Vector2.SignedAngle(toStarDir, rawDirection);

            // 금지 구역 중앙(±_angleClampHysteresisDeg)에서 좌/우 방향이 튀지 않도록 직전 방향 유지
            if (signedAngle > _angleClampHysteresisDeg)
            {
                _lastAllowedSideSign = 1;
            }
            else if (signedAngle < -_angleClampHysteresisDeg)
            {
                _lastAllowedSideSign = -1;
            }

            float minDeg = Mathf.Clamp(_minAngleFromStarDirDeg, 0f, 80f);
            float maxDeg = Mathf.Clamp(_maxAngleFromStarDirDeg, minDeg + 5f, 165f);
            float absAngle = Mathf.Abs(signedAngle);

            if (absAngle < minDeg)
            {
                _isLaunchAngleClamped = true;
                _clampedSideSign = _lastAllowedSideSign;
                return RotateUnitVector2(toStarDir, _lastAllowedSideSign * minDeg);
            }

            if (absAngle > maxDeg)
            {
                int side = signedAngle >= 0f ? 1 : -1;
                _lastAllowedSideSign = side;
                _isLaunchAngleClamped = true;
                _clampedSideSign = side;
                return RotateUnitVector2(toStarDir, side * maxDeg);
            }

            return rawDirection;
        }

        private static Vector2 RotateUnitVector2(Vector2 dir, float angleDegrees)
        {
            float rad = angleDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            return new Vector2(
                (dir.x * cos) - (dir.y * sin),
                (dir.x * sin) + (dir.y * cos));
        }

        /// <summary>
        /// 정규화된 당김 세기(0~1)에 따라 하늘색(약) → 노란색(중) → 주황/붉은색(최대) 색상을 계산합니다.
        /// </summary>
        public Color EvaluatePowerColor(float normalizedPower)
        {
            float t = Mathf.Clamp01(normalizedPower);
            if (t <= 0.5f)
            {
                return Color.Lerp(_weakPowerColor, _midPowerColor, t * 2f);
            }

            return Color.Lerp(_midPowerColor, _maxPowerColor, (t - 0.5f) * 2f);
        }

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
            _shiftSideSign = 1;
            _shiftStepIndex = 0;

            SetMoveTrailEmitting(false, clearExisting: true);
            ApplyLaunchOriginAngle(0f);
            SetMoveTrailEmitting(false, clearExisting: true);

            RebuildLaunchRailVisual();
            HideTransientVisuals();
            ResetCooldownImmediate();
        }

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
                _launchRailLine.positionCount = FullOrbitRailSegmentCount;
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
            _launchRailLine.positionCount = RailSegmentCount + 1;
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

            _destinationBeaconLine.positionCount = BeaconSegmentCount;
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

            _arrivalPingLine.positionCount = RingSegmentCount;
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

            _tensionRingLine.positionCount = RingSegmentCount;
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
                Vector2 dir = RotateUnitVector2(toStarDir, angleDeg);
                buffer[1 + i] = new Vector3(
                    origin.x + (dir.x * _sectorGuideLength),
                    origin.y + (dir.y * _sectorGuideLength),
                    z);
            }

            buffer[SectorGuidePointCount - 1] = origin3;

            Color guideColor = isHighlighted ? _sectorGuideClampedColor : _sectorGuideNormalColor;
            float width = isHighlighted ? 0.036f : 0.022f;

            line.positionCount = SectorGuidePointCount;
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
            // 좌측 → 중앙/우측, 우측 → 중앙/좌측, 중앙 → 좌측/우측 자연 분포 보장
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
            _shiftSideSign = _targetLaunchAngle >= 0f ? -1 : 1;
            _shiftStepIndex++;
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

        private void BeginAim(Vector2 screenPosition)
        {
            _isAiming = true;
            _hasValidDrag = false;
            _hasReachedMaxTension = false;
            _isLaunchAngleClamped = false;
            _clampedSideSign = 0;
            _dragStartScreenPos = screenPosition;
            _currentPointerScreenPos = screenPosition;
            _currentLaunchVelocity = Vector2.zero;
            _currentNormalizedPower = 0f;

            UpdateSectorGuideVisuals(true);
            OnAimStarted?.Invoke();
        }

        private void UpdateAim(Vector2 screenPosition)
        {
            _currentPointerScreenPos = screenPosition;

            // 순수 스크린 드래그 변위(터치 시작점 → 현재 포인터)만 사용해
            // PendulumOrbit 발사대 이동이나 카메라 쉐이크 중에도 조준 각도·세기가 뒤틀리지 않도록 보장
            Vector2 pullVector = CalculateWorldPullVector(_dragStartScreenPos, _currentPointerScreenPos);
            Vector2 computedVelocity = CalculateLaunchVelocity(pullVector, out float normalizedPower);

            if (computedVelocity.sqrMagnitude <= Mathf.Epsilon)
            {
                _hasValidDrag = false;
                _hasReachedMaxTension = false;
                _currentLaunchVelocity = Vector2.zero;
                _currentNormalizedPower = 0f;
                UpdateTensionRingVisual(false, 0f);
            }
            else
            {
                _hasValidDrag = true;
                _currentLaunchVelocity = computedVelocity;
                _currentNormalizedPower = normalizedPower;
                UpdateTensionRingVisual(true, normalizedPower);

                if (normalizedPower >= 0.999f)
                {
                    if (!_hasReachedMaxTension)
                    {
                        _hasReachedMaxTension = true;
                        OnMaxTensionReached?.Invoke();
                    }
                }
                else if (_hasReachedMaxTension && normalizedPower < 0.9f)
                {
                    _hasReachedMaxTension = false;
                }
            }

            // 좌·우 허용 발사 섹터 가이드 갱신 (금지 중앙 구역 진입 시 클램핑 강조)
            UpdateSectorGuideVisuals(true);

            // 동적 발사대(PendulumOrbit / FullOrbit / EllipticalOrbit) 홀드 중에도 매 프레임 최신 LaunchOrigin.position 기준 궤적 갱신
            OnAimUpdated?.Invoke(_currentLaunchVelocity);
        }

        private Vector2 CalculateWorldPullVector(Vector2 startScreenPos, Vector2 currentScreenPos)
        {
            if (_mainCamera != null && _mainCamera.orthographic)
            {
                if (_cameraTransform == null)
                {
                    _cameraTransform = _mainCamera.transform;
                }

                float screenHeight = Mathf.Max(1f, Screen.height);
                float worldUnitsPerPixel = (2f * _mainCamera.orthographicSize) / screenHeight;
                float dx = (startScreenPos.x - currentScreenPos.x) * worldUnitsPerPixel;
                float dy = (startScreenPos.y - currentScreenPos.y) * worldUnitsPerPixel;

                // 카메라가 FullOrbit으로 360° 회전 중이어도 아래로 당기면 항상 화면 위쪽(항성 방향)으로 발사되도록 투영
                Vector3 camRight = _cameraTransform.right;
                Vector3 camUp = _cameraTransform.up;
                return new Vector2(
                    (camRight.x * dx) + (camUp.x * dy),
                    (camRight.y * dx) + (camUp.y * dy));
            }

            return ScreenToWorld2D(startScreenPos) - ScreenToWorld2D(currentScreenPos);
        }

        private void EndAim()
        {
            if (!_hasValidDrag)
            {
                CancelAim();
                return;
            }

            Vector2 launchVelocity = _currentLaunchVelocity;
            _isAiming = false;
            _hasValidDrag = false;
            _hasReachedMaxTension = false;
            _isLaunchAngleClamped = false;
            _clampedSideSign = 0;
            _currentLaunchVelocity = Vector2.zero;
            _currentNormalizedPower = 0f;
            UpdateTensionRingVisual(false, 0f);
            UpdateSectorGuideVisuals(false);

            // 발사 이벤트를 먼저 발행해 현재 발사대 좌표에서 운석을 생성한 뒤 쿨타임 및 부드러운 다음 각도 이동 시작
            OnLaunched?.Invoke(launchVelocity);

            if (_shotCooldown > 0f)
            {
                _cooldownRemaining = _shotCooldown;
                _reloadFlashRemaining = 0f;
                if (_activeReloadVisual != null)
                {
                    _activeReloadVisual.localScale = Vector3.zero;
                }
            }

            AdvanceShiftOnShotTarget();
        }

        private void CancelAim()
        {
            _isAiming = false;
            _hasValidDrag = false;
            _hasReachedMaxTension = false;
            _isLaunchAngleClamped = false;
            _clampedSideSign = 0;
            _currentLaunchVelocity = Vector2.zero;
            _currentNormalizedPower = 0f;
            UpdateTensionRingVisual(false, 0f);
            UpdateSectorGuideVisuals(false);

            OnAimCancelled?.Invoke();
        }

        private bool IsPointerOverUI(Vector2 screenPosition)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }

            if (_pointerEventData == null || _cachedEventSystem != eventSystem)
            {
                _cachedEventSystem = eventSystem;
                _pointerEventData = new PointerEventData(eventSystem);
            }

            _pointerEventData.Reset();
            _pointerEventData.position = screenPosition;
            _uiRaycastResults.Clear();
            eventSystem.RaycastAll(_pointerEventData, _uiRaycastResults);

            bool hasUIHit = _uiRaycastResults.Count > 0;
            _uiRaycastResults.Clear();
            return hasUIHit;
        }

        private Vector2 ScreenToWorld2D(Vector2 screenPosition)
        {
            if (_cameraTransform == null)
            {
                _cameraTransform = _mainCamera.transform;
            }

            float planeDistance = Mathf.Abs(_cameraTransform.position.z);
            Vector3 screenPoint = new Vector3(screenPosition.x, screenPosition.y, planeDistance);
            Vector3 worldPoint = _mainCamera.ScreenToWorldPoint(screenPoint);
            return new Vector2(worldPoint.x, worldPoint.y);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _minDragDistance = Mathf.Max(0.01f, _minDragDistance);
            _maxDragDistance = Mathf.Max(_minDragDistance + 0.1f, _maxDragDistance);
            _launchForceMultiplier = Mathf.Max(0.1f, _launchForceMultiplier);
            _minLaunchSpeed = Mathf.Max(0.5f, _minLaunchSpeed);
            _dragPowerExponent = Mathf.Clamp(_dragPowerExponent, 1f, 2.5f);
            _tensionRingMinRadius = Mathf.Max(0.05f, _tensionRingMinRadius);
            _tensionRingMaxRadius = Mathf.Max(_tensionRingMinRadius, _tensionRingMaxRadius);
            _shotCooldown = Mathf.Max(0f, _shotCooldown);
            _reloadCompletePunchScale = Mathf.Max(1f, _reloadCompletePunchScale);
            _reloadFlashDuration = Mathf.Max(0.05f, _reloadFlashDuration);
            _launchArcHalfAngle = Mathf.Clamp(_launchArcHalfAngle, 0f, 65f);
            _launchSlideSpeed = Mathf.Max(0.5f, _launchSlideSpeed);
            _shiftSlideDuration = Mathf.Max(0.15f, _shiftSlideDuration);
            _minShiftAngleDelta = Mathf.Max(0f, _minShiftAngleDelta);
            _pendulumSpeed = Mathf.Max(0.1f, _pendulumSpeed);
            _pendulumAimSpeedMultiplier = Mathf.Clamp01(_pendulumAimSpeedMultiplier);
            _fullOrbitRadius = Mathf.Max(0f, _fullOrbitRadius);
            _fullOrbitAngularSpeed = Mathf.Clamp(_fullOrbitAngularSpeed, 8f, 35f);
            _fullOrbitRailAlpha = Mathf.Clamp(_fullOrbitRailAlpha, 0.02f, 0.5f);
            _minAngleFromStarDirDeg = Mathf.Clamp(_minAngleFromStarDirDeg, 0f, 75f);
            _maxAngleFromStarDirDeg = Mathf.Clamp(_maxAngleFromStarDirDeg, _minAngleFromStarDirDeg + 5f, 150f);
            _angleClampHysteresisDeg = Mathf.Clamp(_angleClampHysteresisDeg, 0f, 12f);
            _sectorGuideLength = Mathf.Max(0.4f, _sectorGuideLength);
            _launchRailWidth = Mathf.Max(0.005f, _launchRailWidth);
            _arrivalPingDuration = Mathf.Max(0.1f, _arrivalPingDuration);
            _arrivalPingMaxRadius = Mathf.Max(0.2f, _arrivalPingMaxRadius);
        }
#endif
    }
}
