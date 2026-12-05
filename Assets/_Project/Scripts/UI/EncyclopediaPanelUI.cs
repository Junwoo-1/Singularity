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
    /// 천체 도감 상단 카테고리 필터 분류입니다.
    /// StarEvolutionTier 8종을 중복 없이 6개 탭으로 매핑합니다.
    /// </summary>
    public enum EncyclopediaCategory
    {
        All = 0,
        Dwarf = 1,
        MainSequence = 2,
        Giant = 3,
        Supergiant = 4,
        Exotic = 5
    }

    /// <summary>
    /// StageDatabase와 UpgradeManager의 해금 기록을 기반으로 수백 개 이상의 항성에도 60fps를 유지하는
    /// 가상화(Virtualized / Recyclable) 그리드 스크롤, 카테고리 탭, 발견 필터 및 상세 정보 UI를 제공하는 도감 컨트롤러입니다.
    /// </summary>
    public class EncyclopediaPanelUI : MonoBehaviour
    {
        private const int CategoryTabCount = 6;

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

        [Tooltip("패치 3: 챕터 완성 영구 패시브 활성 상태 및 누적 별 수를 표시할 보조 헤더 텍스트 (선택 사항)")]
        [SerializeField] private TMP_Text _chapterPassiveStatusText = null;

        [Tooltip("가상화 스크롤 이벤트를 구독할 ScrollRect")]
        [SerializeField] private ScrollRect _scrollRect = null;

        [Tooltip("가상화 슬롯 풀(고정 21개)이 배치될 ScrollRect Content Transform")]
        [SerializeField] private Transform _slotContainer = null;

        [Tooltip("그리드에 생성할 개별 별 카드 슬롯 프리팹")]
        [SerializeField] private EncyclopediaSlotUI _slotPrefab = null;

        [Header("카테고리 탭 및 서브 필터 UI")]
        [Tooltip("카테고리 탭 버튼 6종 (순서: 전체, 왜성, 주계열성, 거성, 초거성, 특이천체)")]
        [SerializeField] private Button[] _categoryTabButtons = null;

        [Tooltip("카테고리 탭 선택 하이라이트용 배경 Image 6종")]
        [SerializeField] private Image[] _categoryTabBackgrounds = null;

        [Tooltip("[발견한 별만 보기] 토글 버튼")]
        [SerializeField] private Button _discoveredOnlyButton = null;

        [Tooltip("[발견한 별만 보기] 토글 버튼 배경 Image (ON/OFF 강조용)")]
        [SerializeField] private Image _discoveredOnlyBackground = null;

        [Tooltip("[발견한 별만 보기] 토글 상태 라벨 텍스트")]
        [SerializeField] private TMP_Text _discoveredOnlyLabelText = null;

        [Tooltip("Row 3 우측에 배치되는 [전체 챕터 ▼] 순환 필터 버튼")]
        [SerializeField] private Button _chapterFilterButton = null;

        [Tooltip("[전체 챕터 ▼] 순환 필터 버튼 배경 Image")]
        [SerializeField] private Image _chapterFilterBackground = null;

        [Tooltip("[전체 챕터 ▼] 순환 필터 버튼 라벨 텍스트")]
        [SerializeField] private TMP_Text _chapterFilterLabelText = null;

        [Header("챕터 선택 드롭다운 팝업 UI")]
        [Tooltip("챕터 필터 버튼 아래로 펼쳐질 드롭다운 패널 루트 오브젝트 (초기 비활성)")]
        [SerializeField] private GameObject _chapterDropdownPanel = null;

        [Tooltip("드롭다운 바깥 영역 터치 시 팝업을 닫는 전체 화면 투명 Blocker 버튼 (드롭다운 바로 뒤 형제 순서)")]
        [SerializeField] private Button _dropdownDismissBlocker = null;

        [Tooltip("챕터 목록이 20~50개 이상으로 늘어나도 스크롤 가능한 드롭다운 내부 ScrollRect")]
        [SerializeField] private ScrollRect _chapterDropdownScrollRect = null;

        [Tooltip("캐싱된 챕터 선택 아이템 버튼들이 배치될 ScrollRect Content Transform")]
        [SerializeField] private Transform _chapterDropdownContent = null;

        [Tooltip("드롭다운 챕터 항목 복제용 템플릿 Button (초기 비활성, 자식 LabelText / ProgressText 포함)")]
        [SerializeField] private Button _chapterDropdownItemTemplate = null;

        [Tooltip("드롭다운 패널 최대 표시 높이 (픽셀, 기본 520px)")]
        [SerializeField, Range(300f, 700f)] private float _chapterDropdownMaxHeight = 520f;

        [Tooltip("필터링 결과가 0개일 때 목록 중앙에 표시할 안내 텍스트")]
        [SerializeField] private TMP_Text _emptyStateText = null;

        [Header("가상화 그리드 레이아웃 설정")]
        [Tooltip("그리드 가로 열 개수 (기본 3열)")]
        [SerializeField, Range(1, 5)] private int _columnCount = 3;

        [Tooltip("화면에 노출되는 행 + 위아래 버퍼 2행을 포함한 고정 풀링 행 수 (기본 7행 → 21개 슬롯 고정)")]
        [SerializeField, Range(4, 12)] private int _poolRowCount = 7;

        [Tooltip("가상화 슬롯 카드의 가로 크기 (픽셀)")]
        [SerializeField, Min(80f)] private float _cellWidth = 280f;

        [Tooltip("가상화 슬롯 카드의 세로 크기 (픽셀)")]
        [SerializeField, Min(80f)] private float _cellHeight = 320f;

        [Tooltip("슬롯 간 가로 간격 (픽셀)")]
        [SerializeField, Min(0f)] private float _spacingX = 24f;

        [Tooltip("슬롯 간 세로 간격 (픽셀)")]
        [SerializeField, Min(0f)] private float _spacingY = 24f;

        [Tooltip("Content 상단 여백 (픽셀)")]
        [SerializeField, Min(0f)] private float _paddingTop = 20f;

        [Tooltip("Content 하단 여백 (픽셀)")]
        [SerializeField, Min(0f)] private float _paddingBottom = 28f;

        [Tooltip("Content 좌우 최소 여백 (픽셀)")]
        [SerializeField, Min(0f)] private float _paddingHorizontal = 20f;

        [Header("상세 정보 영역 (Detail View)")]
        [Tooltip("상세 정보 영역 루트 오브젝트 (선택 사항)")]
        [SerializeField] private GameObject _detailRoot = null;

        [Tooltip("선택한 별의 확대 프리뷰 이미지 (미해금 시 실루엣 표시)")]
        [SerializeField] private Image _detailStarImage = null;

        [Tooltip("선택한 별의 이름을 표시할 TextMeshPro 텍스트")]
        [SerializeField] private TMP_Text _detailStarNameText = null;

        [Tooltip("선택한 별의 소속 구역 · 별자리를 표시할 TextMeshPro 텍스트 (예: 우리 은하 별자리 · 오리온자리)")]
        [SerializeField] private TMP_Text _detailChapterRegionText = null;

        [Tooltip("선택한 별이 챕터 보스(isBossStage)일 때 활성화되는 [BOSS] 배지 오브젝트")]
        [SerializeField] private GameObject _detailBossBadge = null;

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
        [Tooltip("선택된 카테고리 탭 배경 강조 색상")]
        [SerializeField] private Color _tabSelectedColor = new Color(0.20f, 0.64f, 0.98f, 1f);

        [Tooltip("비선택 카테고리 탭 기본 배경 색상")]
        [SerializeField] private Color _tabUnselectedColor = new Color(0.14f, 0.18f, 0.29f, 0.95f);

        [Tooltip("[발견한 별만 보기] 필터 활성화 배경 색상")]
        [SerializeField] private Color _filterOnColor = new Color(0.16f, 0.72f, 0.44f, 1f);

        [Tooltip("[발견한 별만 보기] 필터 비활성화 배경 색상")]
        [SerializeField] private Color _filterOffColor = new Color(0.16f, 0.20f, 0.30f, 0.95f);

        [Tooltip("특정 챕터 필터가 활성화되었을 때의 기본 배경 강조 색상")]
        [SerializeField] private Color _chapterFilterActiveColor = new Color(0.24f, 0.48f, 0.86f, 1f);

        [Tooltip("전체 챕터 필터 상태일 때 표시할 라벨 문구")]
        [SerializeField] private string _allChaptersLabel = "전체 챕터 ▼";

        [Tooltip("드롭다운 내 선택된 챕터 항목 하이라이트 배경 색상")]
        [SerializeField] private Color _dropdownItemSelectedColor = new Color(0.20f, 0.56f, 0.94f, 1f);

        [Tooltip("드롭다운 내 비선택 챕터 항목 기본 배경 색상")]
        [SerializeField] private Color _dropdownItemNormalColor = new Color(0.12f, 0.16f, 0.26f, 0.98f);

        [Tooltip("드롭다운 항목 수집률 100% 달성 시 강조 텍스트 색상")]
        [SerializeField] private Color _dropdownProgressCompleteColor = new Color(1.00f, 0.86f, 0.30f, 1f);

        [Tooltip("드롭다운 항목 기본 수집률 텍스트 색상")]
        [SerializeField] private Color _dropdownProgressNormalColor = new Color(0.74f, 0.86f, 0.98f, 0.92f);

        [Tooltip("필터링 결과가 0개일 때 표시할 안내 문구")]
        [SerializeField] private string _emptyStateMessage = "아직 발견한 천체가 없습니다.";

        [Tooltip("[발견한 별만 보기] 활성화 문구")]
        [SerializeField] private string _discoveredOnlyOnLabel = "✓ 발견한 별만 보기";

        [Tooltip("[발견한 별만 보기] 비활성화 문구")]
        [SerializeField] private string _discoveredOnlyOffLabel = "☐ 발견한 별만 보기";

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

#pragma warning disable 0414
        [Tooltip("최고 기록 접두사 (레거시 직렬화 호환 보존)")]
        [SerializeField] private string _bestRecordPrefix = "최소 발사: ";

        [Tooltip("최고 기록 접미사 (레거시 직렬화 호환 보존)")]
        [SerializeField] private string _bestRecordSuffix = "회";
#pragma warning restore 0414

        private struct DropdownItemCache
        {
            public Button Button;
            public Image Background;
            public TMP_Text LabelText;
            public TMP_Text ProgressText;
            public UnityEngine.Events.UnityAction ClickAction;
        }

        private readonly List<EncyclopediaSlotUI> _poolSlots = new List<EncyclopediaSlotUI>(24);
        private readonly List<RectTransform> _poolSlotRects = new List<RectTransform>(24);
        private readonly List<int> _poolBoundStageIndices = new List<int>(24);
        private readonly List<int> _filteredStageIndices = new List<int>(128);
        private readonly List<DropdownItemCache> _dropdownItems = new List<DropdownItemCache>(16);
        private readonly StringBuilder _textBuilder = new StringBuilder(128);

        private RectTransform _contentRect;
        private RectTransform _viewportRect;
        private RectTransform _chapterDropdownPanelRect;
        private Action<StarStageData, StageProgressRecord> _slotClickCallback;
        private Sprite _defaultDetailSprite;
        private StarStageData _selectedStageData;
        private StageProgressRecord _selectedStageRecord;
        private EncyclopediaCategory _activeCategory = EncyclopediaCategory.All;
        private int _selectedChapterFilterIndex = -1;
        private bool _discoveredOnly;
        private int _selectedStageIndex = -1;
        private int _lastFirstVisibleRow = int.MinValue;
        private float _lastContainerWidth = -1f;
        private bool _isOpen;
        private bool _isChapterDropdownOpen;
        private bool _hasCachedDefaultSprite;
        private bool _isInitialized;
        private bool _isListenersBound;
        private bool _isPoolCreated;

        /// <summary>도감 패널이 현재 열려 있는지 여부</summary>
        public bool IsOpen => _isOpen && GetPanelRoot().activeSelf;

        /// <summary>챕터 선택 드롭다운 팝업이 현재 펼쳐져 있는지 여부 (Back/ESC 우선 닫기 판별용)</summary>
        public bool IsChapterDropdownOpen => _isChapterDropdownOpen && _chapterDropdownPanel != null && _chapterDropdownPanel.activeSelf;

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
            CloseChapterDropdown();
            _isOpen = false;

            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradeDataChanged -= HandleUpgradeDataChanged;
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!_isOpen || !_isPoolCreated || _filteredStageIndices.Count == 0)
            {
                return;
            }

            UpdateVirtualizedContentHeight();
            UpdateVisiblePoolSlots(forceRebind: true);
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

                if (_scrollRect != null)
                {
                    _scrollRect.onValueChanged.RemoveListener(HandleScrollValueChanged);
                }

                if (_discoveredOnlyButton != null)
                {
                    _discoveredOnlyButton.onClick.RemoveListener(HandleDiscoveredOnlyToggled);
                }

                if (_chapterFilterButton != null)
                {
                    _chapterFilterButton.onClick.RemoveListener(HandleChapterFilterClicked);
                }

                if (_dropdownDismissBlocker != null)
                {
                    _dropdownDismissBlocker.onClick.RemoveListener(CloseChapterDropdown);
                }

                for (int i = 0; i < _dropdownItems.Count; i++)
                {
                    if (_dropdownItems[i].Button != null && _dropdownItems[i].ClickAction != null)
                    {
                        _dropdownItems[i].Button.onClick.RemoveListener(_dropdownItems[i].ClickAction);
                    }
                }

                UnbindCategoryTabButtons();
                _isListenersBound = false;
            }
        }

        /// <summary>
        /// 천체 도감 창을 열고 신규 해금 알림(Red Dot)을 확인 처리한 뒤 가상화 목록과 상세 정보를 갱신합니다.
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
            CloseChapterDropdown();

            if (_upgradeManager != null)
            {
                _upgradeManager.MarkEncyclopediaSeen();
            }

            if (!_isPoolCreated)
            {
                EnsureSlotPoolCreated();
            }

            Canvas.ForceUpdateCanvases();
            RefreshFilterVisuals();
            RefreshEncyclopediaInternal(selectInitialSlot: true, resetScrollToTop: true);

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
            CloseChapterDropdown();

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
        /// 현재 세이브 데이터 및 선택된 필터 기준으로 가상화 목록과 상세 정보를 새로고침합니다.
        /// </summary>
        public void RefreshEncyclopedia(bool selectInitialSlot = false)
        {
            RefreshEncyclopediaInternal(selectInitialSlot, resetScrollToTop: false);
        }

        /// <summary>
        /// 카테고리 탭을 전환하고 Zero-GC 필터 버퍼를 재구성해 목록 상단으로 갱신합니다.
        /// </summary>
        public void SelectCategory(EncyclopediaCategory category)
        {
            CloseChapterDropdown();
            if (_activeCategory == category)
            {
                return;
            }

            _activeCategory = category;
            RefreshFilterVisuals();
            RefreshEncyclopediaInternal(selectInitialSlot: true, resetScrollToTop: true);
        }

        /// <summary>
        /// [발견한 별만 보기] 서브 필터 상태를 토글합니다.
        /// </summary>
        public void ToggleDiscoveredOnly()
        {
            CloseChapterDropdown();
            _discoveredOnly = !_discoveredOnly;
            RefreshFilterVisuals();
            RefreshEncyclopediaInternal(selectInitialSlot: true, resetScrollToTop: true);
        }

        /// <summary>
        /// 챕터 선택 드롭다운 팝업을 열거나 닫습니다. (드롭다운 패널 미연결 시 순환 모드로 폴백)
        /// </summary>
        public void ToggleChapterDropdown()
        {
            if (_chapterDropdownPanel == null)
            {
                CycleChapterFilter();
                return;
            }

            if (IsChapterDropdownOpen)
            {
                CloseChapterDropdown();
            }
            else
            {
                OpenChapterDropdown();
            }
        }

        /// <summary>
        /// 챕터 선택 드롭다운 리스트와 바깥 영역 닫기용 투명 Blocker를 활성화하고 각 챕터의 수집률을 갱신합니다.
        /// </summary>
        public void OpenChapterDropdown()
        {
            EnsureInitialized();
            if (_chapterDropdownPanel == null)
            {
                return;
            }

            RefreshChapterDropdownItems();

            if (_dropdownDismissBlocker != null)
            {
                if (!_dropdownDismissBlocker.gameObject.activeSelf)
                {
                    _dropdownDismissBlocker.gameObject.SetActive(true);
                }

                // Blocker가 드롭다운 바로 뒤에 위치하도록 형제 순서 보장
                Transform blockerParent = _dropdownDismissBlocker.transform.parent;
                if (blockerParent != null && blockerParent == _chapterDropdownPanel.transform.parent)
                {
                    _dropdownDismissBlocker.transform.SetAsLastSibling();
                    _chapterDropdownPanel.transform.SetAsLastSibling();
                }
            }

            if (!_chapterDropdownPanel.activeSelf)
            {
                _chapterDropdownPanel.SetActive(true);
            }

            _isChapterDropdownOpen = true;

            if (_chapterDropdownScrollRect != null)
            {
                _chapterDropdownScrollRect.velocity = Vector2.zero;
                _chapterDropdownScrollRect.verticalNormalizedPosition = 1f;
            }

            RefreshFilterVisuals();
        }

        /// <summary>
        /// 펼쳐진 챕터 선택 드롭다운 리스트와 투명 Blocker를 닫습니다.
        /// </summary>
        public void CloseChapterDropdown()
        {
            bool wasOpen = _isChapterDropdownOpen;
            _isChapterDropdownOpen = false;

            if (_chapterDropdownPanel != null && _chapterDropdownPanel.activeSelf)
            {
                _chapterDropdownPanel.SetActive(false);
            }

            if (_dropdownDismissBlocker != null && _dropdownDismissBlocker.gameObject.activeSelf)
            {
                _dropdownDismissBlocker.gameObject.SetActive(false);
            }

            if (wasOpen)
            {
                RefreshFilterVisuals();
            }
        }

        /// <summary>
        /// [전체 챕터 ▼] 필터를 다음 챕터로 순환 전환합니다 (-1 = 전체 → Ch.01 → ... → 마지막 챕터 → 전체).
        /// </summary>
        public void CycleChapterFilter()
        {
            EnsureInitialized();
            int chapterCount = _stageDatabase != null ? _stageDatabase.TotalChapters : 0;
            if (chapterCount <= 0)
            {
                _selectedChapterFilterIndex = -1;
            }
            else
            {
                _selectedChapterFilterIndex++;
                if (_selectedChapterFilterIndex >= chapterCount)
                {
                    _selectedChapterFilterIndex = -1;
                }
            }

            RefreshFilterVisuals();
            RefreshEncyclopediaInternal(selectInitialSlot: true, resetScrollToTop: true);
        }

        /// <summary>
        /// 지정한 챕터 인덱스(-1 = 전체 챕터)로 도감 챕터 필터를 설정합니다.
        /// </summary>
        public void SelectChapterFilter(int chapterIndex)
        {
            EnsureInitialized();
            int chapterCount = _stageDatabase != null ? _stageDatabase.TotalChapters : 0;
            int clamped = (chapterIndex >= 0 && chapterIndex < chapterCount) ? chapterIndex : -1;
            if (_selectedChapterFilterIndex == clamped)
            {
                return;
            }

            _selectedChapterFilterIndex = clamped;
            RefreshFilterVisuals();
            RefreshEncyclopediaInternal(selectInitialSlot: true, resetScrollToTop: true);
        }

        private void RefreshEncyclopediaInternal(bool selectInitialSlot, bool resetScrollToTop)
        {
            EnsureInitialized();
            EnsureSlotPoolCreated();

            if (_stageDatabase == null || _stageDatabase.TotalStages <= 0)
            {
                _filteredStageIndices.Clear();
                DeactivateAllPoolSlots();
                UpdateCollectionHeader(0, 0);
                SetEmptyStateVisible(true);
                HideDetailView();
                return;
            }

            StarChapterData activeChapterFilter = GetActiveChapterFilter();

            // 1. 사전 할당된 _filteredStageIndices 버퍼를 Clear 후 재채우기 (Zero-GC)
            _filteredStageIndices.Clear();

            int totalStages = _stageDatabase.TotalStages;
            int categoryTotalCount = 0;
            int categoryUnlockedCount = 0;

            for (int i = 0; i < totalStages; i++)
            {
                StarStageData stageData = _stageDatabase.GetStage(i);
                if (stageData == null
                    || !MatchesCategory(stageData, _activeCategory)
                    || !MatchesChapterFilter(stageData, activeChapterFilter))
                {
                    continue;
                }

                categoryTotalCount++;
                StageProgressRecord record = GetRecordForStage(stageData.stageNumber);
                if (record.isCleared)
                {
                    categoryUnlockedCount++;
                }

                if (_discoveredOnly && !record.isCleared)
                {
                    continue;
                }

                _filteredStageIndices.Add(i);
            }

            UpdateCollectionHeader(categoryUnlockedCount, categoryTotalCount);

            // 2. 필터링된 개수에 맞춰 Content 전체 높이 수학적 재계산 (LayoutGroup/ContentSizeFitter 미사용)
            UpdateVirtualizedContentHeight();

            if (resetScrollToTop && _contentRect != null)
            {
                if (_scrollRect != null)
                {
                    _scrollRect.velocity = Vector2.zero;
                }

                Vector2 anchored = _contentRect.anchoredPosition;
                anchored.y = 0f;
                _contentRect.anchoredPosition = anchored;
            }

            // 3. 필터링 결과가 0개인 경우 빈 상태 안내 표시
            if (_filteredStageIndices.Count == 0)
            {
                DeactivateAllPoolSlots();
                SetEmptyStateVisible(true);
                HideDetailView();
                return;
            }

            SetEmptyStateVisible(false);

            // 4. 선택 대상 결정 (현재 필터 결과에 포함된 별 우선)
            int indexToSelect = _selectedStageIndex;
            bool selectedStillInFiltered = indexToSelect >= 0 && ContainsStageIndex(_filteredStageIndices, indexToSelect);

            if (selectInitialSlot || !selectedStillInFiltered)
            {
                int currentStageIndex = _gameManager != null ? _gameManager.CurrentStageIndex : -1;
                if (currentStageIndex >= 0 && ContainsStageIndex(_filteredStageIndices, currentStageIndex))
                {
                    indexToSelect = currentStageIndex;
                }
                else
                {
                    indexToSelect = _filteredStageIndices[0];
                }
            }

            SelectStageByIndex(indexToSelect, updatePoolHighlights: false);

            // 5. 고정 슬롯 풀(21개) 위치 및 데이터 바인딩 강제 갱신
            _lastFirstVisibleRow = int.MinValue;
            UpdateVisiblePoolSlots(forceRebind: true);
        }

        private void EnsureInitialized()
        {
            if (!_isInitialized)
            {
                _slotClickCallback = HandleSlotClicked;
                _isInitialized = true;
            }

            ResolveReferences();

            if (_slotContainer != null && _contentRect == null)
            {
                _contentRect = _slotContainer as RectTransform;
                if (_contentRect == null)
                {
                    _contentRect = _slotContainer.GetComponent<RectTransform>();
                }
            }

            if (_scrollRect != null && _viewportRect == null)
            {
                _viewportRect = _scrollRect.viewport != null
                    ? _scrollRect.viewport
                    : _scrollRect.GetComponent<RectTransform>();
            }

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

                if (_scrollRect != null)
                {
                    _scrollRect.onValueChanged.AddListener(HandleScrollValueChanged);
                }

                if (_discoveredOnlyButton != null)
                {
                    _discoveredOnlyButton.onClick.AddListener(HandleDiscoveredOnlyToggled);
                }

                if (_chapterFilterButton != null)
                {
                    _chapterFilterButton.onClick.AddListener(HandleChapterFilterClicked);
                }

                if (_dropdownDismissBlocker != null)
                {
                    _dropdownDismissBlocker.onClick.AddListener(CloseChapterDropdown);
                }

                if (_chapterDropdownPanel != null)
                {
                    _chapterDropdownPanelRect = _chapterDropdownPanel.GetComponent<RectTransform>();
                    if (_chapterDropdownPanel.activeSelf)
                    {
                        _chapterDropdownPanel.SetActive(false);
                    }
                }

                if (_dropdownDismissBlocker != null && _dropdownDismissBlocker.gameObject.activeSelf)
                {
                    _dropdownDismissBlocker.gameObject.SetActive(false);
                }

                if (_chapterDropdownItemTemplate != null && _chapterDropdownItemTemplate.gameObject.activeSelf)
                {
                    _chapterDropdownItemTemplate.gameObject.SetActive(false);
                }

                BindCategoryTabButtons();
                _isListenersBound = true;
            }
        }

        private void BindCategoryTabButtons()
        {
            if (_categoryTabButtons == null)
            {
                return;
            }

            if (_categoryTabButtons.Length > 0 && _categoryTabButtons[0] != null) _categoryTabButtons[0].onClick.AddListener(HandleTabAllClicked);
            if (_categoryTabButtons.Length > 1 && _categoryTabButtons[1] != null) _categoryTabButtons[1].onClick.AddListener(HandleTabDwarfClicked);
            if (_categoryTabButtons.Length > 2 && _categoryTabButtons[2] != null) _categoryTabButtons[2].onClick.AddListener(HandleTabMainSequenceClicked);
            if (_categoryTabButtons.Length > 3 && _categoryTabButtons[3] != null) _categoryTabButtons[3].onClick.AddListener(HandleTabGiantClicked);
            if (_categoryTabButtons.Length > 4 && _categoryTabButtons[4] != null) _categoryTabButtons[4].onClick.AddListener(HandleTabSupergiantClicked);
            if (_categoryTabButtons.Length > 5 && _categoryTabButtons[5] != null) _categoryTabButtons[5].onClick.AddListener(HandleTabExoticClicked);
        }

        private void UnbindCategoryTabButtons()
        {
            if (_categoryTabButtons == null)
            {
                return;
            }

            if (_categoryTabButtons.Length > 0 && _categoryTabButtons[0] != null) _categoryTabButtons[0].onClick.RemoveListener(HandleTabAllClicked);
            if (_categoryTabButtons.Length > 1 && _categoryTabButtons[1] != null) _categoryTabButtons[1].onClick.RemoveListener(HandleTabDwarfClicked);
            if (_categoryTabButtons.Length > 2 && _categoryTabButtons[2] != null) _categoryTabButtons[2].onClick.RemoveListener(HandleTabMainSequenceClicked);
            if (_categoryTabButtons.Length > 3 && _categoryTabButtons[3] != null) _categoryTabButtons[3].onClick.RemoveListener(HandleTabGiantClicked);
            if (_categoryTabButtons.Length > 4 && _categoryTabButtons[4] != null) _categoryTabButtons[4].onClick.RemoveListener(HandleTabSupergiantClicked);
            if (_categoryTabButtons.Length > 5 && _categoryTabButtons[5] != null) _categoryTabButtons[5].onClick.RemoveListener(HandleTabExoticClicked);
        }

        private void HandleTabAllClicked() => SelectCategory(EncyclopediaCategory.All);
        private void HandleTabDwarfClicked() => SelectCategory(EncyclopediaCategory.Dwarf);
        private void HandleTabMainSequenceClicked() => SelectCategory(EncyclopediaCategory.MainSequence);
        private void HandleTabGiantClicked() => SelectCategory(EncyclopediaCategory.Giant);
        private void HandleTabSupergiantClicked() => SelectCategory(EncyclopediaCategory.Supergiant);
        private void HandleTabExoticClicked() => SelectCategory(EncyclopediaCategory.Exotic);
        private void HandleDiscoveredOnlyToggled() => ToggleDiscoveredOnly();
        private void HandleChapterFilterClicked() => ToggleChapterDropdown();

        private void HandleDropdownItemSelected(int chapterIndex)
        {
            CloseChapterDropdown();
            SelectChapterFilter(chapterIndex);
        }

        private void RefreshChapterDropdownItems()
        {
            if (_chapterDropdownContent == null || _chapterDropdownItemTemplate == null)
            {
                return;
            }

            if (_chapterDropdownItemTemplate.gameObject.activeSelf)
            {
                _chapterDropdownItemTemplate.gameObject.SetActive(false);
            }

            int chapterCount = _stageDatabase != null ? _stageDatabase.TotalChapters : 0;
            int requiredCount = 1 + chapterCount; // 0 = 전체 챕터, 1..N = 개별 챕터

            // 부족한 아이템만 1회 Instantiate 후 캐싱 재사용 (오픈 반복 시 할당 0)
            while (_dropdownItems.Count < requiredCount)
            {
                int slotIndex = _dropdownItems.Count;
                int mappedChapterIndex = slotIndex - 1; // 0 -> -1(전체), 1 -> 0(Ch.01), ...

                Button createdBtn = Instantiate(_chapterDropdownItemTemplate, _chapterDropdownContent);
                createdBtn.name = mappedChapterIndex < 0 ? "ChapterOption_All" : $"ChapterOption_{mappedChapterIndex + 1:D2}";
                createdBtn.gameObject.SetActive(true);

                Image bgImage = createdBtn.GetComponent<Image>();
                TMP_Text labelText = FindChildTextByName(createdBtn.transform, "LabelText");
                TMP_Text progressText = FindChildTextByName(createdBtn.transform, "ProgressText");

                int capturedChapterIndex = mappedChapterIndex;
                UnityEngine.Events.UnityAction clickAction = () => HandleDropdownItemSelected(capturedChapterIndex);
                createdBtn.onClick.AddListener(clickAction);

                _dropdownItems.Add(new DropdownItemCache
                {
                    Button = createdBtn,
                    Background = bgImage,
                    LabelText = labelText,
                    ProgressText = progressText,
                    ClickAction = clickAction
                });
            }

            // 1. 최상단 [전체 챕터] 항목 갱신
            int totalValidStages = _stageDatabase != null ? _stageDatabase.ValidStageCount : 0;
            int totalUnlockedStages = _upgradeManager != null
                ? (_stageDatabase != null ? _upgradeManager.GetUnlockedCount(_stageDatabase) : _upgradeManager.GetUnlockedCount())
                : 0;

            UpdateDropdownOptionVisual(
                _dropdownItems[0],
                isActive: true,
                isSelected: _selectedChapterFilterIndex < 0,
                chapterData: null,
                cleared: totalUnlockedStages,
                total: totalValidStages);

            // 2. StageDatabase.chapters 항목 갱신 (수집률 포함)
            for (int c = 0; c < chapterCount; c++)
            {
                StarChapterData chapter = _stageDatabase.GetChapter(c);
                int cleared = 0;
                int total = 0;
                if (chapter != null && _upgradeManager != null)
                {
                    _upgradeManager.GetChapterClearProgress(chapter.chapterId, _stageDatabase, out cleared, out total);
                }

                UpdateDropdownOptionVisual(
                    _dropdownItems[1 + c],
                    isActive: chapter != null,
                    isSelected: _selectedChapterFilterIndex == c,
                    chapterData: chapter,
                    cleared: cleared,
                    total: total);
            }

            // 3. 잉여 캐시 항목 비활성화
            for (int i = requiredCount; i < _dropdownItems.Count; i++)
            {
                if (_dropdownItems[i].Button != null && _dropdownItems[i].Button.gameObject.activeSelf)
                {
                    _dropdownItems[i].Button.gameObject.SetActive(false);
                }
            }

            // 4. 항목 수에 맞춰 드롭다운 패널 높이 계산 (최대 _chapterDropdownMaxHeight 이하)
            if (_chapterDropdownPanelRect != null)
            {
                const float itemHeight = 68f;
                const float itemSpacing = 6f;
                const float verticalPadding = 16f;
                float requiredHeight = verticalPadding + (requiredCount * itemHeight) + (Mathf.Max(0, requiredCount - 1) * itemSpacing);
                float targetHeight = Mathf.Clamp(requiredHeight, 120f, _chapterDropdownMaxHeight);
                Vector2 size = _chapterDropdownPanelRect.sizeDelta;
                size.y = targetHeight;
                _chapterDropdownPanelRect.sizeDelta = size;
            }
        }

        private void UpdateDropdownOptionVisual(
            DropdownItemCache item,
            bool isActive,
            bool isSelected,
            StarChapterData chapterData,
            int cleared,
            int total)
        {
            if (item.Button == null)
            {
                return;
            }

            if (item.Button.gameObject.activeSelf != isActive)
            {
                item.Button.gameObject.SetActive(isActive);
            }

            if (!isActive)
            {
                return;
            }

            if (item.Background != null)
            {
                item.Background.color = isSelected ? _dropdownItemSelectedColor : _dropdownItemNormalColor;
            }

            if (item.LabelText != null)
            {
                if (chapterData == null)
                {
                    item.LabelText.SetText("전체 챕터");
                }
                else
                {
                    _textBuilder.Clear();
                    _textBuilder.Append("Ch.");
                    if (chapterData.chapterNumber < 10)
                    {
                        _textBuilder.Append('0');
                    }
                    _textBuilder.Append(chapterData.chapterNumber);
                    _textBuilder.Append(' ');
                    _textBuilder.Append(chapterData.chapterName);
                    item.LabelText.SetText(_textBuilder);
                }
            }

            if (item.ProgressText != null)
            {
                bool isCompleted = total > 0 && cleared >= total;
                _textBuilder.Clear();
                _textBuilder.Append(cleared);
                _textBuilder.Append('/');
                _textBuilder.Append(total);
                if (chapterData != null && isCompleted)
                {
                    _textBuilder.Append(" ★");
                }
                item.ProgressText.SetText(_textBuilder);
                item.ProgressText.color = isCompleted
                    ? _dropdownProgressCompleteColor
                    : _dropdownProgressNormalColor;
            }
        }

        private static TMP_Text FindChildTextByName(Transform parent, string childName)
        {
            if (parent == null)
            {
                return null;
            }

            Transform found = parent.Find(childName);
            return found != null ? found.GetComponent<TMP_Text>() : null;
        }

        private StarChapterData GetActiveChapterFilter()
        {
            if (_stageDatabase == null || _selectedChapterFilterIndex < 0)
            {
                return null;
            }

            if (_selectedChapterFilterIndex >= _stageDatabase.TotalChapters)
            {
                _selectedChapterFilterIndex = -1;
                return null;
            }

            return _stageDatabase.GetChapter(_selectedChapterFilterIndex);
        }

        private static bool MatchesChapterFilter(StarStageData stageData, StarChapterData activeChapter)
        {
            if (activeChapter == null)
            {
                return true;
            }

            if (!string.IsNullOrEmpty(stageData.chapterId) && !string.IsNullOrEmpty(activeChapter.chapterId))
            {
                return string.Equals(stageData.chapterId, activeChapter.chapterId, StringComparison.OrdinalIgnoreCase);
            }

            return activeChapter.ContainsStageNumber(stageData.stageNumber);
        }

        private void RefreshFilterVisuals()
        {
            int activeTabIndex = (int)_activeCategory;
            if (_categoryTabBackgrounds != null)
            {
                for (int i = 0; i < _categoryTabBackgrounds.Length; i++)
                {
                    if (_categoryTabBackgrounds[i] != null)
                    {
                        _categoryTabBackgrounds[i].color = i == activeTabIndex ? _tabSelectedColor : _tabUnselectedColor;
                    }
                }
            }

            if (_discoveredOnlyBackground != null)
            {
                _discoveredOnlyBackground.color = _discoveredOnly ? _filterOnColor : _filterOffColor;
            }

            if (_discoveredOnlyLabelText != null)
            {
                _discoveredOnlyLabelText.SetText(_discoveredOnly ? _discoveredOnlyOnLabel : _discoveredOnlyOffLabel);
            }

            StarChapterData activeChapter = GetActiveChapterFilter();
            if (_chapterFilterBackground != null)
            {
                if (activeChapter == null)
                {
                    _chapterFilterBackground.color = _filterOffColor;
                }
                else
                {
                    Color chColor = activeChapter.themeColor;
                    Color tinted = chColor.a > 0.01f
                        ? new Color(chColor.r * 0.58f, chColor.g * 0.58f, chColor.b * 0.58f, 1f)
                        : _chapterFilterActiveColor;
                    _chapterFilterBackground.color = tinted;
                }
            }

            if (_chapterFilterLabelText != null)
            {
                string arrow = _isChapterDropdownOpen ? " ▲" : " ▼";
                if (activeChapter == null)
                {
                    if (_isChapterDropdownOpen)
                    {
                        _chapterFilterLabelText.SetText("전체 챕터 ▲");
                    }
                    else
                    {
                        _chapterFilterLabelText.SetText(_allChaptersLabel);
                    }
                }
                else
                {
                    _textBuilder.Clear();
                    _textBuilder.Append("Ch.");
                    if (activeChapter.chapterNumber < 10)
                    {
                        _textBuilder.Append('0');
                    }
                    _textBuilder.Append(activeChapter.chapterNumber);
                    _textBuilder.Append(' ');
                    _textBuilder.Append(activeChapter.chapterName);
                    _textBuilder.Append(arrow);
                    _chapterFilterLabelText.SetText(_textBuilder);
                }
            }
        }

        private void EnsureSlotPoolCreated()
        {
            if (_isPoolCreated)
            {
                return;
            }

            if (_slotPrefab == null || _slotContainer == null)
            {
                Debug.LogWarning($"[{nameof(EncyclopediaPanelUI)}] _slotPrefab 또는 _slotContainer가 할당되지 않았습니다.", this);
                return;
            }

            // 가상화 스크롤을 위해 기존 LayoutGroup / ContentSizeFitter가 남아 있다면 비활성화
            LayoutGroup legacyLayout = _slotContainer.GetComponent<LayoutGroup>();
            if (legacyLayout != null && legacyLayout.enabled)
            {
                legacyLayout.enabled = false;
            }

            ContentSizeFitter legacyFitter = _slotContainer.GetComponent<ContentSizeFitter>();
            if (legacyFitter != null && legacyFitter.enabled)
            {
                legacyFitter.enabled = false;
            }

            if (_contentRect != null)
            {
                _contentRect.anchorMin = new Vector2(0f, 1f);
                _contentRect.anchorMax = new Vector2(1f, 1f);
                _contentRect.pivot = new Vector2(0.5f, 1f);
            }

            int fixedPoolCount = Mathf.Max(1, _columnCount) * Mathf.Max(4, _poolRowCount);
            if (_poolSlots.Capacity < fixedPoolCount)
            {
                _poolSlots.Capacity = fixedPoolCount;
                _poolSlotRects.Capacity = fixedPoolCount;
                _poolBoundStageIndices.Capacity = fixedPoolCount;
            }

            // 이미 배치된 자식 슬롯이 있다면 우선 재사용하고 부족분만 1회 Instantiate
            for (int i = 0; i < _slotContainer.childCount && _poolSlots.Count < fixedPoolCount; i++)
            {
                Transform child = _slotContainer.GetChild(i);
                if (child.TryGetComponent(out EncyclopediaSlotUI existingSlot))
                {
                    RegisterPoolSlot(existingSlot);
                }
            }

            while (_poolSlots.Count < fixedPoolCount)
            {
                EncyclopediaSlotUI created = Instantiate(_slotPrefab, _slotContainer);
                RegisterPoolSlot(created);
            }

            _isPoolCreated = true;
        }

        private void RegisterPoolSlot(EncyclopediaSlotUI slot)
        {
            RectTransform rect = slot.GetComponent<RectTransform>();
            if (rect != null)
            {
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(_cellWidth, _cellHeight);
                rect.localScale = Vector3.one;
            }

            slot.SetSelected(false);
            slot.gameObject.SetActive(false);

            _poolSlots.Add(slot);
            _poolSlotRects.Add(rect);
            _poolBoundStageIndices.Add(-1);
        }

        private void UpdateVirtualizedContentHeight()
        {
            if (_contentRect == null)
            {
                return;
            }

            int count = _filteredStageIndices.Count;
            int cols = Mathf.Max(1, _columnCount);
            int totalRows = count > 0 ? (count + cols - 1) / cols : 0;

            float requiredHeight = totalRows > 0
                ? _paddingTop + _paddingBottom + (totalRows * _cellHeight) + (Mathf.Max(0, totalRows - 1) * _spacingY)
                : 0f;

            float minHeight = _viewportRect != null ? Mathf.Max(0f, _viewportRect.rect.height) : 0f;
            Vector2 size = _contentRect.sizeDelta;
            size.y = Mathf.Max(requiredHeight, minHeight);
            _contentRect.sizeDelta = size;
        }

        private void HandleScrollValueChanged(Vector2 _)
        {
            if (!_isOpen || !_isPoolCreated || _filteredStageIndices.Count == 0)
            {
                return;
            }

            UpdateVisiblePoolSlots(forceRebind: false);
        }

        private void UpdateVisiblePoolSlots(bool forceRebind)
        {
            if (!_isPoolCreated || _contentRect == null || _poolSlots.Count == 0)
            {
                return;
            }

            int filteredCount = _filteredStageIndices.Count;
            if (filteredCount == 0)
            {
                DeactivateAllPoolSlots();
                return;
            }

            int cols = Mathf.Max(1, _columnCount);
            float rowPitch = _cellHeight + _spacingY;
            float scrollY = Mathf.Max(0f, _contentRect.anchoredPosition.y);

            int totalRows = (filteredCount + cols - 1) / cols;
            int poolRows = Mathf.Max(1, _poolSlots.Count / cols);
            int maxStartRow = Mathf.Max(0, totalRows - poolRows);

            // 상단 1행 버퍼를 포함해 스크롤 중 빈 공간 없이 부드럽게 재사용
            int firstVisibleRow = Mathf.FloorToInt((scrollY - _paddingTop) / Mathf.Max(1f, rowPitch)) - 1;
            firstVisibleRow = Mathf.Clamp(firstVisibleRow, 0, maxStartRow);

            float containerWidth = _viewportRect != null && _viewportRect.rect.width > 1f
                ? _viewportRect.rect.width
                : _contentRect.rect.width;

            if (!forceRebind
                && firstVisibleRow == _lastFirstVisibleRow
                && Mathf.Approximately(containerWidth, _lastContainerWidth))
            {
                return;
            }

            _lastFirstVisibleRow = firstVisibleRow;
            _lastContainerWidth = containerWidth;

            float availableWidth = containerWidth - (2f * _paddingHorizontal) - (Mathf.Max(0, cols - 1) * _spacingX);
            float effectiveCellWidth = (containerWidth > 10f && availableWidth > 0f)
                ? Mathf.Min(_cellWidth, availableWidth / cols)
                : _cellWidth;
            effectiveCellWidth = Mathf.Max(80f, effectiveCellWidth);

            float totalGridWidth = (cols * effectiveCellWidth) + (Mathf.Max(0, cols - 1) * _spacingX);
            float startX = containerWidth > totalGridWidth
                ? (containerWidth - totalGridWidth) * 0.5f
                : _paddingHorizontal;
            float colPitch = effectiveCellWidth + _spacingX;

            int startDataIndex = firstVisibleRow * cols;
            int poolCount = _poolSlots.Count;

            for (int p = 0; p < poolCount; p++)
            {
                EncyclopediaSlotUI slot = _poolSlots[p];
                if (slot == null)
                {
                    continue;
                }

                int dataIndex = startDataIndex + p;
                if (dataIndex >= filteredCount)
                {
                    if (slot.gameObject.activeSelf)
                    {
                        slot.gameObject.SetActive(false);
                    }

                    _poolBoundStageIndices[p] = -1;
                    continue;
                }

                int stageIndex = _filteredStageIndices[dataIndex];
                StarStageData stageData = _stageDatabase.GetStage(stageIndex);
                if (stageData == null)
                {
                    if (slot.gameObject.activeSelf)
                    {
                        slot.gameObject.SetActive(false);
                    }

                    _poolBoundStageIndices[p] = -1;
                    continue;
                }

                int row = dataIndex / cols;
                int col = dataIndex % cols;

                RectTransform slotRect = _poolSlotRects[p];
                if (slotRect != null)
                {
                    slotRect.sizeDelta = new Vector2(effectiveCellWidth, _cellHeight);
                    slotRect.anchoredPosition = new Vector2(
                        startX + (col * colPitch),
                        -(_paddingTop + (row * rowPitch)));
                }

                if (!slot.gameObject.activeSelf)
                {
                    slot.gameObject.SetActive(true);
                }

                StageProgressRecord record = GetRecordForStage(stageData.stageNumber);
                slot.Setup(stageData, record, _slotClickCallback);
                slot.SetSelected(stageIndex == _selectedStageIndex);
                _poolBoundStageIndices[p] = stageIndex;
            }
        }

        private void DeactivateAllPoolSlots()
        {
            for (int i = 0; i < _poolSlots.Count; i++)
            {
                if (_poolSlots[i] != null && _poolSlots[i].gameObject.activeSelf)
                {
                    _poolSlots[i].gameObject.SetActive(false);
                }

                if (i < _poolBoundStageIndices.Count)
                {
                    _poolBoundStageIndices[i] = -1;
                }
            }

            _lastFirstVisibleRow = int.MinValue;
        }

        private void SetEmptyStateVisible(bool isVisible)
        {
            if (_emptyStateText == null)
            {
                return;
            }

            if (isVisible)
            {
                _emptyStateText.SetText(_emptyStateMessage);
            }

            if (_emptyStateText.gameObject.activeSelf != isVisible)
            {
                _emptyStateText.gameObject.SetActive(isVisible);
            }
        }

        private static bool MatchesCategory(StarStageData stageData, EncyclopediaCategory category)
        {
            if (category == EncyclopediaCategory.All)
            {
                return true;
            }

            if (stageData == null || stageData.archetype == null)
            {
                return false;
            }

            StarEvolutionTier tier = stageData.archetype.tier;
            switch (category)
            {
                case EncyclopediaCategory.Dwarf:
                    return tier == StarEvolutionTier.Protostar || tier == StarEvolutionTier.RedDwarf;

                case EncyclopediaCategory.MainSequence:
                    return tier == StarEvolutionTier.MainSequence;

                case EncyclopediaCategory.Giant:
                    return tier == StarEvolutionTier.Subgiant || tier == StarEvolutionTier.RedGiant;

                case EncyclopediaCategory.Supergiant:
                    return tier == StarEvolutionTier.Supergiant;

                case EncyclopediaCategory.Exotic:
                    return tier == StarEvolutionTier.WhiteDwarf || tier == StarEvolutionTier.NeutronStar;

                default:
                    return true;
            }
        }

        private static bool ContainsStageIndex(List<int> list, int targetIndex)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == targetIndex)
                {
                    return true;
                }
            }

            return false;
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

            if (_chapterPassiveStatusText == null || _upgradeManager == null)
            {
                return;
            }

            StarChapterData activeChapter = GetActiveChapterFilter();
            if (activeChapter != null)
            {
                bool completed = _upgradeManager.IsChapterCompleted(activeChapter.chapterId, _stageDatabase);
                string passiveDesc = UpgradeManager.GetChapterPassiveDescription(activeChapter);
                _textBuilder.Clear();
                if (completed)
                {
                    _textBuilder.Append("★ 완성 보너스 활성: ");
                    _textBuilder.Append(passiveDesc);
                    _chapterPassiveStatusText.color = _dropdownProgressCompleteColor;
                }
                else
                {
                    _textBuilder.Append("완성 보너스(10/10): ");
                    _textBuilder.Append(passiveDesc);
                    _chapterPassiveStatusText.color = _dropdownProgressNormalColor;
                }

                _chapterPassiveStatusText.SetText(_textBuilder);
                return;
            }

            int completedChapters = _upgradeManager.CompletedChapterCount;
            int totalStars = _upgradeManager.TotalEarnedStars;
            _textBuilder.Clear();
            if (completedChapters > 0)
            {
                _textBuilder.Append("★ 완성 보너스 ");
                _textBuilder.Append(completedChapters);
                _textBuilder.Append("개 활성 · 누적 ★");
                _textBuilder.Append(totalStars);
                _chapterPassiveStatusText.color = _dropdownProgressCompleteColor;
            }
            else
            {
                _textBuilder.Append("누적 ★");
                _textBuilder.Append(totalStars);
                _textBuilder.Append(" · 챕터 10/10 완성 시 영구 패시브 해금");
                _chapterPassiveStatusText.color = _dropdownProgressNormalColor;
            }

            _chapterPassiveStatusText.SetText(_textBuilder);
        }

        private void SelectStageByIndex(int stageIndex, bool updatePoolHighlights = true)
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

            if (updatePoolHighlights)
            {
                RefreshVisibleSlotSelectionHighlights();
            }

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

            RefreshVisibleSlotSelectionHighlights();
            UpdateDetailView(_selectedStageData, _selectedStageRecord);
        }

        private void RefreshVisibleSlotSelectionHighlights()
        {
            for (int i = 0; i < _poolSlots.Count; i++)
            {
                EncyclopediaSlotUI slot = _poolSlots[i];
                if (slot != null && slot.gameObject.activeSelf)
                {
                    slot.SetSelected(_poolBoundStageIndices[i] == _selectedStageIndex);
                }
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
                ShowLockedDetail(stageData);
            }
        }

        private void ShowUnlockedDetail(StarStageData stageData, StageProgressRecord record)
        {
            if (_detailStarNameText != null)
            {
                if (stageData.isBossStage && _detailBossBadge == null)
                {
                    _textBuilder.Clear();
                    _textBuilder.Append("[BOSS] ");
                    _textBuilder.Append(string.IsNullOrEmpty(stageData.starName) ? _lockedMetadataText : stageData.starName);
                    _detailStarNameText.SetText(_textBuilder);
                }
                else
                {
                    _detailStarNameText.SetText(string.IsNullOrEmpty(stageData.starName) ? _lockedMetadataText : stageData.starName);
                }
            }

            UpdateDetailBossAndRegion(stageData);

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
                AppendDistanceKorean(_textBuilder, stageData.distanceLightYears);
                _textBuilder.Append(_distanceSuffix);
                _detailDistanceText.SetText(_textBuilder);
            }

            string tierName = stageData.archetype != null && !string.IsNullOrEmpty(stageData.archetype.tierDisplayName)
                ? stageData.archetype.tierDisplayName
                : _lockedMetadataText;

            if (_detailChapterRegionText == null && (!string.IsNullOrEmpty(stageData.regionName) || !string.IsNullOrEmpty(stageData.constellationName)))
            {
                _textBuilder.Clear();
                _textBuilder.Append(_tierPrefix);
                _textBuilder.Append(tierName);
                _textBuilder.Append(" · ");
                AppendRegionAndConstellation(_textBuilder, stageData);
                if (_detailTierText != null)
                {
                    _detailTierText.SetText(_textBuilder);
                }
            }
            else
            {
                SetPrefixedText(_detailTierText, _tierPrefix, tierName);
            }

            // 목록 카드에 이미 별점·최소 발사 수가 표시되므로 상세 패널에서는 중복 줄을 숨겨 여백을 확장
            if (_detailBestRecordText != null && _detailBestRecordText.gameObject.activeSelf)
            {
                _detailBestRecordText.gameObject.SetActive(false);
            }

            if (_detailDescriptionText != null)
            {
                _detailDescriptionText.SetText(string.IsNullOrEmpty(stageData.encyclopediaDescription)
                    ? _lockedMetadataText
                    : stageData.encyclopediaDescription);
            }

            SetChallengeButtonVisible(true);
        }

        private void ShowLockedDetail(StarStageData stageData)
        {
            if (_detailStarNameText != null)
            {
                if (stageData != null && stageData.isBossStage && _detailBossBadge == null)
                {
                    _textBuilder.Clear();
                    _textBuilder.Append("[BOSS] ");
                    _textBuilder.Append(_lockedStarName);
                    _detailStarNameText.SetText(_textBuilder);
                }
                else
                {
                    _detailStarNameText.SetText(_lockedStarName);
                }
            }

            UpdateDetailBossAndRegion(stageData);

            SetPrefixedText(_detailCatalogIdText, _catalogIdPrefix, _lockedMetadataText);
            SetPrefixedText(_detailSpectralTypeText, _spectralTypePrefix, _lockedMetadataText);
            SetPrefixedText(_detailDistanceText, _distancePrefix, _lockedMetadataText);
            SetPrefixedText(_detailTierText, _tierPrefix, _lockedMetadataText);
            if (_detailBestRecordText != null && _detailBestRecordText.gameObject.activeSelf)
            {
                _detailBestRecordText.gameObject.SetActive(false);
            }

            if (_detailDescriptionText != null)
            {
                _detailDescriptionText.SetText(_lockedDescriptionMessage);
            }

            SetChallengeButtonVisible(false);
        }

        private void UpdateDetailBossAndRegion(StarStageData stageData)
        {
            bool isBoss = stageData != null && stageData.isBossStage;
            if (_detailBossBadge != null && _detailBossBadge.activeSelf != isBoss)
            {
                _detailBossBadge.SetActive(isBoss);
            }

            if (_detailChapterRegionText != null)
            {
                _textBuilder.Clear();
                if (stageData != null)
                {
                    AppendRegionAndConstellation(_textBuilder, stageData);
                }

                if (_textBuilder.Length == 0)
                {
                    _textBuilder.Append(_lockedMetadataText);
                }

                _detailChapterRegionText.SetText(_textBuilder);
            }
        }

        private void AppendRegionAndConstellation(StringBuilder builder, StarStageData stageData)
        {
            string region = stageData.regionName;
            string constellation = stageData.constellationName;

            if (string.IsNullOrEmpty(region) && _stageDatabase != null)
            {
                StarChapterData chapter = _stageDatabase.GetChapterForStage(stageData.stageNumber);
                if (chapter != null)
                {
                    region = chapter.regionName;
                    if (string.IsNullOrEmpty(constellation))
                    {
                        constellation = chapter.chapterName;
                    }
                }
            }

            if (!string.IsNullOrEmpty(region))
            {
                builder.Append(region);
                if (!string.IsNullOrEmpty(constellation))
                {
                    builder.Append(" · ");
                    builder.Append(constellation);
                }
            }
            else if (!string.IsNullOrEmpty(constellation))
            {
                builder.Append(constellation);
            }
        }

        private static void AppendDistanceKorean(StringBuilder builder, float lightYears)
        {
            if (lightYears >= 100000000f)
            {
                AppendFloatMaxTwoDecimals(builder, lightYears / 100000000f);
                builder.Append('억');
            }
            else if (lightYears >= 10000f)
            {
                AppendFloatMaxTwoDecimals(builder, lightYears / 10000f);
                builder.Append('만');
            }
            else
            {
                AppendFloatMaxTwoDecimals(builder, lightYears);
            }
        }

        private void HideDetailView()
        {
            _selectedStageIndex = -1;
            _selectedStageData = null;
            _selectedStageRecord = default;
            RefreshVisibleSlotSelectionHighlights();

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

#if UNITY_EDITOR
        private void OnValidate()
        {
            _columnCount = Mathf.Clamp(_columnCount, 1, 5);
            _poolRowCount = Mathf.Clamp(_poolRowCount, 4, 12);
            _cellWidth = Mathf.Max(80f, _cellWidth);
            _cellHeight = Mathf.Max(80f, _cellHeight);
            _spacingX = Mathf.Max(0f, _spacingX);
            _spacingY = Mathf.Max(0f, _spacingY);
            _paddingTop = Mathf.Max(0f, _paddingTop);
            _paddingBottom = Mathf.Max(0f, _paddingBottom);
            _paddingHorizontal = Mathf.Max(0f, _paddingHorizontal);
        }
#endif
    }
}
