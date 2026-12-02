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

        [MenuItem("StarForger/Reset Save Data")]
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

        [MenuItem("StarForger/Add 1000 Test StarDust")]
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
            data.starDust += TestStarDustGrantAmount;
            SaveSystem.Save(data);
            Debug.Log($"[SaveDataEditorTool] 테스트 재화 +{TestStarDustGrantAmount} StarDust 저장 완료 (현재 보유: {data.starDust})");
        }
    }
}
#endif
