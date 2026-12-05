using StarForger.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StarForger.Core
{
    /// <summary>
    /// 앱 백그라운드 전환·종료 시 안전한 자동 저장(Android/iOS 공통)과
    /// New Input System 기반 안드로이드 뒤로가기(Back/Escape) 우선순위 스택 및 종료 모달을 전담하는 라이프사이클 매니저입니다.
    /// iOS 빌드에서는 심사 규정에 따라 종료 확인 모달과 Application.Quit() 호출을 완전히 제외합니다.
    /// </summary>
    public class AppLifecycleManager : MonoBehaviour
    {
        private const string ExitInputLockKey = "ExitConfirm";

        [Header("시스템 및 모달 UI 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("현재 게임 상태 조회 및 모달 입력 잠금을 제어할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Tooltip("앱 일시정지·종료 시 즉시 로컬 세이브를 수행할 UpgradeManager")]
        [SerializeField] private UpgradeManager _upgradeManager = null;

        [Tooltip("뒤로가기 스택에서 닫을 천체 도감 모달 UI")]
        [SerializeField] private EncyclopediaPanelUI _encyclopediaPanel = null;

        [Tooltip("뒤로가기 스택에서 닫을 설정 모달 UI")]
        [SerializeField] private SettingsPanelUI _settingsPanel = null;

        [Tooltip("뒤로가기 스택에서 닫을 운석 스킨 격납고 모달 UI")]
        [SerializeField] private SkinShopPanelUI _skinShopPanel = null;

        [Tooltip("열린 팝업이 없을 때 안드로이드에서 표시할 종료 확인 모달 UI")]
        [SerializeField] private ExitConfirmPanelUI _exitConfirmPanel = null;

        [Tooltip("초기 로딩 오버레이 표시 중 뒤로가기 입력을 차단할 SplashLoadingUI")]
        [SerializeField] private SplashLoadingUI _splashLoadingUI = null;

        private bool _isExitModalSubscribed;

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();
            SubscribeExitPanel();
        }

        private void OnDisable()
        {
            UnsubscribeExitPanel();
            UnlockGameplayInput();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                SaveProgressSafely();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                SaveProgressSafely();
            }
        }

        private void OnApplicationQuit()
        {
            SaveProgressSafely();
        }

#if UNITY_ANDROID || UNITY_EDITOR
        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
            {
                return;
            }

            HandleBackPressed();
        }

        private void HandleBackPressed()
        {
            // 0순위: 초기 부트/스플래시 로딩 중에는 뒤로가기 무시
            if (_splashLoadingUI != null && _splashLoadingUI.IsShowing)
            {
                return;
            }

            // 1순위: 종료 확인 팝업이 열려 있으면 닫고 입력 복구
            if (_exitConfirmPanel != null && _exitConfirmPanel.IsOpen)
            {
                _exitConfirmPanel.Close();
                UnlockGameplayInput();
                return;
            }

            // 2순위: 설정 모달이 열려 있으면 닫기
            if (_settingsPanel != null && _settingsPanel.IsOpen)
            {
                _settingsPanel.Close();
                return;
            }

            // 2.5순위: 운석 스킨 격납고 모달이 열려 있으면 닫기
            if (_skinShopPanel != null && _skinShopPanel.IsOpen)
            {
                _skinShopPanel.Close();
                return;
            }

            // 3순위: 천체 도감이 열려 있으면 (드롭다운이 펼쳐져 있으면 드롭다운만 먼저 닫고, 아니면 도감 닫기)
            if (_encyclopediaPanel != null && _encyclopediaPanel.IsOpen)
            {
                if (_encyclopediaPanel.IsChapterDropdownOpen)
                {
                    _encyclopediaPanel.CloseChapterDropdown();
                    return;
                }

                _encyclopediaPanel.Close();
                return;
            }

            // 4순위: 열린 팝업이 없고 Lobby 또는 Playing 상태면 종료 확인 모달 표시
            if (_gameManager != null
                && (_gameManager.CurrentState == GameState.Lobby || _gameManager.CurrentState == GameState.Playing))
            {
                if (_exitConfirmPanel != null)
                {
                    _gameManager.SetGameplayInputLocked(ExitInputLockKey, true);
                    _exitConfirmPanel.Open();
                }
            }
        }
#endif

        private void HandleExitCancelled()
        {
            UnlockGameplayInput();
        }

        private void HandleExitConfirmed()
        {
            SaveProgressSafely();

#if UNITY_EDITOR
            StarForgerLogger.Log("[AppLifecycleManager] 사용자 종료 확인: 데이터 저장 후 에디터 Play 모드를 종료합니다.");
            UnityEditor.EditorApplication.isPlaying = false;
#elif !UNITY_IOS
            Application.Quit();
#endif
        }

        private void SaveProgressSafely()
        {
            if (_upgradeManager != null)
            {
                _upgradeManager.SaveImmediate();
            }
        }

        private void UnlockGameplayInput()
        {
            if (_gameManager != null)
            {
                _gameManager.SetGameplayInputLocked(ExitInputLockKey, false);
            }
        }

        private void SubscribeExitPanel()
        {
            if (_isExitModalSubscribed || _exitConfirmPanel == null)
            {
                return;
            }

            _exitConfirmPanel.OnCancelClicked += HandleExitCancelled;
            _exitConfirmPanel.OnExitConfirmed += HandleExitConfirmed;
            _isExitModalSubscribed = true;
        }

        private void UnsubscribeExitPanel()
        {
            if (!_isExitModalSubscribed || _exitConfirmPanel == null)
            {
                return;
            }

            _exitConfirmPanel.OnCancelClicked -= HandleExitCancelled;
            _exitConfirmPanel.OnExitConfirmed -= HandleExitConfirmed;
            _isExitModalSubscribed = false;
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

            if (_encyclopediaPanel == null)
            {
                _encyclopediaPanel = FindFirstObjectByType<EncyclopediaPanelUI>(FindObjectsInactive.Include);
            }

            if (_settingsPanel == null)
            {
                _settingsPanel = FindFirstObjectByType<SettingsPanelUI>(FindObjectsInactive.Include);
            }

            if (_skinShopPanel == null)
            {
                _skinShopPanel = FindFirstObjectByType<SkinShopPanelUI>(FindObjectsInactive.Include);
            }

            if (_exitConfirmPanel == null)
            {
                _exitConfirmPanel = FindFirstObjectByType<ExitConfirmPanelUI>(FindObjectsInactive.Include);
            }

            if (_splashLoadingUI == null)
            {
                _splashLoadingUI = FindFirstObjectByType<SplashLoadingUI>(FindObjectsInactive.Include);
            }
        }
    }
}
