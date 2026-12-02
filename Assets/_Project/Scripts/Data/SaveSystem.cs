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
        private const string TempFileSuffix = ".tmp";
        private const string BackupFileSuffix = ".bak";

        private static string s_cachedSaveFilePath;
        private static string s_cachedTempFilePath;
        private static string s_cachedBackupFilePath;

        /// <summary>저장 파일의 전체 로컬 경로</summary>
        public static string SaveFilePath
        {
            get
            {
                EnsurePathsCached();
                return s_cachedSaveFilePath;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCachedPaths()
        {
            s_cachedSaveFilePath = null;
            s_cachedTempFilePath = null;
            s_cachedBackupFilePath = null;
        }

        /// <summary>
        /// 플레이어 세이브 데이터를 임시 파일 기록 및 백업 교체 방식으로 안전하게 저장합니다.
        /// 모바일 환경에서 저장 도중 앱이 강제 종료되어도 원본 파일 손상을 방지합니다.
        /// </summary>
        public static void Save(PlayerSaveData data)
        {
            if (data == null)
            {
                return;
            }

            data.Sanitize();
            EnsurePathsCached();

            try
            {
                string directory = Path.GetDirectoryName(s_cachedSaveFilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(s_cachedTempFilePath, json, Encoding.UTF8);

                if (File.Exists(s_cachedSaveFilePath))
                {
                    try
                    {
                        File.Replace(s_cachedTempFilePath, s_cachedSaveFilePath, s_cachedBackupFilePath, ignoreMetadataErrors: true);
                    }
                    catch
                    {
                        File.Copy(s_cachedSaveFilePath, s_cachedBackupFilePath, overwrite: true);
                        File.Copy(s_cachedTempFilePath, s_cachedSaveFilePath, overwrite: true);
                        File.Delete(s_cachedTempFilePath);
                    }
                }
                else
                {
                    File.Move(s_cachedTempFilePath, s_cachedSaveFilePath);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[{nameof(SaveSystem)}] 세이브 파일 저장 실패 ({s_cachedSaveFilePath}): {ex.Message}");
            }
        }

        /// <summary>
        /// 로컬 파일에서 플레이어 세이브 데이터를 불러옵니다.
        /// 주 파일이 손상되었거나 누락된 경우 백업 파일(.bak)에서 자동 복구하며, 모두 실패 시 기본 데이터를 반환합니다.
        /// </summary>
        public static PlayerSaveData Load()
        {
            EnsurePathsCached();

            if (TryLoadFromPath(s_cachedSaveFilePath, out PlayerSaveData primaryData))
            {
                return primaryData;
            }

            if (File.Exists(s_cachedBackupFilePath) && TryLoadFromPath(s_cachedBackupFilePath, out PlayerSaveData backupData))
            {
                Debug.LogWarning($"[{nameof(SaveSystem)}] 주 세이브 파일 손상/누락으로 백업 파일({s_cachedBackupFilePath})에서 자동 복구했습니다.");
                Save(backupData);
                return backupData;
            }

            return CreateDefaultData();
        }

        /// <summary>
        /// 로컬에 저장된 주 세이브 파일, 임시 파일 및 백업 파일을 모두 삭제합니다.
        /// </summary>
        public static void DeleteSave()
        {
            EnsurePathsCached();

            DeleteFileIfExists(s_cachedSaveFilePath);
            DeleteFileIfExists(s_cachedTempFilePath);
            DeleteFileIfExists(s_cachedBackupFilePath);
        }

        private static bool TryLoadFromPath(string path, out PlayerSaveData loadedData)
        {
            loadedData = null;
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                {
                    Debug.LogWarning($"[{nameof(SaveSystem)}] 세이브 파일이 비어 있습니다: {path}");
                    return false;
                }

                PlayerSaveData loaded = JsonUtility.FromJson<PlayerSaveData>(json);
                if (loaded == null)
                {
                    Debug.LogWarning($"[{nameof(SaveSystem)}] 세이브 JSON 파싱 결과가 null입니다: {path}");
                    return false;
                }

                loaded.Sanitize();
                loadedData = loaded;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[{nameof(SaveSystem)}] 세이브 파일 손상 또는 읽기 오류 ({path}): {ex.Message}");
                return false;
            }
        }

        private static void DeleteFileIfExists(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[{nameof(SaveSystem)}] 세이브 파일 삭제 실패 ({path}): {ex.Message}");
            }
        }

        private static void EnsurePathsCached()
        {
            if (!string.IsNullOrEmpty(s_cachedSaveFilePath))
            {
                return;
            }

            s_cachedSaveFilePath = Path.Combine(Application.persistentDataPath, SaveFileName);
            s_cachedTempFilePath = s_cachedSaveFilePath + TempFileSuffix;
            s_cachedBackupFilePath = s_cachedSaveFilePath + BackupFileSuffix;
        }

        private static PlayerSaveData CreateDefaultData()
        {
            PlayerSaveData data = new PlayerSaveData();
            data.Sanitize();
            return data;
        }
    }
}
