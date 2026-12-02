using StarForger.Celestial;
using StarForger.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.UI
{
    /// <summary>
    /// GameManager와 TargetStar의 이벤트를 구독해 잔여 운석 수, 별 진화 게이지, 결과 팝업 UI를 갱신하는 HUD 컨트롤러입니다.
    /// GC 발생을 피하기 위해 Update 루프 없이 이벤트 콜백과 TMP_Text.SetText 포맷팅만 사용합니다.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        private const string AmmoTextFormat = "Ammo: {0} / {1}";
        private const string MassScoreFormat = "{0:0} / {1:0}";
        private const string ClearResultMessage = "Evolution!";
        private const string FailResultMessage = "Failed...";

        [Header("게임 시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("잔여 운석 및 승패 상태 이벤트를 구독할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Tooltip("현재 질량 및 목표 질량 이벤트를 구독할 TargetStar")]
        [SerializeField] private TargetStar _targetStar = null;

        [Header("인게임 HUD UI 요소")]
        [Tooltip("잔여 운석 수를 표시할 TextMeshPro 텍스트 (예: 운석: 5 / 5)")]
        [SerializeField] private TMP_Text _ammoText = null;

        [Tooltip("별 진화 목표 달성률(0~1)을 표시할 UI Slider")]
        [SerializeField] private Slider _massSlider = null;

        [Tooltip("별 현재 질량/목표 질량 점수를 표시할 TextMeshPro 텍스트 (예: 30 / 100)")]
        [SerializeField] private TMP_Text _massScoreText = null;

        [Header("결과 팝업 UI 요소")]
        [Tooltip("스테이지 클리어 또는 실패 시 활성화할 결과 패널 오브젝트")]
        [SerializeField] private GameObject _resultPanel = null;

        [Tooltip("결과 패널 내부의 성공/실패 안내 TextMeshPro 텍스트")]
        [SerializeField] private TMP_Text _resultText = null;

        [Tooltip("클릭 시 스테이지를 처음부터 다시 시작할 [다시 도전] 버튼")]
        [SerializeField] private Button _retryButton = null;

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
                _gameManager.OnAmmoChanged += HandleAmmoChanged;
                _gameManager.OnGameStateChanged += HandleGameStateChanged;
            }

            if (_targetStar != null)
            {
                _targetStar.OnMassChanged += HandleMassChanged;
            }

            if (_retryButton != null)
            {
                _retryButton.onClick.AddListener(HandleRetryButtonClicked);
            }
        }

        private void OnDisable()
        {
            if (_gameManager != null)
            {
                _gameManager.OnAmmoChanged -= HandleAmmoChanged;
                _gameManager.OnGameStateChanged -= HandleGameStateChanged;
            }

            if (_targetStar != null)
            {
                _targetStar.OnMassChanged -= HandleMassChanged;
            }

            if (_retryButton != null)
            {
                _retryButton.onClick.RemoveListener(HandleRetryButtonClicked);
            }
        }

        private void Start()
        {
            RefreshAllUI();
        }

        private void RefreshAllUI()
        {
            if (_gameManager != null)
            {
                HandleAmmoChanged(_gameManager.CurrentAmmo, _gameManager.MaxAmmo);
                HandleGameStateChanged(_gameManager.CurrentState);
            }

            if (_targetStar != null)
            {
                HandleMassChanged(_targetStar.CurrentMassScore, _targetStar.TargetMassScore);
            }
        }

        private void HandleAmmoChanged(int currentAmmo, int maxAmmo)
        {
            if (_ammoText != null)
            {
                _ammoText.SetText(AmmoTextFormat, currentAmmo, maxAmmo);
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
                _massScoreText.SetText(MassScoreFormat, currentMass, targetMass);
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
                    if (_resultText != null)
                    {
                        _resultText.SetText(ClearResultMessage);
                    }
                    _resultPanel.SetActive(true);
                    break;

                case GameState.StageFail:
                    if (_resultText != null)
                    {
                        _resultText.SetText(FailResultMessage);
                    }
                    _resultPanel.SetActive(true);
                    break;
            }
        }

        private void HandleRetryButtonClicked()
        {
            if (_gameManager != null)
            {
                _gameManager.RestartStage();
            }
        }
    }
}
