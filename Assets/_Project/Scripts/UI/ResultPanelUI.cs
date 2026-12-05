using StarForger.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.UI
{
    /// <summary>
    /// 스테이지 클리어(보상 숫자 카운팅 + 대형 초록 NEXT 버튼)와
    /// 스테이지 실패(달성률 게이지 + 인라인 업그레이드 패널 + RETRY 버튼)를 전담 연출하는 결과 화면 UI입니다.
    /// </summary>
    public class ResultPanelUI : MonoBehaviour
    {
        private static readonly string[] StarRatingStrings =
        {
            "☆ ☆ ☆",
            "★ ☆ ☆",
            "★ ★ ☆",
            "★ ★ ★"
        };

        [Header("시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("다음 스테이지 이동 및 재도전을 요청할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Header("공통 루트 및 페이드 설정")]
        [Tooltip("활성/비활성 전환할 결과 패널 루트 오브젝트 (비워 두면 현재 오브젝트 사용)")]
        [SerializeField] private GameObject _panelRoot = null;

        [Tooltip("패널 등장 시 페이드 인에 사용할 CanvasGroup (선택 사항)")]
        [SerializeField] private CanvasGroup _canvasGroup = null;

        [Tooltip("패널 페이드 인 지속 시간(실시간 초)")]
        [SerializeField, Min(0.05f)] private float _panelFadeDuration = 0.22f;

        [Header("클리어 뷰 (StageClear)")]
        [Tooltip("스테이지 클리어 전용 컨테이너 오브젝트")]
        [SerializeField] private GameObject _clearGroup = null;

        [Tooltip("상단 스테이지 번호 라벨 (예: STAGE 1)")]
        [SerializeField] private TMP_Text _clearStageLabelText = null;

        [Tooltip("대형 클리어 타이틀 텍스트 (예: EVOLVED!)")]
        [SerializeField] private TMP_Text _clearTitleText = null;

        [Tooltip("진화 완료된 별 이름을 표시할 서브 타이틀 텍스트 (선택 사항)")]
        [SerializeField] private TMP_Text _clearStarNameText = null;

        [Tooltip("패치 3: 획득한 3성 마스터리 별점(★ ★ ☆)을 표시할 텍스트 (선택 사항)")]
        [SerializeField] private TMP_Text _clearStarsText = null;

        [Tooltip("패치 3: 최고 별점 갱신 시 추가 지급된 마스터리 보너스 안내 텍스트 (선택 사항)")]
        [SerializeField] private TMP_Text _clearMasteryBonusText = null;

        [Tooltip("획득 StarDust가 0부터 목표치까지 빠르게 카운팅되는 텍스트")]
        [SerializeField] private TMP_Text _clearRewardText = null;

        [Tooltip("다음 스테이지로 이동할 대형 초록색 [NEXT] 버튼")]
        [SerializeField] private Button _nextButton = null;

        [Tooltip("[NEXT] 버튼 내부 텍스트 (마지막 스테이지 순환 표기용, 선택 사항)")]
        [SerializeField] private TMP_Text _nextButtonText = null;

        [Header("실패 뷰 (StageFail)")]
        [Tooltip("스테이지 실패 전용 컨테이너 오브젝트")]
        [SerializeField] private GameObject _failGroup = null;

        [Tooltip("진화 달성률 헤드라인 텍스트 (예: 진화 75% 달성!)")]
        [SerializeField] private TMP_Text _failProgressText = null;

        [Tooltip("별 진화 진행률을 시각적으로 표시할 Slider")]
        [SerializeField] private Slider _failProgressSlider = null;

        [Tooltip("실패 위로 보상 StarDust 표시 텍스트 (선택 사항)")]
        [SerializeField] private TMP_Text _failRewardText = null;

        [Tooltip("실패 화면 하단에 배치된 인라인 영구 업그레이드 패널 UI")]
        [SerializeField] private UpgradePanelUI _failUpgradePanel = null;

        [Tooltip("현재 스테이지를 즉시 다시 도전할 [RETRY] 버튼")]
        [SerializeField] private Button _retryButton = null;

        [Header("연출 타이밍 및 문구 설정")]
        [Tooltip("클리어 획득 StarDust 숫자 카운팅에 걸리는 시간(실시간 초, 기본 0.6초)")]
        [SerializeField, Min(0.1f)] private float _rewardCountDuration = 0.6f;

        [Tooltip("실패 화면 진행률 게이지가 0에서 달성률까지 차오르는 시간(실시간 초)")]
        [SerializeField, Min(0.1f)] private float _failGaugeDuration = 0.45f;

        [Tooltip("클리어 상단 스테이지 라벨 포맷 ({0}: 스테이지 번호)")]
        [SerializeField] private string _stageLabelFormat = "STAGE {0}";

        [Tooltip("일반 스테이지 클리어 타이틀")]
        [SerializeField] private string _clearTitleLabel = "EVOLVED!";

        [Tooltip("마지막 스테이지 클리어 타이틀")]
        [SerializeField] private string _allClearTitleLabel = "GALAXY MASTER!";

        [Tooltip("획득 StarDust 카운팅 텍스트 포맷 ({0}: 표시 재화)")]
        [SerializeField] private string _rewardCountFormat = "+{0} StarDust";

        [Tooltip("실패 달성률 텍스트 포맷 ({0}: 정수 퍼센트)")]
        [SerializeField] private string _failProgressFormat = "진화 {0}% 달성!";

        [Tooltip("일반 클리어 시 NEXT 버튼 문구")]
        [SerializeField] private string _nextLabel = "NEXT";

        [Tooltip("마지막 스테이지 클리어 시 NEXT 버튼 문구")]
        [SerializeField] private string _loopNextLabel = "STAGE 1";

        private RectTransform _clearRewardRect;
        private float _fadeElapsed;
        private bool _isFadingIn;

        private int _targetRewardAmount;
        private int _lastDisplayedReward = -1;
        private float _rewardCountElapsed;
        private bool _isCountingReward;

        private float _targetFailProgress;
        private float _failGaugeElapsed;
        private bool _isAnimatingFailGauge;

        private bool _isInitialized;
        private bool _isListenersBound;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (_isListenersBound)
            {
                if (_nextButton != null)
                {
                    _nextButton.onClick.RemoveListener(HandleNextClicked);
                }

                if (_retryButton != null)
                {
                    _retryButton.onClick.RemoveListener(HandleRetryClicked);
                }

                _isListenersBound = false;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_isFadingIn && _canvasGroup != null)
            {
                _fadeElapsed += dt;
                float alpha = Mathf.Clamp01(_fadeElapsed / _panelFadeDuration);
                _canvasGroup.alpha = alpha;

                if (alpha >= 1f)
                {
                    _isFadingIn = false;
                }
            }

            if (_isCountingReward && _clearRewardText != null)
            {
                _rewardCountElapsed += dt;
                float t = Mathf.Clamp01(_rewardCountElapsed / _rewardCountDuration);
                float inv = 1f - t;
                float easeOut = 1f - (inv * inv * inv);

                int displayValue = Mathf.RoundToInt(_targetRewardAmount * easeOut);
                if (displayValue != _lastDisplayedReward)
                {
                    _lastDisplayedReward = displayValue;
                    _clearRewardText.SetText(_rewardCountFormat, displayValue);
                }

                if (_clearRewardRect != null)
                {
                    float scale = t < 0.85f
                        ? Mathf.Lerp(1f, 1.14f, t / 0.85f)
                        : Mathf.Lerp(1.14f, 1f, (t - 0.85f) / 0.15f);
                    _clearRewardRect.localScale = new Vector3(scale, scale, 1f);
                }

                if (t >= 1f)
                {
                    _isCountingReward = false;
                    if (_lastDisplayedReward != _targetRewardAmount)
                    {
                        _lastDisplayedReward = _targetRewardAmount;
                        _clearRewardText.SetText(_rewardCountFormat, _targetRewardAmount);
                    }

                    if (_clearRewardRect != null)
                    {
                        _clearRewardRect.localScale = Vector3.one;
                    }
                }
            }

            if (_isAnimatingFailGauge && _failProgressSlider != null)
            {
                _failGaugeElapsed += dt;
                float t = Mathf.Clamp01(_failGaugeElapsed / _failGaugeDuration);
                float inv = 1f - t;
                float easeOut = 1f - (inv * inv);

                _failProgressSlider.value = _targetFailProgress * easeOut;

                if (t >= 1f)
                {
                    _isAnimatingFailGauge = false;
                    _failProgressSlider.value = _targetFailProgress;
                }
            }
        }

        /// <summary>
        /// 스테이지 클리어 도파민 연출(EVOLVED! 타이틀 + 0.6초 StarDust 카운팅 + 대형 NEXT 버튼)을 표시합니다.
        /// </summary>
        public void ShowClear(int stageNumber, string starName, int earnedStarDust, bool isLastStage)
        {
            ShowClear(stageNumber, starName, earnedStarDust, isLastStage, earnedStars: 1, masteryBonusStarDust: 0);
        }

        /// <summary>
        /// 스테이지 클리어 도파민 연출과 함께 3성 마스터리 별점(★ ★ ★) 및 최초 달성 마스터리 보너스를 표시합니다.
        /// </summary>
        public void ShowClear(
            int stageNumber,
            string starName,
            int earnedStarDust,
            bool isLastStage,
            int earnedStars,
            int masteryBonusStarDust)
        {
            EnsureInitialized();

            ActivatePanelWithFade();
            SetGroupActive(_clearGroup, true);
            SetGroupActive(_failGroup, false);

            if (_clearStageLabelText != null)
            {
                _clearStageLabelText.SetText(_stageLabelFormat, Mathf.Max(1, stageNumber));
            }

            if (_clearTitleText != null)
            {
                _clearTitleText.SetText(isLastStage ? _allClearTitleLabel : _clearTitleLabel);
            }

            if (_clearStarNameText != null)
            {
                _clearStarNameText.SetText(string.IsNullOrEmpty(starName) ? string.Empty : starName);
            }

            if (_clearStarsText != null)
            {
                int clampedStars = Mathf.Clamp(earnedStars, 0, 3);
                _clearStarsText.SetText(StarRatingStrings[clampedStars]);
                if (!_clearStarsText.gameObject.activeSelf)
                {
                    _clearStarsText.gameObject.SetActive(true);
                }
            }

            if (_clearMasteryBonusText != null)
            {
                bool showBonus = masteryBonusStarDust > 0;
                if (_clearMasteryBonusText.gameObject.activeSelf != showBonus)
                {
                    _clearMasteryBonusText.gameObject.SetActive(showBonus);
                }

                if (showBonus)
                {
                    _clearMasteryBonusText.SetText("NEW 마스터리 보너스 +{0} StarDust!", masteryBonusStarDust);
                }
            }

            if (_nextButtonText != null)
            {
                _nextButtonText.SetText(isLastStage ? _loopNextLabel : _nextLabel);
            }

            _isAnimatingFailGauge = false;
            _targetRewardAmount = Mathf.Max(0, earnedStarDust);
            _lastDisplayedReward = 0;
            _rewardCountElapsed = 0f;
            _isCountingReward = _targetRewardAmount > 0;

            if (_clearRewardText != null)
            {
                _clearRewardText.SetText(_rewardCountFormat, _isCountingReward ? 0 : _targetRewardAmount);
            }

            if (_clearRewardRect != null)
            {
                _clearRewardRect.localScale = Vector3.one;
            }
        }

        /// <summary>
        /// 스테이지 실패 연출(진화 XX% 달성 게이지 + 인라인 업그레이드 패널 + RETRY 버튼)을 표시합니다.
        /// </summary>
        public void ShowFail(float progress, int consolationStarDust)
        {
            EnsureInitialized();

            bool upgradeWasActive = _failUpgradePanel != null && _failUpgradePanel.isActiveAndEnabled;

            ActivatePanelWithFade();
            SetGroupActive(_clearGroup, false);
            SetGroupActive(_failGroup, true);

            float clampedProgress = Mathf.Clamp01(progress);
            int percent = Mathf.Clamp(Mathf.RoundToInt(clampedProgress * 100f), 0, 99);

            if (_failProgressText != null)
            {
                _failProgressText.SetText(_failProgressFormat, percent);
            }

            if (_failRewardText != null)
            {
                _failRewardText.SetText(_rewardCountFormat, Mathf.Max(0, consolationStarDust));
            }

            _isCountingReward = false;
            _targetFailProgress = clampedProgress;
            _failGaugeElapsed = 0f;
            _isAnimatingFailGauge = _failProgressSlider != null && clampedProgress > 0.001f;

            if (_failProgressSlider != null)
            {
                _failProgressSlider.value = 0f;
            }

            if (upgradeWasActive && _failUpgradePanel != null)
            {
                _failUpgradePanel.RefreshUI();
            }
        }

        /// <summary>
        /// 결과 패널을 숨기고 진행 중인 카운팅 애니메이션을 정리합니다.
        /// </summary>
        public void Hide()
        {
            _isFadingIn = false;
            _isCountingReward = false;
            _isAnimatingFailGauge = false;

            GameObject root = GetPanelRoot();
            if (root != null && root.activeSelf)
            {
                root.SetActive(false);
            }
        }

        private void EnsureInitialized()
        {
            if (!_isInitialized)
            {
                if (_gameManager == null)
                {
                    _gameManager = FindFirstObjectByType<GameManager>();
                }

                if (_canvasGroup == null)
                {
                    _canvasGroup = GetPanelRoot().GetComponent<CanvasGroup>();
                }

                if (_failUpgradePanel == null && _failGroup != null)
                {
                    _failUpgradePanel = _failGroup.GetComponentInChildren<UpgradePanelUI>(true);
                }

                if (_clearRewardText != null)
                {
                    _clearRewardRect = _clearRewardText.rectTransform;
                }

                if (_failProgressSlider != null)
                {
                    _failProgressSlider.minValue = 0f;
                    _failProgressSlider.maxValue = 1f;
                    _failProgressSlider.interactable = false;
                }

                _isInitialized = true;
            }

            if (!_isListenersBound)
            {
                if (_nextButton != null)
                {
                    _nextButton.onClick.AddListener(HandleNextClicked);
                }

                if (_retryButton != null)
                {
                    _retryButton.onClick.AddListener(HandleRetryClicked);
                }

                _isListenersBound = true;
            }
        }

        private void ActivatePanelWithFade()
        {
            GameObject root = GetPanelRoot();
            if (!root.activeSelf)
            {
                root.SetActive(true);
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _canvasGroup.interactable = true;
                _canvasGroup.blocksRaycasts = true;
                _fadeElapsed = 0f;
                _isFadingIn = true;
            }
        }

        private GameObject GetPanelRoot()
        {
            return _panelRoot != null ? _panelRoot : gameObject;
        }

        private static void SetGroupActive(GameObject group, bool isActive)
        {
            if (group != null && group.activeSelf != isActive)
            {
                group.SetActive(isActive);
            }
        }

        private void HandleNextClicked()
        {
            if (_gameManager != null)
            {
                _gameManager.LoadNextStage();
            }
        }

        private void HandleRetryClicked()
        {
            if (_gameManager != null)
            {
                _gameManager.RestartStage();
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _panelFadeDuration = Mathf.Max(0.05f, _panelFadeDuration);
            _rewardCountDuration = Mathf.Max(0.1f, _rewardCountDuration);
            _failGaugeDuration = Mathf.Max(0.1f, _failGaugeDuration);
        }
#endif
    }
}
