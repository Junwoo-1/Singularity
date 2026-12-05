using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.UI
{
    /// <summary>
    /// 안드로이드 뒤로가기(Back) 입력 시 표시되는 게임 종료 확인 모달 UI입니다.
    /// iOS 심사 규정에 따라 iOS 빌드에서는 완전히 비활성화·숨김 처리됩니다.
    /// </summary>
    public class ExitConfirmPanelUI : MonoBehaviour
    {
        [Header("UI 컴포넌트 참조")]
        [Tooltip("활성/비활성 전환할 종료 확인 모달 루트 오브젝트 (비워 두면 현재 오브젝트 사용)")]
        [SerializeField] private GameObject _panelRoot = null;

#if UNITY_IOS
#pragma warning disable 0414, 0067
#endif
        [Tooltip("종료 안내 문구를 표시할 텍스트 (예: 게임을 종료하시겠습니까?)")]
        [SerializeField] private TMP_Text _messageText = null;

        [Tooltip("종료를 취소하고 게임으로 돌아갈 [취소] 버튼")]
        [SerializeField] private Button _cancelButton = null;

        [Tooltip("데이터 저장 후 앱을 종료할 [종료] 버튼")]
        [SerializeField] private Button _exitButton = null;

        [Header("표시 문구 설정")]
        [Tooltip("종료 확인 모달 안내 문구")]
        [SerializeField] private string _confirmMessage = "게임을 종료하시겠습니까?";

        private bool _isOpen;
        private bool _isListenersBound;

        /// <summary>현재 종료 확인 팝업이 열려 있는지 여부</summary>
        public bool IsOpen => _isOpen && GetPanelRoot().activeSelf;

        /// <summary>[취소] 버튼 클릭 시 호출됩니다.</summary>
        public event Action OnCancelClicked;

        /// <summary>[종료] 버튼 클릭 시 호출됩니다.</summary>
        public event Action OnExitConfirmed;
#if UNITY_IOS
#pragma warning restore 0414, 0067
#endif

        private void Awake()
        {
#if UNITY_IOS
            // iOS 심사 규정 준수: 앱 내 종료 UI 비활성화 및 숨김
            _isOpen = false;
            GameObject iosRoot = GetPanelRoot();
            if (iosRoot.activeSelf)
            {
                iosRoot.SetActive(false);
            }

            if (_exitButton != null)
            {
                _exitButton.gameObject.SetActive(false);
            }
            return;
#else
            EnsureListenersBound();
            if (_messageText != null)
            {
                _messageText.SetText(_confirmMessage);
            }
#endif
        }

        private void OnDestroy()
        {
            if (_isListenersBound)
            {
                if (_cancelButton != null)
                {
                    _cancelButton.onClick.RemoveListener(HandleCancelClicked);
                }

                if (_exitButton != null)
                {
                    _exitButton.onClick.RemoveListener(HandleExitClicked);
                }

                _isListenersBound = false;
            }
        }

        /// <summary>
        /// 종료 확인 모달을 엽니다. (iOS에서는 무시됨)
        /// </summary>
        public void Open()
        {
#if UNITY_IOS
            return;
#else
            EnsureListenersBound();

            if (_messageText != null)
            {
                _messageText.SetText(_confirmMessage);
            }

            GameObject root = GetPanelRoot();
            if (!root.activeSelf)
            {
                root.SetActive(true);
            }

            _isOpen = true;
#endif
        }

        /// <summary>
        /// 종료 확인 모달을 닫습니다.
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
        }

        private void EnsureListenersBound()
        {
            if (_isListenersBound)
            {
                return;
            }

            if (_cancelButton != null)
            {
                _cancelButton.onClick.AddListener(HandleCancelClicked);
            }

            if (_exitButton != null)
            {
                _exitButton.onClick.AddListener(HandleExitClicked);
            }

            _isListenersBound = true;
        }

        private void HandleCancelClicked()
        {
            Close();
            OnCancelClicked?.Invoke();
        }

        private void HandleExitClicked()
        {
#if UNITY_IOS
            Close();
            return;
#else
            OnExitConfirmed?.Invoke();
#endif
        }

        private GameObject GetPanelRoot()
        {
            return _panelRoot != null ? _panelRoot : gameObject;
        }
    }
}
