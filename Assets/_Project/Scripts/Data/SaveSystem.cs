using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace StarForger.Data
{
    /// <summary>
    /// JsonUtility를 이용해 PlayerSaveData를 로컬 파일(Application.persistentDataPath/starforger_save.json)에
    /// 안전하게 저장하고 불러오는 정적 유틸리티 클래스입니다.
    /// </summary>
    public static class SaveSystem
    {
        private const string SaveFileName = "starforger_save.json";

        /// <summary>저장 파일의 전체 로컬 경로</summary>
        public static string SaveFilePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        /// <summary>
        /// 플레이어 세이브 데이터를 JSON 형식으로 로컬 파일에 저장합니다.
        /// </summary>
        public static void Save(PlayerSaveData data)
        {
            if (data == null)
            {
                return;
            }

            data.Sanitize();

            try
            {
                string directory = Path.GetDirectoryName(SaveFilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(SaveFilePath, json, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[{nameof(SaveSystem)}] 세이브 파일 저장 실패 ({SaveFilePath}): {ex.Message}");
            }
        }

        /// <summary>
        /// 로컬 파일에서 플레이어 세이브 데이터를 불러옵니다. 파일이 없거나 손상된 경우 기본 데이터를 반환합니다.
        /// </summary>
        public static PlayerSaveData Load()
        {
            if (!File.Exists(SaveFilePath))
            {
                return CreateDefaultData();
            }

            try
            {
                string json = File.ReadAllText(SaveFilePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                {
                    Debug.LogWarning($"[{nameof(SaveSystem)}] 세이브 파일이 비어 있어 기본값으로 초기화합니다.");
                    return CreateDefaultData();
                }

                PlayerSaveData loaded = JsonUtility.FromJson<PlayerSaveData>(json);
                if (loaded == null)
                {
                    Debug.LogWarning($"[{nameof(SaveSystem)}] 세이브 JSON 파싱 결과가 null이어서 기본값으로 초기화합니다.");
                    return CreateDefaultData();
                }

                loaded.Sanitize();
                return loaded;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[{nameof(SaveSystem)}] 세이브 파일 손상 또는 읽기 오류로 기본값으로 초기화합니다: {ex.Message}");
                return CreateDefaultData();
            }
        }

        /// <summary>
        /// 로컬에 저장된 세이브 파일을 삭제합니다.
        /// </summary>
        public static void DeleteSave()
        {
            try
            {
                if (File.Exists(SaveFilePath))
                {
                    File.Delete(SaveFilePath);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[{nameof(SaveSystem)}] 세이브 파일 삭제 실패 ({SaveFilePath}): {ex.Message}");
            }
        }

        private static PlayerSaveData CreateDefaultData()
        {
            PlayerSaveData data = new PlayerSaveData();
            data.Sanitize();
            return data;
        }
    }
}
