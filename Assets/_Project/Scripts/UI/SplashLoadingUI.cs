using StarForger.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.UI
{
    /// <summary>
    /// MainGame 씬 최상위 레이어에서 앱 시작 시 깊은 우주(#0A0E1A) 부트/로딩 오버레이를 연출하고,
    /// 세이브 데이터 로드 및 초기 스테이지 준비가 완료되면 0.35초간 부드럽게 페이드 아웃하며 로비를 드러내는 컴포넌트입니다.
    /// </summary>
    public class SplashLoadingUI : MonoBehaviour
    {
        private const string InputLockKey = "SplashLoading";

        private enum BootPhase : byte
        {
            Idle,
            Loading,
            FadingOut,
            Completed
        }

        [Header("시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("로딩 중 입력 잠금 및 초기 스테이지 준비 여부를 확인할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Tooltip("세이브 데이터 사전 로드를 보장할 UpgradeManager")]
        [SerializeField] private UpgradeManager _upgradeManager = null;

        [Header("UI 컴포넌트 참조")]
        [Tooltip("활성/비활성 전환할 스플래시 루트 오브젝트 (비워 두면 현재 오브젝트 사용)")]
        [SerializeField] private GameObject _panelRoot = null;

        [Tooltip("페이드 아웃에 사용할 CanvasGroup")]
        [SerializeField] private CanvasGroup _canvasGroup = null;

        [Tooltip("로딩 중 천천히 공전·회전할 중앙 별 엠블럼 RectTransform")]
        [SerializeField] private RectTransform _emblemTransform = null;

        [Tooltip("하단 로딩 진행률 슬라이더 (0 ~ 1)")]
        [SerializeField] private Slider _progressSlider = null;

        [Tooltip("로딩 단계 안내 문구 텍스트")]
        [SerializeField] private TMP_Text _statusText = null;

        [Header("타이밍 및 연출 설정")]
        [Tooltip("최소 로딩 게이지 표시 시간 (실시간 초, 권장 0.9 ~ 1.1초)")]
        [SerializeField, Min(0.3f)] private float _minLoadDuration = 1.0f;

        [Tooltip("100% 도달 후 로비로 페이드 아웃되는 시간 (실시간 초, 권장 0.35초)")]
        [SerializeField, Min(0.05f)] private float _fadeOutDuration = 0.35f;

        [Tooltip("중앙 별 엠블럼 회전 속도 (도/초)")]
        [SerializeField] private float _emblemRotateSpeed = 36f;

#pragma warning disable 0414
        [Tooltip("체크 시 Unity 에디터에서 반복 테스트할 때 스플래시 로딩을 즉시 건너뜁니다.")]
        [SerializeField] private bool _skipInEditor = false;
#pragma warning restore 0414

        [Header("로딩 단계별 상태 문구")]
        [Tooltip("초기화 1단계(0% ~ 40%) 문구")]
        [SerializeField] private string _phase1StatusMessage = "성간 데이터 불러오는 중...";

        [Tooltip("초기화 2단계(40% ~ 90%) 문구")]
        [SerializeField] private string _phase2StatusMessage = "중력장 초기화 중...";

        [Tooltip("초기화 완료(90% ~ 100%) 문구")]
        [SerializeField] private string _phase3StatusMessage = "준비 완료";

        private BootPhase _phase = BootPhase.Idle;
        private float _phaseElapsed;
        private int _lastStatusStage = -1;
        private bool _hasLockedInput;

        /// <summary>스플래시 로딩 오버레이가 현재 화면을 덮고 있는지 여부</summary>
        public bool IsShowing => _phase == BootPhase.Loading || _phase == BootPhase.FadingOut;

        private void Awake()
        {
            ResolveReferences();

#if UNITY_EDITOR
            if (_skipInEditor)
            {
                CompleteImmediately();
                return;
            }
#endif

            BeginBootSequence();
        }

        private void OnDisable()
        {
            ReleaseInputLockIfHeld();
        }

        private void Update()
        {
            if (_phase != BootPhase.Loading && _phase != BootPhase.FadingOut)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (dt > 0.1f)
            {
                // 첫 프레임 씬 로드 스파이크로 게이지가 순간 점프하지 않도록 보정
                dt = 0.016f;
            }

            if (_emblemTransform != null)
            {
                _emblemTransform.Rotate(0f, 0f, -_emblemRotateSpeed * dt);
            }

            if (_phase == BootPhase.Loading)
            {
                _phaseElapsed += dt;
                float normalized = Mathf.Clamp01(_phaseElapsed / Mathf.Max(0.3f, _minLoadDuration));

                // 부드러운 가속-감속 커브로 게이지 채움
                float easedProgress = normalized * normalized * (3f - (2f * normalized));

                // 실제 초기 세이브/스테이지 준비가 끝날 때까지 95%에서 안전 대기 (최대 2.5초 폴백)
                bool isCoreReady = IsCoreInitialized() || _phaseElapsed >= (_minLoadDuration + 1.5f);
                if (!isCoreReady && easedProgress > 0.95f)
                {
                    easedProgress = 0.95f;
                }

                if (_progressSlider != null)
                {
                    _progressSlider.value = easedProgress;
                }

                UpdateStatusLabelForProgress(easedProgress);

                if (normalized >= 1f && isCoreReady)
                {
                    if (_progressSlider != null)
                    {
                        _progressSlider.value = 1f;
                    }

                    UpdateStatusLabelForProgress(1f);
                    _phase = BootPhase.FadingOut;
                    _phaseElapsed = 0f;
                }

                return;
            }

            if (_phase == BootPhase.FadingOut)
            {
                _phaseElapsed += dt;
                float fadeT = Mathf.Clamp01(_phaseElapsed / Mathf.Max(0.05f, _fadeOutDuration));
                float alpha = 1f - (fadeT * fadeT);

                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = alpha;
                }

                if (fadeT >= 1f)
                {
                    FinishBootSequence();
                }
            }
        }

        private void BeginBootSequence()
        {
            GameObject root = GetPanelRoot();
            if (!root.activeSelf)
            {
                root.SetActive(true);
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 1f;
                _canvasGroup.interactable = true;
                _canvasGroup.blocksRaycasts = true;
            }

            if (_progressSlider != null)
            {
                _progressSlider.value = 0f;
            }

            // 세이브 데이터 사전 워밍업
            if (_upgradeManager != null)
            {
                _ = _upgradeManager.StarDust;
            }

            if (_gameManager != null)
            {
                _gameManager.SetGameplayInputLocked(InputLockKey, true);
                _hasLockedInput = true;
            }

            _phase = BootPhase.Loading;
            _phaseElapsed = 0f;
            _lastStatusStage = -1;
            UpdateStatusLabelForProgress(0f);
        }

        private bool IsCoreInitialized()
        {
            if (_gameManager == null)
            {
                return true;
            }

            return _gameManager.CurrentAmmo > 0 || _gameManager.CurrentStageData != null;
        }

        private void UpdateStatusLabelForProgress(float progress)
        {
            if (_statusText == null)
            {
                return;
            }

            int stage = progress < 0.40f ? 0 : (progress < 0.90f ? 1 : 2);
            if (stage == _lastStatusStage)
            {
                return;
            }

            _lastStatusStage = stage;
            switch (stage)
            {
                case 0:
                    _statusText.SetText(_phase1StatusMessage);
                    break;
                case 1:
                    _statusText.SetText(_phase2StatusMessage);
                    break;
                default:
                    _statusText.SetText(_phase3StatusMessage);
                    break;
            }
        }

        private void FinishBootSequence()
        {
            _phase = BootPhase.Completed;

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
            }

            GameObject root = GetPanelRoot();
            if (root.activeSelf)
            {
                root.SetActive(false);
            }

            ReleaseInputLockIfHeld();
        }

        private void CompleteImmediately()
        {
            _phase = BootPhase.Completed;
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
            }

            GameObject root = GetPanelRoot();
            if (root.activeSelf)
            {
                root.SetActive(false);
            }
        }

        private void ReleaseInputLockIfHeld()
        {
            if (!_hasLockedInput)
            {
                return;
            }

            _hasLockedInput = false;
            if (_gameManager != null)
            {
                _gameManager.SetGameplayInputLocked(InputLockKey, false);
            }
        }

        private void ResolveReferences()
        {
            if (_gameManager == null)
            {
                _gameManager = FindFirstObjectByType<GameManager>();
            }

            if (_upgradeManager == null)
            {
                _upgradeManager = FindFirstObjectByType<UpgradeManager>();
            }

            if (_canvasGroup == null)
            {
                _canvasGroup = GetPanelRoot().GetComponent<CanvasGroup>();
            }
        }

        private GameObject GetPanelRoot()
        {
            return _panelRoot != null ? _panelRoot : gameObject;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _minLoadDuration = Mathf.Max(0.3f, _minLoadDuration);
            _fadeOutDuration = Mathf.Max(0.05f, _fadeOutDuration);
        }
#endif
    }
}
