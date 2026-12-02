using System;
using System.Collections.Generic;
using System.Text;
using StarForger.Core;
using StarForger.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.UI
{
    /// <summary>
    /// StageDatabase와 UpgradeManager의 해금 기록을 기반으로 전체 천체 도감 목록과
    /// 상세 천문 정보 및 선택한 별 즉시 도전 기능을 제공하는 팝업 UI 컨트롤러입니다.
    /// 최초 오픈 시 슬롯을 한 번만 생성·캐싱해 재오픈 시 Instantiate/Destroy 없이 갱신합니다.
    /// </summary>
    public class EncyclopediaPanelUI : MonoBehaviour
    {
        [Header("데이터 및 매니저 참조 (비워 두면 자동 탐색)")]
        [Tooltip("전체 별 목록을 읽어올 StageDatabase 에셋 (비워 두면 StageLoader에서 참조)")]
        [SerializeField] private StageDatabase _stageDatabase = null;

        [Tooltip("해금 여부와 최소 발사 기록을 조회할 UpgradeManager")]
        [SerializeField] private UpgradeManager _upgradeManager = null;

        [Tooltip("입력 잠금 제어 및 선택한 별 스테이지 시작을 요청할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Header("패널 및 목록 그리드 UI")]
        [Tooltip("실제로 활성/비활성 전환할 도감 루트 오브젝트 (비워 두면 현재 오브젝트 사용)")]
        [SerializeField] private GameObject _panelRoot = null;

        [Tooltip("도감 창을 닫을 [닫기] 버튼")]
        [SerializeField] private Button _closeButton = null;

        [Tooltip("상단 수집률 텍스트 (예: 천체 도감 (2 / 5))")]
        [SerializeField] private TMP_Text _collectionCountText = null;

        [Tooltip("목록 스크롤 영역 ScrollRect (오픈 시 상단 초기화용, 선택 사항)")]
        [SerializeField] private ScrollRect _scrollRect = null;

        [Tooltip("EncyclopediaSlotUI 카드들이 배치될 GridLayoutGroup Content Transform")]
        [SerializeField] private Transform _slotContainer = null;

        [Tooltip("그리드에 생성할 개별 별 카드 슬롯 프리팹")]
        [SerializeField] private EncyclopediaSlotUI _slotPrefab = null;

        [Header("상세 정보 영역 (Detail View)")]
        [Tooltip("상세 정보 영역 루트 오브젝트 (선택 사항)")]
        [SerializeField] private GameObject _detailRoot = null;

        [Tooltip("선택한 별의 확대 프리뷰 이미지 (미해금 시 실루엣 표시)")]
        [SerializeField] private Image _detailStarImage = null;

        [Tooltip("선택한 별의 이름을 표시할 TextMeshPro 텍스트")]
        [SerializeField] private TMP_Text _detailStarNameText = null;

        [Tooltip("선택한 별의 카탈로그 ID를 표시할 TextMeshPro 텍스트")]
        [SerializeField] private TMP_Text _detailCatalogIdText = null;

        [Tooltip("선택한 별의 분광형을 표시할 TextMeshPro 텍스트")]
        [SerializeField] private TMP_Text _detailSpectralTypeText = null;

        [Tooltip("선택한 별의 지구와의 거리(광년)를 표시할 TextMeshPro 텍스트")]
        [SerializeField] private TMP_Text _detailDistanceText = null;

        [Tooltip("선택한 별의 천체 유형(tierDisplayName)을 표시할 TextMeshPro 텍스트")]
        [SerializeField] private TMP_Text _detailTierText = null;

        [Tooltip("선택한 별의 최고 기록(최소 발사 횟수)을 표시할 TextMeshPro 텍스트")]
        [SerializeField] private TMP_Text _detailBestRecordText = null;

        [Tooltip("선택한 별의 천문학적 설명 또는 미해금 안내 문구를 표시할 TextMeshPro 텍스트")]
        [SerializeField] private TMP_Text _detailDescriptionText = null;

        [Tooltip("해금된 별을 즉시 플레이할 수 있는 [이 별 도전하기] 버튼")]
        [SerializeField] private Button _challengeButton = null;

        [Header("표시 스타일 및 문구 설정")]
        [Tooltip("미해금 별 상세 이미지에 적용할 실루엣 색상")]
        [SerializeField] private Color _lockedSilhouetteColor = new Color(0.12f, 0.12f, 0.15f, 1f);

        [Tooltip("미해금 별 이름 자리에 표시할 문자열")]
        [SerializeField] private string _lockedStarName = "???";

        [Tooltip("미해금 별의 상세 메타 항목 자리에 표시할 문자열")]
        [SerializeField] private string _lockedMetadataText = "-";

        [Tooltip("미해금 별 클릭 시 설명 영역에 표시할 안내 문구")]
        [SerializeField] private string _lockedDescriptionMessage = "아직 발견되지 않은 천체입니다. 스테이지를 클리어해 별을 진화시키세요.";

        [Tooltip("상단 도감 수집률 포맷 ({0}: 해금 수, {1}: 전체 수)")]
        [SerializeField] private string _collectionCountFormat = "천체 도감 ({0} / {1})";

        [Tooltip("카탈로그 ID 접두사")]
        [SerializeField] private string _catalogIdPrefix = "카탈로그 ID: ";

        [Tooltip("분광형 접두사")]
        [SerializeField] private string _spectralTypePrefix = "분광형: ";

        [Tooltip("지구와의 거리 접두사")]
        [SerializeField] private string _distancePrefix = "지구와의 거리: ";

        [Tooltip("지구와의 거리 접미사")]
        [SerializeField] private string _distanceSuffix = " 광년";

        [Tooltip("천체 유형 접두사")]
        [SerializeField] private string _tierPrefix = "천체 유형: ";

        [Tooltip("최고 기록 접두사")]
        [SerializeField] private string _bestRecordPrefix = "최소 발사: ";

        [Tooltip("최고 기록 접미사")]
        [SerializeField] private string _bestRecordSuffix = "회";

        private readonly List<EncyclopediaSlotUI> _spawnedSlots = new List<EncyclopediaSlotUI>(32);
        private readonly StringBuilder _textBuilder = new StringBuilder(128);

        private Action<StarStageData, StageProgressRecord> _slotClickCallback;
        private Sprite _defaultDetailSprite;
        private StarStageData _selectedStageData;
        private StageProgressRecord _selectedStageRecord;
        private int _selectedStageIndex = -1;
        private int _highlightedSlotIndex = -1;
        private bool _isOpen;
        private bool _hasCachedDefaultSprite;
        private bool _isInitialized;
        private bool _isListenersBound;

        /// <summary>도감 패널이 닫혔을 때 호출됩니다.</summary>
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
        }

        private void OnDestroy()
        {
            if (_isListenersBound)
            {
                if (_closeButton != null)
                {
                    _closeButton.onClick.RemoveListener(Close);
                }

                if (_challengeButton != null)
                {
                    _challengeButton.onClick.RemoveListener(HandleChallengeButtonClicked);
                }

                _isListenersBound = false;
            }
        }

        /// <summary>
        /// 천체 도감 창을 열고 최신 해금 기록으로 슬롯 및 상세 정보를 갱신하며 배경 입력을 잠급니다.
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

            bool createdNewSlots = RefreshEncyclopediaInternal(selectInitialSlot: true);

            if (_scrollRect != null)
            {
                if (createdNewSlots)
                {
                    Canvas.ForceUpdateCanvases();
                }

                _scrollRect.verticalNormalizedPosition = 1f;
            }

            if (_gameManager != null)
            {
                _gameManager.SetGameplayInputLocked(true);
            }
        }

        /// <summary>
        /// 천체 도감 창을 닫고 배경 입력 잠금을 해제합니다.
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
                _gameManager.SetGameplayInputLocked(false);
            }

            OnClosed?.Invoke();
        }

        /// <summary>
        /// 현재 세이브 데이터 기준으로 도감 목록과 선택된 별의 상세 정보를 새로고침합니다.
        /// </summary>
        public void RefreshEncyclopedia(bool selectInitialSlot = false)
        {
            RefreshEncyclopediaInternal(selectInitialSlot);
        }

        private bool RefreshEncyclopediaInternal(bool selectInitialSlot)
        {
            EnsureInitialized();

            if (_stageDatabase == null || _stageDatabase.TotalStages <= 0)
            {
                DeactivateSlotsFrom(0);
                UpdateCollectionHeader(0, 0);
                HideDetailView();
                return false;
            }

            int totalStages = _stageDatabase.TotalStages;
            bool createdNewSlots = EnsureSlotsCreated(totalStages);

            int validStageCount = 0;
            int unlockedCount = 0;
            for (int i = 0; i < totalStages; i++)
            {
                StarStageData stageData = _stageDatabase.GetStage(i);
                if (stageData == null)
                {
                    if (i < _spawnedSlots.Count && _spawnedSlots[i] != null && _spawnedSlots[i].gameObject.activeSelf)
                    {
                        _spawnedSlots[i].gameObject.SetActive(false);
                    }
                    continue;
                }

                validStageCount++;
                StageProgressRecord record = GetRecordForStage(stageData.stageNumber);
                if (record.isCleared)
                {
                    unlockedCount++;
                }

                if (i < _spawnedSlots.Count && _spawnedSlots[i] != null)
                {
                    EncyclopediaSlotUI slot = _spawnedSlots[i];
                    if (!slot.gameObject.activeSelf)
                    {
                        slot.gameObject.SetActive(true);
                    }

                    slot.Setup(stageData, record, _slotClickCallback);
                }
            }

            // 데이터베이스 크기가 줄어든 경우 여분 슬롯만 비활성화 (Destroy 없음)
            DeactivateSlotsFrom(totalStages);
            UpdateCollectionHeader(unlockedCount, validStageCount);

            int indexToSelect = _selectedStageIndex;
            if (selectInitialSlot || indexToSelect < 0 || indexToSelect >= totalStages || _stageDatabase.GetStage(indexToSelect) == null)
            {
                int currentStageIndex = _gameManager != null ? _gameManager.CurrentStageIndex : 0;
                indexToSelect = _stageDatabase.TryGetValidStageIndex(currentStageIndex, out int validIndex)
                    ? validIndex
                    : -1;
            }

            SelectStageByIndex(indexToSelect);
            return createdNewSlots;
        }

        private void EnsureInitialized()
        {
            if (!_isInitialized)
            {
                _slotClickCallback = HandleSlotClicked;
                _isInitialized = true;
            }

            ResolveReferences();

            if (!_hasCachedDefaultSprite && _detailStarImage != null)
            {
                _defaultDetailSprite = _detailStarImage.sprite;
                _hasCachedDefaultSprite = true;
            }

            if (!_isListenersBound)
            {
                if (_closeButton != null)
                {
                    _closeButton.onClick.AddListener(Close);
                }

                if (_challengeButton != null)
                {
                    _challengeButton.onClick.AddListener(HandleChallengeButtonClicked);
                }

                _isListenersBound = true;
            }
        }

        private void ResolveReferences()
        {
            if (_upgradeManager == null)
            {
                _upgradeManager = FindFirstObjectByType<UpgradeManager>();
            }

            if (_gameManager == null)
            {
                _gameManager = FindFirstObjectByType<GameManager>();
            }

            if (_stageDatabase == null)
            {
                StageLoader stageLoader = FindFirstObjectByType<StageLoader>();
                if (stageLoader != null)
                {
                    _stageDatabase = stageLoader.Database;
                }
            }
        }

        private GameObject GetPanelRoot()
        {
            return _panelRoot != null ? _panelRoot : gameObject;
        }

        private bool EnsureSlotsCreated(int requiredCount)
        {
            if (_slotPrefab == null || _slotContainer == null)
            {
                Debug.LogWarning($"[{nameof(EncyclopediaPanelUI)}] _slotPrefab 또는 _slotContainer가 할당되지 않았습니다.", this);
                return false;
            }

            int missingCount = requiredCount - _spawnedSlots.Count;
            if (missingCount <= 0)
            {
                return false;
            }

            if (_spawnedSlots.Capacity < requiredCount)
            {
                _spawnedSlots.Capacity = requiredCount;
            }

            // 다수 슬롯(300개+) 일괄 생성 중 매 Instantiate마다 레이아웃이 재계산되는 부하 방지
            LayoutGroup layoutGroup = missingCount > 1 ? _slotContainer.GetComponent<LayoutGroup>() : null;
            ContentSizeFitter sizeFitter = missingCount > 1 ? _slotContainer.GetComponent<ContentSizeFitter>() : null;
            bool restoreLayoutGroup = layoutGroup != null && layoutGroup.enabled;
            bool restoreSizeFitter = sizeFitter != null && sizeFitter.enabled;

            if (restoreLayoutGroup)
            {
                layoutGroup.enabled = false;
            }

            if (restoreSizeFitter)
            {
                sizeFitter.enabled = false;
            }

            try
            {
                while (_spawnedSlots.Count < requiredCount)
                {
                    EncyclopediaSlotUI slot = Instantiate(_slotPrefab, _slotContainer);
                    slot.SetSelected(false);
                    _spawnedSlots.Add(slot);
                }
            }
            finally
            {
                if (restoreLayoutGroup)
                {
                    layoutGroup.enabled = true;
                }

                if (restoreSizeFitter)
                {
                    sizeFitter.enabled = true;
                }
            }

            return true;
        }

        private void DeactivateSlotsFrom(int startIndex)
        {
            for (int i = startIndex; i < _spawnedSlots.Count; i++)
            {
                if (_spawnedSlots[i] != null && _spawnedSlots[i].gameObject.activeSelf)
                {
                    _spawnedSlots[i].gameObject.SetActive(false);
                }
            }

            if (_highlightedSlotIndex >= startIndex)
            {
                UpdateSlotSelectionHighlights(-1);
            }
        }

        private StageProgressRecord GetRecordForStage(int stageNumber)
        {
            if (_upgradeManager != null)
            {
                return _upgradeManager.GetStageRecord(stageNumber);
            }

            return new StageProgressRecord
            {
                stageNumber = stageNumber,
                isCleared = false,
                bestUsedAmmo = 0,
                clearCount = 0
            };
        }

        private void UpdateCollectionHeader(int unlockedCount, int totalCount)
        {
            if (_collectionCountText != null)
            {
                _collectionCountText.SetText(_collectionCountFormat, unlockedCount, totalCount);
            }
        }

        private void SelectStageByIndex(int stageIndex)
        {
            if (_stageDatabase == null || stageIndex < 0 || stageIndex >= _stageDatabase.TotalStages)
            {
                HideDetailView();
                return;
            }

            StarStageData stageData = _stageDatabase.GetStage(stageIndex);
            if (stageData == null)
            {
                HideDetailView();
                return;
            }

            StageProgressRecord record = GetRecordForStage(stageData.stageNumber);
            _selectedStageIndex = stageIndex;
            _selectedStageData = stageData;
            _selectedStageRecord = record;

            UpdateSlotSelectionHighlights(_selectedStageIndex);
            UpdateDetailView(stageData, record);
        }

        private void HandleSlotClicked(StarStageData stageData, StageProgressRecord record)
        {
            if (stageData == null)
            {
                return;
            }

            _selectedStageIndex = FindStageIndex(stageData);
            _selectedStageData = stageData;
            _selectedStageRecord = _selectedStageIndex >= 0
                ? GetRecordForStage(stageData.stageNumber)
                : record;

            UpdateSlotSelectionHighlights(_selectedStageIndex);
            UpdateDetailView(_selectedStageData, _selectedStageRecord);
        }

        private void UpdateSlotSelectionHighlights(int targetIndex)
        {
            if (_highlightedSlotIndex == targetIndex)
            {
                if (_highlightedSlotIndex >= 0
                    && _highlightedSlotIndex < _spawnedSlots.Count
                    && _spawnedSlots[_highlightedSlotIndex] != null)
                {
                    _spawnedSlots[_highlightedSlotIndex].SetSelected(true);
                }
                return;
            }

            if (_highlightedSlotIndex >= 0
                && _highlightedSlotIndex < _spawnedSlots.Count
                && _spawnedSlots[_highlightedSlotIndex] != null)
            {
                _spawnedSlots[_highlightedSlotIndex].SetSelected(false);
            }

            _highlightedSlotIndex = targetIndex;

            if (_highlightedSlotIndex >= 0
                && _highlightedSlotIndex < _spawnedSlots.Count
                && _spawnedSlots[_highlightedSlotIndex] != null)
            {
                _spawnedSlots[_highlightedSlotIndex].SetSelected(true);
            }
        }

        private void UpdateDetailView(StarStageData stageData, StageProgressRecord record)
        {
            if (_detailRoot != null && !_detailRoot.activeSelf)
            {
                _detailRoot.SetActive(true);
            }

            if (_detailStarImage != null)
            {
                Sprite targetSprite = stageData.archetype != null && stageData.archetype.starSprite != null
                    ? stageData.archetype.starSprite
                    : _defaultDetailSprite;
                _detailStarImage.sprite = targetSprite;

                if (record.isCleared)
                {
                    Color unlockedColor = stageData.archetype != null && stageData.archetype.starTintColor.a > 0f
                        ? stageData.archetype.starTintColor
                        : Color.white;
                    _detailStarImage.color = unlockedColor;
                }
                else
                {
                    _detailStarImage.color = _lockedSilhouetteColor;
                }
            }

            if (record.isCleared)
            {
                ShowUnlockedDetail(stageData, record);
            }
            else
            {
                ShowLockedDetail();
            }
        }

        private void ShowUnlockedDetail(StarStageData stageData, StageProgressRecord record)
        {
            if (_detailStarNameText != null)
            {
                _detailStarNameText.SetText(string.IsNullOrEmpty(stageData.starName) ? _lockedMetadataText : stageData.starName);
            }

            SetPrefixedText(
                _detailCatalogIdText,
                _catalogIdPrefix,
                string.IsNullOrEmpty(stageData.catalogId) ? _lockedMetadataText : stageData.catalogId);

            SetPrefixedText(
                _detailSpectralTypeText,
                _spectralTypePrefix,
                string.IsNullOrEmpty(stageData.spectralType) ? _lockedMetadataText : stageData.spectralType);

            if (_detailDistanceText != null)
            {
                _textBuilder.Clear();
                _textBuilder.Append(_distancePrefix);
                AppendFloatMaxTwoDecimals(_textBuilder, stageData.distanceLightYears);
                _textBuilder.Append(_distanceSuffix);
                _detailDistanceText.SetText(_textBuilder);
            }

            string tierName = stageData.archetype != null && !string.IsNullOrEmpty(stageData.archetype.tierDisplayName)
                ? stageData.archetype.tierDisplayName
                : _lockedMetadataText;
            SetPrefixedText(_detailTierText, _tierPrefix, tierName);

            if (_detailBestRecordText != null)
            {
                _textBuilder.Clear();
                _textBuilder.Append(_bestRecordPrefix);
                if (record.bestUsedAmmo > 0)
                {
                    _textBuilder.Append(record.bestUsedAmmo);
                    _textBuilder.Append(_bestRecordSuffix);
                }
                else
                {
                    _textBuilder.Append(_lockedMetadataText);
                }

                _detailBestRecordText.SetText(_textBuilder);
            }

            if (_detailDescriptionText != null)
            {
                _detailDescriptionText.SetText(string.IsNullOrEmpty(stageData.encyclopediaDescription)
                    ? _lockedMetadataText
                    : stageData.encyclopediaDescription);
            }

            SetChallengeButtonVisible(true);
        }

        private void ShowLockedDetail()
        {
            if (_detailStarNameText != null)
            {
                _detailStarNameText.SetText(_lockedStarName);
            }

            SetPrefixedText(_detailCatalogIdText, _catalogIdPrefix, _lockedMetadataText);
            SetPrefixedText(_detailSpectralTypeText, _spectralTypePrefix, _lockedMetadataText);
            SetPrefixedText(_detailDistanceText, _distancePrefix, _lockedMetadataText);
            SetPrefixedText(_detailTierText, _tierPrefix, _lockedMetadataText);
            SetPrefixedText(_detailBestRecordText, _bestRecordPrefix, _lockedMetadataText);

            if (_detailDescriptionText != null)
            {
                _detailDescriptionText.SetText(_lockedDescriptionMessage);
            }

            SetChallengeButtonVisible(false);
        }

        private void HideDetailView()
        {
            UpdateSlotSelectionHighlights(-1);
            _selectedStageIndex = -1;
            _selectedStageData = null;
            _selectedStageRecord = default;

            if (_detailRoot != null && _detailRoot.activeSelf)
            {
                _detailRoot.SetActive(false);
            }

            SetChallengeButtonVisible(false);
        }

        private static void AppendFloatMaxTwoDecimals(StringBuilder builder, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                builder.Append('0');
                return;
            }

            if (value < 0f)
            {
                builder.Append('-');
                value = -value;
            }

            long scaled = (long)Math.Round(value * 100.0, MidpointRounding.AwayFromZero);
            long wholePart = scaled / 100;
            int fractionalPart = (int)(scaled % 100);

            builder.Append(wholePart);
            if (fractionalPart > 0)
            {
                builder.Append('.');
                if (fractionalPart % 10 == 0)
                {
                    builder.Append(fractionalPart / 10);
                }
                else
                {
                    if (fractionalPart < 10)
                    {
                        builder.Append('0');
                    }

                    builder.Append(fractionalPart);
                }
            }
        }

        private void SetPrefixedText(TMP_Text targetText, string prefix, string value)
        {
            if (targetText == null)
            {
                return;
            }

            _textBuilder.Clear();
            if (!string.IsNullOrEmpty(prefix))
            {
                _textBuilder.Append(prefix);
            }

            _textBuilder.Append(value);
            targetText.SetText(_textBuilder);
        }

        private void SetChallengeButtonVisible(bool isVisible)
        {
            if (_challengeButton == null)
            {
                return;
            }

            _challengeButton.interactable = isVisible;
            if (_challengeButton.gameObject.activeSelf != isVisible)
            {
                _challengeButton.gameObject.SetActive(isVisible);
            }
        }

        private int FindStageIndex(StarStageData targetData)
        {
            return _stageDatabase != null ? _stageDatabase.IndexOfStage(targetData) : -1;
        }

        private void HandleChallengeButtonClicked()
        {
            if (_selectedStageIndex < 0
                || _stageDatabase == null
                || _selectedStageIndex >= _stageDatabase.TotalStages
                || !_selectedStageRecord.isCleared)
            {
                return;
            }

            int targetStageIndex = _selectedStageIndex;
            Close();

            if (_gameManager != null)
            {
                _gameManager.StartStage(targetStageIndex);
            }
        }

        private void HandleUpgradeDataChanged()
        {
            if (GetPanelRoot().activeInHierarchy)
            {
                RefreshEncyclopedia(selectInitialSlot: false);
            }
        }
    }
}
