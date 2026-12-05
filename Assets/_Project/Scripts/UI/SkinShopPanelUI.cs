using System;
using System.Text;
using StarForger.Core;
using StarForger.Data;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace StarForger.UI
{
    /// <summary>
    /// StarDust 재화 소비처인 6종 운석 스킨 & 트레일 격납고(Skin Hangar) 모달 UI입니다.
    /// 2열 그리드 카드(색상 미리보기, 이름, 가격 / [장착] / [장착중])를 제공하며
    /// 모달 입력 잠금 및 Android 뒤로가기(AppLifecycleManager) 닫기 스택과 연동됩니다.
    /// </summary>
    public class SkinShopPanelUI : MonoBehaviour
    {
        private const string InputLockKey = "SkinShop";

        [Serializable]
        public struct SkinCardView
        {
            public Image CardBackground;
            public Image PreviewCoreImage;
            public Image PreviewTrailImage;
            public TMP_Text NameText;
            public TMP_Text DescriptionText;
            public Button ActionButton;
            public Image ActionButtonBackground;
            public TMP_Text ActionLabelText;
        }

        [Header("시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("보유 StarDust·누적 별·스킨 구매/장착을 관리할 UpgradeManager")]
        [SerializeField] private UpgradeManager _upgradeManager = null;

        [Tooltip("모달 오픈/클로즈 시 게임플레이 입력 잠금을 제어할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Header("패널 및 헤더 UI")]
        [Tooltip("활성/비활성 전환할 스킨 격납고 루트 오브젝트 (비워 두면 현재 오브젝트 사용)")]
        [SerializeField] private GameObject _panelRoot = null;

        [Tooltip("격납고 팝업을 닫을 [닫기] 버튼")]
        [SerializeField] private Button _closeButton = null;

        [Tooltip("상단에 보유 StarDust 및 누적 별 수를 표시할 텍스트")]
        [SerializeField] private TMP_Text _headerBalanceText = null;

        [Tooltip("6종 스킨 카드 뷰 배열 (AsteroidSkinCatalog.Presets 순서와 1:1 매핑)")]
        [SerializeField] private SkinCardView[] _skinCards = null;

        [Header("카드 및 버튼 상태 색상")]
        [Tooltip("현재 장착 중인 스킨 카드 배경 색상")]
        [SerializeField] private Color _equippedCardBgColor = new Color(0.14f, 0.28f, 0.44f, 0.98f);

        [Tooltip("일반 스킨 카드 배경 색상")]
        [SerializeField] private Color _normalCardBgColor = new Color(0.10f, 0.14f, 0.24f, 0.96f);

        [Tooltip("[장착중] 버튼 배경 색상")]
        [SerializeField] private Color _equippedBtnColor = new Color(0.16f, 0.68f, 0.42f, 1f);

        [Tooltip("[장착] 버튼 배경 색상")]
        [SerializeField] private Color _equipBtnColor = new Color(0.20f, 0.62f, 0.96f, 1f);

        [Tooltip("구매 가능 / 무료 해금 가능 버튼 배경 색상")]
        [SerializeField] private Color _buyAffordableBtnColor = new Color(0.92f, 0.66f, 0.16f, 1f);

        [Tooltip("재화 부족 잠금 버튼 배경 색상")]
        [SerializeField] private Color _buyLockedBtnColor = new Color(0.22f, 0.26f, 0.36f, 0.92f);

        private readonly StringBuilder _sb = new StringBuilder(64);

        private UnityAction[] _cardClickActions;
        private bool _isOpen;
        private bool _isInitialized;
        private bool _isListenersBound;

        /// <summary>스킨 격납고 모달이 현재 열려 있는지 여부</summary>
        public bool IsOpen => _isOpen && GetPanelRoot().activeSelf;

        /// <summary>스킨 격납고 모달이 닫혔을 때 호출됩니다.</summary>
        public event Action OnClosed;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradeDataChanged += HandleUpgradeDataChanged;
            }
        }

        private void OnDisable()
        {
            _isOpen = false;
            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradeDataChanged -= HandleUpgradeDataChanged;
            }

            if (_gameManager != null)
            {
                _gameManager.SetGameplayInputLocked(InputLockKey, false);
            }
        }

        private void OnDestroy()
        {
            UnbindListeners();
        }

        /// <summary>
        /// 스킨 격납고 모달을 열고 배경 슬링샷 입력을 잠근 뒤 6종 스킨 카드 상태를 갱신합니다.
        /// </summary>
        public void Open()
        {
            EnsureInitialized();

            GameObject root = GetPanelRoot();
            if (!root.activeSelf)
            {
                root.SetActive(true);
            }

            _isOpen = true;
            RefreshUI();

            if (_gameManager != null)
            {
                _gameManager.SetGameplayInputLocked(InputLockKey, true);
            }
        }

        /// <summary>
        /// 스킨 격납고 모달을 닫고 배경 슬링샷 입력 잠금을 해제합니다.
        /// </summary>
        public void Close()
        {
            GameObject root = GetPanelRoot();
            if (!_isOpen && !root.activeSelf)
            {
                return;
            }

            _isOpen = false;
            if (root.activeSelf)
            {
                root.SetActive(false);
            }

            if (_gameManager != null)
            {
                _gameManager.SetGameplayInputLocked(InputLockKey, false);
            }

            OnClosed?.Invoke();
        }

        /// <summary>
        /// 현재 보유 StarDust, 누적 별 수 및 6종 스킨의 해금/장착 상태를 UI에 반영합니다. (Zero-GC)
        /// </summary>
        public void RefreshUI()
        {
            EnsureInitialized();
            if (_upgradeManager == null)
            {
                return;
            }

            if (_headerBalanceText != null)
            {
                _sb.Clear();
                _sb.Append("StarDust: ");
                _sb.Append(_upgradeManager.StarDust);
                _sb.Append("   ·   누적 ★");
                _sb.Append(_upgradeManager.TotalEarnedStars);
                _headerBalanceText.SetText(_sb);
            }

            if (_skinCards == null)
            {
                return;
            }

            AsteroidSkinPreset[] presets = AsteroidSkinCatalog.Presets;
            string equippedId = _upgradeManager.EquippedSkinId;
            int currentDust = _upgradeManager.StarDust;

            int cardCount = Mathf.Min(_skinCards.Length, presets.Length);
            for (int i = 0; i < cardCount; i++)
            {
                AsteroidSkinPreset preset = presets[i];
                SkinCardView card = _skinCards[i];

                bool isUnlocked = _upgradeManager.IsSkinUnlocked(preset.Id);
                bool isEquipped = string.Equals(equippedId, preset.Id, StringComparison.OrdinalIgnoreCase);
                bool canUnlockByStars = !isUnlocked && _upgradeManager.CanUnlockSkinByStars(preset);
                bool canAfford = isUnlocked || canUnlockByStars || currentDust >= preset.StarDustCost;

                if (card.CardBackground != null)
                {
                    card.CardBackground.color = isEquipped ? _equippedCardBgColor : _normalCardBgColor;
                }

                if (card.PreviewCoreImage != null)
                {
                    card.PreviewCoreImage.color = preset.CoreColor;
                }

                if (card.PreviewTrailImage != null)
                {
                    Color trailPreview = preset.TrailHeadColor;
                    trailPreview.a = 1f;
                    card.PreviewTrailImage.color = trailPreview;
                }

                if (card.NameText != null)
                {
                    card.NameText.SetText(preset.DisplayName);
                }

                if (card.DescriptionText != null)
                {
                    card.DescriptionText.SetText(preset.Description);
                }

                if (card.ActionButton != null)
                {
                    card.ActionButton.interactable = !isEquipped && canAfford;
                }

                if (card.ActionButtonBackground != null)
                {
                    if (isEquipped)
                    {
                        card.ActionButtonBackground.color = _equippedBtnColor;
                    }
                    else if (isUnlocked)
                    {
                        card.ActionButtonBackground.color = _equipBtnColor;
                    }
                    else
                    {
                        card.ActionButtonBackground.color = canAfford ? _buyAffordableBtnColor : _buyLockedBtnColor;
                    }
                }

                if (card.ActionLabelText != null)
                {
                    if (isEquipped)
                    {
                        card.ActionLabelText.SetText("장착중");
                    }
                    else if (isUnlocked)
                    {
                        card.ActionLabelText.SetText("장착");
                    }
                    else if (canUnlockByStars)
                    {
                        card.ActionLabelText.SetText("★{0} 무료 해금", preset.RequiredTotalStars);
                    }
                    else if (preset.RequiredTotalStars > 0)
                    {
                        _sb.Clear();
                        _sb.Append(preset.StarDustCost);
                        _sb.Append(" / ★");
                        _sb.Append(preset.RequiredTotalStars);
                        card.ActionLabelText.SetText(_sb);
                    }
                    else
                    {
                        _sb.Clear();
                        _sb.Append(preset.StarDustCost);
                        _sb.Append(" Dust");
                        card.ActionLabelText.SetText(_sb);
                    }
                }
            }
        }

        private void EnsureInitialized()
        {
            if (!_isInitialized)
            {
                if (_upgradeManager == null)
                {
                    _upgradeManager = FindFirstObjectByType<UpgradeManager>();
                }

                if (_gameManager == null)
                {
                    _gameManager = FindFirstObjectByType<GameManager>();
                }

                _isInitialized = true;
            }

            if (!_isListenersBound)
            {
                if (_closeButton != null)
                {
                    _closeButton.onClick.AddListener(Close);
                }

                if (_skinCards != null && _skinCards.Length > 0)
                {
                    _cardClickActions = new UnityAction[_skinCards.Length];
                    for (int i = 0; i < _skinCards.Length; i++)
                    {
                        int capturedIndex = i;
                        if (_skinCards[i].ActionButton != null)
                        {
                            _cardClickActions[i] = () => HandleSkinCardClicked(capturedIndex);
                            _skinCards[i].ActionButton.onClick.AddListener(_cardClickActions[i]);
                        }
                    }
                }

                _isListenersBound = true;
            }
        }

        private void UnbindListeners()
        {
            if (!_isListenersBound)
            {
                return;
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveListener(Close);
            }

            if (_skinCards != null && _cardClickActions != null)
            {
                int count = Mathf.Min(_skinCards.Length, _cardClickActions.Length);
                for (int i = 0; i < count; i++)
                {
                    if (_skinCards[i].ActionButton != null && _cardClickActions[i] != null)
                    {
                        _skinCards[i].ActionButton.onClick.RemoveListener(_cardClickActions[i]);
                    }
                }
            }

            _isListenersBound = false;
        }

        private void HandleSkinCardClicked(int index)
        {
            if (_upgradeManager == null)
            {
                return;
            }

            AsteroidSkinPreset[] presets = AsteroidSkinCatalog.Presets;
            if (index < 0 || index >= presets.Length)
            {
                return;
            }

            _upgradeManager.TryPurchaseOrEquipSkin(presets[index].Id);
            RefreshUI();
        }

        private void HandleUpgradeDataChanged()
        {
            if (GetPanelRoot().activeInHierarchy)
            {
                RefreshUI();
            }
        }

        private GameObject GetPanelRoot()
        {
            return _panelRoot != null ? _panelRoot : gameObject;
        }
    }
}
