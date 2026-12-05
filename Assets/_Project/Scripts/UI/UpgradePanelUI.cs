using System;
using System.Text;
using StarForger.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.UI
{
    /// <summary>
    /// 개별 업그레이드 버튼 슬롯의 UI 컴포넌트 참조 묶음입니다.
    /// </summary>
    [Serializable]
    public struct UpgradeSlotUI
    {
        [Tooltip("업그레이드 구매를 실행할 UI Button")]
        public Button button;

        [Tooltip("현재 강화 레벨을 표시할 TextMeshPro 텍스트 (예: Lv.1)")]
        public TMP_Text levelText;

        [Tooltip("현재 수치와 다음 강화 수치를 표시할 TextMeshPro 텍스트 (예: 10 → 15)")]
        public TMP_Text effectText;

        [Tooltip("강화 비용 또는 MAX 여부를 표시할 TextMeshPro 텍스트 (예: 30)")]
        public TMP_Text costText;
    }

    /// <summary>
    /// 결과 패널 내부에 배치되어 3종 영구 업그레이드(질량 강화, 보유량 증가, 멀티 샷)의
    /// 레벨·효과·비용·버튼 활성화 상태를 갱신하고 구매 입력을 처리하는 UI 컨트롤러입니다.
    /// </summary>
    public class UpgradePanelUI : MonoBehaviour
    {
        [Header("시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("업그레이드 구매 및 스탯 조회에 사용할 UpgradeManager")]
        [SerializeField] private UpgradeManager _upgradeManager = null;

        [Header("업그레이드 버튼 슬롯 3종")]
        [Tooltip("운석 질량 강화 슬롯 UI 참조")]
        [SerializeField] private UpgradeSlotUI _massSlot = default;

        [Tooltip("운석 보유량 증가 슬롯 UI 참조")]
        [SerializeField] private UpgradeSlotUI _ammoSlot = default;

        [Tooltip("멀티 샷 강화 슬롯 UI 참조")]
        [SerializeField] private UpgradeSlotUI _multiShotSlot = default;

        [Header("표시 포맷 설정")]
        [Tooltip("레벨 표시 포맷 ({0}: 현재 레벨)")]
        [SerializeField] private string _levelFormat = "Lv.{0}";

        [Tooltip("최대 레벨 표시 포맷 ({0}: 최대 레벨)")]
        [SerializeField] private string _maxLevelFormat = "Lv.{0} (MAX)";

        [Tooltip("비용 표시 포맷 ({0}: 필요 StarDust)")]
        [SerializeField] private string _costFormat = "{0}";

        [Tooltip("최대 레벨 도달 시 비용 텍스트에 표시할 문구")]
        [SerializeField] private string _maxCostLabel = "MAX";

        [Tooltip("현재 수치와 다음 수치 사이 화살표 구분자")]
        [SerializeField] private string _arrowSeparator = " → ";

        [Tooltip("보유량 효과 수치 접두사 (예: +)")]
        [SerializeField] private string _ammoPrefix = "+";

        [Tooltip("멀티 샷 효과 수치 접미사 (예: 발)")]
        [SerializeField] private string _multiShotSuffix = "발";

        private readonly StringBuilder _effectBuilder = new StringBuilder(32);

        private void Awake()
        {
            ResolveUpgradeManager();
        }

        private void OnEnable()
        {
            ResolveUpgradeManager();

            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradeDataChanged += RefreshUI;
            }

            RegisterButton(_massSlot.button, HandleMassUpgradeClicked);
            RegisterButton(_ammoSlot.button, HandleAmmoUpgradeClicked);
            RegisterButton(_multiShotSlot.button, HandleMultiShotUpgradeClicked);

            RefreshUI();
        }

        private void OnDisable()
        {
            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradeDataChanged -= RefreshUI;
            }

            UnregisterButton(_massSlot.button, HandleMassUpgradeClicked);
            UnregisterButton(_ammoSlot.button, HandleAmmoUpgradeClicked);
            UnregisterButton(_multiShotSlot.button, HandleMultiShotUpgradeClicked);
        }

        private void ResolveUpgradeManager()
        {
            if (_upgradeManager == null)
            {
                _upgradeManager = FindFirstObjectByType<UpgradeManager>();
            }
        }

        /// <summary>
        /// 현재 UpgradeManager의 재화 및 업그레이드 레벨을 기반으로 3개 슬롯 UI를 일괄 갱신합니다.
        /// </summary>
        public void RefreshUI()
        {
            if (_upgradeManager == null)
            {
                return;
            }

            int starDust = _upgradeManager.StarDust;

            RefreshSlot(
                _massSlot,
                _upgradeManager.MassLevel,
                _upgradeManager.IsMassMaxLevel,
                _upgradeManager.MassUpgradeCost,
                starDust,
                Mathf.RoundToInt(_upgradeManager.CurrentAsteroidMass),
                Mathf.RoundToInt(_upgradeManager.NextAsteroidMass),
                string.Empty,
                string.Empty);

            RefreshSlot(
                _ammoSlot,
                _upgradeManager.AmmoLevel,
                _upgradeManager.IsAmmoMaxLevel,
                _upgradeManager.AmmoUpgradeCost,
                starDust,
                _upgradeManager.BonusAmmoCount,
                _upgradeManager.NextBonusAmmoCount,
                _ammoPrefix,
                string.Empty);

            RefreshMultiShotSlot(
                _multiShotSlot,
                _upgradeManager.MultiShotLevel,
                _upgradeManager.IsMultiShotMaxLevel,
                _upgradeManager.MultiShotUpgradeCost,
                starDust,
                _upgradeManager.CurrentProjectileCount,
                _upgradeManager.NextProjectileCount,
                Mathf.RoundToInt(_upgradeManager.CurrentMultiShotDamageMultiplier * 100f),
                Mathf.RoundToInt(_upgradeManager.NextMultiShotDamageMultiplier * 100f));
        }

        private void RefreshMultiShotSlot(
            UpgradeSlotUI slot,
            int level,
            bool isMax,
            int cost,
            int currentStarDust,
            int currentCount,
            int nextCount,
            int currentPercent,
            int nextPercent)
        {
            if (slot.levelText != null)
            {
                slot.levelText.SetText(isMax ? _maxLevelFormat : _levelFormat, level);
            }

            if (slot.effectText != null)
            {
                _effectBuilder.Clear();
                _effectBuilder.Append(currentCount);
                if (!string.IsNullOrEmpty(_multiShotSuffix))
                {
                    _effectBuilder.Append(_multiShotSuffix);
                }

                if (currentCount > 1)
                {
                    _effectBuilder.Append('(');
                    _effectBuilder.Append(currentPercent);
                    _effectBuilder.Append("%)");
                }

                if (isMax)
                {
                    _effectBuilder.Append(" (");
                    _effectBuilder.Append(_maxCostLabel);
                    _effectBuilder.Append(')');
                }
                else
                {
                    _effectBuilder.Append(_arrowSeparator);
                    _effectBuilder.Append(nextCount);
                    if (!string.IsNullOrEmpty(_multiShotSuffix))
                    {
                        _effectBuilder.Append(_multiShotSuffix);
                    }

                    _effectBuilder.Append('(');
                    _effectBuilder.Append(nextPercent);
                    _effectBuilder.Append("%)");
                }

                slot.effectText.SetText(_effectBuilder);
            }

            if (slot.costText != null)
            {
                if (isMax)
                {
                    slot.costText.SetText(_maxCostLabel);
                }
                else
                {
                    slot.costText.SetText(_costFormat, cost);
                }
            }

            if (slot.button != null)
            {
                slot.button.interactable = !isMax && currentStarDust >= cost;
            }
        }

        private void RefreshSlot(
            UpgradeSlotUI slot,
            int level,
            bool isMax,
            int cost,
            int currentStarDust,
            int currentValue,
            int nextValue,
            string valuePrefix,
            string valueSuffix)
        {
            if (slot.levelText != null)
            {
                slot.levelText.SetText(isMax ? _maxLevelFormat : _levelFormat, level);
            }

            if (slot.effectText != null)
            {
                _effectBuilder.Clear();
                if (!string.IsNullOrEmpty(valuePrefix))
                {
                    _effectBuilder.Append(valuePrefix);
                }
                _effectBuilder.Append(currentValue);
                if (!string.IsNullOrEmpty(valueSuffix))
                {
                    _effectBuilder.Append(valueSuffix);
                }

                if (isMax)
                {
                    _effectBuilder.Append(" (");
                    _effectBuilder.Append(_maxCostLabel);
                    _effectBuilder.Append(')');
                }
                else
                {
                    _effectBuilder.Append(_arrowSeparator);
                    if (!string.IsNullOrEmpty(valuePrefix))
                    {
                        _effectBuilder.Append(valuePrefix);
                    }
                    _effectBuilder.Append(nextValue);
                    if (!string.IsNullOrEmpty(valueSuffix))
                    {
                        _effectBuilder.Append(valueSuffix);
                    }
                }

                slot.effectText.SetText(_effectBuilder);
            }

            if (slot.costText != null)
            {
                if (isMax)
                {
                    slot.costText.SetText(_maxCostLabel);
                }
                else
                {
                    slot.costText.SetText(_costFormat, cost);
                }
            }

            if (slot.button != null)
            {
                slot.button.interactable = !isMax && currentStarDust >= cost;
            }
        }

        private void HandleMassUpgradeClicked()
        {
            if (_upgradeManager != null)
            {
                _upgradeManager.TryUpgradeMass();
            }
        }

        private void HandleAmmoUpgradeClicked()
        {
            if (_upgradeManager != null)
            {
                _upgradeManager.TryUpgradeAmmo();
            }
        }

        private void HandleMultiShotUpgradeClicked()
        {
            if (_upgradeManager != null)
            {
                _upgradeManager.TryUpgradeMultiShot();
            }
        }

        private static void RegisterButton(Button button, UnityEngine.Events.UnityAction callback)
        {
            if (button != null)
            {
                button.onClick.AddListener(callback);
            }
        }

        private static void UnregisterButton(Button button, UnityEngine.Events.UnityAction callback)
        {
            if (button != null)
            {
                button.onClick.RemoveListener(callback);
            }
        }
    }
}
