#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StarForger.Editor
{
    /// <summary>
    /// 선택한 한글 TMP_FontAsset을 현재 열린 씬(비활성 오브젝트 포함), Assets/_Project/Prefabs/ 하위 프리팹,
    /// 그리고 TMP_Settings의 기본 폰트(m_defaultFontAsset)에 일괄 적용하는 에디터 윈도우 도구입니다.
    /// </summary>
    public class TMPFontBatchApplier : EditorWindow
    {
        private const string MenuPath = "StarForger/Tools/Apply Korean TMP Font";
        private const string WindowTitle = "Korean TMP Font Applier";
        private const string PrefabsSearchFolder = "Assets/_Project/Prefabs";
        private const string ProjectAssetsSearchFolder = "Assets/_Project";
        private const string DefaultFontAssetPropertyName = "m_defaultFontAsset";

        private TMP_FontAsset _targetFont;
        private string _lastSummaryMessage = string.Empty;

        [MenuItem(MenuPath, false, 100)]
        public static void ShowWindow()
        {
            TMPFontBatchApplier window = GetWindow<TMPFontBatchApplier>(utility: true, title: WindowTitle, focus: true);
            window.minSize = new Vector2(420f, 250f);
            window.maxSize = new Vector2(640f, 420f);
            window.Show();
        }

        private void OnEnable()
        {
            if (_targetFont == null)
            {
                _targetFont = FindDefaultProjectFontAsset();
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("한글 TextMeshPro 폰트 일괄 적용", EditorStyles.boldLabel);

            EditorGUILayout.HelpBox(
                "선택한 TMP_FontAsset을 아래 대상에 한 번에 적용합니다.\n" +
                "1. 현재 열린 씬 내 모든 TMP_Text (비활성 팝업 포함)\n" +
                "2. Assets/_Project/Prefabs/ 하위 모든 프리팹 내 TMP_Text\n" +
                "3. TMP_Settings의 기본 폰트 (Default Font Asset)",
                MessageType.Info);

            EditorGUILayout.Space(6f);

            _targetFont = (TMP_FontAsset)EditorGUILayout.ObjectField(
                new GUIContent("한글 TMP Font Asset", "일괄 적용할 TextMeshPro SDF 폰트 에셋을 드래그하세요."),
                _targetFont,
                typeof(TMP_FontAsset),
                allowSceneObjects: false);

            if (Application.isPlaying)
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.HelpBox("Play 모드에서는 씬 변경 사항이 저장되지 않습니다. Play 모드를 중지한 뒤 실행해 주세요.", MessageType.Warning);
            }
            else if (_targetFont == null)
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.HelpBox("적용할 한글 TMP_FontAsset을 위 슬롯에 드래그해 주세요.", MessageType.Warning);
            }

            EditorGUILayout.Space(10f);

            using (new EditorGUI.DisabledScope(_targetFont == null || Application.isPlaying))
            {
                if (GUILayout.Button("전체 일괄 적용", GUILayout.Height(36f)))
                {
                    ApplyFontBatch(_targetFont);
                }
            }

            if (!string.IsNullOrEmpty(_lastSummaryMessage))
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(_lastSummaryMessage, MessageType.None);
            }
        }

        private void ApplyFontBatch(TMP_FontAsset targetFont)
        {
            if (targetFont == null)
            {
                Debug.LogWarning("[TMPFontBatchApplier] 적용할 TMP_FontAsset이 선택되지 않았습니다.");
                return;
            }

            List<string> modifiedPrefabs = ApplyToProjectPrefabs(targetFont, out int prefabTmpChangedCount);
            int sceneChangedCount = ApplyToOpenScenes(targetFont);
            bool settingsUpdated = ApplyToTMPSettings(targetFont, out string settingsPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            SceneView.RepaintAll();

            string prefabListSummary = modifiedPrefabs.Count > 0
                ? string.Join("\n  - ", modifiedPrefabs)
                : "(TMP_Text가 포함된 수정 프리팹 없음)";

            string settingsStatus = settingsUpdated
                ? $"변경 완료 ({settingsPath})"
                : "변경 실패 또는 TMP_Settings 에셋 미발견 (TMP Essentials 임포트 여부를 확인하세요)";

            string logMessage =
                $"[TMPFontBatchApplier] '{targetFont.name}' 일괄 적용 완료!\n" +
                $"• 씬 내 변경된 TMP 개수: {sceneChangedCount}개 (Ctrl + S로 씬을 저장하세요)\n" +
                $"• 수정된 프리팹 목록 ({modifiedPrefabs.Count}개 파일, TMP {prefabTmpChangedCount}개):\n  - {prefabListSummary}\n" +
                $"• TMP 기본 폰트(Default Font Asset): {settingsStatus}";

            Debug.Log(logMessage, targetFont);

            _lastSummaryMessage =
                $"적용 완료: '{targetFont.name}'\n" +
                $"- 씬 내 변경된 TMP: {sceneChangedCount}개 (Ctrl + S로 씬 저장 필요)\n" +
                $"- 수정된 프리팹: {modifiedPrefabs.Count}개 (TMP {prefabTmpChangedCount}개)\n" +
                $"- TMP 기본 폰트: {(settingsUpdated ? "변경 완료" : "미발견/실패")}";
            Repaint();
        }

        private static int ApplyToOpenScenes(TMP_FontAsset targetFont)
        {
            TMP_Text[] allLoadedTexts = Object.FindObjectsByType<TMP_Text>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Apply Korean TMP Font ({targetFont.name})");

            HashSet<Scene> dirtyScenes = new HashSet<Scene>();
            int changedCount = 0;

            for (int i = 0; i < allLoadedTexts.Length; i++)
            {
                TMP_Text tmp = allLoadedTexts[i];
                if (tmp == null || EditorUtility.IsPersistent(tmp))
                {
                    continue;
                }

                Scene ownerScene = tmp.gameObject.scene;
                if (!ownerScene.IsValid() || !ownerScene.isLoaded)
                {
                    continue;
                }

                Undo.RecordObject(tmp, "Apply Korean TMP Font");
                AssignFontAndMaterial(tmp, targetFont);
                PrefabUtility.RecordPrefabInstancePropertyModifications(tmp);
                EditorUtility.SetDirty(tmp);

                dirtyScenes.Add(ownerScene);
                changedCount++;
            }

            Undo.CollapseUndoOperations(undoGroup);

            if (dirtyScenes.Count > 0)
            {
                foreach (Scene scene in dirtyScenes)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                }
            }
            else
            {
                Scene activeScene = SceneManager.GetActiveScene();
                if (activeScene.IsValid())
                {
                    EditorSceneManager.MarkSceneDirty(activeScene);
                }
            }

            return changedCount;
        }

        private static List<string> ApplyToProjectPrefabs(TMP_FontAsset targetFont, out int totalPrefabTmpChangedCount)
        {
            List<string> modifiedPrefabs = new List<string>();
            totalPrefabTmpChangedCount = 0;

            if (!AssetDatabase.IsValidFolder(PrefabsSearchFolder))
            {
                Debug.LogWarning($"[TMPFontBatchApplier] 프리팹 검색 폴더를 찾을 수 없습니다: {PrefabsSearchFolder}");
                return modifiedPrefabs;
            }

            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabsSearchFolder });
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                if (string.IsNullOrEmpty(prefabPath))
                {
                    continue;
                }

                GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
                if (prefabRoot == null)
                {
                    continue;
                }

                try
                {
                    TMP_Text[] prefabTexts = prefabRoot.GetComponentsInChildren<TMP_Text>(true);
                    if (prefabTexts == null || prefabTexts.Length == 0)
                    {
                        continue;
                    }

                    for (int j = 0; j < prefabTexts.Length; j++)
                    {
                        TMP_Text tmp = prefabTexts[j];
                        if (tmp == null)
                        {
                            continue;
                        }

                        AssignFontAndMaterial(tmp, targetFont);
                        EditorUtility.SetDirty(tmp);
                    }

                    PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath, out bool saveSuccess);
                    if (saveSuccess)
                    {
                        totalPrefabTmpChangedCount += prefabTexts.Length;
                        modifiedPrefabs.Add($"{prefabPath} (TMP {prefabTexts.Length}개)");
                    }
                    else
                    {
                        Debug.LogWarning($"[TMPFontBatchApplier] 프리팹 저장 실패: {prefabPath}");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(prefabRoot);
                }
            }

            return modifiedPrefabs;
        }

        private static bool ApplyToTMPSettings(TMP_FontAsset targetFont, out string settingsAssetPath)
        {
            settingsAssetPath = string.Empty;
            TMP_Settings tmpSettings = FindTMPSettingsAsset(out settingsAssetPath);
            if (tmpSettings == null)
            {
                return false;
            }

            Undo.RecordObject(tmpSettings, "Change TMP Default Font Asset");

            SerializedObject settingsSo = new SerializedObject(tmpSettings);
            SerializedProperty defaultFontProp = settingsSo.FindProperty(DefaultFontAssetPropertyName);
            if (defaultFontProp == null)
            {
                Debug.LogWarning($"[TMPFontBatchApplier] TMP_Settings에서 '{DefaultFontAssetPropertyName}' 직렬화 필드를 찾지 못했습니다.", tmpSettings);
                return false;
            }

            defaultFontProp.objectReferenceValue = targetFont;
            settingsSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(tmpSettings);

            return true;
        }

        private static TMP_Settings FindTMPSettingsAsset(out string assetPath)
        {
            assetPath = string.Empty;

            string[] guids = AssetDatabase.FindAssets("t:TMP_Settings");
            if (guids != null && guids.Length > 0)
            {
                assetPath = AssetDatabase.GUIDToAssetPath(guids[0]);
                TMP_Settings loaded = AssetDatabase.LoadAssetAtPath<TMP_Settings>(assetPath);
                if (loaded != null)
                {
                    return loaded;
                }
            }

            TMP_Settings instance = TMP_Settings.instance;
            if (instance != null)
            {
                assetPath = AssetDatabase.GetAssetPath(instance);
            }

            return instance;
        }

        private static TMP_FontAsset FindDefaultProjectFontAsset()
        {
            if (!AssetDatabase.IsValidFolder(ProjectAssetsSearchFolder))
            {
                return null;
            }

            string[] fontGuids = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { ProjectAssetsSearchFolder });
            if (fontGuids != null && fontGuids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(fontGuids[0]);
                return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            }

            return null;
        }

        private static void AssignFontAndMaterial(TMP_Text tmp, TMP_FontAsset targetFont)
        {
            tmp.font = targetFont;
            if (targetFont.material != null)
            {
                tmp.fontSharedMaterial = targetFont.material;
            }

            tmp.SetAllDirty();
        }
    }
}
#endif
