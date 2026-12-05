using StarForger.Core;
using StarForger.Data;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.UI
{
    public partial class HUDController
    {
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

        private void HandleSettingsButtonClicked()
        {
            if (_settingsPanel == null)
            {
                Debug.LogWarning($"[{nameof(HUDController)}] _settingsPanel이 연결되지 않아 설정 창을 열 수 없습니다.", this);
                return;
            }

            if (_encyclopediaPanel != null && _encyclopediaPanel.IsOpen)
            {
                _encyclopediaPanel.Close();
            }

            if (_skinShopPanel != null && _skinShopPanel.IsOpen)
            {
                _skinShopPanel.Close();
            }

            _settingsPanel.Open();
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

        private static void SetButtonVisible(Button button, bool isVisible)
        {
            if (button != null)
            {
                button.gameObject.SetActive(isVisible);
            }
        }
    }
}
