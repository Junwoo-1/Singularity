using System.Text;
using StarForger.Celestial;
using StarForger.Core;
using StarForger.Data;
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

        [Header("상단 스테이지 및 재화 정보 UI")]
        [Tooltip("현재 스테이지 번호와 실제 별 이름을 표시할 TextMeshPro 텍스트 (예: STAGE 1 · 프록시마 센타우리)")]
        [SerializeField] private TMP_Text _stageTitleText = null;

        [Tooltip("현재 별의 천체 유형 이름을 표시할 TextMeshPro 텍스트 (예: 적색왜성)")]
        [SerializeField] private TMP_Text _starTierText = null;

        [Tooltip("화면 상단에 총 보유 StarDust를 상시 표시할 TextMeshPro 텍스트")]
        [SerializeField] private TMP_Text _starDustText = null;

        [Tooltip("Helix Jump 스타일 상단 진행 바 좌측의 현재 스테이지 번호 배지 텍스트")]
        [SerializeField] private TMP_Text _currentStageBadgeText = null;

        [Tooltip("Helix Jump 스타일 상단 진행 바 우측의 다음 스테이지 번호 배지 텍스트")]
        [SerializeField] private TMP_Text _nextStageBadgeText = null;

        [Header("인게임 HUD UI 요소")]
        [Tooltip("잔여 운석 수를 표시할 TextMeshPro 텍스트 (예: 운석: 5 / 5)")]
        [SerializeField] private TMP_Text _ammoText = null;

        [Tooltip("아이콘 기반 하단 잔여 운석 바 UI (연결 시 텍스트 대신 아이콘 바로 운석 수 표시)")]
        [SerializeField] private AmmoIconBarUI _ammoIconBar = null;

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

        [Header("도감 및 설정 모달 UI 연결")]
        [Tooltip("상단 HUD에서 천체 도감 팝업을 열 [도감] 버튼")]
        [SerializeField] private Button _encyclopediaButton = null;

        [Tooltip("열고 닫을 천체 도감 패널 UI (비워 두면 Awake에서 비활성 자식 포함 탐색)")]
        [SerializeField] private EncyclopediaPanelUI _encyclopediaPanel = null;

        [Tooltip("상단 HUD에서 설정 모달을 열 [설정(톱니바퀴)] 버튼")]
        [SerializeField] private Button _settingsButton = null;

        [Tooltip("열고 닫을 설정 모달 UI (비워 두면 Awake에서 비활성 자식 포함 탐색)")]
        [SerializeField] private SettingsPanelUI _settingsPanel = null;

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

        private Vector2 _lobbySlideBasePosition;
        private Vector2 _dragGuideBasePosition;
        private float _lobbyTransitionElapsed;
        private float _lobbyStartAlpha;
        private float _lobbyTargetAlpha;
        private bool _isLobbyTransitioning;
        private bool _hasCachedLobbyPositions;
        private GameState _lastVisualState = GameState.Lobby;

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

            if (_upgradePanel == null)
            {
                _upgradePanel = GetComponentInChildren<UpgradePanelUI>(true);
            }

            if (_ammoIconBar == null)
            {
                _ammoIconBar = GetComponentInChildren<AmmoIconBarUI>(true);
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
        }

        private void OnDisable()
        {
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

            if (_lastVisualState == GameState.Lobby
                && _dragGuideTransform != null
                && _dragGuideTransform.gameObject.activeInHierarchy)
            {
                float bobOffset = Mathf.Sin(Time.unscaledTime * _dragGuideBobSpeed) * _dragGuideBobAmplitude;
                _dragGuideTransform.anchoredPosition = new Vector2(
                    _dragGuideBasePosition.x,
                    _dragGuideBasePosition.y + bobOffset);
            }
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
        }

        private void HandleStageLoaded(StarStageData stageData, int stageIndex)
        {
            int currentStageNumber = stageData != null ? stageData.stageNumber : stageIndex + 1;
            bool isLastStage = _gameManager != null && _gameManager.IsLastStage;

            if (_currentStageBadgeText != null)
            {
                _currentStageBadgeText.SetText("{0}", currentStageNumber);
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
                    // Helix Jump 상단 바 사용 시 번호 배지와 중복되지 않도록 별 이름만 간결하게 표시
                    _stageTitleText.SetText(stageData.starName);
                }
                else
                {
                    _stageTitleBuilder.Clear();
                    _stageTitleBuilder.Append("STAGE ");
                    _stageTitleBuilder.Append(currentStageNumber);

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
                _starTierText.SetText(tierName);
            }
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
                    bool isLast = _gameManager != null && _gameManager.IsLastStage;
                    _dopamineResultPanel.ShowClear(stageNumber, starName, earned, isLast);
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

            _settingsPanel.Open();
        }

        private void HandleSettingsClosed()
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
