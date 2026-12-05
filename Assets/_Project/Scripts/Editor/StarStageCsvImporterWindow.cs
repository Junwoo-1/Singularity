#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using StarForger.Data;
using UnityEditor;
using UnityEngine;

namespace StarForger.Editor
{
    /// <summary>
    /// RFC-4180 CSV 마스터 파일에서 대규모 실제 별 스테이지(StarStageData) 에셋을 GUID 보존(Upsert) 방식으로
    /// 검증(Dry Run)·일괄 생성·StageDatabase 정렬 등록·UTF-8 BOM CSV 내보내기까지 수행하는 에디터 윈도우입니다.
    /// </summary>
    public class StarStageCsvImporterWindow : EditorWindow
    {
        private const string MenuPath = "StarForger/Stage CSV Pipeline Window";
        private const string DefaultMasterCsvPath = "Assets/_Project/Data/CSV/StarStagesMaster.csv";
        private const string DefaultStagesFolder = "Assets/_Project/Data/Stages";
        private const string DefaultArchetypesFolder = "Assets/_Project/Data/Archetypes";
        private const string DefaultDatabasePath = "Assets/_Project/Data/StageDatabase.asset";

        private static readonly string[] CanonicalHeaders =
        {
            "stageNumber",
            "starName",
            "catalogId",
            "spectralType",
            "distanceLightYears",
            "archetypeKey",
            "encyclopediaDescription",
            "targetMass",
            "startingAmmo",
            "starGravity",
            "starInfluenceRadius",
            "launchMode",
            "launchArcHalfAngle",
            "customPlanets"
        };

        private enum LogSeverity
        {
            Info,
            Success,
            Warning,
            Error
        }

        private struct LogEntry
        {
            public LogSeverity Severity;
            public string Message;
        }

        private readonly struct ArchetypePreset
        {
            public readonly string Key;
            public readonly string FileName;
            public readonly StarEvolutionTier Tier;
            public readonly string DisplayName;
            public readonly Color TintColor;
            public readonly float DefaultBaseScale;

            public ArchetypePreset(
                string key,
                string fileName,
                StarEvolutionTier tier,
                string displayName,
                Color tintColor,
                float defaultBaseScale)
            {
                Key = key;
                FileName = fileName;
                Tier = tier;
                DisplayName = displayName;
                TintColor = tintColor;
                DefaultBaseScale = defaultBaseScale;
            }
        }

        private sealed class ParsedStageRow
        {
            public int LineNumber;
            public int StageNumber;
            public string StarName;
            public string CatalogId;
            public string SpectralType;
            public float DistanceLightYears;
            public string ArchetypeKey;
            public ArchetypePreset ArchetypePreset;
            public string Description;
            public float CsvTargetMass;
            public int CsvStartingAmmo;
            public float CsvStarGravity;
            public float CsvStarInfluenceRadius;
            public LaunchOriginMode? CsvLaunchMode;
            public float CsvLaunchArcHalfAngle;
            public string RawCustomPlanets;
            public List<PlanetOrbitConfig> CustomPlanets;
        }

        // 도감 5대 분류(왜성/주계열성/거성/초거성/특이천체)를 빠짐없이 커버하는 12종 아키타입 프리셋
        private static readonly ArchetypePreset[] ArchetypePresets =
        {
            new ArchetypePreset("Protostar",        "Archetype_Protostar.asset",        StarEvolutionTier.Protostar,    "원시성",          new Color(1.00f, 0.58f, 0.25f, 1f), 0.62f),
            new ArchetypePreset("RedDwarf",         "Archetype_RedDwarf.asset",         StarEvolutionTier.RedDwarf,     "적색왜성",        new Color(1.00f, 0.38f, 0.24f, 1f), 0.66f),
            new ArchetypePreset("MainSequence",     "Archetype_MainSequence.asset",     StarEvolutionTier.MainSequence, "주계열성",        new Color(1.00f, 0.85f, 0.35f, 1f), 0.76f),
            new ArchetypePreset("BlueMainSequence", "Archetype_BlueMainSequence.asset", StarEvolutionTier.MainSequence, "청백색 주계열성", new Color(0.72f, 0.88f, 1.00f, 1f), 0.80f),
            new ArchetypePreset("Subgiant",         "Archetype_Subgiant.asset",         StarEvolutionTier.Subgiant,     "준거성",          new Color(1.00f, 0.78f, 0.48f, 1f), 0.84f),
            new ArchetypePreset("RedGiant",         "Archetype_RedGiant.asset",         StarEvolutionTier.RedGiant,     "적색거성",        new Color(1.00f, 0.34f, 0.16f, 1f), 0.90f),
            new ArchetypePreset("Supergiant",       "Archetype_Supergiant.asset",       StarEvolutionTier.Supergiant,   "초거성",          new Color(1.00f, 0.26f, 0.15f, 1f), 0.96f),
            new ArchetypePreset("BlueSupergiant",   "Archetype_BlueSupergiant.asset",   StarEvolutionTier.Supergiant,   "청색초거성",      new Color(0.36f, 0.78f, 1.00f, 1f), 0.94f),
            new ArchetypePreset("Hypergiant",       "Archetype_Hypergiant.asset",       StarEvolutionTier.Supergiant,   "극대거성",        new Color(1.00f, 0.22f, 0.14f, 1f), 1.02f),
            new ArchetypePreset("WhiteDwarf",       "Archetype_WhiteDwarf.asset",       StarEvolutionTier.WhiteDwarf,   "백색왜성",        new Color(0.75f, 0.92f, 1.00f, 1f), 0.46f),
            new ArchetypePreset("NeutronStar",      "Archetype_NeutronStar.asset",      StarEvolutionTier.NeutronStar,  "중성자별",        new Color(0.55f, 0.82f, 1.00f, 1f), 0.38f),
            new ArchetypePreset("BlackHole",        "Archetype_BlackHole.asset",        StarEvolutionTier.NeutronStar,  "항성질량 블랙홀", new Color(0.62f, 0.34f, 1.00f, 1f), 0.42f)
        };

        private static readonly Dictionary<string, string> ArchetypeAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Dwarf", "RedDwarf" },
            { "원시성", "Protostar" },
            { "적색왜성", "RedDwarf" },
            { "왜성", "RedDwarf" },
            { "주계열성", "MainSequence" },
            { "청백색주계열성", "BlueMainSequence" },
            { "청백색 주계열성", "BlueMainSequence" },
            { "준거성", "Subgiant" },
            { "거성", "RedGiant" },
            { "적색거성", "RedGiant" },
            { "초거성", "Supergiant" },
            { "적색초거성", "Supergiant" },
            { "청색초거성", "BlueSupergiant" },
            { "극대거성", "Hypergiant" },
            { "백색왜성", "WhiteDwarf" },
            { "중성자별", "NeutronStar" },
            { "펄서", "NeutronStar" },
            { "마그네타", "NeutronStar" },
            { "블랙홀", "BlackHole" },
            { "항성질량 블랙홀", "BlackHole" },
            { "특이천체", "NeutronStar" }
        };

        private TextAsset _csvAsset;
        private string _stagesOutputFolder = DefaultStagesFolder;
        private string _archetypesFolder = DefaultArchetypesFolder;
        private StageDatabase _stageDatabase;
        private bool _cleanOrphanStageAssets = false;

        private readonly List<LogEntry> _logs = new List<LogEntry>(128);
        private Vector2 _logScrollPosition;
        private int _lastErrorCount;
        private int _lastWarningCount;
        private string _lastSummaryBanner = "CSV 파일을 연결하고 [1. CSV 데이터 검증 (Dry Run)]을 실행해 주세요.";

        [MenuItem(MenuPath)]
        public static void ShowWindow()
        {
            StarStageCsvImporterWindow window = GetWindow<StarStageCsvImporterWindow>("Stage CSV Pipeline");
            window.minSize = new Vector2(640f, 560f);
            window.Show();
        }

        private void OnEnable()
        {
            AutoResolveDefaultAssets();
        }

        private void AutoResolveDefaultAssets()
        {
            if (_csvAsset == null)
            {
                _csvAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultMasterCsvPath);
            }

            if (_stageDatabase == null)
            {
                _stageDatabase = AssetDatabase.LoadAssetAtPath<StageDatabase>(DefaultDatabasePath);
                if (_stageDatabase == null)
                {
                    string[] dbGuids = AssetDatabase.FindAssets("t:StageDatabase");
                    if (dbGuids.Length > 0)
                    {
                        string path = AssetDatabase.GUIDToAssetPath(dbGuids[0]);
                        _stageDatabase = AssetDatabase.LoadAssetAtPath<StageDatabase>(path);
                    }
                }
            }
        }

        private void OnGUI()
        {
            DrawHeaderSection();
            DrawConfigurationSection();
            DrawActionButtonsSection();
            DrawSummaryBanner();
            DrawLogScrollSection();
        }

        private void DrawHeaderSection()
        {
            EditorGUILayout.Space(6f);
            GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 15
            };
            EditorGUILayout.LabelField("Star Forger — CSV 스테이지 자동 생성 파이프라인", titleStyle);
            EditorGUILayout.LabelField(
                "기존 StarStageData 에셋의 GUID를 보존(Upsert)하며 대규모 실제 별 스테이지와 StageDatabase를 안전하게 갱신합니다.",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(8f);
        }

        private void DrawConfigurationSection()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // CSV TextAsset 슬롯
            EditorGUILayout.BeginHorizontal();
            _csvAsset = (TextAsset)EditorGUILayout.ObjectField(
                new GUIContent("마스터 CSV 파일", "UTF-8(BOM 유무 무관) RFC-4180 형식의 별 스테이지 CSV TextAsset"),
                _csvAsset,
                typeof(TextAsset),
                false);
            if (GUILayout.Button("기본 CSV", GUILayout.Width(82f)))
            {
                _csvAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultMasterCsvPath);
                if (_csvAsset == null)
                {
                    AddLog(LogSeverity.Warning, $"기본 CSV 경로를 찾지 못했습니다: {DefaultMasterCsvPath}");
                }
            }
            EditorGUILayout.EndHorizontal();

            // 스테이지 출력 폴더 경로
            EditorGUILayout.BeginHorizontal();
            _stagesOutputFolder = EditorGUILayout.TextField(
                new GUIContent("스테이지 출력 폴더", "StarStageData .asset 파일이 Upsert 저장될 Assets 하위 폴더"),
                _stagesOutputFolder);
            if (GUILayout.Button("선택", GUILayout.Width(54f)))
            {
                string picked = PickProjectFolder("스테이지 출력 폴더 선택", _stagesOutputFolder);
                if (!string.IsNullOrEmpty(picked))
                {
                    _stagesOutputFolder = picked;
                }
            }
            EditorGUILayout.EndHorizontal();

            // 아키타입 폴더 경로
            EditorGUILayout.BeginHorizontal();
            _archetypesFolder = EditorGUILayout.TextField(
                new GUIContent("아키타입 폴더", "StarArchetypeData 프리셋 에셋을 조회/자동 보완할 폴더"),
                _archetypesFolder);
            if (GUILayout.Button("선택", GUILayout.Width(54f)))
            {
                string picked = PickProjectFolder("아키타입 폴더 선택", _archetypesFolder);
                if (!string.IsNullOrEmpty(picked))
                {
                    _archetypesFolder = picked;
                }
            }
            EditorGUILayout.EndHorizontal();

            // StageDatabase 참조 슬롯
            EditorGUILayout.BeginHorizontal();
            _stageDatabase = (StageDatabase)EditorGUILayout.ObjectField(
                new GUIContent("StageDatabase", "stageNumber 오름차순으로 자동 정렬·등록될 대상 StageDatabase 에셋"),
                _stageDatabase,
                typeof(StageDatabase),
                false);
            if (GUILayout.Button("자동 탐색", GUILayout.Width(82f)))
            {
                _stageDatabase = null;
                AutoResolveDefaultAssets();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);
            _cleanOrphanStageAssets = EditorGUILayout.ToggleLeft(
                new GUIContent(
                    "Clean Orphan Stage Assets (CSV에 없는 잉여 스테이지 .asset 정리)",
                    "체크 시 임포트 완료 후 출력 폴더에 남아 있는 CSV 외 스테이지 에셋을 확인 창을 거쳐 삭제합니다. 기본값은 안전을 위해 꺼져 있습니다."),
                _cleanOrphanStageAssets);

            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6f);
        }

        private void DrawActionButtonsSection()
        {
            EditorGUILayout.BeginHorizontal();

            GUI.enabled = _csvAsset != null;
            if (GUILayout.Button("1. CSV 데이터 검증 (Dry Run)", GUILayout.Height(34f)))
            {
                RunDryRunValidation();
            }

            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.32f, 0.78f, 0.48f, 1f);
            if (GUILayout.Button("2. 스테이지 에셋 일괄 생성 및 DB 갱신", GUILayout.Height(34f)))
            {
                RunImportAndUpsert();
            }
            GUI.backgroundColor = prevBg;
            GUI.enabled = true;

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();

            GUI.enabled = _stageDatabase != null;
            if (GUILayout.Button("현재 DB를 CSV로 내보내기 (Export, UTF-8 BOM)", GUILayout.Height(26f)))
            {
                RunExportDatabaseToCsv();
            }
            GUI.enabled = true;

            if (GUILayout.Button("로그 지우기", GUILayout.Width(96f), GUILayout.Height(26f)))
            {
                _logs.Clear();
                _lastErrorCount = 0;
                _lastWarningCount = 0;
                _lastSummaryBanner = "로그를 초기화했습니다.";
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(6f);
        }

        private void DrawSummaryBanner()
        {
            MessageType msgType = _lastErrorCount > 0
                ? MessageType.Error
                : (_lastWarningCount > 0 ? MessageType.Warning : MessageType.Info);
            EditorGUILayout.HelpBox(_lastSummaryBanner, msgType);
        }

        private void DrawLogScrollSection()
        {
            EditorGUILayout.LabelField($"검증 및 작업 로그 ({_logs.Count}건)", EditorStyles.boldLabel);

            _logScrollPosition = EditorGUILayout.BeginScrollView(_logScrollPosition, EditorStyles.helpBox);

            GUIStyle entryStyle = new GUIStyle(EditorStyles.label)
            {
                wordWrap = true,
                richText = true
            };

            for (int i = 0; i < _logs.Count; i++)
            {
                LogEntry entry = _logs[i];
                string colorHex = entry.Severity switch
                {
                    LogSeverity.Error => "#FF6B6B",
                    LogSeverity.Warning => "#FFD166",
                    LogSeverity.Success => "#6BCB77",
                    _ => "#DCE4F2"
                };

                string prefix = entry.Severity switch
                {
                    LogSeverity.Error => "[오류]",
                    LogSeverity.Warning => "[경고]",
                    LogSeverity.Success => "[완료]",
                    _ => "[정보]"
                };

                EditorGUILayout.LabelField($"<color={colorHex}><b>{prefix}</b> {entry.Message}</color>", entryStyle);
            }

            EditorGUILayout.EndScrollView();
        }

        private void RunDryRunValidation()
        {
            _logs.Clear();
            _lastErrorCount = 0;
            _lastWarningCount = 0;

            if (!ParseAndValidateCsv(out List<ParsedStageRow> parsedRows, out int errorCount, out int warningCount))
            {
                _lastErrorCount = errorCount;
                _lastWarningCount = warningCount;
                _lastSummaryBanner = $"Dry Run 실패 — 오류 {errorCount}건, 경고 {warningCount}건 (수정 후 다시 검증하세요).";
                return;
            }

            LogCategoryBreakdown(parsedRows);

            _lastErrorCount = errorCount;
            _lastWarningCount = warningCount;
            if (errorCount == 0)
            {
                _lastSummaryBanner = $"Dry Run 통과! 총 {parsedRows.Count}개 스테이지 유효 (오류 0건, 경고 {warningCount}건). 에셋 수정 없음.";
                AddLog(LogSeverity.Success, _lastSummaryBanner);
            }
            else
            {
                _lastSummaryBanner = $"Dry Run 완료 — 총 {parsedRows.Count}행 중 오류 {errorCount}건, 경고 {warningCount}건 발견.";
            }
        }

        private void RunImportAndUpsert()
        {
            _logs.Clear();
            _lastErrorCount = 0;
            _lastWarningCount = 0;

            if (!ParseAndValidateCsv(out List<ParsedStageRow> parsedRows, out int errorCount, out int warningCount))
            {
                _lastErrorCount = errorCount;
                _lastWarningCount = warningCount;
                _lastSummaryBanner = $"검증 오류 {errorCount}건으로 인해 임포트를 중단했습니다. 로그를 확인해 주세요.";
                return;
            }

            if (errorCount > 0)
            {
                _lastErrorCount = errorCount;
                _lastWarningCount = warningCount;
                _lastSummaryBanner = $"치명적 오류 {errorCount}건이 발견되어 임포트를 취소했습니다. 먼저 오류를 수정해 주세요.";
                return;
            }

            string stagesFolder = NormalizeProjectFolderPath(_stagesOutputFolder, DefaultStagesFolder);
            string archetypesFolder = NormalizeProjectFolderPath(_archetypesFolder, DefaultArchetypesFolder);

            EnsureFolderExists(stagesFolder);
            EnsureFolderExists(archetypesFolder);

            int createdCount = 0;
            int updatedCount = 0;
            int createdArchetypeCount = 0;
            int deletedOrphanCount = 0;

            try
            {
                EditorUtility.DisplayProgressBar("Star Forger CSV Pipeline", "기존 아키타입 및 스테이지 에셋 스캔 중...", 0.05f);

                // 1. 기존 아키타입 로드 및 부족한 아키타입만 안전 생성 (기존 GUID 및 스프라이트 보호)
                Dictionary<string, StarArchetypeData> archetypeMap = LoadOrCreateNeededArchetypes(
                    archetypesFolder,
                    parsedRows,
                    out createdArchetypeCount);

                // 2. 기존 스테이지 에셋 스캔 -> stageNumber 기준 Upsert 맵 구축 (GUID 100% 보존!)
                Dictionary<int, StarStageData> existingByStageNumber = new Dictionary<int, StarStageData>(128);
                Dictionary<int, string> existingPathByStageNumber = new Dictionary<int, string>(128);
                List<string> allExistingStagePaths = new List<string>(128);

                string[] stageGuids = AssetDatabase.FindAssets("t:StarStageData", new[] { stagesFolder });
                for (int i = 0; i < stageGuids.Length; i++)
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(stageGuids[i]);
                    StarStageData existing = AssetDatabase.LoadAssetAtPath<StarStageData>(assetPath);
                    if (existing == null)
                    {
                        continue;
                    }

                    allExistingStagePaths.Add(assetPath);
                    if (!existingByStageNumber.ContainsKey(existing.stageNumber))
                    {
                        existingByStageNumber.Add(existing.stageNumber, existing);
                        existingPathByStageNumber.Add(existing.stageNumber, assetPath);
                    }
                }

                // 3. CSV 행 순회 Upsert 생성/갱신
                List<StarStageData> upsertedStages = new List<StarStageData>(parsedRows.Count);
                HashSet<string> keptAssetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < parsedRows.Count; i++)
                {
                    ParsedStageRow row = parsedRows[i];
                    float progress = 0.12f + (0.76f * ((i + 1f) / Mathf.Max(1f, parsedRows.Count)));
                    EditorUtility.DisplayProgressBar(
                        "Star Forger CSV Pipeline",
                        $"Stage {row.StageNumber:D3} — {row.StarName} Upsert 처리 중 ({i + 1}/{parsedRows.Count})",
                        progress);

                    StarArchetypeData archetypeAsset = archetypeMap[row.ArchetypePreset.Key];
                    float starBaseScale = archetypeAsset != null ? archetypeAsset.defaultBaseScale : row.ArchetypePreset.DefaultBaseScale;

                    StageBalanceGenerator.GeneratedStageBalance resolved = StageBalanceGenerator.ResolveStageBalance(
                        row.StageNumber,
                        row.ArchetypePreset.Tier,
                        starBaseScale,
                        row.CsvTargetMass,
                        row.CsvStartingAmmo,
                        row.CsvStarGravity,
                        row.CsvStarInfluenceRadius,
                        row.CsvLaunchMode,
                        row.CsvLaunchArcHalfAngle,
                        row.CustomPlanets);

                    StarStageData stageAsset;
                    string assetPath;

                    if (existingByStageNumber.TryGetValue(row.StageNumber, out StarStageData existingAsset) && existingAsset != null)
                    {
                        stageAsset = existingAsset;
                        assetPath = existingPathByStageNumber[row.StageNumber];
                        updatedCount++;
                    }
                    else
                    {
                        string slug = BuildAsciiSlug(row.CatalogId, row.StageNumber);
                        assetPath = $"{stagesFolder}/Stage_{row.StageNumber:D3}_{slug}.asset";
                        stageAsset = AssetDatabase.LoadAssetAtPath<StarStageData>(assetPath);
                        if (stageAsset == null)
                        {
                            stageAsset = ScriptableObject.CreateInstance<StarStageData>();
                            AssetDatabase.CreateAsset(stageAsset, assetPath);
                            createdCount++;
                        }
                        else
                        {
                            updatedCount++;
                        }
                    }

                    stageAsset.stageNumber = row.StageNumber;
                    stageAsset.starName = row.StarName;
                    stageAsset.catalogId = row.CatalogId;
                    stageAsset.spectralType = row.SpectralType;
                    stageAsset.distanceLightYears = row.DistanceLightYears;
                    stageAsset.encyclopediaDescription = row.Description;
                    stageAsset.archetype = archetypeAsset;
                    stageAsset.targetMassScore = resolved.TargetMassScore;
                    stageAsset.startingAmmo = resolved.StartingAmmo;
                    stageAsset.starGravityStrength = resolved.StarGravityStrength;
                    stageAsset.starInfluenceRadius = resolved.StarInfluenceRadius;
                    stageAsset.launchOriginMode = resolved.LaunchOriginMode;
                    stageAsset.launchArcHalfAngle = resolved.LaunchArcHalfAngle;
                    stageAsset.planets = resolved.Planets;

                    EditorUtility.SetDirty(stageAsset);
                    upsertedStages.Add(stageAsset);
                    keptAssetPaths.Add(assetPath);
                }

                // 4. stageNumber 오름차순 정렬 및 StageDatabase 갱신
                EditorUtility.DisplayProgressBar("Star Forger CSV Pipeline", "StageDatabase 정렬 및 저장 중...", 0.92f);
                upsertedStages.Sort((a, b) => a.stageNumber.CompareTo(b.stageNumber));

                if (_stageDatabase == null)
                {
                    _stageDatabase = AssetDatabase.LoadAssetAtPath<StageDatabase>(DefaultDatabasePath);
                    if (_stageDatabase == null)
                    {
                        EnsureFolderExists(Path.GetDirectoryName(DefaultDatabasePath)?.Replace('\\', '/') ?? "Assets/_Project/Data");
                        _stageDatabase = ScriptableObject.CreateInstance<StageDatabase>();
                        AssetDatabase.CreateAsset(_stageDatabase, DefaultDatabasePath);
                    }
                }

                if (_stageDatabase.stages == null)
                {
                    _stageDatabase.stages = new List<StarStageData>(upsertedStages.Count);
                }
                else
                {
                    _stageDatabase.stages.Clear();
                }

                _stageDatabase.stages.AddRange(upsertedStages);
                _stageDatabase.InvalidateLookupCache();
                EditorUtility.SetDirty(_stageDatabase);

                // 5. 선택적 잉여(Orphan) 스테이지 에셋 정리
                if (_cleanOrphanStageAssets)
                {
                    List<string> orphanPaths = new List<string>();
                    for (int i = 0; i < allExistingStagePaths.Count; i++)
                    {
                        if (!keptAssetPaths.Contains(allExistingStagePaths[i]))
                        {
                            orphanPaths.Add(allExistingStagePaths[i]);
                        }
                    }

                    if (orphanPaths.Count > 0)
                    {
                        EditorUtility.ClearProgressBar();
                        bool confirmed = EditorUtility.DisplayDialog(
                            "잉여 스테이지 에셋 정리 확인",
                            $"출력 폴더({stagesFolder})에 CSV에 포함되지 않은 스테이지 에셋 {orphanPaths.Count}개가 있습니다.\n삭제하시겠습니까?",
                            "삭제",
                            "유지");

                        if (confirmed)
                        {
                            for (int i = 0; i < orphanPaths.Count; i++)
                            {
                                if (AssetDatabase.DeleteAsset(orphanPaths[i]))
                                {
                                    deletedOrphanCount++;
                                    AddLog(LogSeverity.Info, $"잉여 에셋 삭제: {orphanPaths[i]}");
                                }
                            }
                        }
                    }
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (_stageDatabase != null)
                {
                    Selection.activeObject = _stageDatabase;
                    EditorGUIUtility.PingObject(_stageDatabase);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            LogCategoryBreakdown(parsedRows);

            _lastErrorCount = 0;
            _lastWarningCount = warningCount;
            _lastSummaryBanner =
                $"일괄 생성 완료! 총 {parsedRows.Count}개 등록 (기존 GUID 유지 갱신 {updatedCount}개 / 신규 생성 {createdCount}개 / 아키타입 추가 {createdArchetypeCount}개 / 잉여 삭제 {deletedOrphanCount}개 / 경고 {warningCount}건)";
            AddLog(LogSeverity.Success, _lastSummaryBanner);
            Debug.Log($"[StarStageCsvImporterWindow] {_lastSummaryBanner}");
        }

        private void RunExportDatabaseToCsv()
        {
            if (_stageDatabase == null || _stageDatabase.stages == null || _stageDatabase.stages.Count == 0)
            {
                AddLog(LogSeverity.Warning, "내보낼 StageDatabase가 비어 있거나 연결되지 않았습니다.");
                return;
            }

            string defaultDir = Path.GetFullPath("Assets/_Project/Data/CSV");
            if (!Directory.Exists(defaultDir))
            {
                Directory.CreateDirectory(defaultDir);
            }

            string savePath = EditorUtility.SaveFilePanel(
                "현재 StageDatabase를 UTF-8 BOM CSV로 내보내기",
                defaultDir,
                "StarStagesExport.csv",
                "csv");

            if (string.IsNullOrEmpty(savePath))
            {
                return;
            }

            List<StarStageData> sorted = new List<StarStageData>(_stageDatabase.stages.Count);
            for (int i = 0; i < _stageDatabase.stages.Count; i++)
            {
                if (_stageDatabase.stages[i] != null)
                {
                    sorted.Add(_stageDatabase.stages[i]);
                }
            }

            sorted.Sort((a, b) => a.stageNumber.CompareTo(b.stageNumber));

            List<IReadOnlyList<string>> rows = new List<IReadOnlyList<string>>(sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                StarStageData stage = sorted[i];
                string archetypeKey = ResolveArchetypeKeyFromAsset(stage.archetype);
                string customPlanets = StageBalanceGenerator.FormatCustomPlanets(stage.planets);

                rows.Add(new[]
                {
                    stage.stageNumber.ToString(CultureInfo.InvariantCulture),
                    stage.starName ?? string.Empty,
                    stage.catalogId ?? string.Empty,
                    stage.spectralType ?? string.Empty,
                    stage.distanceLightYears.ToString("0.####", CultureInfo.InvariantCulture),
                    archetypeKey,
                    stage.encyclopediaDescription ?? string.Empty,
                    stage.targetMassScore.ToString("0.##", CultureInfo.InvariantCulture),
                    stage.startingAmmo.ToString(CultureInfo.InvariantCulture),
                    stage.starGravityStrength.ToString("0.##", CultureInfo.InvariantCulture),
                    stage.starInfluenceRadius.ToString("0.##", CultureInfo.InvariantCulture),
                    stage.launchOriginMode.ToString(),
                    stage.launchArcHalfAngle.ToString("0.##", CultureInfo.InvariantCulture),
                    customPlanets
                });
            }

            CsvParser.WriteFileWithUtf8Bom(savePath, CanonicalHeaders, rows);

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/');
            string normalizedSave = Path.GetFullPath(savePath).Replace('\\', '/');
            if (normalizedSave.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase))
            {
                AssetDatabase.Refresh();
                string relativeAssetPath = normalizedSave.Substring(projectRoot.Length).TrimStart('/');
                TextAsset exportedAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(relativeAssetPath);
                if (exportedAsset != null)
                {
                    EditorGUIUtility.PingObject(exportedAsset);
                }
            }

            _lastErrorCount = 0;
            _lastWarningCount = 0;
            _lastSummaryBanner = $"CSV 내보내기 완료! {rows.Count}개 스테이지가 UTF-8(BOM) 형식으로 저장되었습니다: {savePath}";
            AddLog(LogSeverity.Success, _lastSummaryBanner);
            Debug.Log($"[StarStageCsvImporterWindow] {_lastSummaryBanner}");
        }

        private bool ParseAndValidateCsv(out List<ParsedStageRow> parsedRows, out int errorCount, out int warningCount)
        {
            parsedRows = new List<ParsedStageRow>(64);
            errorCount = 0;
            warningCount = 0;

            if (_csvAsset == null)
            {
                AddLog(LogSeverity.Error, "CSV TextAsset이 할당되지 않았습니다.");
                errorCount++;
                return false;
            }

            CsvParser.CsvTable table;
            try
            {
                string assetPath = AssetDatabase.GetAssetPath(_csvAsset);
                if (!string.IsNullOrEmpty(assetPath) && File.Exists(assetPath))
                {
                    table = CsvParser.ParseFile(assetPath);
                    AddLog(LogSeverity.Info, $"CSV 로드 완료: {assetPath} (데이터 {table.Rows.Count}행)");
                }
                else
                {
                    table = CsvParser.Parse(_csvAsset.text);
                    AddLog(LogSeverity.Info, $"CSV TextAsset 파싱 완료 (데이터 {table.Rows.Count}행)");
                }
            }
            catch (Exception ex)
            {
                AddLog(LogSeverity.Error, $"CSV 파싱 예외 발생: {ex.Message}");
                errorCount++;
                return false;
            }

            if (table.Headers.Count == 0 || table.Rows.Count == 0)
            {
                AddLog(LogSeverity.Error, "CSV에 헤더 또는 데이터 행이 비어 있습니다.");
                errorCount++;
                return false;
            }

            // 필수 컬럼 존재 확인
            if (!table.HasColumn("stageNumber")) { AddLog(LogSeverity.Error, "필수 헤더 컬럼 누락: stageNumber"); errorCount++; }
            if (!table.HasColumn("starName")) { AddLog(LogSeverity.Error, "필수 헤더 컬럼 누락: starName"); errorCount++; }
            if (!table.HasColumn("archetypeKey", "archetype")) { AddLog(LogSeverity.Error, "필수 헤더 컬럼 누락: archetypeKey"); errorCount++; }

            if (errorCount > 0)
            {
                return false;
            }

            HashSet<int> seenStageNumbers = new HashSet<int>();
            HashSet<string> seenCatalogIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int r = 0; r < table.Rows.Count; r++)
            {
                CsvParser.CsvRow row = table.Rows[r];
                int line = row.LineNumber;

                string stageNumRaw = table.GetValue(row, "stageNumber").Trim();
                if (!int.TryParse(stageNumRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int stageNumber) || stageNumber < 1)
                {
                    AddLog(LogSeverity.Error, $"Line {line}: stageNumber('{stageNumRaw}')는 1 이상의 정수여야 합니다.");
                    errorCount++;
                    continue;
                }

                if (!seenStageNumbers.Add(stageNumber))
                {
                    AddLog(LogSeverity.Error, $"Line {line}: 중복된 stageNumber({stageNumber})가 발견되었습니다.");
                    errorCount++;
                    continue;
                }

                string starName = table.GetValue(row, "starName").Trim();
                if (string.IsNullOrEmpty(starName))
                {
                    AddLog(LogSeverity.Error, $"Line {line} (Stage {stageNumber}): starName이 비어 있습니다.");
                    errorCount++;
                    continue;
                }

                string catalogId = table.GetValue(row, "catalogId").Trim();
                if (string.IsNullOrEmpty(catalogId))
                {
                    AddLog(LogSeverity.Warning, $"Line {line} (Stage {stageNumber}, {starName}): catalogId가 비어 있습니다.");
                    warningCount++;
                }
                else if (!seenCatalogIds.Add(catalogId))
                {
                    AddLog(LogSeverity.Error, $"Line {line} (Stage {stageNumber}, {starName}): 중복된 catalogId('{catalogId}')가 발견되었습니다.");
                    errorCount++;
                }

                string spectralType = table.GetValue(row, "spectralType").Trim();
                if (string.IsNullOrEmpty(spectralType))
                {
                    AddLog(LogSeverity.Warning, $"Line {line} (Stage {stageNumber}, {starName}): spectralType이 비어 있습니다.");
                    warningCount++;
                }

                float distanceLightYears = 0f;
                string distRaw = table.GetValue(row, "distanceLightYears", "distance").Trim();
                if (!string.IsNullOrEmpty(distRaw))
                {
                    if (!float.TryParse(distRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out distanceLightYears) || distanceLightYears < 0f)
                    {
                        AddLog(LogSeverity.Error, $"Line {line} (Stage {stageNumber}): distanceLightYears('{distRaw}') 숫자 파싱 실패.");
                        errorCount++;
                    }
                }

                string archetypeKeyRaw = table.GetValue(row, "archetypeKey", "archetype").Trim();
                if (!TryResolveArchetypePreset(archetypeKeyRaw, out ArchetypePreset archetypePreset))
                {
                    AddLog(
                        LogSeverity.Error,
                        $"Line {line} (Stage {stageNumber}, {starName}): 존재하지 않는 archetypeKey('{archetypeKeyRaw}'). 지원 키: Protostar, RedDwarf, MainSequence, BlueMainSequence, Subgiant, RedGiant, Supergiant, BlueSupergiant, Hypergiant, WhiteDwarf, NeutronStar, BlackHole");
                    errorCount++;
                    continue;
                }

                string description = table.GetValue(row, "encyclopediaDescription", "description").Trim();
                if (string.IsNullOrEmpty(description))
                {
                    AddLog(LogSeverity.Warning, $"Line {line} (Stage {stageNumber}, {starName}): encyclopediaDescription(한글 도감 설명)이 누락되었습니다.");
                    warningCount++;
                }
                else if (description.Length < 12)
                {
                    AddLog(LogSeverity.Warning, $"Line {line} (Stage {stageNumber}, {starName}): 도감 설명이 너무 짧습니다({description.Length}자).");
                    warningCount++;
                }

                float csvTargetMass = ParseOptionalFloat(table.GetValue(row, "targetMass", "targetMassScore"), line, stageNumber, "targetMass", ref errorCount);
                int csvStartingAmmo = ParseOptionalInt(table.GetValue(row, "startingAmmo"), line, stageNumber, "startingAmmo", ref errorCount);
                float csvStarGravity = ParseOptionalFloat(table.GetValue(row, "starGravity", "starGravityStrength"), line, stageNumber, "starGravity", ref errorCount);
                float csvStarInfluence = ParseOptionalFloat(table.GetValue(row, "starInfluenceRadius"), line, stageNumber, "starInfluenceRadius", ref errorCount);
                float csvLaunchArc = ParseOptionalFloat(table.GetValue(row, "launchArcHalfAngle"), line, stageNumber, "launchArcHalfAngle", ref errorCount);

                LaunchOriginMode? csvLaunchMode = null;
                string launchModeRaw = table.GetValue(row, "launchMode", "launchOriginMode").Trim();
                if (!string.IsNullOrEmpty(launchModeRaw))
                {
                    if (Enum.TryParse(launchModeRaw, ignoreCase: true, out LaunchOriginMode parsedMode))
                    {
                        csvLaunchMode = parsedMode;
                    }
                    else
                    {
                        AddLog(LogSeverity.Error, $"Line {line} (Stage {stageNumber}): 알 수 없는 launchMode('{launchModeRaw}'). 허용값: FixedCenter, ShiftOnShot, PendulumOrbit");
                        errorCount++;
                    }
                }

                string rawCustomPlanets = table.GetValue(row, "customPlanets").Trim();
                List<PlanetOrbitConfig> customPlanets = null;
                if (!string.IsNullOrEmpty(rawCustomPlanets))
                {
                    if (!StageBalanceGenerator.TryParseCustomPlanets(rawCustomPlanets, stageNumber, out customPlanets, out string planetErr))
                    {
                        AddLog(LogSeverity.Error, $"Line {line} (Stage {stageNumber}, {starName}) customPlanets 파싱 실패: {planetErr}");
                        errorCount++;
                    }
                }

                // 최종 적용될 행성 리스트(수동 또는 자동 생성)의 비겹침 반지름 검증
                StageBalanceGenerator.GeneratedStageBalance preview = StageBalanceGenerator.ResolveStageBalance(
                    stageNumber,
                    archetypePreset.Tier,
                    archetypePreset.DefaultBaseScale,
                    csvTargetMass,
                    csvStartingAmmo,
                    csvStarGravity,
                    csvStarInfluence,
                    csvLaunchMode,
                    csvLaunchArc,
                    customPlanets);

                if (StageBalanceGenerator.HasOrbitOverlapOrBoundWarning(preview.Planets, out string orbitWarn))
                {
                    AddLog(LogSeverity.Warning, $"Line {line} (Stage {stageNumber}, {starName}): {orbitWarn}");
                    warningCount++;
                }

                parsedRows.Add(new ParsedStageRow
                {
                    LineNumber = line,
                    StageNumber = stageNumber,
                    StarName = starName,
                    CatalogId = catalogId,
                    SpectralType = spectralType,
                    DistanceLightYears = distanceLightYears,
                    ArchetypeKey = archetypePreset.Key,
                    ArchetypePreset = archetypePreset,
                    Description = description,
                    CsvTargetMass = csvTargetMass,
                    CsvStartingAmmo = csvStartingAmmo,
                    CsvStarGravity = csvStarGravity,
                    CsvStarInfluenceRadius = csvStarInfluence,
                    CsvLaunchMode = csvLaunchMode,
                    CsvLaunchArcHalfAngle = csvLaunchArc,
                    RawCustomPlanets = rawCustomPlanets,
                    CustomPlanets = customPlanets
                });
            }

            return true;
        }

        private float ParseOptionalFloat(string raw, int line, int stageNumber, string fieldName, ref int errorCount)
        {
            string trimmed = raw != null ? raw.Trim() : string.Empty;
            if (string.IsNullOrEmpty(trimmed))
            {
                return 0f;
            }

            if (!float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) || parsed < 0f)
            {
                AddLog(LogSeverity.Error, $"Line {line} (Stage {stageNumber}): {fieldName}('{trimmed}')는 0 이상의 숫자여야 합니다.");
                errorCount++;
                return 0f;
            }

            return parsed;
        }

        private int ParseOptionalInt(string raw, int line, int stageNumber, string fieldName, ref int errorCount)
        {
            string trimmed = raw != null ? raw.Trim() : string.Empty;
            if (string.IsNullOrEmpty(trimmed))
            {
                return 0;
            }

            if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) || parsed < 0)
            {
                AddLog(LogSeverity.Error, $"Line {line} (Stage {stageNumber}): {fieldName}('{trimmed}')는 0 이상의 정수여야 합니다.");
                errorCount++;
                return 0;
            }

            return parsed;
        }

        private Dictionary<string, StarArchetypeData> LoadOrCreateNeededArchetypes(
            string archetypesFolder,
            List<ParsedStageRow> parsedRows,
            out int createdCount)
        {
            createdCount = 0;
            Dictionary<string, StarArchetypeData> result = new Dictionary<string, StarArchetypeData>(StringComparer.OrdinalIgnoreCase);

            // 기존 아키타입 중 스프라이트가 지정된 에셋이 있다면 신규 아키타입 기본 스프라이트로 상속
            Sprite sharedStarSprite = null;
            string[] existingGuids = AssetDatabase.FindAssets("t:StarArchetypeData", new[] { archetypesFolder });
            for (int i = 0; i < existingGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(existingGuids[i]);
                StarArchetypeData existing = AssetDatabase.LoadAssetAtPath<StarArchetypeData>(path);
                if (existing != null && existing.starSprite != null)
                {
                    sharedStarSprite = existing.starSprite;
                    break;
                }
            }

            HashSet<string> neededKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < parsedRows.Count; i++)
            {
                neededKeys.Add(parsedRows[i].ArchetypePreset.Key);
            }

            for (int i = 0; i < ArchetypePresets.Length; i++)
            {
                ArchetypePreset preset = ArchetypePresets[i];
                if (!neededKeys.Contains(preset.Key))
                {
                    continue;
                }

                string assetPath = $"{archetypesFolder}/{preset.FileName}";
                StarArchetypeData asset = AssetDatabase.LoadAssetAtPath<StarArchetypeData>(assetPath);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<StarArchetypeData>();
                    asset.tier = preset.Tier;
                    asset.tierDisplayName = preset.DisplayName;
                    asset.starTintColor = preset.TintColor;
                    asset.defaultBaseScale = preset.DefaultBaseScale;
                    asset.starSprite = sharedStarSprite;
                    AssetDatabase.CreateAsset(asset, assetPath);
                    EditorUtility.SetDirty(asset);
                    createdCount++;
                    AddLog(LogSeverity.Info, $"신규 아키타입 자동 생성: {assetPath} ({preset.DisplayName}, Tier={preset.Tier})");
                }

                result[preset.Key] = asset;
            }

            return result;
        }

        private void LogCategoryBreakdown(List<ParsedStageRow> parsedRows)
        {
            int dwarf = 0;
            int mainSeq = 0;
            int giant = 0;
            int supergiant = 0;
            int exotic = 0;
            int bossCustomCount = 0;

            for (int i = 0; i < parsedRows.Count; i++)
            {
                ParsedStageRow row = parsedRows[i];
                if (row.CustomPlanets != null && row.CustomPlanets.Count > 0)
                {
                    bossCustomCount++;
                }

                switch (row.ArchetypePreset.Tier)
                {
                    case StarEvolutionTier.Protostar:
                    case StarEvolutionTier.RedDwarf:
                        dwarf++;
                        break;
                    case StarEvolutionTier.MainSequence:
                        mainSeq++;
                        break;
                    case StarEvolutionTier.Subgiant:
                    case StarEvolutionTier.RedGiant:
                        giant++;
                        break;
                    case StarEvolutionTier.Supergiant:
                        supergiant++;
                        break;
                    case StarEvolutionTier.WhiteDwarf:
                    case StarEvolutionTier.NeutronStar:
                        exotic++;
                        break;
                }
            }

            AddLog(
                LogSeverity.Info,
                $"도감 5대 분류 분포 — 왜성: {dwarf}개 | 주계열성: {mainSeq}개 | 거성: {giant}개 | 초거성: {supergiant}개 | 특이천체: {exotic}개 (수동 커스텀 궤도 스테이지: {bossCustomCount}개)");
        }

        private static bool TryResolveArchetypePreset(string rawKey, out ArchetypePreset preset)
        {
            preset = default;
            if (string.IsNullOrWhiteSpace(rawKey))
            {
                return false;
            }

            string normalized = rawKey.Trim();
            if (ArchetypeAliases.TryGetValue(normalized, out string mappedKey))
            {
                normalized = mappedKey;
            }

            for (int i = 0; i < ArchetypePresets.Length; i++)
            {
                if (string.Equals(ArchetypePresets[i].Key, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    preset = ArchetypePresets[i];
                    return true;
                }
            }

            return false;
        }

        private static string ResolveArchetypeKeyFromAsset(StarArchetypeData archetype)
        {
            if (archetype == null)
            {
                return "MainSequence";
            }

            string assetName = archetype.name ?? string.Empty;
            if (assetName.StartsWith("Archetype_", StringComparison.OrdinalIgnoreCase))
            {
                string candidate = assetName.Substring("Archetype_".Length);
                if (TryResolveArchetypePreset(candidate, out ArchetypePreset matched))
                {
                    return matched.Key;
                }
            }

            return archetype.tier.ToString();
        }

        private static string BuildAsciiSlug(string catalogId, int stageNumber)
        {
            if (string.IsNullOrWhiteSpace(catalogId))
            {
                return $"Star{stageNumber:D3}";
            }

            StringBuilder sb = new StringBuilder(catalogId.Length);
            for (int i = 0; i < catalogId.Length; i++)
            {
                char c = catalogId[i];
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    sb.Append(c);
                }
            }

            if (sb.Length == 0)
            {
                return $"Star{stageNumber:D3}";
            }

            return sb.Length > 28 ? sb.ToString(0, 28) : sb.ToString();
        }

        private static string NormalizeProjectFolderPath(string path, string fallback)
        {
            string normalized = string.IsNullOrWhiteSpace(path) ? fallback : path.Trim().Replace('\\', '/').TrimEnd('/');
            return normalized.StartsWith("Assets", StringComparison.Ordinal) ? normalized : fallback;
        }

        private static string PickProjectFolder(string title, string currentFolder)
        {
            string fullCurrent = Path.GetFullPath(string.IsNullOrWhiteSpace(currentFolder) ? "Assets" : currentFolder);
            string selected = EditorUtility.OpenFolderPanel(title, fullCurrent, string.Empty);
            if (string.IsNullOrEmpty(selected))
            {
                return string.Empty;
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/');
            string normalizedSelected = Path.GetFullPath(selected).Replace('\\', '/');
            if (!normalizedSelected.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("폴더 경로 오류", "프로젝트의 Assets/ 하위 폴더를 선택해 주세요.", "확인");
                return string.Empty;
            }

            return normalizedSelected.Substring(projectRoot.Length).TrimStart('/');
        }

        private static void EnsureFolderExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string[] parts = folderPath.Split('/');
            string currentPath = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string nextPath = currentPath + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(nextPath))
                {
                    AssetDatabase.CreateFolder(currentPath, parts[i]);
                }

                currentPath = nextPath;
            }
        }

        private void AddLog(LogSeverity severity, string message)
        {
            _logs.Add(new LogEntry
            {
                Severity = severity,
                Message = message
            });
        }
    }
}
#endif
