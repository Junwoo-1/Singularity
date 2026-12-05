using System.Text;
using StarForger.Celestial;
using StarForger.Core;
using StarForger.Data;
using StarForger.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.UI
{
    /// <summary>
    /// GameManager, TargetStar, UpgradeManager의 이벤트를 구독해 스테이지 헤더, 보유 StarDust,
    /// 잔여 운석 수, 별 진화 게이지, 결과 팝업 및 업그레이드 패널을 갱신하는 HUD 컨트롤러입니다.
    /// GC 발생을 피하기 위해 Update 루프 없이 이벤트 콜백과 TMP_Text.SetText 포맷팅만 사용합니다.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("게임 시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("스테이지 로드, 잔여 운석 및 승패 상태 이벤트를 구독할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Tooltip("현재 질량 및 목표 질량 이벤트를 구독할 TargetStar")]
        [SerializeField] private TargetStar _targetStar = null;

        [Tooltip("총 보유 StarDust 변경 이벤트를 구독할 UpgradeManager")]
        [SerializeField] private UpgradeManager _upgradeManager = null;

        [Tooltip("도감 수집률(해금 수 / 전체 수) 표시에 사용할 StageLoader (비워 두면 Awake에서 자동 탐색)")]
        [SerializeField] private StageLoader _stageLoader = null;

        [Header("상단 스테이지 및 재화 정보 UI")]
        [Tooltip("현재 스테이지 번호와 실제 별 이름을 표시할 TextMeshPro 텍스트 (예: STAGE 1 · 프록시마 센타우리)")]
        [SerializeField] private TMP_Text _stageTitleText = null;

        [Tooltip("현재 별의 천체 유형 이름을 표시할 TextMeshPro 텍스트 (예: 적색왜성)")]
        [SerializeField] private TMP_Text _starTierText = null;

        [Tooltip("화면 상단에 총 보유 StarDust를 상시 표시할 TextMeshPro 텍스트")]
        [SerializeField] private TMP_Text _starDustText = null;

        [Tooltip("Helix Jump 스타일 상단 진행 바 좌측의 현재 스테이지 번호 배지 텍스트")]
        [SerializeField] private TMP_Text _currentStageBadgeText = null;

        [Tooltip("현재 스테이지 번호 원형 배지 배경 Image (보스 스테이지 시 황금색 강조, 비워 두면 자동 탐색)")]
        [SerializeField] private Image _currentStageBadgeBackground = null;

        [Tooltip("일반 스테이지 번호 배지 색상")]
        [SerializeField] private Color _normalStageBadgeColor = new Color(0.18f, 0.68f, 1.00f, 1f);

        [Tooltip("보스 스테이지 번호 배지 강조 색상")]
        [SerializeField] private Color _bossStageBadgeColor = new Color(0.96f, 0.62f, 0.16f, 1f);

        [Tooltip("Helix Jump 스타일 상단 진행 바 우측의 다음 스테이지 번호 배지 텍스트")]
        [SerializeField] private TMP_Text _nextStageBadgeText = null;

        [Tooltip("인게임(Playing) 상태에서만 표시하고 로비에서는 숨길 상단 스테이지 진행 바 + 별 이름 그룹 CanvasGroup")]
        [SerializeField] private CanvasGroup _stageInfoGroup = null;

        [Header("인게임 HUD UI 요소")]
        [Tooltip("잔여 운석 수를 표시할 TextMeshPro 텍스트 (예: 운석: 5 / 5)")]
        [SerializeField] private TMP_Text _ammoText = null;

        [Tooltip("아이콘 기반 하단 잔여 운석 바 UI (연결 시 텍스트 대신 아이콘 바로 운석 수 표시)")]
        [SerializeField] private AmmoIconBarUI _ammoIconBar = null;

        [Tooltip("인게임(Playing) 상태에서만 표시하고 로비에서는 숨길 하단 AmmoIconBar CanvasGroup (비워 두면 _ammoIconBar에서 자동 탐색)")]
        [SerializeField] private CanvasGroup _ammoBarCanvasGroup = null;

        [Tooltip("별 진화 목표 달성률(0~1)을 표시할 UI Slider")]
        [SerializeField] private Slider _massSlider = null;

        [Tooltip("별 현재 질량/목표 질량 점수를 표시할 TextMeshPro 텍스트 (예: 30 / 100)")]
        [SerializeField] private TMP_Text _massScoreText = null;

        [Header("심리스 로비 오버레이 (Seamless Lobby)")]
        [Tooltip("로비 상태에 표시되고 드래그 시작 시 0.2초 동안 페이드/슬라이드 아웃될 CanvasGroup")]
        [SerializeField] private CanvasGroup _lobbyOverlayGroup = null;

        [Tooltip("로비 퇴장 시 부드럽게 슬라이드 이동시킬 내부 RectTransform (선택 사항)")]
        [SerializeField] private RectTransform _lobbySlideTarget = null;

        [Tooltip("로비 하단에 배치된 3종 영구 업그레이드 패널 UI")]
        [SerializeField] private UpgradePanelUI _lobbyUpgradePanel = null;

        [Tooltip("로비 중앙 하단에서 위아래로 부드럽게 움직일 드래그 가이드(DRAG TO LAUNCH) RectTransform")]
        [SerializeField] private RectTransform _dragGuideTransform = null;

        [Tooltip("로비 오버레이가 페이드/슬라이드 아웃되는 시간(실시간 초, 기본 0.2초)")]
        [SerializeField, Min(0.05f)] private float _lobbyFadeDuration = 0.2f;

        [Tooltip("로비 퇴장 시 슬라이드 이동할 Y 오프셋(픽셀)")]
        [SerializeField] private float _lobbySlideOffsetY = -48f;

        [Tooltip("드래그 가이드 위아래 움직임 진폭(픽셀)")]
        [SerializeField, Min(0f)] private float _dragGuideBobAmplitude = 16f;

        [Tooltip("드래그 가이드 위아래 움직임 속도(라디안/초)")]
        [SerializeField, Min(0.5f)] private float _dragGuideBobSpeed = 3.2f;

        [Tooltip("드래그 가이드 자동 배치 기준이 되는 월드 발사 원점 Transform (비워 두면 SlingshotController.LaunchOrigin 자동 탐색)")]
        [SerializeField] private Transform _launchOriginTransform = null;

        [Tooltip("드래그 가이드가 겹치지 않도록 하단 여유를 계산할 로비 천체 도감 버튼 RectTransform (비워 두면 _encyclopediaButton에서 자동 탐색)")]
        [SerializeField] private RectTransform _lobbyEncyclopediaRect = null;

        [Tooltip("드래그 가이드 중심을 LaunchOrigin 흰 점 바로 위쪽에 배치할 기본 오프셋 (Canvas 픽셀, 권장 70~90)")]
        [SerializeField, Range(40f, 160f)] private float _dragGuideOffsetAboveLaunchOrigin = 82f;

        [Tooltip("드래그 가이드 최하단(바운스 포함)과 하단 천체 도감 버튼 상단 사이의 최소 간격 (Canvas 픽셀)")]
        [SerializeField, Min(16f)] private float _dragGuideMinGapAboveEncyclopedia = 36f;

        [Header("도감 및 설정 모달 UI 연결")]
        [Tooltip("로비 엄지 영역(또는 HUD)에서 천체 도감 팝업을 열 [도감] 버튼")]
        [SerializeField] private Button _encyclopediaButton = null;

        [Tooltip("엄지 영역 도감 카드 버튼 내부에 수집률(예: 2 / 5)을 표시할 서브 텍스트 (선택 사항)")]
        [SerializeField] private TMP_Text _encyclopediaCollectionText = null;

        [Tooltip("신규 해금 천체가 있을 때 도감 버튼 우측 상단에 점등될 빨간 알림 점(Red Dot) 오브젝트")]
        [SerializeField] private GameObject _encyclopediaRedDot = null;

        [Tooltip("열고 닫을 천체 도감 패널 UI (비워 두면 Awake에서 비활성 자식 포함 탐색)")]
        [SerializeField] private EncyclopediaPanelUI _encyclopediaPanel = null;

        [Tooltip("상단 HUD에서 설정 모달을 열 [설정(톱니바퀴)] 버튼")]
        [SerializeField] private Button _settingsButton = null;

        [Tooltip("열고 닫을 설정 모달 UI (비워 두면 Awake에서 비활성 자식 포함 탐색)")]
        [SerializeField] private SettingsPanelUI _settingsPanel = null;

        [Header("패치 3 — 운석 스킨 격납고 모달 연결")]
        [Tooltip("로비 우측 하단 엄지 영역(천체 도감 대칭 위치)에 배치할 [스킨] 배지 버튼")]
        [SerializeField] private Button _skinShopButton = null;

        [Tooltip("[스킨] 버튼 내부에 현재 장착 중인 스킨 이름을 표시할 서브 텍스트 (선택 사항)")]
        [SerializeField] private TMP_Text _skinShopEquippedText = null;

        [Tooltip("열고 닫을 운석 스킨 격납고 모달 UI (비워 두면 Awake에서 비활성 자식 포함 탐색)")]
        [SerializeField] private SkinShopPanelUI _skinShopPanel = null;

        [Header("결과 팝업 및 업그레이드 UI 요소")]
        [Tooltip("도파민 결과 연출(클리어 카운팅/실패 진행률)을 전담할 신규 ResultPanelUI (연결 시 우선 사용)")]
        [SerializeField] private ResultPanelUI _dopamineResultPanel = null;

        [Tooltip("스테이지 클리어 또는 실패 시 활성화할 결과 패널 오브젝트")]
        [SerializeField] private GameObject _resultPanel = null;

        [Tooltip("결과 패널 내부의 성공/실패 안내 TextMeshPro 텍스트")]
        [SerializeField] private TMP_Text _resultText = null;

        [Tooltip("결과 패널 내부에 이번 판 획득 재화를 표시할 TextMeshPro 텍스트 (예: +75 StarDust)")]
        [SerializeField] private TMP_Text _earnedStarDustText = null;

        [Tooltip("결과 패널 내부에 배치된 영구 업그레이드 패널 UI (비워 두면 자식에서 자동 탐색)")]
        [SerializeField] private UpgradePanelUI _upgradePanel = null;

        [Tooltip("스테이지 클리어 시 다음 스테이지로 이동할 [다음 별 도전] 버튼")]
        [SerializeField] private Button _nextStageButton = null;

        [Tooltip("[다음 별 도전] 버튼 내부의 텍스트 (마지막 스테이지 문구 변경용, 선택 사항)")]
        [SerializeField] private TMP_Text _nextStageButtonText = null;

        [Tooltip("스테이지 실패(또는 재시도) 시 현재 스테이지를 다시 시작할 [다시 도전] 버튼")]
        [SerializeField] private Button _retryButton = null;

        [Header("표시 문구 및 포맷 설정")]
        [Tooltip("총 보유 StarDust 포맷 문자열 ({0}: 보유 재화)")]
        [SerializeField] private string _starDustFormat = "StarDust: {0}";

        [Tooltip("이번 판 획득 StarDust 포맷 문자열 ({0}: 획득 재화)")]
        [SerializeField] private string _earnedStarDustFormat = "+{0} StarDust";

        [Tooltip("잔여 운석 수 포맷 문자열 ({0}: 현재 운석 수, {1}: 최대 운석 수)")]
        [SerializeField] private string _ammoTextFormat = "운석: {0} / {1}";

        [Tooltip("질량 점수 포맷 문자열 ({0:0}: 현재 질량, {1:0}: 목표 질량)")]
        [SerializeField] private string _massScoreFormat = "{0:0} / {1:0}";

        [Tooltip("스테이지 클리어 시 결과 패널에 표시할 문구")]
        [SerializeField] private string _clearResultMessage = "별 진화 성공!";

        [Tooltip("마지막 스테이지까지 클리어했을 때 결과 패널에 표시할 문구")]
        [SerializeField] private string _allClearResultMessage = "모든 별 진화 완료!";

        [Tooltip("스테이지 실패 시 결과 패널에 표시할 문구")]
        [SerializeField] private string _failResultMessage = "진화 실패...";

        [Tooltip("일반 스테이지 클리어 시 다음 버튼 라벨")]
        [SerializeField] private string _nextStageLabel = "다음 별 도전";

        [Tooltip("마지막 스테이지 클리어 후 첫 스테이지로 순환할 때 다음 버튼 라벨")]
        [SerializeField] private string _restartLoopLabel = "처음부터 도전";

        private readonly StringBuilder _stageTitleBuilder = new StringBuilder(64);
        private readonly StringBuilder _starSubtitleBuilder = new StringBuilder(64);

        private Vector2 _lobbySlideBasePosition;
        private Vector2 _dragGuideBasePosition;
        private float _lobbyTransitionElapsed;
        private float _lobbyStartAlpha;
        private float _lobbyTargetAlpha;
        private bool _isLobbyTransitioning;
        private bool _hasCachedLobbyPositions;
        private GameState _lastVisualState = GameState.Lobby;

        private float _stageInfoFadeElapsed;
        private float _stageInfoStartAlpha;
        private float _stageInfoTargetAlpha;
        private bool _isStageInfoFading;

        private float _ammoBarFadeElapsed;
        private float _ammoBarStartAlpha;
        private float _ammoBarTargetAlpha;
        private bool _isAmmoBarFading;

        private Camera _mainCamera;
        private Canvas _rootCanvas;
        private RectTransform _dragGuideParentRect;
        private SafeAreaFitter _lobbySafeAreaFitter;
        private int _lastDragGuideScreenWidth = -1;
        private int _lastDragGuideScreenHeight = -1;
        private Rect _lastDragGuideSafeArea;
        private float _lastDragGuideOrthoSize = -1f;
        private float _lastDragGuideParentHeight = -1f;
        private Vector3 _lastDragGuideOriginWorldPos;
        private bool _hasPositionedDragGuide;

        private void Awake()
        {
            if (_gameManager == null)
            {
                _gameManager = FindFirstObjectByType<GameManager>();
            }

            if (_targetStar == null)
            {
                _targetStar = FindFirstObjectByType<TargetStar>();
            }

            if (_upgradeManager == null)
            {
                _upgradeManager = FindFirstObjectByType<UpgradeManager>();
            }

            if (_stageLoader == null)
            {
                _stageLoader = FindFirstObjectByType<StageLoader>();
            }

            if (_upgradePanel == null)
            {
                _upgradePanel = GetComponentInChildren<UpgradePanelUI>(true);
            }

            if (_ammoIconBar == null)
            {
                _ammoIconBar = GetComponentInChildren<AmmoIconBarUI>(true);
            }

            if (_ammoBarCanvasGroup == null && _ammoIconBar != null)
            {
                _ammoBarCanvasGroup = _ammoIconBar.GetComponent<CanvasGroup>();
            }

            if (_launchOriginTransform == null)
            {
                SlingshotController slingshot = FindFirstObjectByType<SlingshotController>();
                if (slingshot != null)
                {
                    _launchOriginTransform = slingshot.LaunchOrigin;
                }
            }

            if (_lobbyEncyclopediaRect == null && _encyclopediaButton != null)
            {
                _lobbyEncyclopediaRect = _encyclopediaButton.GetComponent<RectTransform>();
            }

            if (_currentStageBadgeBackground == null && _currentStageBadgeText != null && _currentStageBadgeText.transform.parent != null)
            {
                _currentStageBadgeBackground = _currentStageBadgeText.transform.parent.GetComponent<Image>();
            }

            _mainCamera = Camera.main;
            Canvas parentCanvas = GetComponentInParent<Canvas>();
            _rootCanvas = parentCanvas != null ? parentCanvas.rootCanvas : null;

            if (_dragGuideTransform != null)
            {
                _dragGuideParentRect = _dragGuideTransform.parent as RectTransform;
                _lobbySafeAreaFitter = _dragGuideTransform.GetComponentInParent<SafeAreaFitter>();
            }

            if (_dopamineResultPanel == null)
            {
                _dopamineResultPanel = GetComponentInChildren<ResultPanelUI>(true);
            }

            if (_encyclopediaPanel == null)
            {
                _encyclopediaPanel = GetComponentInChildren<EncyclopediaPanelUI>(true);
                if (_encyclopediaPanel == null)
                {
                    _encyclopediaPanel = FindFirstObjectByType<EncyclopediaPanelUI>(FindObjectsInactive.Include);
                }
            }

            if (_settingsPanel == null)
            {
                _settingsPanel = GetComponentInChildren<SettingsPanelUI>(true);
                if (_settingsPanel == null)
                {
                    _settingsPanel = FindFirstObjectByType<SettingsPanelUI>(FindObjectsInactive.Include);
                }
            }

            if (_skinShopPanel == null)
            {
                _skinShopPanel = GetComponentInChildren<SkinShopPanelUI>(true);
                if (_skinShopPanel == null)
                {
                    _skinShopPanel = FindFirstObjectByType<SkinShopPanelUI>(FindObjectsInactive.Include);
                }
            }

            if (_massSlider != null)
            {
                _massSlider.minValue = 0f;
                _massSlider.maxValue = 1f;
                _massSlider.interactable = false;
            }

            CacheLobbyPositions();
        }

        private void OnEnable()
        {
            if (_gameManager != null)
            {
                _gameManager.OnStageLoaded += HandleStageLoaded;
                _gameManager.OnAmmoChanged += HandleAmmoChanged;
                _gameManager.OnGameStateChanged += HandleGameStateChanged;
            }

            if (_targetStar != null)
            {
                _targetStar.OnMassChanged += HandleMassChanged;
            }

            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradeDataChanged += HandleUpgradeDataChanged;
            }

            if (_nextStageButton != null)
            {
                _nextStageButton.onClick.AddListener(HandleNextStageButtonClicked);
            }

            if (_retryButton != null)
            {
                _retryButton.onClick.AddListener(HandleRetryButtonClicked);
            }

            if (_encyclopediaButton != null)
            {
                _encyclopediaButton.onClick.AddListener(HandleEncyclopediaButtonClicked);
            }

            if (_encyclopediaPanel != null)
            {
                _encyclopediaPanel.OnClosed += HandleEncyclopediaClosed;
            }

            if (_settingsButton != null)
            {
                _settingsButton.onClick.AddListener(HandleSettingsButtonClicked);
            }

            if (_settingsPanel != null)
            {
                _settingsPanel.OnClosed += HandleSettingsClosed;
            }

            if (_skinShopButton != null)
            {
                _skinShopButton.onClick.AddListener(HandleSkinShopButtonClicked);
            }

            if (_skinShopPanel != null)
            {
                _skinShopPanel.OnClosed += HandleSkinShopClosed;
            }

            if (_lobbySafeAreaFitter != null)
            {
                _lobbySafeAreaFitter.OnSafeAreaApplied += HandleSafeAreaApplied;
            }
        }

        private void OnDisable()
        {
            if (_lobbySafeAreaFitter != null)
            {
                _lobbySafeAreaFitter.OnSafeAreaApplied -= HandleSafeAreaApplied;
            }
            if (_gameManager != null)
            {
                _gameManager.OnStageLoaded -= HandleStageLoaded;
                _gameManager.OnAmmoChanged -= HandleAmmoChanged;
                _gameManager.OnGameStateChanged -= HandleGameStateChanged;
            }

            if (_targetStar != null)
            {
                _targetStar.OnMassChanged -= HandleMassChanged;
            }

            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradeDataChanged -= HandleUpgradeDataChanged;
            }

            if (_nextStageButton != null)
            {
                _nextStageButton.onClick.RemoveListener(HandleNextStageButtonClicked);
            }

            if (_retryButton != null)
            {
                _retryButton.onClick.RemoveListener(HandleRetryButtonClicked);
            }

            if (_encyclopediaButton != null)
            {
                _encyclopediaButton.onClick.RemoveListener(HandleEncyclopediaButtonClicked);
            }

            if (_encyclopediaPanel != null)
            {
                _encyclopediaPanel.OnClosed -= HandleEncyclopediaClosed;
            }

            if (_settingsButton != null)
            {
                _settingsButton.onClick.RemoveListener(HandleSettingsButtonClicked);
            }

            if (_settingsPanel != null)
            {
                _settingsPanel.OnClosed -= HandleSettingsClosed;
            }

            if (_skinShopButton != null)
            {
                _skinShopButton.onClick.RemoveListener(HandleSkinShopButtonClicked);
            }

            if (_skinShopPanel != null)
            {
                _skinShopPanel.OnClosed -= HandleSkinShopClosed;
            }
        }

        private void Start()
        {
            RefreshAllUI();
        }

        private void Update()
        {
            if (_isLobbyTransitioning && _lobbyOverlayGroup != null)
            {
                _lobbyTransitionElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(_lobbyTransitionElapsed / _lobbyFadeDuration);
                float inv = 1f - t;
                float easeOut = 1f - (inv * inv);

                float alpha = Mathf.Lerp(_lobbyStartAlpha, _lobbyTargetAlpha, easeOut);
                _lobbyOverlayGroup.alpha = alpha;

                if (_lobbySlideTarget != null)
                {
                    float slideOffset = _lobbyTargetAlpha <= 0f
                        ? Mathf.Lerp(0f, _lobbySlideOffsetY, easeOut)
                        : Mathf.Lerp(_lobbySlideOffsetY, 0f, easeOut);
                    _lobbySlideTarget.anchoredPosition = new Vector2(
                        _lobbySlideBasePosition.x,
                        _lobbySlideBasePosition.y + slideOffset);
                }

                if (t >= 1f)
                {
                    _isLobbyTransitioning = false;
                    _lobbyOverlayGroup.alpha = _lobbyTargetAlpha;

                    if (_lobbyTargetAlpha <= 0f)
                    {
                        _lobbyOverlayGroup.interactable = false;
                        _lobbyOverlayGroup.blocksRaycasts = false;
                        if (_lobbyOverlayGroup.gameObject.activeSelf)
                        {
                            _lobbyOverlayGroup.gameObject.SetActive(false);
                        }
                    }
                    else
                    {
                        _lobbyOverlayGroup.interactable = true;
                        _lobbyOverlayGroup.blocksRaycasts = true;
                        if (_lobbySlideTarget != null)
                        {
                            _lobbySlideTarget.anchoredPosition = _lobbySlideBasePosition;
                        }
                    }
                }
            }

            UpdateCanvasGroupFade(
                _stageInfoGroup,
                ref _isStageInfoFading,
                ref _stageInfoFadeElapsed,
                _stageInfoStartAlpha,
                _stageInfoTargetAlpha);

            UpdateCanvasGroupFade(
                _ammoBarCanvasGroup,
                ref _isAmmoBarFading,
                ref _ammoBarFadeElapsed,
                _ammoBarStartAlpha,
                _ammoBarTargetAlpha);

            if (_lastVisualState == GameState.Lobby
                && _dragGuideTransform != null
                && _dragGuideTransform.gameObject.activeInHierarchy)
            {
                if (!_isLobbyTransitioning && NeedsDragGuideReposition())
                {
                    RepositionDragGuideAboveLaunchOrigin(force: false);
                }

                float bobOffset = Mathf.Sin(Time.unscaledTime * _dragGuideBobSpeed) * _dragGuideBobAmplitude;
                _dragGuideTransform.anchoredPosition = new Vector2(
                    _dragGuideBasePosition.x,
                    _dragGuideBasePosition.y + bobOffset);
            }
        }

        private void UpdateCanvasGroupFade(
            CanvasGroup group,
            ref bool isFading,
            ref float elapsed,
            float startAlpha,
            float targetAlpha)
        {
            if (!isFading || group == null)
            {
                return;
            }

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / _lobbyFadeDuration);
            float inv = 1f - t;
            float easeOut = 1f - (inv * inv);

            group.alpha = Mathf.Lerp(startAlpha, targetAlpha, easeOut);
            if (t >= 1f)
            {
                isFading = false;
                group.alpha = targetAlpha;
            }
        }

        private void HandleSafeAreaApplied()
        {
            if (_lastVisualState == GameState.Lobby && !_isLobbyTransitioning)
            {
                RepositionDragGuideAboveLaunchOrigin(force: true);
            }
        }

        private bool NeedsDragGuideReposition()
        {
            if (!_hasPositionedDragGuide)
            {
                return true;
            }

            if (Screen.width != _lastDragGuideScreenWidth
                || Screen.height != _lastDragGuideScreenHeight
                || Screen.safeArea != _lastDragGuideSafeArea)
            {
                return true;
            }

            if (_mainCamera != null && !Mathf.Approximately(_mainCamera.orthographicSize, _lastDragGuideOrthoSize))
            {
                return true;
            }

            if (_dragGuideParentRect != null && !Mathf.Approximately(_dragGuideParentRect.rect.height, _lastDragGuideParentHeight))
            {
                return true;
            }

            if (_launchOriginTransform != null)
            {
                Vector3 currentPos = _launchOriginTransform.position;
                if ((currentPos - _lastDragGuideOriginWorldPos).sqrMagnitude > 0.0001f)
                {
                    return true;
                }
            }

            return false;
        }

        private void RepositionDragGuideAboveLaunchOrigin(bool force)
        {
            if (_dragGuideTransform == null || _launchOriginTransform == null)
            {
                return;
            }

            if (!force && !NeedsDragGuideReposition())
            {
                return;
            }

            if (_dragGuideParentRect == null)
            {
                _dragGuideParentRect = _dragGuideTransform.parent as RectTransform;
                if (_dragGuideParentRect == null)
                {
                    return;
                }
            }

            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
                if (_mainCamera == null)
                {
                    return;
                }
            }

            Rect parentRect = _dragGuideParentRect.rect;
            if (parentRect.height <= 1f)
            {
                return;
            }

            Vector3 originWorldPos = _launchOriginTransform.position;
            Vector3 screenPos = _mainCamera.WorldToScreenPoint(originWorldPos);
            if (screenPos.z < 0f)
            {
                return;
            }

            Camera uiCamera = (_rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? _rootCanvas.worldCamera
                : null;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _dragGuideParentRect,
                    new Vector2(screenPos.x, screenPos.y),
                    uiCamera,
                    out Vector2 originLocalPoint))
            {
                return;
            }

            float dragHeight = _dragGuideTransform.rect.height > 1f
                ? _dragGuideTransform.rect.height
                : _dragGuideTransform.sizeDelta.y;
            float dragHalfHeight = dragHeight * 0.5f;

            // LaunchOrigin 흰 점 중심 기준 위쪽(+70~+90px) 여유 공간에 가이드 중심을 배치
            float targetCenterLocalY = originLocalPoint.y + _dragGuideOffsetAboveLaunchOrigin;

            // 하단 천체 도감 버튼(LobbyEncyclopediaButton) 상단과 최소 36px 이상 간격 보장
            if (_lobbyEncyclopediaRect != null && _lobbyEncyclopediaRect.gameObject.activeInHierarchy)
            {
                float encTopLocalY;
                if (_lobbyEncyclopediaRect.parent == _dragGuideParentRect)
                {
                    float encHeight = _lobbyEncyclopediaRect.rect.height > 1f
                        ? _lobbyEncyclopediaRect.rect.height
                        : _lobbyEncyclopediaRect.sizeDelta.y;
                    float encAnchorLocalY = parentRect.yMin + (_lobbyEncyclopediaRect.anchorMin.y * parentRect.height);
                    encTopLocalY = encAnchorLocalY
                        + _lobbyEncyclopediaRect.anchoredPosition.y
                        + ((1f - _lobbyEncyclopediaRect.pivot.y) * encHeight);
                }
                else
                {
                    Vector3 encWorldTop = _lobbyEncyclopediaRect.TransformPoint(new Vector3(0f, _lobbyEncyclopediaRect.rect.yMax, 0f));
                    encTopLocalY = _dragGuideParentRect.InverseTransformPoint(encWorldTop).y;
                }

                float minCenterLocalY = encTopLocalY + _dragGuideMinGapAboveEncyclopedia + dragHalfHeight + _dragGuideBobAmplitude;
                if (targetCenterLocalY < minCenterLocalY)
                {
                    targetCenterLocalY = minCenterLocalY;
                }
            }

            float maxCenterLocalY = parentRect.yMax - 360f;
            if (targetCenterLocalY > maxCenterLocalY && maxCenterLocalY > parentRect.yMin + dragHalfHeight)
            {
                targetCenterLocalY = maxCenterLocalY;
            }

            float anchorLocalY = parentRect.yMin + (_dragGuideTransform.anchorMin.y * parentRect.height);
            float pivotOffsetFromCenter = (_dragGuideTransform.pivot.y - 0.5f) * dragHeight;
            float anchoredY = (targetCenterLocalY + pivotOffsetFromCenter) - anchorLocalY;

            _dragGuideBasePosition = new Vector2(0f, anchoredY);
            _dragGuideTransform.anchoredPosition = _dragGuideBasePosition;

            _lastDragGuideScreenWidth = Screen.width;
            _lastDragGuideScreenHeight = Screen.height;
            _lastDragGuideSafeArea = Screen.safeArea;
            _lastDragGuideOrthoSize = _mainCamera.orthographicSize;
            _lastDragGuideParentHeight = parentRect.height;
            _lastDragGuideOriginWorldPos = originWorldPos;
            _hasPositionedDragGuide = true;
        }

        private void CacheLobbyPositions()
        {
            if (_hasCachedLobbyPositions)
            {
                return;
            }

            if (_lobbySlideTarget != null)
            {
                _lobbySlideBasePosition = _lobbySlideTarget.anchoredPosition;
            }

            if (_dragGuideTransform != null)
            {
                _dragGuideBasePosition = _dragGuideTransform.anchoredPosition;
            }

            _hasCachedLobbyPositions = true;
        }

        private void RefreshAllUI()
        {
            HandleUpgradeDataChanged();

            if (_gameManager != null)
            {
                HandleStageLoaded(_gameManager.CurrentStageData, _gameManager.CurrentStageIndex);
                HandleAmmoChanged(_gameManager.CurrentAmmo, _gameManager.MaxAmmo);
                HandleGameStateChanged(_gameManager.CurrentState);
            }

            if (_targetStar != null)
            {
                HandleMassChanged(_targetStar.CurrentMassScore, _targetStar.TargetMassScore);
            }
        }

        private void HandleUpgradeDataChanged()
        {
            if (_starDustText != null && _upgradeManager != null)
            {
                _starDustText.SetText(_starDustFormat, _upgradeManager.StarDust);
            }

            RefreshEncyclopediaButtonBadge();
        }

        private void RefreshEncyclopediaButtonBadge()
        {
            if (_upgradeManager == null)
            {
                return;
            }

            if (_encyclopediaRedDot != null)
            {
                bool showRedDot = _upgradeManager.HasUnseenEncyclopediaStar;
                if (_encyclopediaRedDot.activeSelf != showRedDot)
                {
                    _encyclopediaRedDot.SetActive(showRedDot);
                }
            }

            if (_encyclopediaCollectionText != null)
            {
                StageDatabase db = _stageLoader != null ? _stageLoader.Database : null;
                int total = db != null ? db.ValidStageCount : 0;
                int unlocked = db != null ? _upgradeManager.GetUnlockedCount(db) : _upgradeManager.GetUnlockedCount();
                _encyclopediaCollectionText.SetText("{0} / {1}", unlocked, total);
            }

            if (_skinShopEquippedText != null)
            {
                AsteroidSkinPreset equipped = _upgradeManager.EquippedSkinPreset;
                _skinShopEquippedText.SetText(equipped != null ? equipped.DisplayName : "기본 운석");
            }
        }

        private void HandleStageLoaded(StarStageData stageData, int stageIndex)
        {
            int currentStageNumber = stageData != null ? stageData.stageNumber : stageIndex + 1;
            bool isLastStage = _gameManager != null && _gameManager.IsLastStage;
            bool isBossStage = stageData != null && stageData.isBossStage;

            if (_currentStageBadgeText != null)
            {
                _currentStageBadgeText.SetText("{0}", currentStageNumber);
            }

            if (_currentStageBadgeBackground != null)
            {
                _currentStageBadgeBackground.color = isBossStage ? _bossStageBadgeColor : _normalStageBadgeColor;
            }

            if (_nextStageBadgeText != null)
            {
                if (isLastStage)
                {
                    _nextStageBadgeText.SetText("★");
                }
                else
                {
                    _nextStageBadgeText.SetText("{0}", currentStageNumber + 1);
                }
            }

            if (_stageTitleText != null)
            {
                if (_currentStageBadgeText != null && stageData != null && !string.IsNullOrEmpty(stageData.starName))
                {
                    // Helix Jump 상단 바 사용 시 별 이름만 간결히 표시 (보스 스테이지는 [BOSS] 강조)
                    if (isBossStage)
                    {
                        _stageTitleBuilder.Clear();
                        _stageTitleBuilder.Append("[BOSS] ");
                        _stageTitleBuilder.Append(stageData.starName);
                        _stageTitleText.SetText(_stageTitleBuilder);
                    }
                    else
                    {
                        _stageTitleText.SetText(stageData.starName);
                    }
                }
                else
                {
                    _stageTitleBuilder.Clear();
                    _stageTitleBuilder.Append("STAGE ");
                    _stageTitleBuilder.Append(currentStageNumber);

                    if (isBossStage)
                    {
                        _stageTitleBuilder.Append(" [BOSS]");
                    }

                    if (stageData != null && !string.IsNullOrEmpty(stageData.starName))
                    {
                        _stageTitleBuilder.Append(" · ");
                        _stageTitleBuilder.Append(stageData.starName);
                    }

                    _stageTitleText.SetText(_stageTitleBuilder);
                }
            }

            if (_starTierText != null)
            {
                string tierName = stageData != null && stageData.archetype != null && stageData.archetype.tierDisplayName != null
                    ? stageData.archetype.tierDisplayName
                    : string.Empty;

                StarChapterData chapter = ResolveChapterForStage(stageData, currentStageNumber);
                _starSubtitleBuilder.Clear();

                if (!string.IsNullOrEmpty(tierName))
                {
                    _starSubtitleBuilder.Append(tierName);
                }

                if (chapter != null && !string.IsNullOrEmpty(chapter.chapterName))
                {
                    if (_starSubtitleBuilder.Length > 0)
                    {
                        _starSubtitleBuilder.Append(" · ");
                    }

                    _starSubtitleBuilder.Append("Ch.");
                    if (chapter.chapterNumber < 10)
                    {
                        _starSubtitleBuilder.Append('0');
                    }
                    _starSubtitleBuilder.Append(chapter.chapterNumber);
                    _starSubtitleBuilder.Append(' ');
                    _starSubtitleBuilder.Append(chapter.chapterName);
                }
                else if (stageData != null && !string.IsNullOrEmpty(stageData.constellationName))
                {
                    if (_starSubtitleBuilder.Length > 0)
                    {
                        _starSubtitleBuilder.Append(" · ");
                    }

                    _starSubtitleBuilder.Append(stageData.constellationName);
                }

                _starTierText.SetText(_starSubtitleBuilder);
            }

            if (_lastVisualState == GameState.Lobby)
            {
                RepositionDragGuideAboveLaunchOrigin(force: true);
            }
        }

        private StarChapterData ResolveChapterForStage(StarStageData stageData, int stageNumber)
        {
            StageDatabase db = _stageLoader != null ? _stageLoader.Database : null;
            if (db == null)
            {
                return null;
            }

            if (stageData != null && !string.IsNullOrEmpty(stageData.chapterId))
            {
                StarChapterData byId = db.GetChapterById(stageData.chapterId);
                if (byId != null)
                {
                    return byId;
                }
            }

            return db.GetChapterForStage(stageNumber);
        }

        private void HandleAmmoChanged(int currentAmmo, int maxAmmo)
        {
            if (_ammoText != null)
            {
                _ammoText.SetText(_ammoTextFormat, currentAmmo, maxAmmo);
            }
        }

        private void HandleMassChanged(float currentMass, float targetMass)
        {
            if (_massSlider != null)
            {
                _massSlider.value = targetMass > 0f ? Mathf.Clamp01(currentMass / targetMass) : 1f;
            }

            if (_massScoreText != null)
            {
                _massScoreText.SetText(_massScoreFormat, currentMass, targetMass);
            }
        }

        private void HandleGameStateChanged(GameState state)
        {
            _lastVisualState = state;
            UpdateLobbyOverlayForState(state);

            if (_dopamineResultPanel != null)
            {
                if (_resultPanel != null && _resultPanel.activeSelf)
                {
                    _resultPanel.SetActive(false);
                }

                HandleDopamineResultPanel(state);
                return;
            }

            if (_resultPanel == null)
            {
                return;
            }

            switch (state)
            {
                case GameState.Lobby:
                case GameState.Playing:
                    _resultPanel.SetActive(false);
                    break;

                case GameState.StageClear:
                    bool isLastStage = _gameManager != null && _gameManager.IsLastStage;
                    if (_resultText != null)
                    {
                        _resultText.SetText(isLastStage ? _allClearResultMessage : _clearResultMessage);
                    }

                    if (_nextStageButtonText != null)
                    {
                        _nextStageButtonText.SetText(isLastStage ? _restartLoopLabel : _nextStageLabel);
                    }

                    UpdateEarnedStarDustText();
                    SetButtonVisible(_nextStageButton, true);
                    SetButtonVisible(_retryButton, false);

                    bool upgradePanelWasActiveOnClear = _upgradePanel != null && _upgradePanel.isActiveAndEnabled;
                    if (!_resultPanel.activeSelf)
                    {
                        _resultPanel.SetActive(true);
                    }

                    if (upgradePanelWasActiveOnClear)
                    {
                        _upgradePanel.RefreshUI();
                    }
                    break;

                case GameState.StageFail:
                    if (_resultText != null)
                    {
                        _resultText.SetText(_failResultMessage);
                    }

                    UpdateEarnedStarDustText();
                    SetButtonVisible(_nextStageButton, false);
                    SetButtonVisible(_retryButton, true);

                    bool upgradePanelWasActiveOnFail = _upgradePanel != null && _upgradePanel.isActiveAndEnabled;
                    if (!_resultPanel.activeSelf)
                    {
                        _resultPanel.SetActive(true);
                    }

                    if (upgradePanelWasActiveOnFail)
                    {
                        _upgradePanel.RefreshUI();
                    }
                    break;
            }
        }

        private void UpdateLobbyOverlayForState(GameState state)
        {
            UpdateInGameHudGroupsForState(state);

            if (_lobbyOverlayGroup == null)
            {
                return;
            }

            CacheLobbyPositions();

            if (state == GameState.Lobby)
            {
                bool lobbyUpgradeWasActive = _lobbyUpgradePanel != null && _lobbyUpgradePanel.isActiveAndEnabled;

                if (!_lobbyOverlayGroup.gameObject.activeSelf)
                {
                    _lobbyOverlayGroup.gameObject.SetActive(true);
                }

                _isLobbyTransitioning = false;
                _lobbyOverlayGroup.alpha = 1f;
                _lobbyOverlayGroup.interactable = true;
                _lobbyOverlayGroup.blocksRaycasts = true;

                if (_lobbySlideTarget != null)
                {
                    _lobbySlideTarget.anchoredPosition = _lobbySlideBasePosition;
                }

                if (_dragGuideTransform != null)
                {
                    _dragGuideTransform.anchoredPosition = _dragGuideBasePosition;
                    RepositionDragGuideAboveLaunchOrigin(force: true);
                }

                if (lobbyUpgradeWasActive && _lobbyUpgradePanel != null)
                {
                    _lobbyUpgradePanel.RefreshUI();
                }
            }
            else if (state == GameState.Playing)
            {
                // 드래그 시작 즉시 레이캐스트를 차단하고 0.2초 동안 부드럽게 페이드/슬라이드 아웃
                _lobbyOverlayGroup.interactable = false;
                _lobbyOverlayGroup.blocksRaycasts = false;

                if (_lobbyOverlayGroup.gameObject.activeSelf && _lobbyOverlayGroup.alpha > 0.01f)
                {
                    _lobbyStartAlpha = _lobbyOverlayGroup.alpha;
                    _lobbyTargetAlpha = 0f;
                    _lobbyTransitionElapsed = 0f;
                    _isLobbyTransitioning = true;
                }
                else
                {
                    _isLobbyTransitioning = false;
                    _lobbyOverlayGroup.alpha = 0f;
                    if (_lobbyOverlayGroup.gameObject.activeSelf)
                    {
                        _lobbyOverlayGroup.gameObject.SetActive(false);
                    }
                }
            }
            else
            {
                _isLobbyTransitioning = false;
                _lobbyOverlayGroup.alpha = 0f;
                _lobbyOverlayGroup.interactable = false;
                _lobbyOverlayGroup.blocksRaycasts = false;
                if (_lobbyOverlayGroup.gameObject.activeSelf)
                {
                    _lobbyOverlayGroup.gameObject.SetActive(false);
                }
            }
        }

        private void UpdateInGameHudGroupsForState(GameState state)
        {
            if (state == GameState.Lobby)
            {
                // 로비에서는 상단 스테이지 진행 바/별 이름 및 하단 운석 바를 숨겨 타이틀·업그레이드 패널과 완전 분리
                SetCanvasGroupImmediate(_stageInfoGroup, 0f, ref _isStageInfoFading);
                SetCanvasGroupImmediate(_ammoBarCanvasGroup, 0f, ref _isAmmoBarFading);
            }
            else if (state == GameState.Playing)
            {
                // 인게임 전환 시 상단 스테이지 진행 바와 하단 운석 바를 부드럽게 페이드 인
                BeginCanvasGroupFade(_stageInfoGroup, 1f, ref _isStageInfoFading, ref _stageInfoFadeElapsed, ref _stageInfoStartAlpha, ref _stageInfoTargetAlpha);
                BeginCanvasGroupFade(_ammoBarCanvasGroup, 1f, ref _isAmmoBarFading, ref _ammoBarFadeElapsed, ref _ammoBarStartAlpha, ref _ammoBarTargetAlpha);
            }
            else
            {
                SetCanvasGroupImmediate(_stageInfoGroup, 1f, ref _isStageInfoFading);
                SetCanvasGroupImmediate(_ammoBarCanvasGroup, 0f, ref _isAmmoBarFading);
            }
        }

        private static void SetCanvasGroupImmediate(CanvasGroup group, float alpha, ref bool isFading)
        {
            isFading = false;
            if (group == null)
            {
                return;
            }

            group.alpha = alpha;
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        private static void BeginCanvasGroupFade(
            CanvasGroup group,
            float targetAlpha,
            ref bool isFading,
            ref float elapsed,
            ref float startAlpha,
            ref float cachedTargetAlpha)
        {
            if (group == null)
            {
                isFading = false;
                return;
            }

            group.interactable = false;
            group.blocksRaycasts = false;

            if (Mathf.Approximately(group.alpha, targetAlpha))
            {
                isFading = false;
                group.alpha = targetAlpha;
                return;
            }

            startAlpha = group.alpha;
            cachedTargetAlpha = targetAlpha;
            elapsed = 0f;
            isFading = true;
        }

        private void HandleDopamineResultPanel(GameState state)
        {
            switch (state)
            {
                case GameState.Lobby:
                case GameState.Playing:
                    _dopamineResultPanel.Hide();
                    break;

                case GameState.StageClear:
                    StarStageData stageData = _gameManager != null ? _gameManager.CurrentStageData : null;
                    int stageNumber = stageData != null
                        ? stageData.stageNumber
                        : (_gameManager != null ? _gameManager.CurrentStageIndex + 1 : 1);
                    string starName = stageData != null ? stageData.starName : string.Empty;
                    int earned = _gameManager != null ? _gameManager.LastEarnedStarDust : 0;
                    int earnedStars = _gameManager != null ? _gameManager.LastEarnedStars : 1;
                    int masteryBonus = _gameManager != null ? _gameManager.LastMasteryBonusStarDust : 0;
                    bool isLast = _gameManager != null && _gameManager.IsLastStage;
                    _dopamineResultPanel.ShowClear(stageNumber, starName, earned, isLast, earnedStars, masteryBonus);
                    break;

                case GameState.StageFail:
                    float progress = _targetStar != null ? _targetStar.Progress : 0f;
                    int consolation = _gameManager != null ? _gameManager.LastEarnedStarDust : 0;
                    _dopamineResultPanel.ShowFail(progress, consolation);
                    break;
            }
        }

        private void UpdateEarnedStarDustText()
        {
            if (_earnedStarDustText != null && _gameManager != null)
            {
                _earnedStarDustText.SetText(_earnedStarDustFormat, _gameManager.LastEarnedStarDust);
            }
        }

        private void HandleNextStageButtonClicked()
        {
            if (_gameManager != null)
            {
                _gameManager.LoadNextStage();
            }
        }

        private void HandleRetryButtonClicked()
        {
            if (_gameManager != null)
            {
                _gameManager.RestartStage();
            }
        }

        private void HandleEncyclopediaButtonClicked()
        {
            if (_encyclopediaPanel == null)
            {
                Debug.LogWarning($"[{nameof(HUDController)}] _encyclopediaPanel이 연결되지 않아 천체 도감을 열 수 없습니다.", this);
                return;
            }

            if (_settingsPanel != null && _settingsPanel.IsOpen)
            {
                _settingsPanel.Close();
            }

            if (_skinShopPanel != null && _skinShopPanel.IsOpen)
            {
                _skinShopPanel.Close();
            }

            if (_upgradeManager != null)
            {
                _upgradeManager.MarkEncyclopediaSeen();
            }

            _encyclopediaPanel.Open();
        }

        private void HandleEncyclopediaClosed()
        {
            if (_gameManager != null)
            {
                _gameManager.SetGameplayInputLocked(false);
            }
        }

        private void HandleSettingsButtonClicked()
        {
            if (_settingsPanel == null)
            {
                Debug.LogWarning($"[{nameof(HUDController)}] _settingsPanel이 연결되지 않아 설정 창을 열 수 없습니다.", this);
                return;
            }

            if (_encyclopediaPanel != null && _encyclopediaPanel.gameObject.activeInHierarchy)
            {
                _encyclopediaPanel.Close();
            }

            if (_skinShopPanel != null && _skinShopPanel.IsOpen)
            {
                _skinShopPanel.Close();
            }

            _settingsPanel.Open();
        }

        private void HandleSettingsClosed()
        {
            if (_gameManager != null)
            {
                _gameManager.SetGameplayInputLocked(false);
            }
        }

        private void HandleSkinShopButtonClicked()
        {
            if (_skinShopPanel == null)
            {
                Debug.LogWarning($"[{nameof(HUDController)}] _skinShopPanel이 연결되지 않아 운석 격납고를 열 수 없습니다.", this);
                return;
            }

            if (_settingsPanel != null && _settingsPanel.IsOpen)
            {
                _settingsPanel.Close();
            }

            if (_encyclopediaPanel != null && _encyclopediaPanel.IsOpen)
            {
                _encyclopediaPanel.Close();
            }

            _skinShopPanel.Open();
        }

        private void HandleSkinShopClosed()
        {
            if (_gameManager != null)
            {
                _gameManager.SetGameplayInputLocked(false);
            }
        }

        private static void SetButtonVisible(Button button, bool isVisible)
        {
            if (button != null)
            {
                button.gameObject.SetActive(isVisible);
            }
        }
    }
}
