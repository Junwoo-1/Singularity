#if UNITY_EDITOR
using System.Collections.Generic;
using StarForger.Data;
using UnityEditor;
using UnityEngine;

namespace StarForger.Editor
{
    /// <summary>
    /// 알파 테스트용 천체 유형 프리셋(StarArchetypeData), 실제 우주 별 스테이지 5종(StarStageData),
    /// 그리고 이를 묶는 StageDatabase 에셋을 원클릭으로 생성/갱신하는 에디터 도구입니다.
    /// </summary>
    public static class AlphaStageGenerator
    {
        private const string DataRootPath = "Assets/_Project/Data";
        private const string ArchetypesFolderPath = DataRootPath + "/Archetypes";
        private const string StagesFolderPath = DataRootPath + "/Stages";
        private const string DatabaseAssetPath = DataRootPath + "/StageDatabase.asset";

        [MenuItem("StarForger/Legacy/Generate Alpha 5 Stages", false, 500)]
        public static void GenerateAlphaStages()
        {
            EnsureFolderExists(DataRootPath);
            EnsureFolderExists(ArchetypesFolderPath);
            EnsureFolderExists(StagesFolderPath);

            // 1. 천체 유형별 공유 프리셋(Archetype) 생성 (카메라 가로 폭 10.0 기준 줌아웃 스케일)
            CreateOrUpdateArchetype(
                "Archetype_Protostar.asset",
                StarEvolutionTier.Protostar,
                "원시성",
                new Color(1f, 0.58f, 0.25f, 1f),
                0.62f);

            StarArchetypeData redDwarf = CreateOrUpdateArchetype(
                "Archetype_RedDwarf.asset",
                StarEvolutionTier.RedDwarf,
                "적색왜성",
                new Color(1f, 0.38f, 0.24f, 1f),
                0.66f);

            StarArchetypeData mainSequence = CreateOrUpdateArchetype(
                "Archetype_MainSequence.asset",
                StarEvolutionTier.MainSequence,
                "주계열성",
                new Color(1f, 0.85f, 0.35f, 1f),
                0.76f);

            CreateOrUpdateArchetype(
                "Archetype_Subgiant.asset",
                StarEvolutionTier.Subgiant,
                "준거성",
                new Color(1f, 0.78f, 0.48f, 1f),
                0.84f);

            CreateOrUpdateArchetype(
                "Archetype_RedGiant.asset",
                StarEvolutionTier.RedGiant,
                "적색거성",
                new Color(1f, 0.34f, 0.16f, 1f),
                0.90f);

            StarArchetypeData supergiant = CreateOrUpdateArchetype(
                "Archetype_Supergiant.asset",
                StarEvolutionTier.Supergiant,
                "초거성",
                new Color(1f, 0.26f, 0.15f, 1f),
                0.96f);

            StarArchetypeData whiteDwarf = CreateOrUpdateArchetype(
                "Archetype_WhiteDwarf.asset",
                StarEvolutionTier.WhiteDwarf,
                "백색왜성",
                new Color(0.75f, 0.92f, 1f, 1f),
                0.46f);

            CreateOrUpdateArchetype(
                "Archetype_NeutronStar.asset",
                StarEvolutionTier.NeutronStar,
                "중성자별",
                new Color(0.55f, 0.82f, 1f, 1f),
                0.38f);

            // 2. 실제 우주 유명 별 5종 스테이지 생성
            List<StarStageData> generatedStages = new List<StarStageData>(5)
            {
                CreateStage01ProximaCentauri(redDwarf),
                CreateStage02AlphaCentauriA(mainSequence),
                CreateStage03SiriusA(mainSequence),
                CreateStage04Betelgeuse(supergiant),
                CreateStage05SiriusB(whiteDwarf)
            };

            // 3. StageDatabase 에셋 연결 및 저장
            StageDatabase database = LoadOrCreateAsset<StageDatabase>(DatabaseAssetPath);
            if (database.stages == null)
            {
                database.stages = new List<StarStageData>(generatedStages.Count);
            }
            else
            {
                database.stages.Clear();
            }

            database.stages.AddRange(generatedStages);
            EditorUtility.SetDirty(database);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = database;
            EditorGUIUtility.PingObject(database);

            Debug.Log($"[AlphaStageGenerator] 알파 5스테이지 및 Archetype 에셋 생성 완료: {DatabaseAssetPath}");
        }

        private static StarStageData CreateStage01ProximaCentauri(StarArchetypeData archetype)
        {
            StarStageData stage = LoadOrCreateAsset<StarStageData>(StagesFolderPath + "/Stage_01_ProximaCentauri.asset");
            stage.stageNumber = 1;
            stage.starName = "프록시마 센타우리";
            stage.catalogId = "Alpha Centauri C";
            stage.spectralType = "M5.5Ve";
            stage.distanceLightYears = 4.2465f;
            stage.encyclopediaDescription =
                "태양계에서 가장 가까운 이웃 항성으로, 작고 어두운 적색왜성입니다. " +
                "질량은 태양의 약 12% 수준이지만 활발한 플레어 활동이 관측되며 외계 행성 프록시마 b를 거느리고 있습니다.";
            stage.archetype = archetype;
            stage.targetMassScore = 40f;
            stage.startingAmmo = 6;
            stage.starGravityStrength = 48f;
            stage.starInfluenceRadius = 10.5f;
            stage.launchOriginMode = LaunchOriginMode.FixedCenter;
            stage.launchArcHalfAngle = 0f;

            stage.planets = new List<PlanetOrbitConfig>
            {
                new PlanetOrbitConfig
                {
                    orbitRadius = 2.15f,
                    angularSpeed = 72f,
                    initialAngle = 250f,
                    gravityStrength = 14.0f,
                    influenceRadius = 3.2f,
                    planetScale = 0.36f,
                    planetColor = new Color(0.52f, 0.78f, 0.96f, 1f)
                }
            };

            EditorUtility.SetDirty(stage);
            return stage;
        }

        private static StarStageData CreateStage02AlphaCentauriA(StarArchetypeData archetype)
        {
            StarStageData stage = LoadOrCreateAsset<StarStageData>(StagesFolderPath + "/Stage_02_AlphaCentauriA.asset");
            stage.stageNumber = 2;
            stage.starName = "알파 센타우리 A";
            stage.catalogId = "Alpha Centauri A";
            stage.spectralType = "G2V";
            stage.distanceLightYears = 4.344f;
            stage.encyclopediaDescription =
                "태양과 같은 G2V 분광형의 주계열성으로, 반지름과 질량이 태양보다 조금 더 큰 밝은 항성입니다. " +
                "알파 센타우리 삼중성계의 주성으로서 안정적인 중력장을 형성합니다.";
            stage.archetype = archetype;
            stage.targetMassScore = 60f;
            stage.startingAmmo = 8;
            stage.starGravityStrength = 60f;
            stage.starInfluenceRadius = 11.0f;
            stage.launchOriginMode = LaunchOriginMode.ShiftOnShot;
            stage.launchArcHalfAngle = 28f;

            stage.planets = new List<PlanetOrbitConfig>
            {
                new PlanetOrbitConfig
                {
                    orbitRadius = 2.00f,
                    angularSpeed = 88f,
                    initialAngle = 235f,
                    gravityStrength = 15.5f,
                    influenceRadius = 3.3f,
                    planetScale = 0.32f,
                    planetColor = new Color(0.42f, 0.72f, 0.98f, 1f)
                },
                new PlanetOrbitConfig
                {
                    orbitRadius = 3.35f,
                    angularSpeed = -64f,
                    initialAngle = 55f,
                    gravityStrength = 17.5f,
                    influenceRadius = 3.6f,
                    planetScale = 0.36f,
                    planetColor = new Color(0.65f, 0.62f, 0.95f, 1f)
                }
            };

            EditorUtility.SetDirty(stage);
            return stage;
        }

        private static StarStageData CreateStage03SiriusA(StarArchetypeData archetype)
        {
            StarStageData stage = LoadOrCreateAsset<StarStageData>(StagesFolderPath + "/Stage_03_SiriusA.asset");
            stage.stageNumber = 3;
            stage.starName = "시리우스 A";
            stage.catalogId = "Alpha Canis Majoris A";
            stage.spectralType = "A1V";
            stage.distanceLightYears = 8.6f;
            stage.encyclopediaDescription =
                "밤하늘에서 가장 밝게 빛나는 큰개자리의 으뜸별입니다. " +
                "태양 질량의 약 2배에 달하는 뜨거운 A형 주계열성으로, 강한 인력과 교차 공전하는 행성들이 특징입니다.";
            stage.archetype = archetype;
            stage.targetMassScore = 70f;
            stage.startingAmmo = 9;
            stage.starGravityStrength = 78f;
            stage.starInfluenceRadius = 11.5f;
            stage.launchOriginMode = LaunchOriginMode.ShiftOnShot;
            stage.launchArcHalfAngle = 32f;

            stage.planets = new List<PlanetOrbitConfig>
            {
                new PlanetOrbitConfig
                {
                    orbitRadius = 2.00f,
                    angularSpeed = 112f,
                    initialAngle = 45f,
                    gravityStrength = 18.0f,
                    influenceRadius = 3.4f,
                    planetScale = 0.32f,
                    planetColor = new Color(0.45f, 0.88f, 0.92f, 1f)
                },
                new PlanetOrbitConfig
                {
                    orbitRadius = 3.35f,
                    angularSpeed = -90f,
                    initialAngle = 225f,
                    gravityStrength = 20.0f,
                    influenceRadius = 3.7f,
                    planetScale = 0.36f,
                    planetColor = new Color(0.92f, 0.64f, 0.42f, 1f)
                }
            };

            EditorUtility.SetDirty(stage);
            return stage;
        }

        private static StarStageData CreateStage04Betelgeuse(StarArchetypeData archetype)
        {
            StarStageData stage = LoadOrCreateAsset<StarStageData>(StagesFolderPath + "/Stage_04_Betelgeuse.asset");
            stage.stageNumber = 4;
            stage.starName = "베텔게우스";
            stage.catalogId = "Alpha Orionis";
            stage.spectralType = "M1-M2 Ia-ab";
            stage.distanceLightYears = 548f;
            stage.encyclopediaDescription =
                "오리온자리의 어깨를 빛내는 거대한 적색초거성입니다. " +
                "반지름이 태양의 수백 배에 달해 거대한 몸집을 자랑하며, 3중 공전 궤도를 피해 정교하게 운석을 안착시켜야 합니다.";
            stage.archetype = archetype;
            stage.targetMassScore = 90f;
            stage.startingAmmo = 11;
            stage.starGravityStrength = 72f;
            stage.starInfluenceRadius = 12.0f;
            stage.launchOriginMode = LaunchOriginMode.ShiftOnShot;
            stage.launchArcHalfAngle = 34f;

            stage.planets = new List<PlanetOrbitConfig>
            {
                new PlanetOrbitConfig
                {
                    orbitRadius = 1.75f,
                    angularSpeed = 102f,
                    initialAngle = 0f,
                    gravityStrength = 16.0f,
                    influenceRadius = 3.2f,
                    planetScale = 0.30f,
                    planetColor = new Color(0.52f, 0.82f, 0.96f, 1f)
                },
                new PlanetOrbitConfig
                {
                    orbitRadius = 3.00f,
                    angularSpeed = -82f,
                    initialAngle = 120f,
                    gravityStrength = 18.0f,
                    influenceRadius = 3.5f,
                    planetScale = 0.33f,
                    planetColor = new Color(0.75f, 0.65f, 0.98f, 1f)
                },
                new PlanetOrbitConfig
                {
                    orbitRadius = 4.28f,
                    angularSpeed = 66f,
                    initialAngle = 240f,
                    gravityStrength = 20.0f,
                    influenceRadius = 3.7f,
                    planetScale = 0.35f,
                    planetColor = new Color(0.96f, 0.58f, 0.42f, 1f)
                }
            };

            EditorUtility.SetDirty(stage);
            return stage;
        }

        private static StarStageData CreateStage05SiriusB(StarArchetypeData archetype)
        {
            StarStageData stage = LoadOrCreateAsset<StarStageData>(StagesFolderPath + "/Stage_05_SiriusB.asset");
            stage.stageNumber = 5;
            stage.starName = "시리우스 B";
            stage.catalogId = "Alpha Canis Majoris B";
            stage.spectralType = "DA2";
            stage.distanceLightYears = 8.6f;
            stage.encyclopediaDescription =
                "시리우스 A의 짝별이자 지구에서 가장 가까운 고밀도 백색왜성입니다. " +
                "크기는 지구와 비슷할 만큼 작지만 태양과 맞먹는 질량이 압축되어 있어 극도로 강한 중력 스윙바이가 요구됩니다.";
            stage.archetype = archetype;
            stage.targetMassScore = 80f;
            stage.startingAmmo = 10;
            stage.starGravityStrength = 115f;
            stage.starInfluenceRadius = 12.5f;
            stage.launchOriginMode = LaunchOriginMode.PendulumOrbit;
            stage.launchArcHalfAngle = 32f;

            stage.planets = new List<PlanetOrbitConfig>
            {
                new PlanetOrbitConfig
                {
                    orbitRadius = 2.00f,
                    angularSpeed = 135f,
                    initialAngle = 90f,
                    gravityStrength = 22.0f,
                    influenceRadius = 3.5f,
                    planetScale = 0.32f,
                    planetColor = new Color(0.45f, 0.92f, 0.98f, 1f)
                },
                new PlanetOrbitConfig
                {
                    orbitRadius = 3.35f,
                    angularSpeed = -110f,
                    initialAngle = 270f,
                    gravityStrength = 24.0f,
                    influenceRadius = 3.8f,
                    planetScale = 0.36f,
                    planetColor = new Color(0.86f, 0.68f, 1f, 1f)
                }
            };

            EditorUtility.SetDirty(stage);
            return stage;
        }

        private static StarArchetypeData CreateOrUpdateArchetype(
            string fileName,
            StarEvolutionTier tier,
            string displayName,
            Color tintColor,
            float defaultBaseScale)
        {
            string assetPath = $"{ArchetypesFolderPath}/{fileName}";
            StarArchetypeData archetype = LoadOrCreateAsset<StarArchetypeData>(assetPath);
            archetype.tier = tier;
            archetype.tierDisplayName = displayName;
            archetype.starTintColor = tintColor;
            archetype.defaultBaseScale = defaultBaseScale;

            EditorUtility.SetDirty(archetype);
            return archetype;
        }

        private static T LoadOrCreateAsset<T>(string assetPath) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }

            return asset;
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
    }
}
#endif
