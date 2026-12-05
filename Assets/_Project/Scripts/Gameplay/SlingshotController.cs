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
    /// 비선형 발사력 곡선, 연타 방지 장전 쿨타임 연출, 스테이지별 동적 발사대(FixedCenter/ShiftOnShot/PendulumOrbit)를 통합 제어합니다.
    /// </summary>
    public class SlingshotController : MonoBehaviour
    {
        private static readonly float[] ShiftArcNormalizedSteps = { 0.92f, 0.72f, 1.0f, 0.58f, 0.84f, 0.66f };

        [Header("발사 기준 및 조작 설정")]
        [Tooltip("발사체와 궤적 예측선이 시작될 기준 Transform")]
        [SerializeField] private Transform _launchOrigin = null;

        [Tooltip("이 거리(월드 단위) 미만으로 드래그 후 손을 떼면 발사가 취소됩니다.")]
        [SerializeField, Min(0.01f)] private float _minDragDistance = 0.35f;

        [Tooltip("최대 파워로 인정되는 드래그 거리 상한선 (월드 단위)")]
        [SerializeField, Min(0.1f)] private float _maxDragDistance = 3.4f;

        [Tooltip("드래그 거리(클램핑됨)에 곱해질 최대 발사 속도 계수 (최대 속도 = _maxDragDistance * _launchForceMultiplier)")]
        [SerializeField, Min(0.1f)] private float _launchForceMultiplier = 5.5f;

        [Tooltip("최소 유효 드래그 직후 적용되는 저에너지 발사 속도 하한 (약한 샷이 항성으로 낙하하도록 튜닝)")]
        [SerializeField, Min(0.5f)] private float _minLaunchSpeed = 2.6f;

        [Tooltip("드래그 비율에 적용할 비선형 지수 (> 1이면 약한 당김 구간을 세밀하게 제어)")]
        [SerializeField, Range(1f, 2.5f)] private float _dragPowerExponent = 1.35f;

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

        [Header("동적 발사대 (Dynamic Launch Origin) 설정")]
        [Tooltip("동적 발사대가 하단 중앙(0도) 기준으로 이동할 기본 최대 각도 범위 (도 단위)")]
        [SerializeField, Range(0f, 65f)] private float _launchArcHalfAngle = 32f;

        [Tooltip("ShiftOnShot 모드에서 새 발사 각도로 슬라이드 이동하는 보간 속도")]
        [SerializeField, Min(0.5f)] private float _launchSlideSpeed = 7.5f;

        [Tooltip("PendulumOrbit 모드에서 하단 호를 왕복하는 기본 각속도 (라디안/초)")]
        [SerializeField, Min(0.1f)] private float _pendulumSpeed = 0.85f;

        [Tooltip("PendulumOrbit 모드에서 플레이어가 조준 드래그 중일 때의 이동 속도 배율 (0 = 완전 일시정지, 0.15 = 슬로우)")]
        [SerializeField, Range(0f, 1f)] private float _pendulumAimSpeedMultiplier = 0.15f;

        [Header("카메라 참조 (선택)")]
        [Tooltip("비워 두면 Awake에서 Camera.main을 자동으로 캐싱합니다.")]
        [SerializeField] private Camera _mainCamera;

        private readonly List<RaycastResult> _uiRaycastResults = new List<RaycastResult>(8);

        private Transform _cachedTransform;
        private Transform _cameraTransform;
        private Transform _arcCenterTransform;
        private Transform _activeReloadVisual;
        private SpriteRenderer _reloadSpriteRenderer;
        private Vector3 _reloadBaseScale = Vector3.one;
        private Color _reloadBaseColor = Color.white;
        private Vector3 _baseLaunchWorldPosition;
        private float _launchArcRadius = 6.8f;
        private bool _hasCachedBaseLaunchPosition;

        private LaunchOriginMode _launchOriginMode = LaunchOriginMode.FixedCenter;
        private float _activeArcHalfAngle;
        private float _currentLaunchAngle;
        private float _targetLaunchAngle;
        private float _pendulumPhase;
        private int _shiftSideSign = 1;
        private int _shiftStepIndex;

        private float _cooldownRemaining;
        private float _reloadFlashRemaining;

        private PointerEventData _pointerEventData;
        private EventSystem _cachedEventSystem;
        private bool _inputEnabled = true;
        private bool _isAiming;
        private bool _hasValidDrag;
        private bool _hasReachedMaxTension;
        private Vector2 _dragStartWorldPos;
        private Vector2 _currentLaunchVelocity;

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

        /// <summary>현재 발사 후 장전 쿨타임 대기 중인지 여부</summary>
        public bool IsOnCooldown => _cooldownRemaining > 0f;

        /// <summary>현재 장전 완료 진행률 (0 = 발사 직후, 1 = 장전 완료)</summary>
        public float CooldownProgress => _shotCooldown > 0f
            ? 1f - Mathf.Clamp01(_cooldownRemaining / _shotCooldown)
            : 1f;

        /// <summary>현재 활성화된 동적 발사대 모드</summary>
        public LaunchOriginMode CurrentLaunchOriginMode => _launchOriginMode;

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

        private void Awake()
        {
            _cachedTransform = transform;
            CacheLaunchAndReloadVisuals();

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
        /// 스테이지 설정에 맞춰 동적 발사대 모드, 이동 각도 범위, 호 기준 중심(TargetStar)을 초기화합니다.
        /// </summary>
        public void ConfigureLaunchOrigin(LaunchOriginMode mode, float arcHalfAngle, Transform arcCenter = null)
        {
            CacheLaunchAndReloadVisuals();

            _launchOriginMode = mode;
            _activeArcHalfAngle = Mathf.Clamp(arcHalfAngle > 0f ? arcHalfAngle : _launchArcHalfAngle, 0f, 65f);
            _arcCenterTransform = arcCenter;

            if (_arcCenterTransform != null && _hasCachedBaseLaunchPosition)
            {
                Vector2 centerPos = _arcCenterTransform.position;
                Vector2 basePos = _baseLaunchWorldPosition;
                float computedRadius = Vector2.Distance(centerPos, basePos);
                _launchArcRadius = Mathf.Max(2f, computedRadius);
            }

            _currentLaunchAngle = 0f;
            _targetLaunchAngle = 0f;
            _pendulumPhase = 0f;
            _shiftSideSign = 1;
            _shiftStepIndex = 0;

            ApplyLaunchOriginAngle(0f);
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

                    if (_reloadSpriteRenderer != null)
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

                    if (_reloadSpriteRenderer != null)
                    {
                        _reloadSpriteRenderer.color = Color.Lerp(_reloadBaseColor, _reloadFlashColor, t);
                    }
                }
            }
        }

        private void UpdateDynamicLaunchOrigin()
        {
            if (_launchOrigin == null || _launchOriginMode == LaunchOriginMode.FixedCenter || _activeArcHalfAngle <= 0.01f)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_launchOriginMode == LaunchOriginMode.ShiftOnShot)
            {
                if (!Mathf.Approximately(_currentLaunchAngle, _targetLaunchAngle))
                {
                    _currentLaunchAngle = Mathf.Lerp(
                        _currentLaunchAngle,
                        _targetLaunchAngle,
                        1f - Mathf.Exp(-_launchSlideSpeed * dt));

                    if (Mathf.Abs(_currentLaunchAngle - _targetLaunchAngle) <= 0.05f)
                    {
                        _currentLaunchAngle = _targetLaunchAngle;
                    }

                    ApplyLaunchOriginAngle(_currentLaunchAngle);
                }
            }
            else if (_launchOriginMode == LaunchOriginMode.PendulumOrbit)
            {
                float speedScale = _isAiming ? _pendulumAimSpeedMultiplier : 1f;
                if (speedScale > 0f)
                {
                    _pendulumPhase += _pendulumSpeed * speedScale * dt;
                    _currentLaunchAngle = Mathf.Sin(_pendulumPhase) * _activeArcHalfAngle;
                    ApplyLaunchOriginAngle(_currentLaunchAngle);
                }
            }
        }

        private void AdvanceShiftOnShotTarget()
        {
            if (_launchOriginMode != LaunchOriginMode.ShiftOnShot || _activeArcHalfAngle <= 0.01f)
            {
                return;
            }

            float normalizedMagnitude = ShiftArcNormalizedSteps[_shiftStepIndex % ShiftArcNormalizedSteps.Length];
            _shiftStepIndex++;
            _targetLaunchAngle = _shiftSideSign * normalizedMagnitude * _activeArcHalfAngle;
            _shiftSideSign = -_shiftSideSign;
        }

        private void ApplyLaunchOriginAngle(float angleDegrees)
        {
            if (_launchOrigin == null)
            {
                return;
            }

            if (_arcCenterTransform != null && !Mathf.Approximately(angleDegrees, 0f))
            {
                Vector3 centerPos = _arcCenterTransform.position;
                float rad = angleDegrees * Mathf.Deg2Rad;
                float x = centerPos.x + (Mathf.Sin(rad) * _launchArcRadius);
                float y = centerPos.y - (Mathf.Cos(rad) * _launchArcRadius);
                _launchOrigin.position = new Vector3(x, y, _baseLaunchWorldPosition.z);
                return;
            }

            if (_hasCachedBaseLaunchPosition)
            {
                if (Mathf.Approximately(angleDegrees, 0f))
                {
                    _launchOrigin.position = _baseLaunchWorldPosition;
                    return;
                }

                // 기준 중심이 없을 때도 기본 하단 호를 따라 이동
                float rad = angleDegrees * Mathf.Deg2Rad;
                float x = _baseLaunchWorldPosition.x + (Mathf.Sin(rad) * _launchArcRadius);
                float y = (_baseLaunchWorldPosition.y + _launchArcRadius) - (Mathf.Cos(rad) * _launchArcRadius);
                _launchOrigin.position = new Vector3(x, y, _baseLaunchWorldPosition.z);
            }
        }

        private void BeginAim(Vector2 screenPosition)
        {
            _isAiming = true;
            _hasValidDrag = false;
            _hasReachedMaxTension = false;
            _dragStartWorldPos = ScreenToWorld2D(screenPosition);
            _currentLaunchVelocity = Vector2.zero;

            OnAimStarted?.Invoke();
        }

        private void UpdateAim(Vector2 screenPosition)
        {
            Vector2 currentWorldPos = ScreenToWorld2D(screenPosition);

            // 상대 좌표 가상 슬링샷: 드래그 벡터의 반대 방향으로 발사 벡터 계산
            Vector2 pullVector = _dragStartWorldPos - currentWorldPos;
            float dragDistance = pullVector.magnitude;

            if (dragDistance < _minDragDistance)
            {
                _hasValidDrag = false;
                _hasReachedMaxTension = false;
                _currentLaunchVelocity = Vector2.zero;
            }
            else
            {
                _hasValidDrag = true;
                float clampedDistance = Mathf.Min(dragDistance, _maxDragDistance);
                Vector2 launchDirection = pullVector / dragDistance;

                // 비선형 발사력 곡선: 약한 당김 구간에서는 저에너지 정밀 낙하 샷, 강한 당김에서는 고속 스윙바이 샷 구현
                float dragRange = Mathf.Max(0.01f, _maxDragDistance - _minDragDistance);
                float normalizedPull = Mathf.Clamp01((clampedDistance - _minDragDistance) / dragRange);
                float curvedPower = Mathf.Pow(normalizedPull, _dragPowerExponent);
                float maxLaunchSpeed = Mathf.Max(_minLaunchSpeed, _maxDragDistance * _launchForceMultiplier);
                float launchSpeed = Mathf.Lerp(_minLaunchSpeed, maxLaunchSpeed, curvedPower);

                _currentLaunchVelocity = launchDirection * launchSpeed;

                if (dragDistance >= _maxDragDistance)
                {
                    if (!_hasReachedMaxTension)
                    {
                        _hasReachedMaxTension = true;
                        OnMaxTensionReached?.Invoke();
                    }
                }
                else if (_hasReachedMaxTension && dragDistance < _maxDragDistance * 0.9f)
                {
                    _hasReachedMaxTension = false;
                }
            }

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
            _isAiming = false;
            _hasValidDrag = false;
            _hasReachedMaxTension = false;
            _currentLaunchVelocity = Vector2.zero;

            // 발사 이벤트를 먼저 발행해 현재 발사대 좌표에서 운석을 생성한 뒤 쿨타임 및 다음 각도 이동 시작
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
            _currentLaunchVelocity = Vector2.zero;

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
            _maxDragDistance = Mathf.Max(_minDragDistance, _maxDragDistance);
            _launchForceMultiplier = Mathf.Max(0.1f, _launchForceMultiplier);
            _minLaunchSpeed = Mathf.Max(0.5f, _minLaunchSpeed);
            _dragPowerExponent = Mathf.Clamp(_dragPowerExponent, 1f, 2.5f);
            _shotCooldown = Mathf.Max(0f, _shotCooldown);
            _reloadCompletePunchScale = Mathf.Max(1f, _reloadCompletePunchScale);
            _reloadFlashDuration = Mathf.Max(0.05f, _reloadFlashDuration);
            _launchArcHalfAngle = Mathf.Clamp(_launchArcHalfAngle, 0f, 65f);
            _launchSlideSpeed = Mathf.Max(0.5f, _launchSlideSpeed);
            _pendulumSpeed = Mathf.Max(0.1f, _pendulumSpeed);
            _pendulumAimSpeedMultiplier = Mathf.Clamp01(_pendulumAimSpeedMultiplier);
        }
#endif
    }
}
