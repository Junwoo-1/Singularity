using System;
using System.Text;
using StarForger.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.UI
{
    /// <summary>
    /// 천체 도감 그리드 내 개별 별 카드 슬롯을 표시하고 클릭 이벤트를 전달하는 UI 컴포넌트입니다.
    /// 해금 여부에 따라 원본 색상/이름 또는 어두운 실루엣/"???" 상태로 전환합니다.
    /// </summary>
    public class EncyclopediaSlotUI : MonoBehaviour
    {
        [Header("슬롯 UI 요소 참조")]
        [Tooltip("슬롯 선택 입력을 받을 UI Button (비워 두면 현재 오브젝트에서 자동 탐색)")]
        [SerializeField] private Button _button = null;

        [Tooltip("별 아이콘 또는 미해금 실루엣을 표시할 UI Image")]
        [SerializeField] private Image _starIcon = null;

        [Tooltip("스테이지 카탈로그 번호를 표시할 TextMeshPro 텍스트 (예: No.001)")]
        [SerializeField] private TMP_Text _numberText = null;

        [Tooltip("별 이름 또는 미해금 표기(???)를 표시할 TextMeshPro 텍스트")]
        [SerializeField] private TMP_Text _nameText = null;

        [Tooltip("클리어 최고 기록(최소 발사 횟수)을 표시할 텍스트 (선택 사항)")]
        [SerializeField] private TMP_Text _bestRecordText = null;

        [Tooltip("최고 기록 뱃지 전체 오브젝트 (선택 사항, 미해금 시 자동 비활성화)")]
        [SerializeField] private GameObject _bestRecordBadge = null;

        [Tooltip("현재 선택된 슬롯임을 강조할 외곽선/하이라이트 오브젝트 (선택 사항)")]
        [SerializeField] private GameObject _selectedHighlight = null;

        [Tooltip("패치 3: 획득한 3성 마스터리 별점(★★★)을 표시할 텍스트 (선택 사항)")]
        [SerializeField] private TMP_Text _starsText = null;

        [Header("표시 스타일 및 문구 설정")]
        [Tooltip("미해금 별 아이콘에 적용할 어두운 실루엣 색상")]
        [SerializeField] private Color _lockedSilhouetteColor = new Color(0.12f, 0.12f, 0.15f, 1f);

        [Tooltip("미해금 별 이름 자리에 표시할 문자열")]
        [SerializeField] private string _lockedStarName = "???";

        [Tooltip("최고 기록 뱃지 포맷 문자열 ({0}: 최소 사용 운석 수)")]
        [SerializeField] private string _bestRecordFormat = "최소 {0}발";

        private static readonly StringBuilder s_numberBuilder = new StringBuilder(32);
        private static readonly string[] s_starLabels = { string.Empty, "★ ☆ ☆", "★ ★ ☆", "★ ★ ★" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticBuffers()
        {
            s_numberBuilder.Clear();
        }

        private StarStageData _stageData;
        private StageProgressRecord _record;
        private Action<StarStageData, StageProgressRecord> _onClicked;
        private Sprite _defaultStarSprite;
        private StarStageData _cachedStageData;
        private StarArchetypeData _cachedArchetype;
        private string _cachedStarName;
        private int _cachedStageNumber;
        private int _cachedBestUsedAmmo;
        private int _cachedBestStars;
        private bool _cachedIsCleared;
        private bool _cachedIsBossStage;
        private bool _hasBoundVisualState;
        private bool _hasCachedDefaultSprite;
        private bool _isClickListenerRegistered;

        /// <summary>현재 슬롯에 바인딩된 스테이지 데이터</summary>
        public StarStageData StageData => _stageData;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (_isClickListenerRegistered && _button != null)
            {
                _button.onClick.RemoveListener(HandleButtonClicked);
                _isClickListenerRegistered = false;
            }
        }

        /// <summary>
        /// 슬롯에 별 데이터와 해금/최고 기록 정보를 바인딩하여 UI를 갱신합니다.
        /// </summary>
        public void Setup(
            StarStageData data,
            StageProgressRecord record,
            Action<StarStageData, StageProgressRecord> onClicked)
        {
            EnsureInitialized();

            _stageData = data;
            _record = record;
            _onClicked = onClicked;

            if (data == null)
            {
                return;
            }

            // 수백 개 슬롯 재오픈 시 변경이 없는 슬롯의 TMP 메시 재빌드 및 레이아웃 갱신을 생략
            if (_hasBoundVisualState
                && ReferenceEquals(_cachedStageData, data)
                && _cachedStageNumber == data.stageNumber
                && ReferenceEquals(_cachedArchetype, data.archetype)
                && string.Equals(_cachedStarName, data.starName, StringComparison.Ordinal)
                && _cachedIsCleared == record.isCleared
                && _cachedBestUsedAmmo == record.bestUsedAmmo
                && _cachedBestStars == record.bestStars
                && _cachedIsBossStage == data.isBossStage)
            {
                return;
            }

            _cachedStageData = data;
            _cachedStageNumber = data.stageNumber;
            _cachedArchetype = data.archetype;
            _cachedStarName = data.starName;
            _cachedIsCleared = record.isCleared;
            _cachedBestUsedAmmo = record.bestUsedAmmo;
            _cachedBestStars = record.bestStars;
            _cachedIsBossStage = data.isBossStage;
            _hasBoundVisualState = true;

            if (_starIcon != null)
            {
                Sprite targetSprite = data.archetype != null && data.archetype.starSprite != null
                    ? data.archetype.starSprite
                    : _defaultStarSprite;
                if (_starIcon.sprite != targetSprite)
                {
                    _starIcon.sprite = targetSprite;
                }

                Color targetColor = record.isCleared
                    ? (data.archetype != null && data.archetype.starTintColor.a > 0f
                        ? data.archetype.starTintColor
                        : Color.white)
                    : _lockedSilhouetteColor;

                if (_starIcon.color != targetColor)
                {
                    _starIcon.color = targetColor;
                }
            }

            if (_numberText != null)
            {
                int stageNumber = Mathf.Max(0, data.stageNumber);
                s_numberBuilder.Clear();
                s_numberBuilder.Append("No.");
                if (stageNumber < 100)
                {
                    s_numberBuilder.Append('0');
                }
                if (stageNumber < 10)
                {
                    s_numberBuilder.Append('0');
                }
                s_numberBuilder.Append(stageNumber);
                if (data.isBossStage)
                {
                    s_numberBuilder.Append(" ★");
                }
                _numberText.SetText(s_numberBuilder);
            }

            if (_nameText != null)
            {
                string displayName = record.isCleared
                    ? (string.IsNullOrEmpty(data.starName) ? string.Empty : data.starName)
                    : _lockedStarName;
                _nameText.SetText(displayName);
            }

            UpdateBestRecordBadge(record);
            UpdateStarsVisual(record);
        }

        private void UpdateStarsVisual(StageProgressRecord record)
        {
            if (_starsText == null)
            {
                return;
            }

            bool showStars = record.isCleared;
            if (_starsText.gameObject != gameObject && _starsText.gameObject.activeSelf != showStars)
            {
                _starsText.gameObject.SetActive(showStars);
            }

            if (showStars)
            {
                int starCount = Mathf.Clamp(record.bestStars <= 0 ? 1 : record.bestStars, 1, 3);
                _starsText.SetText(s_starLabels[starCount]);
            }
            else if (_starsText.gameObject == gameObject)
            {
                _starsText.SetText(string.Empty);
            }
        }

        /// <summary>
        /// 슬롯의 선택 강조 표시 상태를 변경합니다.
        /// </summary>
        public void SetSelected(bool isSelected)
        {
            if (_selectedHighlight != null && _selectedHighlight.activeSelf != isSelected)
            {
                _selectedHighlight.SetActive(isSelected);
            }
        }

        private void EnsureInitialized()
        {
            if (_button == null)
            {
                TryGetComponent(out _button);
            }

            if (!_hasCachedDefaultSprite && _starIcon != null)
            {
                _defaultStarSprite = _starIcon.sprite;
                _hasCachedDefaultSprite = true;
            }

            if (!_isClickListenerRegistered && _button != null)
            {
                _button.onClick.AddListener(HandleButtonClicked);
                _isClickListenerRegistered = true;
            }
        }

        private void UpdateBestRecordBadge(StageProgressRecord record)
        {
            bool hasBestRecord = record.isCleared && record.bestUsedAmmo > 0;

            if (_bestRecordBadge != null && _bestRecordBadge.activeSelf != hasBestRecord)
            {
                _bestRecordBadge.SetActive(hasBestRecord);
            }

            if (_bestRecordText == null)
            {
                return;
            }

            if (hasBestRecord)
            {
                if (_bestRecordText.gameObject != gameObject && !_bestRecordText.gameObject.activeSelf)
                {
                    _bestRecordText.gameObject.SetActive(true);
                }

                _bestRecordText.SetText(_bestRecordFormat, record.bestUsedAmmo);
            }
            else if (_bestRecordBadge == null)
            {
                if (_bestRecordText.gameObject != gameObject)
                {
                    _bestRecordText.gameObject.SetActive(false);
                }
                else
                {
                    _bestRecordText.SetText(string.Empty);
                }
            }
        }

        private void HandleButtonClicked()
        {
            _onClicked?.Invoke(_stageData, _record);
        }
    }
}
