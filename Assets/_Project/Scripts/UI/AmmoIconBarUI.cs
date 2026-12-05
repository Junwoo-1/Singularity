using StarForger.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.UI
{
    /// <summary>
    /// 화면 하단 발사 영역 아래에 잔여 운석 수를 아이콘 가로 배열로 표시하는 HUD 컴포넌트입니다.
    /// Awake에서 최대 슬롯 수만큼 Image를 사전 풀링하며, 소모되는 아이콘은 축소·페이드 연출 후 비활성화됩니다.
    /// </summary>
    public class AmmoIconBarUI : MonoBehaviour
    {
        private enum SlotPhase : byte
        {
            Hidden,
            Active,
            PopIn,
            Consuming
        }

        private struct SlotVisualState
        {
            public Image Icon;
            public RectTransform Rect;
            public SlotPhase Phase;
            public float Timer;
        }

        [Header("시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("잔여 운석 변경 이벤트(OnAmmoChanged)를 구독할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Header("아이콘 풀링 설정")]
        [Tooltip("아이콘들이 가로로 배치될 컨테이너 Transform (비워 두면 현재 오브젝트 사용)")]
        [SerializeField] private Transform _iconContainer = null;

        [Tooltip("운석 아이콘 복제용 템플릿 Image (미할당 시 컨테이너의 기존 자식 Image 또는 기본 원형 Image 사용)")]
        [SerializeField] private Image _iconTemplate = null;

        [Tooltip("최대 풀링 슬롯 개수 초과 시 '+N'을 표시할 선택적 텍스트")]
        [SerializeField] private TMP_Text _overflowText = null;

        [Tooltip("Awake에서 미리 생성·캐싱할 최대 운석 아이콘 슬롯 수")]
        [SerializeField, Range(5, 24)] private int _maxIconSlots = 15;

        [Tooltip("템플릿 미할당 시 생성되는 아이콘의 기본 크기 (픽셀)")]
        [SerializeField, Min(12f)] private float _defaultIconSize = 36f;

        [Header("아이콘 색상 및 소모 연출")]
        [Tooltip("활성 잔여 운석 아이콘의 기본 색상")]
        [SerializeField] private Color _activeIconColor = new Color(0.86f, 0.95f, 1f, 1f);

        [Tooltip("운석 소모 시 축소·페이드 연출에 걸리는 시간(실시간 초)")]
        [SerializeField, Min(0.05f)] private float _consumeAnimDuration = 0.22f;

        [Tooltip("운석 충전/업그레이드 시 팝인 연출에 걸리는 시간(실시간 초)")]
        [SerializeField, Min(0.05f)] private float _popInAnimDuration = 0.18f;

        private SlotVisualState[] _slots;
        private int _lastDisplayedAmmo = -1;
        private int _animatingSlotCount;
        private bool _isInitialized;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();

            if (_gameManager != null)
            {
                _gameManager.OnAmmoChanged += HandleAmmoChanged;
                ApplyAmmoCount(_gameManager.CurrentAmmo, animateChanges: false);
            }
        }

        private void OnDisable()
        {
            if (_gameManager != null)
            {
                _gameManager.OnAmmoChanged -= HandleAmmoChanged;
            }
        }

        private void Update()
        {
            if (_animatingSlotCount <= 0 || _slots == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            int activeAnimations = 0;

            for (int i = 0; i < _slots.Length; i++)
            {
                SlotVisualState state = _slots[i];
                if (state.Phase != SlotPhase.Consuming && state.Phase != SlotPhase.PopIn)
                {
                    continue;
                }

                if (state.Icon == null)
                {
                    state.Phase = SlotPhase.Hidden;
                    _slots[i] = state;
                    continue;
                }

                state.Timer += dt;

                if (state.Phase == SlotPhase.Consuming)
                {
                    float t = Mathf.Clamp01(state.Timer / _consumeAnimDuration);
                    float inv = 1f - t;
                    float scale = Mathf.Lerp(0.05f, 1f, inv * inv);
                    state.Rect.localScale = new Vector3(scale, scale, 1f);

                    Color c = _activeIconColor;
                    c.a = _activeIconColor.a * inv;
                    state.Icon.color = c;

                    if (t >= 1f)
                    {
                        state.Phase = SlotPhase.Hidden;
                        state.Icon.gameObject.SetActive(false);
                        state.Rect.localScale = Vector3.one;
                        state.Icon.color = _activeIconColor;
                    }
                    else
                    {
                        activeAnimations++;
                    }
                }
                else if (state.Phase == SlotPhase.PopIn)
                {
                    float t = Mathf.Clamp01(state.Timer / _popInAnimDuration);
                    float scale = Mathf.Lerp(1.32f, 1f, t);
                    state.Rect.localScale = new Vector3(scale, scale, 1f);
                    state.Icon.color = _activeIconColor;

                    if (t >= 1f)
                    {
                        state.Phase = SlotPhase.Active;
                        state.Rect.localScale = Vector3.one;
                    }
                    else
                    {
                        activeAnimations++;
                    }
                }

                _slots[i] = state;
            }

            _animatingSlotCount = activeAnimations;
        }

        /// <summary>
        /// 잔여 운석 수를 아이콘 바에 반영합니다. 감소 시 소모 아이콘에 축소·페이드 연출을 적용합니다.
        /// </summary>
        public void ApplyAmmoCount(int currentAmmo, bool animateChanges = true)
        {
            EnsureInitialized();
            if (_slots == null)
            {
                return;
            }

            int clampedVisible = Mathf.Clamp(currentAmmo, 0, _slots.Length);
            int previousVisible = _lastDisplayedAmmo >= 0
                ? Mathf.Clamp(_lastDisplayedAmmo, 0, _slots.Length)
                : clampedVisible;

            int animCount = 0;

            for (int i = 0; i < _slots.Length; i++)
            {
                SlotVisualState state = _slots[i];
                if (state.Icon == null)
                {
                    continue;
                }

                if (i < clampedVisible)
                {
                    if (!state.Icon.gameObject.activeSelf)
                    {
                        state.Icon.gameObject.SetActive(true);
                    }

                    if (animateChanges && i >= previousVisible)
                    {
                        state.Phase = SlotPhase.PopIn;
                        state.Timer = 0f;
                        state.Rect.localScale = new Vector3(1.32f, 1.32f, 1f);
                        state.Icon.color = _activeIconColor;
                        animCount++;
                    }
                    else
                    {
                        state.Phase = SlotPhase.Active;
                        state.Timer = 0f;
                        state.Rect.localScale = Vector3.one;
                        state.Icon.color = _activeIconColor;
                    }
                }
                else if (animateChanges && i < previousVisible && state.Icon.gameObject.activeSelf)
                {
                    state.Phase = SlotPhase.Consuming;
                    state.Timer = 0f;
                    state.Rect.localScale = Vector3.one;
                    state.Icon.color = _activeIconColor;
                    animCount++;
                }
                else
                {
                    state.Phase = SlotPhase.Hidden;
                    state.Timer = 0f;
                    state.Rect.localScale = Vector3.one;
                    state.Icon.color = _activeIconColor;
                    if (state.Icon.gameObject.activeSelf)
                    {
                        state.Icon.gameObject.SetActive(false);
                    }
                }

                _slots[i] = state;
            }

            _animatingSlotCount = animCount;
            _lastDisplayedAmmo = currentAmmo;

            if (_overflowText != null)
            {
                int overflow = currentAmmo - _slots.Length;
                bool showOverflow = overflow > 0;
                if (_overflowText.gameObject.activeSelf != showOverflow)
                {
                    _overflowText.gameObject.SetActive(showOverflow);
                }

                if (showOverflow)
                {
                    _overflowText.SetText("+{0}", overflow);
                }
            }
        }

        private void EnsureInitialized()
        {
            if (_isInitialized)
            {
                return;
            }

            if (_gameManager == null)
            {
                _gameManager = FindFirstObjectByType<GameManager>();
            }

            if (_iconContainer == null)
            {
                _iconContainer = transform;
            }

            int capacity = Mathf.Clamp(_maxIconSlots, 5, 24);
            _slots = new SlotVisualState[capacity];

            int collectedCount = 0;

            // 씬/에디터 툴에서 이미 배치해 둔 자식 아이콘 Image가 있다면 우선 재사용
            for (int i = 0; i < _iconContainer.childCount && collectedCount < capacity; i++)
            {
                Transform child = _iconContainer.GetChild(i);
                if (_overflowText != null && child == _overflowText.transform)
                {
                    continue;
                }

                Image img = child.GetComponent<Image>();
                if (img == null)
                {
                    continue;
                }

                if (_iconTemplate == null)
                {
                    _iconTemplate = img;
                }

                RegisterSlot(collectedCount, img);
                collectedCount++;
            }

            // 부족한 슬롯은 Awake에서 1회 사전 생성 (런타임 Instantiate 없음)
            for (int i = collectedCount; i < capacity; i++)
            {
                Image created = CreateSlotImage(i);
                RegisterSlot(i, created);
            }

            if (_overflowText != null)
            {
                _overflowText.transform.SetAsLastSibling();
                _overflowText.gameObject.SetActive(false);
            }

            _isInitialized = true;
        }

        private void RegisterSlot(int index, Image icon)
        {
            icon.raycastTarget = false;
            icon.color = _activeIconColor;
            icon.gameObject.SetActive(false);

            _slots[index] = new SlotVisualState
            {
                Icon = icon,
                Rect = icon.rectTransform,
                Phase = SlotPhase.Hidden,
                Timer = 0f
            };
        }

        private Image CreateSlotImage(int index)
        {
            if (_iconTemplate != null)
            {
                Image clone = Instantiate(_iconTemplate, _iconContainer);
                clone.name = $"AmmoIcon_{index:00}";
                return clone;
            }

            GameObject obj = new GameObject($"AmmoIcon_{index:00}", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(_iconContainer, false);

            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(_defaultIconSize, _defaultIconSize);

            Image img = obj.GetComponent<Image>();
            img.color = _activeIconColor;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private void HandleAmmoChanged(int currentAmmo, int _)
        {
            bool animate = _lastDisplayedAmmo >= 0;
            ApplyAmmoCount(currentAmmo, animateChanges: animate);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _maxIconSlots = Mathf.Clamp(_maxIconSlots, 5, 24);
            _defaultIconSize = Mathf.Max(12f, _defaultIconSize);
            _consumeAnimDuration = Mathf.Max(0.05f, _consumeAnimDuration);
            _popInAnimDuration = Mathf.Max(0.05f, _popInAnimDuration);
        }
#endif
    }
}
