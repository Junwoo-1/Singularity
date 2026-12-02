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

        [Header("인게임 HUD UI 요소")]
        [Tooltip("잔여 운석 수를 표시할 TextMeshPro 텍스트 (예: 운석: 5 / 5)")]
        [SerializeField] private TMP_Text _ammoText = null;

        [Tooltip("별 진화 목표 달성률(0~1)을 표시할 UI Slider")]
        [SerializeField] private Slider _massSlider = null;

        [Tooltip("별 현재 질량/목표 질량 점수를 표시할 TextMeshPro 텍스트 (예: 30 / 100)")]
        [SerializeField] private TMP_Text _massScoreText = null;

        [Header("도감 UI 연결")]
        [Tooltip("상단 HUD에서 천체 도감 팝업을 열 [도감] 버튼")]
        [SerializeField] private Button _encyclopediaButton = null;

        [Tooltip("열고 닫을 천체 도감 패널 UI (비워 두면 Awake에서 비활성 자식 포함 탐색)")]
        [SerializeField] private EncyclopediaPanelUI _encyclopediaPanel = null;

        [Header("결과 팝업 및 업그레이드 UI 요소")]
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

            if (_encyclopediaPanel == null)
            {
                _encyclopediaPanel = GetComponentInChildren<EncyclopediaPanelUI>(true);
                if (_encyclopediaPanel == null)
                {
                    _encyclopediaPanel = FindFirstObjectByType<EncyclopediaPanelUI>(FindObjectsInactive.Include);
                }
            }

            if (_massSlider != null)
            {
                _massSlider.minValue = 0f;
                _massSlider.maxValue = 1f;
                _massSlider.interactable = false;
            }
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
        }

        private void Start()
        {
            RefreshAllUI();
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
            if (_stageTitleText != null)
            {
                _stageTitleBuilder.Clear();
                _stageTitleBuilder.Append("STAGE ");
                _stageTitleBuilder.Append(stageData != null ? stageData.stageNumber : stageIndex + 1);

                if (stageData != null && !string.IsNullOrEmpty(stageData.starName))
                {
                    _stageTitleBuilder.Append(" · ");
                    _stageTitleBuilder.Append(stageData.starName);
                }

                _stageTitleText.SetText(_stageTitleBuilder);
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
            if (_resultPanel == null)
            {
                return;
            }

            switch (state)
            {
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

            _encyclopediaPanel.Open();
        }

        private void HandleEncyclopediaClosed()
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
