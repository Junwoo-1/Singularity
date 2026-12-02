using System;
using StarForger.Data;
using UnityEngine;

namespace StarForger.Core
{
    /// <summary>
    /// SaveSystem을 통해 PlayerSaveData를 로드·저장하며 StarDust 재화 관리와
    /// 영구 업그레이드 3종(질량 강화, 보유량 증가, 멀티 샷)의 밸런스 계산 및 구매를 담당하는 매니저입니다.
    /// </summary>
    public class UpgradeManager : MonoBehaviour
    {
        /// <summary>멀티 샷 시스템이 지원하는 최대 동시 발사 수 (버퍼 사전 할당 기준)</summary>
        public const int MaxSupportedMultiShot = 5;

        [Header("질량 강화 (Mass) 밸런스")]
        [Tooltip("레벨 1 기준 운석 1발당 기본 질량 점수")]
        [SerializeField, Min(0.1f)] private float _baseAsteroidMass = 10f;

        [Tooltip("질량 강화 레벨당 추가되는 질량 점수")]
        [SerializeField, Min(0f)] private float _massPerLevel = 5f;

        [Tooltip("질량 강화 최대 레벨")]
        [SerializeField, Min(1)] private int _massMaxLevel = 20;

        [Tooltip("질량 강화 레벨 1→2 기본 업그레이드 비용")]
        [SerializeField, Min(1)] private int _massBaseCost = 30;

        [Tooltip("질량 강화 레벨당 비용 증가 배율")]
        [SerializeField, Min(1f)] private float _massCostMultiplier = 1.35f;

        [Header("보유량 증가 (Ammo) 밸런스")]
        [Tooltip("보유량 강화 레벨당 추가되는 운석 개수")]
        [SerializeField, Min(1)] private int _ammoPerLevel = 1;

        [Tooltip("보유량 강화 최대 레벨")]
        [SerializeField, Min(1)] private int _ammoMaxLevel = 10;

        [Tooltip("보유량 강화 레벨 1→2 기본 업그레이드 비용")]
        [SerializeField, Min(1)] private int _ammoBaseCost = 50;

        [Tooltip("보유량 강화 레벨당 비용 증가 배율")]
        [SerializeField, Min(1f)] private float _ammoCostMultiplier = 1.5f;

        [Header("멀티 샷 (MultiShot) 밸런스")]
        [Tooltip("멀티 샷 강화 레벨당 추가되는 동시 발사체 수 (레벨 1 = 1발)")]
        [SerializeField, Min(1)] private int _projectilesPerLevel = 1;

        [Tooltip("멀티 샷 최대 레벨 (최대 5연발 기준 5)")]
        [SerializeField, Range(1, MaxSupportedMultiShot)] private int _multiShotMaxLevel = 5;

        [Tooltip("멀티 샷 발사체 사이의 확산 각도 간격 (도 단위)")]
        [SerializeField, Min(0f)] private float _spreadAngleStep = 6f;

        [Tooltip("멀티 샷 레벨 1→2 기본 업그레이드 비용")]
        [SerializeField, Min(1)] private int _multiShotBaseCost = 100;

        [Tooltip("멀티 샷 레벨당 비용 증가 배율")]
        [SerializeField, Min(1f)] private float _multiShotCostMultiplier = 1.8f;

        private PlayerSaveData _saveData;
        private bool _isLoaded;

        /// <summary>재화 또는 업그레이드 레벨이 변경될 때 호출됩니다.</summary>
        public event Action OnUpgradeDataChanged;

        /// <summary>로드된 원본 세이브 데이터 (도감 등 확장용)</summary>
        public PlayerSaveData SaveData
        {
            get
            {
                EnsureLoaded();
                return _saveData;
            }
        }

        /// <summary>현재 보유 중인 StarDust 재화</summary>
        public int StarDust
        {
            get
            {
                EnsureLoaded();
                return _saveData.starDust;
            }
        }

        /// <summary>현재 해금된 최고 스테이지 인덱스</summary>
        public int UnlockedStageIndex
        {
            get
            {
                EnsureLoaded();
                return _saveData.unlockedStageIndex;
            }
        }

        /// <summary>질량 강화 현재 레벨</summary>
        public int MassLevel
        {
            get
            {
                EnsureLoaded();
                return _saveData.massLevel;
            }
        }

        /// <summary>보유량 강화 현재 레벨</summary>
        public int AmmoLevel
        {
            get
            {
                EnsureLoaded();
                return _saveData.ammoLevel;
            }
        }

        /// <summary>멀티 샷 현재 레벨</summary>
        public int MultiShotLevel
        {
            get
            {
                EnsureLoaded();
                return _saveData.multiShotLevel;
            }
        }

        /// <summary>질량 강화 최대 레벨</summary>
        public int MassMaxLevel => _massMaxLevel;

        /// <summary>보유량 강화 최대 레벨</summary>
        public int AmmoMaxLevel => _ammoMaxLevel;

        /// <summary>멀티 샷 최대 레벨</summary>
        public int MultiShotMaxLevel => _multiShotMaxLevel;

        /// <summary>질량 강화 최대 레벨 도달 여부</summary>
        public bool IsMassMaxLevel => MassLevel >= _massMaxLevel;

        /// <summary>보유량 강화 최대 레벨 도달 여부</summary>
        public bool IsAmmoMaxLevel => AmmoLevel >= _ammoMaxLevel;

        /// <summary>멀티 샷 최대 레벨 도달 여부</summary>
        public bool IsMultiShotMaxLevel => MultiShotLevel >= _multiShotMaxLevel;

        /// <summary>현재 적용되는 운석 1발당 질량 점수</summary>
        public float CurrentAsteroidMass => GetAsteroidMassForLevel(MassLevel);

        /// <summary>다음 레벨 강화 시 적용될 운석 1발당 질량 점수</summary>
        public float NextAsteroidMass => GetAsteroidMassForLevel(Mathf.Min(MassLevel + 1, _massMaxLevel));

        /// <summary>현재 스테이지 기본 운석 수에 더해지는 추가 운석 보유량</summary>
        public int BonusAmmoCount => GetBonusAmmoForLevel(AmmoLevel);

        /// <summary>다음 레벨 강화 시 적용될 추가 운석 보유량</summary>
        public int NextBonusAmmoCount => GetBonusAmmoForLevel(Mathf.Min(AmmoLevel + 1, _ammoMaxLevel));

        /// <summary>현재 1회 발사 시 동시에 날아가는 운석 개수</summary>
        public int CurrentProjectileCount => GetProjectileCountForLevel(MultiShotLevel);

        /// <summary>다음 레벨 강화 시 적용될 동시 발사 운석 개수</summary>
        public int NextProjectileCount => GetProjectileCountForLevel(Mathf.Min(MultiShotLevel + 1, _multiShotMaxLevel));

        /// <summary>멀티 샷 발사체 사이의 확산 각도 (도 단위)</summary>
        public float SpreadAngleStep => _spreadAngleStep;

        /// <summary>현재 질량 강화 비용 (최대 레벨이면 0)</summary>
        public int MassUpgradeCost => IsMassMaxLevel
            ? 0
            : CalculateUpgradeCost(_massBaseCost, _massCostMultiplier, MassLevel);

        /// <summary>현재 보유량 강화 비용 (최대 레벨이면 0)</summary>
        public int AmmoUpgradeCost => IsAmmoMaxLevel
            ? 0
            : CalculateUpgradeCost(_ammoBaseCost, _ammoCostMultiplier, AmmoLevel);

        /// <summary>현재 멀티 샷 강화 비용 (최대 레벨이면 0)</summary>
        public int MultiShotUpgradeCost => IsMultiShotMaxLevel
            ? 0
            : CalculateUpgradeCost(_multiShotBaseCost, _multiShotCostMultiplier, MultiShotLevel);

        private void Awake()
        {
            EnsureLoaded();
        }

        /// <summary>
        /// StarDust 재화를 지급하고 로컬 파일에 즉시 저장합니다.
        /// </summary>
        public void AddStarDust(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            EnsureLoaded();
            _saveData.starDust += amount;
            SaveAndNotify();
        }

        /// <summary>
        /// 지정한 양의 StarDust 재화를 소모합니다. 재화가 부족하면 false를 반환합니다.
        /// </summary>
        public bool TrySpendStarDust(int amount)
        {
            if (amount <= 0)
            {
                return false;
            }

            EnsureLoaded();
            if (_saveData.starDust < amount)
            {
                return false;
            }

            _saveData.starDust -= amount;
            SaveAndNotify();
            return true;
        }

        /// <summary>
        /// 운석 질량 강화 업그레이드를 구매합니다.
        /// </summary>
        public bool TryUpgradeMass()
        {
            EnsureLoaded();
            if (IsMassMaxLevel)
            {
                return false;
            }

            int cost = MassUpgradeCost;
            if (_saveData.starDust < cost)
            {
                return false;
            }

            _saveData.starDust -= cost;
            _saveData.massLevel = Mathf.Min(_saveData.massLevel + 1, _massMaxLevel);
            SaveAndNotify();
            return true;
        }

        /// <summary>
        /// 운석 보유량 증가 업그레이드를 구매합니다.
        /// </summary>
        public bool TryUpgradeAmmo()
        {
            EnsureLoaded();
            if (IsAmmoMaxLevel)
            {
                return false;
            }

            int cost = AmmoUpgradeCost;
            if (_saveData.starDust < cost)
            {
                return false;
            }

            _saveData.starDust -= cost;
            _saveData.ammoLevel = Mathf.Min(_saveData.ammoLevel + 1, _ammoMaxLevel);
            SaveAndNotify();
            return true;
        }

        /// <summary>
        /// 멀티 샷 업그레이드를 구매합니다.
        /// </summary>
        public bool TryUpgradeMultiShot()
        {
            EnsureLoaded();
            if (IsMultiShotMaxLevel)
            {
                return false;
            }

            int cost = MultiShotUpgradeCost;
            if (_saveData.starDust < cost)
            {
                return false;
            }

            _saveData.starDust -= cost;
            _saveData.multiShotLevel = Mathf.Min(_saveData.multiShotLevel + 1, _multiShotMaxLevel);
            SaveAndNotify();
            return true;
        }

        /// <summary>
        /// 스테이지 클리어 기록(해금 스테이지, 최초 해금, 최소 사용 운석 수)을 갱신하고 저장합니다.
        /// </summary>
        public void RecordStageClear(int stageIndex, int stageNumber, int usedAmmo)
        {
            EnsureLoaded();

            int nextUnlockedIndex = Mathf.Max(0, stageIndex + 1);
            if (nextUnlockedIndex > _saveData.unlockedStageIndex)
            {
                _saveData.unlockedStageIndex = nextUnlockedIndex;
            }

            int safeStageNumber = Mathf.Max(1, stageNumber);
            int safeUsedAmmo = Mathf.Max(1, usedAmmo);
            int recordIndex = FindStageRecordIndex(safeStageNumber);

            if (recordIndex >= 0)
            {
                StageProgressRecord record = _saveData.stageRecords[recordIndex];
                record.isCleared = true;
                record.clearCount++;
                if (record.bestUsedAmmo <= 0 || safeUsedAmmo < record.bestUsedAmmo)
                {
                    record.bestUsedAmmo = safeUsedAmmo;
                }

                _saveData.stageRecords[recordIndex] = record;
            }
            else
            {
                _saveData.stageRecords.Add(new StageProgressRecord
                {
                    stageNumber = safeStageNumber,
                    isCleared = true,
                    bestUsedAmmo = safeUsedAmmo,
                    clearCount = 1
                });
            }

            SaveAndNotify();
        }

        /// <summary>
        /// 특정 스테이지 번호에 해당하는 도감 해금 및 최고 기록을 조회합니다.
        /// 기록이 없으면 isCleared = false, bestUsedAmmo = 0인 기본값을 반환합니다.
        /// </summary>
        public StageProgressRecord GetStageRecord(int stageNumber)
        {
            EnsureLoaded();

            int recordIndex = FindStageRecordIndex(stageNumber);
            if (recordIndex >= 0)
            {
                return _saveData.stageRecords[recordIndex];
            }

            return new StageProgressRecord
            {
                stageNumber = stageNumber,
                isCleared = false,
                bestUsedAmmo = 0,
                clearCount = 0
            };
        }

        /// <summary>
        /// 현재까지 클리어하여 도감에 해금된 전체 별 개수를 반환합니다.
        /// </summary>
        public int GetUnlockedCount()
        {
            EnsureLoaded();

            int count = 0;
            for (int i = 0; i < _saveData.stageRecords.Count; i++)
            {
                if (_saveData.stageRecords[i].isCleared)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// 전달받은 StageDatabase의 모든 별을 해금 상태로 기록하고 저장합니다. (에디터 테스트용)
        /// </summary>
        public void UnlockAllStages(StageDatabase database)
        {
            if (database == null)
            {
                return;
            }

            EnsureLoaded();
            ApplyUnlockAllRecords(_saveData, database);
            SaveAndNotify();
        }

        /// <summary>
        /// 세이브 데이터의 stageRecords에 데이터베이스 내 모든 스테이지를 해금 상태로 반영합니다.
        /// </summary>
        public static int ApplyUnlockAllRecords(PlayerSaveData saveData, StageDatabase database)
        {
            if (saveData == null || database == null || database.stages == null)
            {
                return 0;
            }

            saveData.Sanitize();

            int unlockedCount = 0;
            for (int i = 0; i < database.stages.Count; i++)
            {
                StarStageData stage = database.stages[i];
                if (stage == null)
                {
                    continue;
                }

                int stageNumber = Mathf.Max(1, stage.stageNumber);
                int sampleBestAmmo = Mathf.Max(1, Mathf.Min(stage.startingAmmo, 3));
                int existingIndex = FindStageRecordIndex(saveData, stageNumber);

                if (existingIndex >= 0)
                {
                    StageProgressRecord record = saveData.stageRecords[existingIndex];
                    record.isCleared = true;
                    record.clearCount = Mathf.Max(1, record.clearCount);
                    if (record.bestUsedAmmo <= 0)
                    {
                        record.bestUsedAmmo = sampleBestAmmo;
                    }

                    saveData.stageRecords[existingIndex] = record;
                }
                else
                {
                    saveData.stageRecords.Add(new StageProgressRecord
                    {
                        stageNumber = stageNumber,
                        isCleared = true,
                        bestUsedAmmo = sampleBestAmmo,
                        clearCount = 1
                    });
                }

                unlockedCount++;
            }

            int lastStageIndex = Mathf.Max(0, database.TotalStages - 1);
            if (lastStageIndex > saveData.unlockedStageIndex)
            {
                saveData.unlockedStageIndex = lastStageIndex;
            }

            return unlockedCount;
        }

        private int FindStageRecordIndex(int stageNumber)
        {
            return FindStageRecordIndex(_saveData, stageNumber);
        }

        private static int FindStageRecordIndex(PlayerSaveData saveData, int stageNumber)
        {
            if (saveData == null || saveData.stageRecords == null)
            {
                return -1;
            }

            for (int i = 0; i < saveData.stageRecords.Count; i++)
            {
                if (saveData.stageRecords[i].stageNumber == stageNumber)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// 세이브 데이터를 초기화하고 저장 파일을 삭제합니다. (에디터 테스트/설정 초기화용)
        /// </summary>
        public void ResetSaveData()
        {
            SaveSystem.DeleteSave();
            _saveData = new PlayerSaveData();
            _saveData.Sanitize();
            _isLoaded = true;
            OnUpgradeDataChanged?.Invoke();
        }

        private void EnsureLoaded()
        {
            if (_isLoaded && _saveData != null)
            {
                return;
            }

            _saveData = SaveSystem.Load();
            _saveData.massLevel = Mathf.Clamp(_saveData.massLevel, 1, _massMaxLevel);
            _saveData.ammoLevel = Mathf.Clamp(_saveData.ammoLevel, 1, _ammoMaxLevel);
            _saveData.multiShotLevel = Mathf.Clamp(_saveData.multiShotLevel, 1, _multiShotMaxLevel);
            _isLoaded = true;
        }

        private void SaveAndNotify()
        {
            SaveSystem.Save(_saveData);
            OnUpgradeDataChanged?.Invoke();
        }

        private float GetAsteroidMassForLevel(int level)
        {
            int clampedLevel = Mathf.Clamp(level, 1, _massMaxLevel);
            return _baseAsteroidMass + ((clampedLevel - 1) * _massPerLevel);
        }

        private int GetBonusAmmoForLevel(int level)
        {
            int clampedLevel = Mathf.Clamp(level, 1, _ammoMaxLevel);
            return (clampedLevel - 1) * _ammoPerLevel;
        }

        private int GetProjectileCountForLevel(int level)
        {
            int clampedLevel = Mathf.Clamp(level, 1, _multiShotMaxLevel);
            int count = 1 + ((clampedLevel - 1) * _projectilesPerLevel);
            return Mathf.Clamp(count, 1, MaxSupportedMultiShot);
        }

        private static int CalculateUpgradeCost(int baseCost, float costMultiplier, int currentLevel)
        {
            int exponent = Mathf.Max(0, currentLevel - 1);
            return Mathf.Max(1, Mathf.RoundToInt(baseCost * Mathf.Pow(costMultiplier, exponent)));
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _baseAsteroidMass = Mathf.Max(0.1f, _baseAsteroidMass);
            _massPerLevel = Mathf.Max(0f, _massPerLevel);
            _massMaxLevel = Mathf.Max(1, _massMaxLevel);
            _massBaseCost = Mathf.Max(1, _massBaseCost);
            _massCostMultiplier = Mathf.Max(1f, _massCostMultiplier);

            _ammoPerLevel = Mathf.Max(1, _ammoPerLevel);
            _ammoMaxLevel = Mathf.Max(1, _ammoMaxLevel);
            _ammoBaseCost = Mathf.Max(1, _ammoBaseCost);
            _ammoCostMultiplier = Mathf.Max(1f, _ammoCostMultiplier);

            _projectilesPerLevel = Mathf.Max(1, _projectilesPerLevel);
            _multiShotMaxLevel = Mathf.Clamp(_multiShotMaxLevel, 1, MaxSupportedMultiShot);
            _spreadAngleStep = Mathf.Max(0f, _spreadAngleStep);
            _multiShotBaseCost = Mathf.Max(1, _multiShotBaseCost);
            _multiShotCostMultiplier = Mathf.Max(1f, _multiShotCostMultiplier);
        }
#endif
    }
}
