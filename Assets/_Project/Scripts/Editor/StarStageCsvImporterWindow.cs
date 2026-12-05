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
    /// 다중 챕터 CSV 폴더(Assets/_Project/Data/CSV/Chapters/) 일괄 병합 임포트 및 단일 CSV 임포트를 지원하는
    /// Star Forger 대규모 스테이지·챕터 파이프라인 에디터 윈도우입니다.
    /// 기존 StarStageData/StarArchetypeData GUID를 보존(Upsert)하며, Dry Run 밸런스·연속성 검증,
    /// StageDatabase.chapters 자동 집계, UTF-8 BOM CSV 내보내기를 제공합니다.
    /// </summary>
    public class StarStageCsvImporterWindow : EditorWindow
    {
        private const string MenuPath = "StarForger/Stage CSV Pipeline Window";
        private const string DefaultChaptersCsvFolder = "Assets/_Project/Data/CSV/Chapters";
        private const string DefaultMasterCsvPath = "Assets/_Project/Data/CSV/StarStagesMaster.csv";
        private const string DefaultStagesFolder = "Assets/_Project/Data/Stages";
        private const string DefaultArchetypesFolder = "Assets/_Project/Data/Archetypes";
        private const string DefaultDatabasePath = "Assets/_Project/Data/StageDatabase.asset";
        private const string ChaptersMetaFileName = "ChaptersMeta.csv";

        private enum ImportSourceMode
        {
            ImportAllChapterCsvs = 0,
            SingleCsvAsset = 1
        }

        private static readonly string[] ExtendedExportHeaders =
        {
            "stageNumber",
            "chapterId",
            "regionName",
            "constellationName",
            "starName",
            "catalogId",
            "archetypeKey",
            "spectralType",
            "distanceLightYears",
            "isBossStage",
            "targetMass",
            "startingAmmo",
            "parShots",
            "planetCount",
            "launchMode",
            "gimmickTag",
            "customPlanets",
            "encyclopediaDescription",
            "starGravity",
            "starInfluenceRadius",
            "launchArcHalfAngle",
            "launchOrbitSpeedDeg",
            "launchOrbitEccentricity",
            "launchOrbitTiltDeg"
        };

        private static readonly HashSet<string> KnownGimmickTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "None",
            "ArcShield",
            "BinaryStar",
            "BlackHole",
            "Wormhole"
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

        private readonly struct ChapterPreset
        {
            public readonly string ChapterId;
            public readonly int ChapterNumber;
            public readonly string RegionName;
            public readonly string ChapterName;
            public readonly string ChapterSubtitle;
            public readonly Color ThemeColor;
            public readonly string PassiveRewardTag;

            public ChapterPreset(
                string chapterId,
                int chapterNumber,
                string regionName,
                string chapterName,
                string chapterSubtitle,
                Color themeColor,
                string passiveRewardTag)
            {
                ChapterId = chapterId;
                ChapterNumber = chapterNumber;
                RegionName = regionName;
                ChapterName = chapterName;
                ChapterSubtitle = chapterSubtitle;
                ThemeColor = themeColor;
                PassiveRewardTag = passiveRewardTag;
            }
        }

        private sealed class ParsedStageRow
        {
            public string SourceFileName;
            public int LineNumber;
            public int StageNumber;
            public string ChapterId;
            public string RegionName;
            public string ConstellationName;
            public string StarName;
            public string CatalogId;
            public string SpectralType;
            public float DistanceLightYears;
            public string ArchetypeKey;
            public ArchetypePreset ArchetypePreset;
            public bool IsBossStage;
            public string Description;
            public float CsvTargetMass;
            public int CsvStartingAmmo;
            public int CsvParShots;
            public int CsvPlanetCount;
            public float CsvStarGravity;
            public float CsvStarInfluenceRadius;
            public LaunchOriginMode? CsvLaunchMode;
            public float CsvLaunchArcHalfAngle;
            public float CsvLaunchOrbitSpeedDeg;
            public float CsvLaunchOrbitEccentricity;
            public float CsvLaunchOrbitTiltDeg;
            public string GimmickTag;
            public string RawCustomPlanets;
            public List<PlanetOrbitConfig> CustomPlanets;
            public StageBalanceGenerator.GeneratedStageBalance PreviewBalance;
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

        // 10개 기본 챕터 메타데이터 프리셋 (11챕터 이후 추가 시 자동 생성 + ChaptersMeta.csv 오버라이드 지원)
        private static readonly ChapterPreset[] BuiltinChapterPresets =
        {
            new ChapterPreset("CH01_LOCAL",    1,  "태양계 이웃",       "가까운 이웃",            "태양계에서 가장 가까운 이웃 항성과 시리우스 성계", new Color(0.30f, 0.80f, 1.00f, 1f), "CH01_STARDUST_5"),
            new ChapterPreset("CH02_ORION",    2,  "태양계 이웃",       "오리온 & 겨울 대삼각형", "겨울 밤하늘을 수놓는 거대한 청색·적색 초거성 지대", new Color(0.45f, 0.72f, 1.00f, 1f), "CH02_MASS_5"),
            new ChapterPreset("CH03_TAURUS",   3,  "우리 은하 별자리",  "황소 & 마차부자리",      "플레이아데스 산개성단과 붉은 황소의 눈 알데바란", new Color(1.00f, 0.68f, 0.32f, 1f), "CH03_SWINGBY_5"),
            new ChapterPreset("CH04_URSA",     4,  "우리 은하 별자리",  "북두칠성 & 북극성",      "북쪽 하늘의 길잡이 북두칠성과 변광 초거성 폴라리스", new Color(0.64f, 0.86f, 1.00f, 1f), "CH04_AMMO_1"),
            new ChapterPreset("CH05_CYGNUS",   5,  "우리 은하 별자리",  "백조 & 여름 대삼각형",   "은하수 위를 나는 여름 대삼각형과 최초의 블랙홀", new Color(0.52f, 0.62f, 1.00f, 1f), "CH05_SWINGBY_8"),
            new ChapterPreset("CH06_SCORPIUS", 6,  "우리 은하 별자리",  "전갈 & 궁수자리",        "은하수 중심 방향으로 빛나는 전갈의 심장 안타레스", new Color(1.00f, 0.42f, 0.34f, 1f), "CH06_MASS_8"),
            new ChapterPreset("CH07_PERSEUS",  7,  "우리 은하 별자리",  "카시오페이아 & 페르세우스", "식변광성 알골과 은하 외곽의 초대형 극대거성", new Color(0.84f, 0.54f, 1.00f, 1f), "CH07_STARDUST_10"),
            new ChapterPreset("CH08_SOUTHERN", 8,  "우리 은하 별자리",  "남십자 & 남반구 거성",   "카노푸스, 아크룩스, 폭발하는 거인 에타 카리나이", new Color(0.32f, 0.90f, 0.78f, 1f), "CH08_SWINGBY_10"),
            new ChapterPreset("CH09_CORE",     9,  "은하 중심 & 외은하", "은하 중심 & 극한 천체", "초고밀도 펄서·마그네타와 우리 은하 중심 궁수자리 A*", new Color(1.00f, 0.78f, 0.24f, 1f), "CH09_MASS_12"),
            new ChapterPreset("CH10_EXTRA",    10, "은하 중심 & 외은하", "마젤란 & 외은하 끝자락", "마젤란·안드로메다 은하를 넘어 태초의 별 에아렌델까지", new Color(0.76f, 0.40f, 1.00f, 1f), "CH10_COSMIC_MASTER")
        };

        private static readonly Color[] FallbackChapterColors =
        {
            new Color(0.30f, 0.80f, 1.00f, 1f),
            new Color(1.00f, 0.68f, 0.32f, 1f),
            new Color(0.54f, 0.64f, 1.00f, 1f),
            new Color(0.32f, 0.90f, 0.78f, 1f),
            new Color(0.84f, 0.54f, 1.00f, 1f),
            new Color(1.00f, 0.45f, 0.38f, 1f)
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
            { "초대질량 블랙홀", "BlackHole" },
            { "항성질량 블랙홀", "BlackHole" },
            { "특이천체", "NeutronStar" }
        };

        private ImportSourceMode _sourceMode = ImportSourceMode.ImportAllChapterCsvs;
        private string _chaptersCsvFolder = DefaultChaptersCsvFolder;
        private TextAsset _csvAsset;
        private string _stagesOutputFolder = DefaultStagesFolder;
        private string _archetypesFolder = DefaultArchetypesFolder;
        private StageDatabase _stageDatabase;
        private bool _cleanOrphanStageAssets = false;

        private readonly List<LogEntry> _logs = new List<LogEntry>(256);
        private Vector2 _logScrollPosition;
        private int _lastErrorCount;
        private int _lastWarningCount;
        private string _lastSummaryBanner = "기본 모드(Import All Chapter CSVs)에서 [1. CSV 데이터 검증 (Dry Run)]을 실행해 10개 챕터(100개 별)를 확인해 주세요.";

        [MenuItem(MenuPath, false, 10)]
        public static void ShowWindow()
        {
            StarStageCsvImporterWindow window = GetWindow<StarStageCsvImporterWindow>("Stage CSV Pipeline");
            window.minSize = new Vector2(680f, 620f);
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
            EditorGUILayout.LabelField("Star Forger — 다중 챕터 CSV 스테이지 자동 생성 파이프라인", titleStyle);
            EditorGUILayout.LabelField(
                "Chapters 폴더 내 모든 CSV를 파일명 순으로 병합 검증·GUID 보존 Upsert 생성하며, StageDatabase의 스테이지(1~100+) 및 챕터 메타데이터를 자동 갱신합니다.",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(6f);
        }

        private void DrawConfigurationSection()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // 임포트 모드 전환 툴바
            _sourceMode = (ImportSourceMode)GUILayout.Toolbar(
                (int)_sourceMode,
                new[] { "Import All Chapter CSVs (폴더 일괄)", "Single CSV TextAsset (단일 파일)" },
                GUILayout.Height(26f));
            EditorGUILayout.Space(6f);

            if (_sourceMode == ImportSourceMode.ImportAllChapterCsvs)
            {
                EditorGUILayout.BeginHorizontal();
                _chaptersCsvFolder = EditorGUILayout.TextField(
                    new GUIContent("챕터 CSV 폴더", "Ch01_*.csv ~ Ch10_*.csv 등 챕터별 CSV 파일이 들어 있는 폴더"),
                    _chaptersCsvFolder);
                if (GUILayout.Button("선택", GUILayout.Width(54f)))
                {
                    string picked = PickProjectFolder("챕터 CSV 폴더 선택", _chaptersCsvFolder);
                    if (!string.IsNullOrEmpty(picked))
                    {
                        _chaptersCsvFolder = picked;
                    }
                }
                if (GUILayout.Button("기본값", GUILayout.Width(58f)))
                {
                    _chaptersCsvFolder = DefaultChaptersCsvFolder;
                }
                EditorGUILayout.EndHorizontal();

                int discoveredCsvCount = CountChapterCsvFiles(_chaptersCsvFolder);
                EditorGUILayout.LabelField($"  └ 감지된 챕터 CSV 파일: {discoveredCsvCount}개 ({_chaptersCsvFolder})", EditorStyles.miniLabel);
            }
            else
            {
                EditorGUILayout.BeginHorizontal();
                _csvAsset = (TextAsset)EditorGUILayout.ObjectField(
                    new GUIContent("단일 CSV 파일", "UTF-8(BOM 유무 무관) RFC-4180 형식의 별 스테이지 CSV TextAsset"),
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
            }

            EditorGUILayout.Space(4f);

            // 스테이지 출력 폴더 경로
            EditorGUILayout.BeginHorizontal();
            _stagesOutputFolder = EditorGUILayout.TextField(
                new GUIContent("스테이지 출력 폴더", "StarStageData .asset 파일이 GUID 보존 Upsert 저장될 Assets 하위 폴더"),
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
                new GUIContent("StageDatabase", "stageNumber 오름차순 및 chapters 자동 집계 결과가 저장될 대상 에셋"),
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
            bool canRunSource = _sourceMode == ImportSourceMode.ImportAllChapterCsvs
                ? CountChapterCsvFiles(_chaptersCsvFolder) > 0
                : _csvAsset != null;

            EditorGUILayout.BeginHorizontal();

            GUI.enabled = canRunSource;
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

            if (!ParseAndValidateSources(out List<ParsedStageRow> parsedRows, out List<StarChapterData> chapters, out int errorCount, out int warningCount))
            {
                _lastErrorCount = errorCount;
                _lastWarningCount = warningCount;
                _lastSummaryBanner = $"Dry Run 실패 — 오류 {errorCount}건, 경고 {warningCount}건 (로그를 확인 후 수정하세요).";
                return;
            }

            LogValidationAnalytics(parsedRows, chapters);

            _lastErrorCount = errorCount;
            _lastWarningCount = warningCount;
            if (errorCount == 0)
            {
                _lastSummaryBanner =
                    $"Dry Run 통과! 총 {parsedRows.Count}개 스테이지 · {chapters.Count}개 챕터 유효 (오류 0건, 경고 {warningCount}건). 에셋 수정 없음.";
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

            if (!ParseAndValidateSources(out List<ParsedStageRow> parsedRows, out List<StarChapterData> aggregatedChapters, out int errorCount, out int warningCount))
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

                // 1. 기존 아키타입 로드 및 누락된 아키타입만 안전 생성 (기존 GUID·스프라이트 보존)
                Dictionary<string, StarArchetypeData> archetypeMap = LoadOrCreateNeededArchetypes(
                    archetypesFolder,
                    parsedRows,
                    out createdArchetypeCount);

                // 2. 기존 스테이지 에셋 스캔 -> stageNumber 기준 Upsert 맵 구축 (GUID 100% 보존!)
                Dictionary<int, StarStageData> existingByStageNumber = new Dictionary<int, StarStageData>(256);
                Dictionary<int, string> existingPathByStageNumber = new Dictionary<int, string>(256);
                List<string> allExistingStagePaths = new List<string>(256);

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
                        row.IsBossStage,
                        row.CsvTargetMass,
                        row.CsvStartingAmmo,
                        row.CsvParShots,
                        row.CsvPlanetCount,
                        row.CsvStarGravity,
                        row.CsvStarInfluenceRadius,
                        row.CsvLaunchMode,
                        row.CsvLaunchArcHalfAngle,
                        row.CustomPlanets,
                        row.CsvLaunchOrbitSpeedDeg,
                        row.CsvLaunchOrbitEccentricity,
                        row.CsvLaunchOrbitTiltDeg);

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
                    stageAsset.chapterId = row.ChapterId;
                    stageAsset.regionName = row.RegionName;
                    stageAsset.constellationName = row.ConstellationName;
                    stageAsset.isBossStage = row.IsBossStage;
                    stageAsset.parShots = resolved.ParShots;
                    stageAsset.gimmickTag = string.IsNullOrWhiteSpace(row.GimmickTag) ? "None" : row.GimmickTag;
                    stageAsset.archetype = archetypeAsset;
                    stageAsset.targetMassScore = resolved.TargetMassScore;
                    stageAsset.startingAmmo = resolved.StartingAmmo;
                    stageAsset.starGravityStrength = resolved.StarGravityStrength;
                    stageAsset.starInfluenceRadius = resolved.StarInfluenceRadius;
                    stageAsset.launchOriginMode = resolved.LaunchOriginMode;
                    stageAsset.launchArcHalfAngle = resolved.LaunchArcHalfAngle;
                    stageAsset.launchOrbitSpeedDeg = resolved.LaunchOrbitSpeedDeg;
                    stageAsset.launchOrbitEccentricity = resolved.LaunchOrbitEccentricity;
                    stageAsset.launchOrbitTiltDeg = resolved.LaunchOrbitTiltDeg;
                    stageAsset.planets = resolved.Planets;

                    EditorUtility.SetDirty(stageAsset);
                    upsertedStages.Add(stageAsset);
                    keptAssetPaths.Add(assetPath);
                }

                // 4. stageNumber 오름차순 정렬 및 StageDatabase (stages + chapters) 갱신
                EditorUtility.DisplayProgressBar("Star Forger CSV Pipeline", "StageDatabase 스테이지·챕터 정렬 및 저장 중...", 0.92f);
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

                if (_stageDatabase.chapters == null)
                {
                    _stageDatabase.chapters = new List<StarChapterData>(aggregatedChapters.Count);
                }
                else
                {
                    _stageDatabase.chapters.Clear();
                }

                _stageDatabase.chapters.AddRange(aggregatedChapters);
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

            LogValidationAnalytics(parsedRows, aggregatedChapters);

            _lastErrorCount = 0;
            _lastWarningCount = warningCount;
            _lastSummaryBanner =
                $"일괄 생성 완료! 총 {parsedRows.Count}개 스테이지 · {aggregatedChapters.Count}개 챕터 등록 (기존 GUID 유지 갱신 {updatedCount} / 신규 {createdCount} / 아키타입 추가 {createdArchetypeCount} / 잉여 삭제 {deletedOrphanCount} / 경고 {warningCount}건)";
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
                int planetCount = stage.planets != null ? stage.planets.Count : 0;

                rows.Add(new[]
                {
                    stage.stageNumber.ToString(CultureInfo.InvariantCulture),
                    stage.chapterId ?? string.Empty,
                    stage.regionName ?? string.Empty,
                    stage.constellationName ?? string.Empty,
                    stage.starName ?? string.Empty,
                    stage.catalogId ?? string.Empty,
                    archetypeKey,
                    stage.spectralType ?? string.Empty,
                    stage.distanceLightYears.ToString("0.####", CultureInfo.InvariantCulture),
                    stage.isBossStage ? "true" : "false",
                    stage.targetMassScore.ToString("0.##", CultureInfo.InvariantCulture),
                    stage.startingAmmo.ToString(CultureInfo.InvariantCulture),
                    stage.parShots.ToString(CultureInfo.InvariantCulture),
                    planetCount.ToString(CultureInfo.InvariantCulture),
                    stage.launchOriginMode.ToString(),
                    string.IsNullOrWhiteSpace(stage.gimmickTag) ? "None" : stage.gimmickTag,
                    customPlanets,
                    stage.encyclopediaDescription ?? string.Empty,
                    stage.starGravityStrength.ToString("0.##", CultureInfo.InvariantCulture),
                    stage.starInfluenceRadius.ToString("0.##", CultureInfo.InvariantCulture),
                    stage.launchArcHalfAngle.ToString("0.##", CultureInfo.InvariantCulture),
                    stage.launchOrbitSpeedDeg.ToString("0.##", CultureInfo.InvariantCulture),
                    stage.launchOrbitEccentricity.ToString("0.##", CultureInfo.InvariantCulture),
                    stage.launchOrbitTiltDeg.ToString("0.#", CultureInfo.InvariantCulture)
                });
            }

            CsvParser.WriteFileWithUtf8Bom(savePath, ExtendedExportHeaders, rows);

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

        private bool ParseAndValidateSources(
            out List<ParsedStageRow> parsedRows,
            out List<StarChapterData> aggregatedChapters,
            out int errorCount,
            out int warningCount)
        {
            parsedRows = new List<ParsedStageRow>(128);
            aggregatedChapters = new List<StarChapterData>(16);
            errorCount = 0;
            warningCount = 0;

            List<(string displayName, CsvParser.CsvTable table)> loadedTables = new List<(string, CsvParser.CsvTable)>(16);
            Dictionary<string, StarChapterData> metaOverrides = new Dictionary<string, StarChapterData>(StringComparer.OrdinalIgnoreCase);

            if (_sourceMode == ImportSourceMode.ImportAllChapterCsvs)
            {
                string folder = NormalizeProjectFolderPath(_chaptersCsvFolder, DefaultChaptersCsvFolder);
                if (!Directory.Exists(folder))
                {
                    AddLog(LogSeverity.Error, $"챕터 CSV 폴더가 존재하지 않습니다: {folder}");
                    errorCount++;
                    return false;
                }

                string[] files = Directory.GetFiles(folder, "*.csv", SearchOption.TopDirectoryOnly);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < files.Length; i++)
                {
                    string filePath = files[i];
                    string fileName = Path.GetFileName(filePath);

                    if (string.Equals(fileName, ChaptersMetaFileName, StringComparison.OrdinalIgnoreCase))
                    {
                        LoadChaptersMetaOverrides(filePath, metaOverrides, ref warningCount);
                        continue;
                    }

                    try
                    {
                        CsvParser.CsvTable table = CsvParser.ParseFile(filePath);
                        loadedTables.Add((fileName, table));
                        AddLog(LogSeverity.Info, $"챕터 CSV 로드: {fileName} ({table.Rows.Count}행)");
                    }
                    catch (Exception ex)
                    {
                        AddLog(LogSeverity.Error, $"{fileName} 파싱 예외: {ex.Message}");
                        errorCount++;
                    }
                }

                if (loadedTables.Count == 0)
                {
                    AddLog(LogSeverity.Error, $"폴더({folder})에 임포트할 챕터 CSV 파일이 없습니다.");
                    errorCount++;
                    return false;
                }
            }
            else
            {
                if (_csvAsset == null)
                {
                    AddLog(LogSeverity.Error, "단일 CSV TextAsset이 할당되지 않았습니다.");
                    errorCount++;
                    return false;
                }

                try
                {
                    string assetPath = AssetDatabase.GetAssetPath(_csvAsset);
                    CsvParser.CsvTable table = (!string.IsNullOrEmpty(assetPath) && File.Exists(assetPath))
                        ? CsvParser.ParseFile(assetPath)
                        : CsvParser.Parse(_csvAsset.text);
                    string fileName = !string.IsNullOrEmpty(assetPath) ? Path.GetFileName(assetPath) : _csvAsset.name;
                    loadedTables.Add((fileName, table));
                    AddLog(LogSeverity.Info, $"단일 CSV 로드: {fileName} ({table.Rows.Count}행)");
                }
                catch (Exception ex)
                {
                    AddLog(LogSeverity.Error, $"CSV 파싱 예외: {ex.Message}");
                    errorCount++;
                    return false;
                }
            }

            HashSet<int> seenStageNumbers = new HashSet<int>();
            HashSet<string> seenCatalogIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int t = 0; t < loadedTables.Count; t++)
            {
                string fileName = loadedTables[t].displayName;
                CsvParser.CsvTable table = loadedTables[t].table;

                if (table.Headers.Count == 0 || table.Rows.Count == 0)
                {
                    AddLog(LogSeverity.Warning, $"{fileName}: 헤더 또는 데이터 행이 비어 있어 건너뜁니다.");
                    warningCount++;
                    continue;
                }

                bool hasHeaderError = false;
                if (!table.HasColumn("stageNumber")) { AddLog(LogSeverity.Error, $"{fileName}: 필수 헤더 누락 'stageNumber'"); errorCount++; hasHeaderError = true; }
                if (!table.HasColumn("starName")) { AddLog(LogSeverity.Error, $"{fileName}: 필수 헤더 누락 'starName'"); errorCount++; hasHeaderError = true; }
                if (!table.HasColumn("archetypeKey", "archetype")) { AddLog(LogSeverity.Error, $"{fileName}: 필수 헤더 누락 'archetypeKey'"); errorCount++; hasHeaderError = true; }
                if (hasHeaderError)
                {
                    continue;
                }

                for (int r = 0; r < table.Rows.Count; r++)
                {
                    CsvParser.CsvRow row = table.Rows[r];
                    int line = row.LineNumber;

                    string stageNumRaw = table.GetValue(row, "stageNumber").Trim();
                    if (!int.TryParse(stageNumRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int stageNumber) || stageNumber < 1)
                    {
                        AddLog(LogSeverity.Error, $"{fileName} Line {line}: stageNumber('{stageNumRaw}')는 1 이상의 정수여야 합니다.");
                        errorCount++;
                        continue;
                    }

                    if (!seenStageNumbers.Add(stageNumber))
                    {
                        AddLog(LogSeverity.Error, $"{fileName} Line {line}: 중복된 stageNumber({stageNumber})가 발견되었습니다.");
                        errorCount++;
                        continue;
                    }

                    string starName = table.GetValue(row, "starName").Trim();
                    if (string.IsNullOrEmpty(starName))
                    {
                        AddLog(LogSeverity.Error, $"{fileName} Line {line} (Stage {stageNumber}): starName이 비어 있습니다.");
                        errorCount++;
                        continue;
                    }

                    string catalogId = table.GetValue(row, "catalogId").Trim();
                    if (string.IsNullOrEmpty(catalogId))
                    {
                        AddLog(LogSeverity.Warning, $"{fileName} Line {line} (Stage {stageNumber}, {starName}): catalogId가 비어 있습니다.");
                        warningCount++;
                    }
                    else if (!seenCatalogIds.Add(catalogId))
                    {
                        AddLog(LogSeverity.Error, $"{fileName} Line {line} (Stage {stageNumber}, {starName}): 중복된 catalogId('{catalogId}')가 발견되었습니다.");
                        errorCount++;
                    }

                    string spectralType = table.GetValue(row, "spectralType").Trim();
                    if (string.IsNullOrEmpty(spectralType))
                    {
                        AddLog(LogSeverity.Warning, $"{fileName} Line {line} (Stage {stageNumber}, {starName}): spectralType이 비어 있습니다.");
                        warningCount++;
                    }

                    float distanceLightYears = 0f;
                    string distRaw = table.GetValue(row, "distanceLightYears", "distance").Trim();
                    if (!string.IsNullOrEmpty(distRaw))
                    {
                        if (!float.TryParse(distRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out distanceLightYears) || distanceLightYears < 0f)
                        {
                            AddLog(LogSeverity.Error, $"{fileName} Line {line} (Stage {stageNumber}): distanceLightYears('{distRaw}') 숫자 파싱 실패.");
                            errorCount++;
                        }
                    }

                    string archetypeKeyRaw = table.GetValue(row, "archetypeKey", "archetype").Trim();
                    if (!TryResolveArchetypePreset(archetypeKeyRaw, out ArchetypePreset archetypePreset))
                    {
                        AddLog(
                            LogSeverity.Error,
                            $"{fileName} Line {line} (Stage {stageNumber}, {starName}): 존재하지 않는 archetypeKey('{archetypeKeyRaw}').");
                        errorCount++;
                        continue;
                    }

                    string description = table.GetValue(row, "encyclopediaDescription", "description").Trim();
                    if (string.IsNullOrEmpty(description))
                    {
                        AddLog(LogSeverity.Warning, $"{fileName} Line {line} (Stage {stageNumber}, {starName}): encyclopediaDescription이 누락되었습니다.");
                        warningCount++;
                    }
                    else if (description.Length < 12)
                    {
                        AddLog(LogSeverity.Warning, $"{fileName} Line {line} (Stage {stageNumber}, {starName}): 도감 설명이 너무 짧습니다({description.Length}자).");
                        warningCount++;
                    }

                    // 챕터 소속 및 패치 3 확장 컬럼 (구버전 14컬럼 CSV 하위 호환)
                    string chapterId = table.GetValue(row, "chapterId").Trim();
                    if (string.IsNullOrEmpty(chapterId))
                    {
                        int inferredChapterNum = ((stageNumber - 1) / 10) + 1;
                        chapterId = $"CH{inferredChapterNum:D2}_AUTO";
                    }

                    string regionName = table.GetValue(row, "regionName").Trim();
                    string constellationName = table.GetValue(row, "constellationName").Trim();

                    bool isBossStage = ParseOptionalBool(table.GetValue(row, "isBossStage"), defaultValue: stageNumber >= 10 && stageNumber % 10 == 0);

                    float csvTargetMass = ParseOptionalFloat(table.GetValue(row, "targetMass", "targetMassScore"), fileName, line, stageNumber, "targetMass", ref errorCount);
                    int csvStartingAmmo = ParseOptionalInt(table.GetValue(row, "startingAmmo"), fileName, line, stageNumber, "startingAmmo", ref errorCount);
                    int csvParShots = ParseOptionalInt(table.GetValue(row, "parShots"), fileName, line, stageNumber, "parShots", ref errorCount);
                    int csvPlanetCount = ParseOptionalInt(table.GetValue(row, "planetCount"), fileName, line, stageNumber, "planetCount", ref errorCount);
                    float csvStarGravity = ParseOptionalFloat(table.GetValue(row, "starGravity", "starGravityStrength"), fileName, line, stageNumber, "starGravity", ref errorCount);
                    float csvStarInfluence = ParseOptionalFloat(table.GetValue(row, "starInfluenceRadius"), fileName, line, stageNumber, "starInfluenceRadius", ref errorCount);
                    float csvLaunchArc = ParseOptionalFloat(table.GetValue(row, "launchArcHalfAngle"), fileName, line, stageNumber, "launchArcHalfAngle", ref errorCount);
                    float csvLaunchOrbitSpeed = ParseOptionalSignedFloat(table.GetValue(row, "launchOrbitSpeedDeg", "orbitSpeedDeg"), fileName, line, stageNumber, "launchOrbitSpeedDeg", -35f, 35f, ref errorCount);
                    float csvLaunchOrbitEccentricity = ParseOptionalFloat(table.GetValue(row, "launchOrbitEccentricity", "orbitEccentricity"), fileName, line, stageNumber, "launchOrbitEccentricity", ref errorCount);
                    if (csvLaunchOrbitEccentricity > 0.55f)
                    {
                        AddLog(LogSeverity.Warning, $"{fileName} Line {line} (Stage {stageNumber}): launchOrbitEccentricity({csvLaunchOrbitEccentricity:0.00})가 상한(0.55)을 초과해 0.55로 클램핑됩니다.");
                        warningCount++;
                    }
                    float csvLaunchOrbitTilt = ParseOptionalTiltDeg(table.GetValue(row, "launchOrbitTiltDeg", "orbitTiltDeg"), fileName, line, stageNumber, ref errorCount);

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
                            AddLog(LogSeverity.Error, $"{fileName} Line {line} (Stage {stageNumber}): 알 수 없는 launchMode('{launchModeRaw}').");
                            errorCount++;
                        }
                    }

                    string gimmickTag = table.GetValue(row, "gimmickTag").Trim();
                    if (string.IsNullOrEmpty(gimmickTag))
                    {
                        gimmickTag = "None";
                    }
                    else if (!KnownGimmickTags.Contains(gimmickTag))
                    {
                        AddLog(LogSeverity.Warning, $"{fileName} Line {line} (Stage {stageNumber}, {starName}): 미등록 gimmickTag('{gimmickTag}'). 표준 태그: None, ArcShield, BinaryStar, BlackHole, Wormhole");
                        warningCount++;
                    }

                    string rawCustomPlanets = table.GetValue(row, "customPlanets").Trim();
                    List<PlanetOrbitConfig> customPlanets = null;
                    if (!string.IsNullOrEmpty(rawCustomPlanets))
                    {
                        if (!StageBalanceGenerator.TryParseCustomPlanets(rawCustomPlanets, stageNumber, out customPlanets, out string planetErr))
                        {
                            AddLog(LogSeverity.Error, $"{fileName} Line {line} (Stage {stageNumber}, {starName}) customPlanets 파싱 실패: {planetErr}");
                            errorCount++;
                        }
                    }
                    else if (isBossStage)
                    {
                        AddLog(LogSeverity.Warning, $"{fileName} Line {line} (Stage {stageNumber}, {starName}): 보스 스테이지(isBossStage=true)이지만 customPlanets가 비어 있어 자동 생성 궤도가 적용됩니다.");
                        warningCount++;
                    }

                    StageBalanceGenerator.GeneratedStageBalance preview = StageBalanceGenerator.ResolveStageBalance(
                        stageNumber,
                        archetypePreset.Tier,
                        archetypePreset.DefaultBaseScale,
                        isBossStage,
                        csvTargetMass,
                        csvStartingAmmo,
                        csvParShots,
                        csvPlanetCount,
                        csvStarGravity,
                        csvStarInfluence,
                        csvLaunchMode,
                        csvLaunchArc,
                        customPlanets,
                        csvLaunchOrbitSpeed,
                        csvLaunchOrbitEccentricity,
                        csvLaunchOrbitTilt);

                    if (StageBalanceGenerator.HasOrbitOverlapOrBoundWarning(preview.Planets, out string orbitWarn))
                    {
                        AddLog(LogSeverity.Warning, $"{fileName} Line {line} (Stage {stageNumber}, {starName}): {orbitWarn}");
                        warningCount++;
                    }

                    if (!StageBalanceGenerator.ValidateStageFeasibility(preview.TargetMassScore, preview.StartingAmmo, preview.ParShots, out string balanceWarn))
                    {
                        AddLog(LogSeverity.Warning, $"{fileName} Line {line} (Stage {stageNumber}, {starName}) 밸런스 경고: {balanceWarn}");
                        warningCount++;
                    }

                    parsedRows.Add(new ParsedStageRow
                    {
                        SourceFileName = fileName,
                        LineNumber = line,
                        StageNumber = stageNumber,
                        ChapterId = chapterId,
                        RegionName = regionName,
                        ConstellationName = constellationName,
                        StarName = starName,
                        CatalogId = catalogId,
                        SpectralType = spectralType,
                        DistanceLightYears = distanceLightYears,
                        ArchetypeKey = archetypePreset.Key,
                        ArchetypePreset = archetypePreset,
                        IsBossStage = isBossStage,
                        Description = description,
                        CsvTargetMass = csvTargetMass,
                        CsvStartingAmmo = csvStartingAmmo,
                        CsvParShots = csvParShots,
                        CsvPlanetCount = csvPlanetCount,
                        CsvStarGravity = csvStarGravity,
                        CsvStarInfluenceRadius = csvStarInfluence,
                        CsvLaunchMode = csvLaunchMode,
                        CsvLaunchArcHalfAngle = csvLaunchArc,
                        CsvLaunchOrbitSpeedDeg = csvLaunchOrbitSpeed,
                        CsvLaunchOrbitEccentricity = csvLaunchOrbitEccentricity,
                        CsvLaunchOrbitTiltDeg = csvLaunchOrbitTilt,
                        GimmickTag = gimmickTag,
                        RawCustomPlanets = rawCustomPlanets,
                        CustomPlanets = customPlanets,
                        PreviewBalance = preview
                    });
                }
            }

            if (parsedRows.Count == 0)
            {
                AddLog(LogSeverity.Error, "유효하게 파싱된 스테이지 행이 없습니다.");
                errorCount++;
                return false;
            }

            // stageNumber 오름차순 정렬 후 1..N 연속성(누락 번호) 검사
            parsedRows.Sort((a, b) => a.StageNumber.CompareTo(b.StageNumber));
            int maxStageNumber = parsedRows[parsedRows.Count - 1].StageNumber;
            List<int> missingNumbers = new List<int>();
            for (int n = 1; n <= maxStageNumber; n++)
            {
                if (!seenStageNumbers.Contains(n))
                {
                    missingNumbers.Add(n);
                }
            }

            if (missingNumbers.Count > 0)
            {
                string sample = missingNumbers.Count <= 10
                    ? string.Join(", ", missingNumbers)
                    : $"{string.Join(", ", missingNumbers.GetRange(0, 10))} 외 {missingNumbers.Count - 10}개";
                AddLog(LogSeverity.Warning, $"스테이지 번호 1~{maxStageNumber} 연속성 누락 감지 ({missingNumbers.Count}개): {sample}");
                warningCount++;
            }

            // 챕터 메타데이터 자동 집계
            aggregatedChapters = AggregateChaptersFromRows(parsedRows, metaOverrides);
            return true;
        }

        private List<StarChapterData> AggregateChaptersFromRows(
            List<ParsedStageRow> sortedRows,
            Dictionary<string, StarChapterData> metaOverrides)
        {
            Dictionary<string, StarChapterData> chapterMap = new Dictionary<string, StarChapterData>(StringComparer.OrdinalIgnoreCase);
            List<StarChapterData> chapters = new List<StarChapterData>(16);

            for (int i = 0; i < sortedRows.Count; i++)
            {
                ParsedStageRow row = sortedRows[i];
                if (!chapterMap.TryGetValue(row.ChapterId, out StarChapterData chapter))
                {
                    chapter = CreateChapterMetadata(row, chapters.Count + 1, metaOverrides);
                    chapterMap.Add(row.ChapterId, chapter);
                    chapters.Add(chapter);
                }
                else
                {
                    if (row.StageNumber < chapter.startStageNumber)
                    {
                        chapter.startStageNumber = row.StageNumber;
                    }
                    if (row.StageNumber > chapter.endStageNumber)
                    {
                        chapter.endStageNumber = row.StageNumber;
                    }
                    if (string.IsNullOrEmpty(chapter.regionName) && !string.IsNullOrEmpty(row.RegionName))
                    {
                        chapter.regionName = row.RegionName;
                    }
                }
            }

            chapters.Sort((a, b) =>
            {
                int cmp = a.chapterNumber.CompareTo(b.chapterNumber);
                return cmp != 0 ? cmp : a.startStageNumber.CompareTo(b.startStageNumber);
            });

            return chapters;
        }

        private static StarChapterData CreateChapterMetadata(
            ParsedStageRow firstRow,
            int fallbackOrder,
            Dictionary<string, StarChapterData> metaOverrides)
        {
            if (metaOverrides != null && metaOverrides.TryGetValue(firstRow.ChapterId, out StarChapterData meta))
            {
                return new StarChapterData
                {
                    chapterId = firstRow.ChapterId,
                    chapterNumber = meta.chapterNumber > 0 ? meta.chapterNumber : ParseChapterNumberFromId(firstRow.ChapterId, fallbackOrder),
                    regionName = !string.IsNullOrEmpty(meta.regionName) ? meta.regionName : firstRow.RegionName,
                    chapterName = !string.IsNullOrEmpty(meta.chapterName) ? meta.chapterName : firstRow.ConstellationName,
                    chapterSubtitle = meta.chapterSubtitle ?? string.Empty,
                    themeColor = meta.themeColor,
                    startStageNumber = firstRow.StageNumber,
                    endStageNumber = firstRow.StageNumber,
                    passiveRewardTag = meta.passiveRewardTag ?? string.Empty
                };
            }

            for (int i = 0; i < BuiltinChapterPresets.Length; i++)
            {
                ChapterPreset preset = BuiltinChapterPresets[i];
                if (string.Equals(preset.ChapterId, firstRow.ChapterId, StringComparison.OrdinalIgnoreCase))
                {
                    return new StarChapterData
                    {
                        chapterId = preset.ChapterId,
                        chapterNumber = preset.ChapterNumber,
                        regionName = !string.IsNullOrEmpty(firstRow.RegionName) ? firstRow.RegionName : preset.RegionName,
                        chapterName = preset.ChapterName,
                        chapterSubtitle = preset.ChapterSubtitle,
                        themeColor = preset.ThemeColor,
                        startStageNumber = firstRow.StageNumber,
                        endStageNumber = firstRow.StageNumber,
                        passiveRewardTag = preset.PassiveRewardTag
                    };
                }
            }

            int parsedNum = ParseChapterNumberFromId(firstRow.ChapterId, fallbackOrder);
            string resolvedRegion = !string.IsNullOrEmpty(firstRow.RegionName) ? firstRow.RegionName : "심우주 확장 구역";
            string resolvedName = !string.IsNullOrEmpty(firstRow.ConstellationName) ? firstRow.ConstellationName : $"챕터 {parsedNum:D2}";
            Color fallbackColor = FallbackChapterColors[(Mathf.Max(1, parsedNum) - 1) % FallbackChapterColors.Length];

            return new StarChapterData
            {
                chapterId = firstRow.ChapterId,
                chapterNumber = parsedNum,
                regionName = resolvedRegion,
                chapterName = resolvedName,
                chapterSubtitle = $"{resolvedRegion} · {resolvedName} 항성계 탐사",
                themeColor = fallbackColor,
                startStageNumber = firstRow.StageNumber,
                endStageNumber = firstRow.StageNumber,
                passiveRewardTag = $"{firstRow.ChapterId.ToUpperInvariant()}_REWARD"
            };
        }

        private static int ParseChapterNumberFromId(string chapterId, int fallbackOrder)
        {
            if (string.IsNullOrEmpty(chapterId))
            {
                return fallbackOrder;
            }

            int start = -1;
            int end = -1;
            for (int i = 0; i < chapterId.Length; i++)
            {
                if (char.IsDigit(chapterId[i]))
                {
                    if (start < 0) start = i;
                    end = i;
                }
                else if (start >= 0)
                {
                    break;
                }
            }

            if (start >= 0 && end >= start
                && int.TryParse(chapterId.Substring(start, end - start + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int num)
                && num > 0)
            {
                return num;
            }

            return fallbackOrder;
        }

        private void LoadChaptersMetaOverrides(string metaCsvPath, Dictionary<string, StarChapterData> targetMap, ref int warningCount)
        {
            try
            {
                CsvParser.CsvTable table = CsvParser.ParseFile(metaCsvPath);
                for (int i = 0; i < table.Rows.Count; i++)
                {
                    CsvParser.CsvRow row = table.Rows[i];
                    string id = table.GetValue(row, "chapterId").Trim();
                    if (string.IsNullOrEmpty(id))
                    {
                        continue;
                    }

                    int.TryParse(table.GetValue(row, "chapterNumber").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int num);
                    Color color = FallbackChapterColors[i % FallbackChapterColors.Length];
                    string colRaw = table.GetValue(row, "themeColor").Trim();
                    if (!string.IsNullOrEmpty(colRaw))
                    {
                        ColorUtility.TryParseHtmlString(colRaw.StartsWith("#") ? colRaw : "#" + colRaw, out color);
                    }

                    targetMap[id] = new StarChapterData
                    {
                        chapterId = id,
                        chapterNumber = num,
                        regionName = table.GetValue(row, "regionName").Trim(),
                        chapterName = table.GetValue(row, "chapterName").Trim(),
                        chapterSubtitle = table.GetValue(row, "chapterSubtitle").Trim(),
                        themeColor = color,
                        passiveRewardTag = table.GetValue(row, "passiveRewardTag").Trim()
                    };
                }

                AddLog(LogSeverity.Info, $"{ChaptersMetaFileName} 메타데이터 {targetMap.Count}개 챕터 오버라이드 로드");
            }
            catch (Exception ex)
            {
                AddLog(LogSeverity.Warning, $"{ChaptersMetaFileName} 로드 실패(기본 프리셋 사용): {ex.Message}");
                warningCount++;
            }
        }

        private void LogValidationAnalytics(List<ParsedStageRow> parsedRows, List<StarChapterData> chapters)
        {
            int dwarf = 0;
            int mainSeq = 0;
            int giant = 0;
            int supergiant = 0;
            int exotic = 0;
            int bossCount = 0;
            int customCount = 0;

            float minMass = float.MaxValue;
            float maxMass = 0f;
            int minPar = int.MaxValue;
            int maxPar = 0;
            int feasibleCount = 0;

            Dictionary<string, int> gimmickCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<LaunchOriginMode, int> launchModeCounts = new Dictionary<LaunchOriginMode, int>();

            for (int i = 0; i < parsedRows.Count; i++)
            {
                ParsedStageRow row = parsedRows[i];
                if (row.IsBossStage) bossCount++;
                if (row.CustomPlanets != null && row.CustomPlanets.Count > 0) customCount++;

                float mass = row.PreviewBalance.TargetMassScore;
                int par = row.PreviewBalance.ParShots;
                if (mass < minMass) minMass = mass;
                if (mass > maxMass) maxMass = mass;
                if (par < minPar) minPar = par;
                if (par > maxPar) maxPar = par;
                if (StageBalanceGenerator.ValidateStageFeasibility(mass, row.PreviewBalance.StartingAmmo, par, out _))
                {
                    feasibleCount++;
                }

                LaunchOriginMode resolvedLaunchMode = row.PreviewBalance.LaunchOriginMode;
                if (!launchModeCounts.TryGetValue(resolvedLaunchMode, out int lmCount)) lmCount = 0;
                launchModeCounts[resolvedLaunchMode] = lmCount + 1;

                string gTag = string.IsNullOrEmpty(row.GimmickTag) ? "None" : row.GimmickTag;
                if (!gimmickCounts.TryGetValue(gTag, out int gCount)) gCount = 0;
                gimmickCounts[gTag] = gCount + 1;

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
                $"도감 5대 분류 분포 — 왜성: {dwarf} | 주계열성: {mainSeq} | 거성: {giant} | 초거성: {supergiant} | 특이천체: {exotic} (총 {parsedRows.Count}개)");
            AddLog(
                LogSeverity.Info,
                $"밸런스 리포트 (UpgradeManager 최대 강화 기준) — 클리어 가능성 통과: {feasibleCount}/{parsedRows.Count} | targetMass: {minMass:0}~{maxMass:0} | parShots: {minPar}~{maxPar}발 | 보스: {bossCount}개 (커스텀 궤도 {customCount}개)");

            StringBuilder gimmickSb = new StringBuilder("패치 3 기믹 태깅 현황 — ");
            bool firstGimmick = true;
            foreach (KeyValuePair<string, int> kv in gimmickCounts)
            {
                if (!firstGimmick) gimmickSb.Append(" | ");
                gimmickSb.Append(kv.Key).Append(": ").Append(kv.Value);
                firstGimmick = false;
            }
            AddLog(LogSeverity.Info, gimmickSb.ToString());

            launchModeCounts.TryGetValue(LaunchOriginMode.FixedCenter, out int fixedCnt);
            launchModeCounts.TryGetValue(LaunchOriginMode.ShiftOnShot, out int shiftCnt);
            launchModeCounts.TryGetValue(LaunchOriginMode.PendulumOrbit, out int pendCnt);
            launchModeCounts.TryGetValue(LaunchOriginMode.FullOrbit, out int fullCnt);
            launchModeCounts.TryGetValue(LaunchOriginMode.EllipticalOrbit, out int ellipticalCnt);
            AddLog(
                LogSeverity.Info,
                $"동적 발사대 분포 — FixedCenter: {fixedCnt} | ShiftOnShot: {shiftCnt} | PendulumOrbit: {pendCnt} | FullOrbit(원형 360°): {fullCnt} | EllipticalOrbit(타원 360°): {ellipticalCnt}");

            StringBuilder chapterSb = new StringBuilder($"집계된 챕터 ({chapters.Count}개): ");
            for (int c = 0; c < chapters.Count; c++)
            {
                if (c > 0) chapterSb.Append(", ");
                StarChapterData ch = chapters[c];
                chapterSb.Append($"Ch.{ch.chapterNumber:D2} {ch.chapterName}({ch.startStageNumber}~{ch.endStageNumber})");
            }
            AddLog(LogSeverity.Info, chapterSb.ToString());
        }

        private float ParseOptionalFloat(string raw, string fileName, int line, int stageNumber, string fieldName, ref int errorCount)
        {
            string trimmed = raw != null ? raw.Trim() : string.Empty;
            if (string.IsNullOrEmpty(trimmed))
            {
                return 0f;
            }

            if (!float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) || parsed < 0f)
            {
                AddLog(LogSeverity.Error, $"{fileName} Line {line} (Stage {stageNumber}): {fieldName}('{trimmed}')는 0 이상의 숫자여야 합니다.");
                errorCount++;
                return 0f;
            }

            return parsed;
        }

        private float ParseOptionalSignedFloat(
            string raw,
            string fileName,
            int line,
            int stageNumber,
            string fieldName,
            float minAllowed,
            float maxAllowed,
            ref int errorCount)
        {
            string trimmed = raw != null ? raw.Trim() : string.Empty;
            if (string.IsNullOrEmpty(trimmed))
            {
                return 0f;
            }

            if (!float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                || parsed < minAllowed
                || parsed > maxAllowed)
            {
                AddLog(
                    LogSeverity.Error,
                    $"{fileName} Line {line} (Stage {stageNumber}): {fieldName}('{trimmed}')는 {minAllowed:0.#} ~ {maxAllowed:0.#} 범위의 숫자여야 합니다.");
                errorCount++;
                return 0f;
            }

            return parsed;
        }

        private float ParseOptionalTiltDeg(string raw, string fileName, int line, int stageNumber, ref int errorCount)
        {
            string trimmed = raw != null ? raw.Trim() : string.Empty;
            if (string.IsNullOrEmpty(trimmed))
            {
                return -1f;
            }

            if (!float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                || parsed < 0f
                || parsed > 360f)
            {
                AddLog(
                    LogSeverity.Error,
                    $"{fileName} Line {line} (Stage {stageNumber}): launchOrbitTiltDeg('{trimmed}')는 0 ~ 360 범위의 각도여야 합니다.");
                errorCount++;
                return -1f;
            }

            return parsed;
        }

        private int ParseOptionalInt(string raw, string fileName, int line, int stageNumber, string fieldName, ref int errorCount)
        {
            string trimmed = raw != null ? raw.Trim() : string.Empty;
            if (string.IsNullOrEmpty(trimmed))
            {
                return 0;
            }

            if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) || parsed < 0)
            {
                AddLog(LogSeverity.Error, $"{fileName} Line {line} (Stage {stageNumber}): {fieldName}('{trimmed}')는 0 이상의 정수여야 합니다.");
                errorCount++;
                return 0;
            }

            return parsed;
        }

        private static bool ParseOptionalBool(string raw, bool defaultValue)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return defaultValue;
            }

            string normalized = raw.Trim();
            if (string.Equals(normalized, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalized, "1", StringComparison.Ordinal)
                || string.Equals(normalized, "yes", StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalized, "y", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(normalized, "false", StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalized, "0", StringComparison.Ordinal)
                || string.Equals(normalized, "no", StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalized, "n", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return defaultValue;
        }

        private Dictionary<string, StarArchetypeData> LoadOrCreateNeededArchetypes(
            string archetypesFolder,
            List<ParsedStageRow> parsedRows,
            out int createdCount)
        {
            createdCount = 0;
            Dictionary<string, StarArchetypeData> result = new Dictionary<string, StarArchetypeData>(StringComparer.OrdinalIgnoreCase);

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

        private static int CountChapterCsvFiles(string folderPath)
        {
            string normalized = NormalizeProjectFolderPath(folderPath, DefaultChaptersCsvFolder);
            if (!Directory.Exists(normalized))
            {
                return 0;
            }

            string[] files = Directory.GetFiles(normalized, "*.csv", SearchOption.TopDirectoryOnly);
            int count = 0;
            for (int i = 0; i < files.Length; i++)
            {
                if (!string.Equals(Path.GetFileName(files[i]), ChaptersMetaFileName, StringComparison.OrdinalIgnoreCase))
                {
                    count++;
                }
            }

            return count;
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
