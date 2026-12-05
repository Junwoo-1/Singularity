using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace StarForger.Gameplay
{
    /// <summary>
    /// 화면 어디든 터치/클릭 후 드래그하는 상대 좌표 가상 슬링샷 입력을 처리합니다.
    /// Unity 6 New Input System의 Pointer.current를 사용하여 별도 InputActions 에셋 없이 마우스와 터치를 모두 지원합니다.
    /// </summary>
    public class SlingshotController : MonoBehaviour
    {
        [Header("발사 기준 및 조작 설정")]
        [Tooltip("발사체와 궤적 예측선이 시작될 기준 Transform")]
        [SerializeField] private Transform _launchOrigin = null;

        [Tooltip("이 거리(월드 단위) 미만으로 드래그 후 손을 떼면 발사가 취소됩니다.")]
        [SerializeField, Min(0.01f)] private float _minDragDistance = 0.25f;

        [Tooltip("최대 파워로 인정되는 드래그 거리 상한선 (월드 단위)")]
        [SerializeField, Min(0.1f)] private float _maxDragDistance = 2.5f;

        [Tooltip("드래그 거리(클램핑됨)에 곱해질 발사 속도 배수")]
        [SerializeField, Min(0.1f)] private float _launchForceMultiplier = 5f;

        [Header("카메라 참조 (선택)")]
        [Tooltip("비워 두면 Awake에서 Camera.main을 자동으로 캐싱합니다.")]
        [SerializeField] private Camera _mainCamera;

        private readonly List<RaycastResult> _uiRaycastResults = new List<RaycastResult>(8);

        private Transform _cachedTransform;
        private Transform _cameraTransform;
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

        /// <summary>발사 기준점 Transform</summary>
        public Transform LaunchOrigin => _launchOrigin;

        /// <summary>발사 시작 2D 월드 좌표 (_launchOrigin 미지정 시 현재 오브젝트 위치 사용)</summary>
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
                if (pointer.press.wasPressedThisFrame)
                {
                    // HUD 버튼(도감 등) 위에서의 터치 시작은 슬링샷 조준으로 처리하지 않음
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
                _currentLaunchVelocity = launchDirection * (clampedDistance * _launchForceMultiplier);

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

            OnLaunched?.Invoke(launchVelocity);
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
        }
#endif
    }
}
