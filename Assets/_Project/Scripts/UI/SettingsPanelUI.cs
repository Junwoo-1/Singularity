using System;
using StarForger.Audio;
using StarForger.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.UI
{
    /// <summary>
    /// 사운드 ON/OFF, 모바일 진동(Haptic) ON/OFF, 2회 클릭 확인 세이브 데이터 초기화, 닫기 버튼을 제공하는
    /// 하이퍼캐주얼 설정 모달 팝업 컨트롤러입니다.
    /// </summary>
    public class SettingsPanelUI : MonoBehaviour
    {
        private const string InputLockKey = "Settings";

        [Header("시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("모달 오픈 시 입력 잠금 및 데이터 초기화 후 Stage 1 복귀를 처리할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Tooltip("데이터 초기화 실행 시 세이브 파일 삭제를 수행할 UpgradeManager")]
        [SerializeField] private UpgradeManager _upgradeManager = null;

        [Tooltip("사운드 음소거 토글을 연동할 AudioManager")]
        [SerializeField] private AudioManager _audioManager = null;

        [Tooltip("진동(Haptic) 토글을 연동할 FeedbackManager")]
        [SerializeField] private FeedbackManager _feedbackManager = null;

        [Header("UI 컴포넌트 참조")]
        [Tooltip("활성/비활성 전환할 설정 모달 루트 오브젝트 (비워 두면 현재 오브젝트 사용)")]
        [SerializeField] private GameObject _panelRoot = null;

        [Tooltip("사운드 ON/OFF 토글 버튼")]
        [SerializeField] private Button _soundToggleButton = null;

        [Tooltip("사운드 현재 상태를 표시할 텍스트")]
        [SerializeField] private TMP_Text _soundStateText = null;

        [Tooltip("사운드 버튼 배경 Image (ON/OFF 색상 전환용)")]
        [SerializeField] private Image _soundToggleBackground = null;

        [Tooltip("모바일 진동(Haptic) ON/OFF 토글 버튼")]
        [SerializeField] private Button _hapticToggleButton = null;

        [Tooltip("진동 현재 상태를 표시할 텍스트")]
        [SerializeField] private TMP_Text _hapticStateText = null;

        [Tooltip("진동 버튼 배경 Image (ON/OFF 색상 전환용)")]
        [SerializeField] private Image _hapticToggleBackground = null;

        [Tooltip("2회 클릭 확인 안전장치가 적용된 세이브 데이터 초기화 버튼")]
        [SerializeField] private Button _resetDataButton = null;

        [Tooltip("데이터 초기화 버튼 상태 문구 텍스트")]
        [SerializeField] private TMP_Text _resetButtonText = null;

        [Tooltip("데이터 초기화 버튼 배경 Image (1차 클릭 시 경고색 강조용)")]
        [SerializeField] private Image _resetButtonBackground = null;

        [Tooltip("설정 창을 닫을 [X] 닫기 버튼")]
        [SerializeField] private Button _closeButton = null;

        [Header("스타일 및 문구 설정")]
        [Tooltip("토글 ON 상태 버튼 배경 색상")]
        [SerializeField] private Color _toggleOnColor = new Color(0.16f, 0.72f, 0.42f, 1f);

        [Tooltip("토글 OFF 상태 버튼 배경 색상")]
        [SerializeField] private Color _toggleOffColor = new Color(0.26f, 0.29f, 0.38f, 1f);

        [Tooltip("초기화 대기 상태 버튼 배경 색상")]
        [SerializeField] private Color _resetIdleColor = new Color(0.38f, 0.20f, 0.24f, 1f);

        [Tooltip("초기화 1차 클릭(확인 대기) 시 경고 배경 색상")]
        [SerializeField] private Color _resetConfirmColor = new Color(0.86f, 0.22f, 0.22f, 1f);

        [Tooltip("초기화 1차 클릭 후 확인 대기 상태가 자동 해제되는 시간(실시간 초)")]
        [SerializeField, Min(1f)] private float _resetConfirmTimeout = 3f;

        [Tooltip("사운드 ON 문구")]
        [SerializeField] private string _soundOnLabel = "사운드: ON";

        [Tooltip("사운드 OFF 문구")]
        [SerializeField] private string _soundOffLabel = "사운드: OFF";

        [Tooltip("진동 ON 문구")]
        [SerializeField] private string _hapticOnLabel = "진동: ON";

        [Tooltip("진동 OFF 문구")]
        [SerializeField] private string _hapticOffLabel = "진동: OFF";

        [Tooltip("초기화 기본 버튼 문구")]
        [SerializeField] private string _resetIdleLabel = "데이터 초기화";

        [Tooltip("초기화 1차 클릭 후 재확인 경고 문구")]
        [SerializeField] private string _resetConfirmLabel = "한 번 더 누르면 초기화!";

        private float _resetConfirmRemainingTime;
        private bool _isResetArmed;
        private bool _isOpen;
        private bool _isListenersBound;

        /// <summary>설정 창이 닫혔을 때 호출됩니다.</summary>
        public event Action OnClosed;

        /// <summary>현재 설정 창이 열려 있는지 여부</summary>
        public bool IsOpen => _isOpen && GetPanelRoot().activeSelf;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            SubscribeManagerEvents();
            RefreshToggleVisuals();
        }

        private void OnDisable()
        {
            _isOpen = false;
            DisarmResetConfirmation();
            UnsubscribeManagerEvents();
            if (_gameManager != null)
            {
                _gameManager.SetGameplayInputLocked(InputLockKey, false);
            }
        }

        private void OnDestroy()
        {
            if (_isListenersBound)
            {
                if (_soundToggleButton != null)
                {
                    _soundToggleButton.onClick.RemoveListener(HandleSoundToggleClicked);
                }

                if (_hapticToggleButton != null)
                {
                    _hapticToggleButton.onClick.RemoveListener(HandleHapticToggleClicked);
                }

                if (_resetDataButton != null)
                {
                    _resetDataButton.onClick.RemoveListener(HandleResetDataClicked);
                }

                if (_closeButton != null)
                {
                    _closeButton.onClick.RemoveListener(Close);
                }

                _isListenersBound = false;
            }
        }

        private void Update()
        {
            if (!_isResetArmed)
            {
                return;
            }

            _resetConfirmRemainingTime -= Time.unscaledDeltaTime;
            if (_resetConfirmRemainingTime <= 0f)
            {
                DisarmResetConfirmation();
            }
        }

        /// <summary>
        /// 설정 모달을 열고 배경 게임플레이 입력을 잠급니다.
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
            DisarmResetConfirmation();
            RefreshToggleVisuals();

            if (_gameManager != null)
            {
                _gameManager.SetGameplayInputLocked(InputLockKey, true);
            }
        }

        /// <summary>
        /// 설정 모달을 닫고 배경 게임플레이 입력 잠금을 해제합니다.
        /// </summary>
        public void Close()
        {
            GameObject root = GetPanelRoot();
            if (!_isOpen && !root.activeSelf)
            {
                return;
            }

            _isOpen = false;
            DisarmResetConfirmation();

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

        private void EnsureInitialized()
        {
            if (_gameManager == null)
            {
                _gameManager = FindFirstObjectByType<GameManager>();
            }

            if (_upgradeManager == null)
            {
                _upgradeManager = FindFirstObjectByType<UpgradeManager>();
            }

            if (_audioManager == null)
            {
                _audioManager = AudioManager.Instance != null
                    ? AudioManager.Instance
                    : FindFirstObjectByType<AudioManager>();
            }

            if (_feedbackManager == null)
            {
                _feedbackManager = FeedbackManager.Instance != null
                    ? FeedbackManager.Instance
                    : FindFirstObjectByType<FeedbackManager>();
            }

            if (!_isListenersBound)
            {
                if (_soundToggleButton != null)
                {
                    _soundToggleButton.onClick.AddListener(HandleSoundToggleClicked);
                }

                if (_hapticToggleButton != null)
                {
                    _hapticToggleButton.onClick.AddListener(HandleHapticToggleClicked);
                }

                if (_resetDataButton != null)
                {
                    _resetDataButton.onClick.AddListener(HandleResetDataClicked);
                }

                if (_closeButton != null)
                {
                    _closeButton.onClick.AddListener(Close);
                }

                _isListenersBound = true;
            }
        }

        private void SubscribeManagerEvents()
        {
            if (_audioManager != null)
            {
                _audioManager.OnMuteChanged += HandleAudioMuteChanged;
            }

            if (_feedbackManager != null)
            {
                _feedbackManager.OnHapticChanged += HandleHapticStateChanged;
            }
        }

        private void UnsubscribeManagerEvents()
        {
            if (_audioManager != null)
            {
                _audioManager.OnMuteChanged -= HandleAudioMuteChanged;
            }

            if (_feedbackManager != null)
            {
                _feedbackManager.OnHapticChanged -= HandleHapticStateChanged;
            }
        }

        private void RefreshToggleVisuals()
        {
            bool soundOn = _audioManager == null || !_audioManager.IsMuted;
            ApplyToggleVisual(_soundStateText, _soundToggleBackground, soundOn, _soundOnLabel, _soundOffLabel);

            bool hapticOn = _feedbackManager == null || _feedbackManager.IsHapticEnabled;
            ApplyToggleVisual(_hapticStateText, _hapticToggleBackground, hapticOn, _hapticOnLabel, _hapticOffLabel);

            RefreshResetButtonVisual();
        }

        private void ApplyToggleVisual(
            TMP_Text labelText,
            Image background,
            bool isOn,
            string onLabel,
            string offLabel)
        {
            if (labelText != null)
            {
                labelText.SetText(isOn ? onLabel : offLabel);
            }

            if (background != null)
            {
                background.color = isOn ? _toggleOnColor : _toggleOffColor;
            }
        }

        private void RefreshResetButtonVisual()
        {
            if (_resetButtonText != null)
            {
                _resetButtonText.SetText(_isResetArmed ? _resetConfirmLabel : _resetIdleLabel);
            }

            if (_resetButtonBackground != null)
            {
                _resetButtonBackground.color = _isResetArmed ? _resetConfirmColor : _resetIdleColor;
            }
        }

        private void DisarmResetConfirmation()
        {
            _isResetArmed = false;
            _resetConfirmRemainingTime = 0f;
            RefreshResetButtonVisual();
        }

        private GameObject GetPanelRoot()
        {
            return _panelRoot != null ? _panelRoot : gameObject;
        }

        private void HandleSoundToggleClicked()
        {
            EnsureInitialized();
            if (_audioManager != null)
            {
                _audioManager.ToggleMute();
            }

            RefreshToggleVisuals();
        }

        private void HandleHapticToggleClicked()
        {
            EnsureInitialized();
            if (_feedbackManager != null)
            {
                _feedbackManager.ToggleHaptic();
            }

            RefreshToggleVisuals();
        }

        private void HandleResetDataClicked()
        {
            if (!_isResetArmed)
            {
                _isResetArmed = true;
                _resetConfirmRemainingTime = _resetConfirmTimeout;
                RefreshResetButtonVisual();
                return;
            }

            DisarmResetConfirmation();
            EnsureInitialized();

            if (_upgradeManager != null)
            {
                _upgradeManager.ResetSaveData();
            }

            Close();

            if (_gameManager != null)
            {
                _gameManager.StartStage(0, enterLobby: true);
            }
        }

        private void HandleAudioMuteChanged(bool _)
        {
            RefreshToggleVisuals();
        }

        private void HandleHapticStateChanged(bool _)
        {
            RefreshToggleVisuals();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _resetConfirmTimeout = Mathf.Max(1f, _resetConfirmTimeout);
        }
#endif
    }
}
