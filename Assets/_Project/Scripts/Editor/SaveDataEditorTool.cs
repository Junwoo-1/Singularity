#if UNITY_EDITOR
using StarForger.Core;
using StarForger.Data;
using UnityEditor;
using UnityEngine;

namespace StarForger.Editor
{
    /// <summary>
    /// 에디터 상단 메뉴에서 로컬 세이브 데이터를 초기화하거나 테스트용 StarDust를 지급할 수 있는 유틸리티입니다.
    /// </summary>
    public static class SaveDataEditorTool
    {
        private const int TestStarDustGrantAmount = 1000;
        private const string DefaultStageDatabasePath = "Assets/_Project/Data/StageDatabase.asset";

        [MenuItem("StarForger/Tools/Save Data/Reset Save Data", false, 110)]
        public static void ResetSaveData()
        {
            if (Application.isPlaying)
            {
                UpgradeManager upgradeManager = Object.FindFirstObjectByType<UpgradeManager>();
                if (upgradeManager != null)
                {
                    upgradeManager.ResetSaveData();
                    Debug.Log($"[SaveDataEditorTool] 플레이 중 세이브 데이터 초기화 완료: {SaveSystem.SaveFilePath}");
                    return;
                }
            }

            SaveSystem.DeleteSave();
            Debug.Log($"[SaveDataEditorTool] 로컬 세이브 파일 삭제 완료: {SaveSystem.SaveFilePath}");
        }

        [MenuItem("StarForger/Tools/Save Data/Add 1000 Test StarDust", false, 111)]
        public static void AddTestStarDust()
        {
            if (Application.isPlaying)
            {
                UpgradeManager upgradeManager = Object.FindFirstObjectByType<UpgradeManager>();
                if (upgradeManager != null)
                {
                    upgradeManager.AddStarDust(TestStarDustGrantAmount);
                    Debug.Log($"[SaveDataEditorTool] 플레이 중 테스트 재화 +{TestStarDustGrantAmount} StarDust 지급 (현재 보유: {upgradeManager.StarDust})");
                    return;
                }
            }

            PlayerSaveData data = SaveSystem.Load();
            long nextStarDust = (long)data.starDust + TestStarDustGrantAmount;
            data.starDust = nextStarDust >= int.MaxValue ? int.MaxValue : (int)nextStarDust;
            SaveSystem.Save(data);
            Debug.Log($"[SaveDataEditorTool] 테스트 재화 +{TestStarDustGrantAmount} StarDust 저장 완료 (현재 보유: {data.starDust})");
        }

        [MenuItem("StarForger/Tools/Save Data/Unlock All Encyclopedia Stars", false, 112)]
        public static void UnlockAllEncyclopediaStars()
        {
            StageDatabase database = FindStageDatabase();
            if (database == null)
            {
                Debug.LogWarning("[SaveDataEditorTool] StageDatabase 에셋을 찾을 수 없어 도감 해금을 실행할 수 없습니다.");
                return;
            }

            if (Application.isPlaying)
            {
                UpgradeManager upgradeManager = Object.FindFirstObjectByType<UpgradeManager>();
                if (upgradeManager != null)
                {
                    upgradeManager.UnlockAllStages(database);
                    Debug.Log($"[SaveDataEditorTool] 플레이 중 도감 전체 별 해금 완료 ({upgradeManager.GetUnlockedCount(database)} / {database.ValidStageCount})");
                    return;
                }
            }

            PlayerSaveData data = SaveSystem.Load();
            int unlockedCount = UpgradeManager.ApplyUnlockAllRecords(data, database);
            SaveSystem.Save(data);
            Debug.Log($"[SaveDataEditorTool] 도감 전체 별 해금 저장 완료 ({unlockedCount} / {database.ValidStageCount}): {SaveSystem.SaveFilePath}");
        }

        private static StageDatabase FindStageDatabase()
        {
            if (Application.isPlaying)
            {
                StageLoader stageLoader = Object.FindFirstObjectByType<StageLoader>();
                if (stageLoader != null && stageLoader.Database != null)
                {
                    return stageLoader.Database;
                }
            }

            StageDatabase database = AssetDatabase.LoadAssetAtPath<StageDatabase>(DefaultStageDatabasePath);
            if (database != null)
            {
                return database;
            }

            string[] guids = AssetDatabase.FindAssets("t:StageDatabase");
            if (guids != null && guids.Length > 0)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[0]);
                return AssetDatabase.LoadAssetAtPath<StageDatabase>(assetPath);
            }

            return null;
        }
    }
}
#endif
