using System;
using System.Collections.Generic;
using StarForger.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace StarForger.Gameplay
{
    /// <summary>
    /// 화면 어디든 터치/클릭 후 드래그하는 상대 좌표 가상 슬링샷 입력을 처리하며,
    /// 단일 진실 공급원(CalculateLaunchVelocity) 기반 비선형 발사력 커브·좌·우 측면 발사각 제한·장력 색상 피드백,
    /// 연타 방지 장전 쿨타임 연출, 동적 발사대(Fixed/Shift/Pendulum/FullOrbit/EllipticalOrbit) 및 시선 유도 UX를 통합 제어합니다.
    /// (책임별 partial 분리: SlingshotController / .Ballistics / .Orbit / .Visuals)
    /// </summary>
    public partial class SlingshotController : MonoBehaviour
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

#pragma warning disable 0414
        [Tooltip("레거시/폴백용 슬라이드 속도 파라미터 (기존 Inspector 호환 유지)")]
        [SerializeField, Min(0.5f)] private float _launchSlideSpeed = 7.5f;
#pragma warning restore 0414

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
            CancelAimIfActive();
            HideTransientVisuals();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                CancelAimIfActive();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                CancelAimIfActive();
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
                CancelAimIfActive();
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
        /// 현재 조준 드래그가 진행 중인 경우 안전하게 취소하고 시각 가이드를 숨깁니다.
        /// (팝업 오픈, 스테이지 전환, 포커스 상실 시 상태 정합성 보장용)
        /// </summary>
        public void CancelAimIfActive()
        {
            if (_isAiming)
            {
                CancelAim();
            }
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
            // PendulumOrbit/FullOrbit/EllipticalOrbit 발사대 이동이나 카메라 쉐이크 중에도 조준 각도·세기가 뒤틀리지 않도록 보장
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

            // 동적 발사대 홀드 중에도 매 프레임 최신 LaunchOrigin.position 기준 궤적 갱신
            OnAimUpdated?.Invoke(_currentLaunchVelocity);
        }

        private void EndAim()
        {
            if (!_hasValidDrag)
            {
                CancelAim();
                return;
            }

            Vector2 launchVelocity = _currentLaunchVelocity;
            ResetAimTrackingState();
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
            ResetAimTrackingState();
            UpdateTensionRingVisual(false, 0f);
            UpdateSectorGuideVisuals(false);

            OnAimCancelled?.Invoke();
        }

        private void ResetAimTrackingState()
        {
            _isAiming = false;
            _hasValidDrag = false;
            _hasReachedMaxTension = false;
            _isLaunchAngleClamped = false;
            _clampedSideSign = 0;
            _currentLaunchVelocity = Vector2.zero;
            _currentNormalizedPower = 0f;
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
