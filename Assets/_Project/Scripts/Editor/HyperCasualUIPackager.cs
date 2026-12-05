#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using StarForger.Audio;
using StarForger.Celestial;
using StarForger.Core;
using StarForger.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StarForger.Editor
{
    /// <summary>
    /// 현재 열린 MainGame 씬에 Helix Jump 스타일의 하이퍼캐주얼 모바일 UI 계층
    /// (별 원형 진화 링, 상단 스테이지 진행 바, 하단 아이콘 운석 바, 심리스 로비, 도파민 결과 팝업, 설정 모달)을
    /// 9:16(1080x1920) 해상도 기준으로 자동 구성하고 모든 Inspector 참조를 SerializedObject로 연결하는 에디터 도구입니다.
    /// </summary>
    public static class HyperCasualUIPackager
    {
        private const string MenuPath = "StarForger/Legacy/Package Hyper-Casual UI";
        private const string BuiltinCircleSpriteGuid = "a86470a33a6bf42c4b3595704624658b";
        private const string ProjectAssetsRoot = "Assets/_Project";
        private const int PrebuiltAmmoIconCount = 15;

        private static readonly HashSet<string> LegacyHudChildNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "StageTitleText",
            "StarTierText",
            "StarDustText",
            "EncyclopediaButton",
            "MassGaugeSlider",
            "MassScoreText",
            "AmmoText",
            "ResultPanel"
        };

        // 하이퍼캐주얼 다크 코스모스 팔레트
        private static readonly Color BadgeDarkBg = new Color(0.08f, 0.11f, 0.20f, 0.84f);
        private static readonly Color IconButtonBlueBg = new Color(0.14f, 0.22f, 0.38f, 0.94f);
        private static readonly Color IconButtonSlateBg = new Color(0.16f, 0.20f, 0.30f, 0.94f);
        private static readonly Color StageCurrentBadgeColor = new Color(0.18f, 0.68f, 1.00f, 1.00f);
        private static readonly Color StageNextBadgeColor = new Color(0.16f, 0.21f, 0.34f, 0.94f);
        private static readonly Color SliderTrackColor = new Color(0.09f, 0.13f, 0.23f, 0.88f);
        private static readonly Color SliderFillCyan = new Color(0.24f, 0.88f, 1.00f, 1.00f);
        private static readonly Color SliderFillAmber = new Color(1.00f, 0.68f, 0.22f, 1.00f);
        private static readonly Color GoldAccent = new Color(1.00f, 0.86f, 0.26f, 1.00f);
        private static readonly Color GoldTextColor = new Color(1.00f, 0.93f, 0.64f, 1.00f);
        private static readonly Color ClearGreenButton = new Color(0.14f, 0.80f, 0.40f, 1.00f);
        private static readonly Color RetryBlueButton = new Color(0.20f, 0.56f, 0.96f, 1.00f);
        private static readonly Color ModalDimColor = new Color(0.02f, 0.04f, 0.09f, 0.84f);
        private static readonly Color ModalCardColor = new Color(0.10f, 0.14f, 0.24f, 0.98f);
        private static readonly Color UpgradeCardBg = new Color(0.12f, 0.16f, 0.27f, 0.95f);
        private static readonly Color UpgradeCostPillBg = new Color(0.07f, 0.10f, 0.18f, 0.95f);
        private static readonly Color AmmoIconColor = new Color(0.86f, 0.95f, 1.00f, 1.00f);

        private struct TopHudRefs
        {
            public TMP_Text StarDustText;
            public Button EncyclopediaButton;
            public Button SettingsButton;
            public TMP_Text CurrentStageBadgeText;
            public TMP_Text NextStageBadgeText;
            public Slider ProgressSlider;
            public TMP_Text StageTitleText;
            public TMP_Text StarTierText;
        }

        private struct LobbyRefs
        {
            public CanvasGroup OverlayGroup;
            public RectTransform SlideContent;
            public RectTransform DragGuide;
            public UpgradePanelUI LobbyUpgradePanel;
        }

        [MenuItem(MenuPath, false, 502)]
        public static void PackageHyperCasualUI()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogError("[HyperCasualUIPackager] 유효한 활성 씬이 없습니다. MainGame 씬을 연 뒤 다시 실행해 주세요.");
                return;
            }

            List<string> completedItems = new List<string>(24);
            List<string> warnings = new List<string>(8);

            // 0. 공통 에셋 해석 (런타임 Resources.Load 미사용, 에디터 AssetDatabase 사용)
            Sprite uiPanelSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Sprite circleSprite = ResolveCircleSprite();
            TMP_FontAsset fontAsset = ResolvePreferredFontAsset();

            if (fontAsset != null)
            {
                completedItems.Add($"TMP 폰트 자동 적용: {fontAsset.name}");
            }
            else
            {
                warnings.Add("TMP_FontAsset을 찾지 못해 기본 TMP 폰트를 유지합니다. (StarForger > Apply Korean TMP Font로 일괄 교체 가능)");
            }

            // 1. 핵심 씬 매니저 탐색 및 누락 폴리싱 매니저 보완
            GameManager gameManager = UnityEngine.Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            TargetStar targetStar = UnityEngine.Object.FindFirstObjectByType<TargetStar>(FindObjectsInactive.Include);
            UpgradeManager upgradeManager = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>(FindObjectsInactive.Include);
            EncyclopediaPanelUI encyclopediaPanel = UnityEngine.Object.FindFirstObjectByType<EncyclopediaPanelUI>(FindObjectsInactive.Include);

            FeedbackManager feedbackManager = EnsureSceneManager<FeedbackManager>("PolishManagers", completedItems);
            AudioManager audioManager = EnsureSceneManager<AudioManager>("PolishManagers", completedItems);
            EnsureSceneManager<VFXManager>("PolishManagers", completedItems);
            EnsureSceneManager<FloatingTextManager>("PolishManagers", completedItems);

            if (gameManager == null)
            {
                warnings.Add("씬에서 GameManager를 찾지 못했습니다.");
            }

            if (upgradeManager == null)
            {
                warnings.Add("씬에서 UpgradeManager를 찾지 못했습니다.");
            }

            // 2. TargetStar 자식으로 StarProgressRing 부착 및 LineRenderer 세팅
            if (targetStar != null)
            {
                SetupStarProgressRing(targetStar, completedItems);
            }
            else
            {
                warnings.Add("씬에서 TargetStar(TestStar)를 찾지 못해 StarProgressRing을 부착하지 못했습니다.");
            }

            // 3. HUDCanvas 탐색 및 9:16(1080x1920) CanvasScaler 정렬
            HUDController hudController = EnsureHUDCanvasAndController(completedItems);
            Transform canvasTransform = hudController.transform;

            // 기존 구버전 HUD 직계 자식 오브젝트 비파괴 비활성화 (EncyclopediaPanel은 유지)
            DeactivateLegacyHudChildren(canvasTransform, completedItems);

            // 4. 신규 하이퍼캐주얼 UI 계층 생성/갱신 (그리기 순서: 뒤 -> 앞)
            // 4-0. SafeAreaRoot (상단 상태바/노치 및 하단 내비게이션 바 회피용 비차단 Safe Area 컨테이너)
            RectTransform safeAreaRoot = BuildSafeAreaContainer(canvasTransform, "SafeAreaRoot");
            completedItems.Add("SafeAreaRoot 생성 및 SafeAreaFitter 부착 (상단 HUD · 하단 운석 바 · 로비 안전 영역 보호)");

            // 4-1. TopProgressHUD (우상단 재화/도감/설정 + 상단 중앙 Helix Jump 진행 바 + 별 이름/등급)
            TopHudRefs topHudRefs = BuildTopProgressHud(safeAreaRoot, canvasTransform, uiPanelSprite, circleSprite, fontAsset, completedItems);

            // 4-2. AmmoIconBar (하단 15개 사전 풀링 운석 아이콘 바)
            AmmoIconBarUI ammoIconBar = BuildAmmoIconBar(safeAreaRoot, canvasTransform, gameManager, circleSprite, fontAsset, completedItems);

            // 4-3. LobbyOverlay (심리스 로비: 풀스크린 Raycast 차단 없음, 타이틀 + 드래그 가이드 + 하단 3종 업그레이드)
            LobbyRefs lobbyRefs = BuildLobbyOverlay(safeAreaRoot, canvasTransform, upgradeManager, uiPanelSprite, fontAsset, completedItems);

            // 4-4. DopamineResultPanel (풀스크린 어두운 배경 + 내부 SafeAreaContent에 ClearView/FailView 배치)
            ResultPanelUI resultPanel = BuildDopamineResultPanel(
                canvasTransform,
                gameManager,
                upgradeManager,
                uiPanelSprite,
                fontAsset,
                completedItems);

            // 4-5. 기존 EncyclopediaPanel을 결과 패널 위로 이동 및 SafeAreaFitter 부착
            if (encyclopediaPanel != null)
            {
                if (encyclopediaPanel.transform.parent == canvasTransform)
                {
                    encyclopediaPanel.transform.SetAsLastSibling();
                }

                GetOrAddComponent<SafeAreaFitter>(encyclopediaPanel.gameObject);
                EditorUtility.SetDirty(encyclopediaPanel.gameObject);
                completedItems.Add("EncyclopediaPanel 형제 순서 정렬 및 SafeAreaFitter 부착");
            }

            // 4-6. SettingsPanel (최상위 모달: 풀스크린 배경 + 내부 SafeAreaContent)
            SettingsPanelUI settingsPanel = BuildSettingsPanel(
                canvasTransform,
                gameManager,
                upgradeManager,
                audioManager,
                feedbackManager,
                uiPanelSprite,
                fontAsset,
                completedItems);

            // 5. HUDController Inspector 참조 일괄 연결
            WireHudController(
                hudController,
                gameManager,
                targetStar,
                upgradeManager,
                topHudRefs,
                ammoIconBar,
                lobbyRefs,
                encyclopediaPanel,
                settingsPanel,
                resultPanel,
                completedItems,
                warnings);

            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();
            LogSummary(completedItems, warnings);
        }

        private static T EnsureSceneManager<T>(string containerName, List<string> completedItems) where T : Component
        {
            T existing = UnityEngine.Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
            if (existing != null)
            {
                return existing;
            }

            GameObject container = GameObject.Find(containerName);
            if (container == null)
            {
                container = new GameObject(containerName);
                Undo.RegisterCreatedObjectUndo(container, $"Create {containerName}");
            }

            GameObject obj = new GameObject(typeof(T).Name);
            obj.transform.SetParent(container.transform, false);
            Undo.RegisterCreatedObjectUndo(obj, $"Create {typeof(T).Name}");

            T added = Undo.AddComponent<T>(obj);
            completedItems.Add($"{typeof(T).Name} 씬 매니저 자동 생성");
            return added;
        }

        private static void SetupStarProgressRing(TargetStar targetStar, List<string> completedItems)
        {
            StarProgressRing ring = targetStar.GetComponentInChildren<StarProgressRing>(true);
            GameObject ringObject;

            if (ring != null)
            {
                ringObject = ring.gameObject;
            }
            else
            {
                Transform existingChild = targetStar.transform.Find("ProgressRing");
                if (existingChild != null)
                {
                    ringObject = existingChild.gameObject;
                }
                else
                {
                    ringObject = new GameObject("ProgressRing");
                    ringObject.transform.SetParent(targetStar.transform, false);
                    Undo.RegisterCreatedObjectUndo(ringObject, "Create Star ProgressRing");
                }

                ring = GetOrAddComponent<StarProgressRing>(ringObject);
            }

            Undo.RecordObject(ringObject.transform, "Configure ProgressRing Transform");
            ringObject.transform.localPosition = Vector3.zero;
            ringObject.transform.localRotation = Quaternion.identity;
            ringObject.transform.localScale = Vector3.one;

            LineRenderer lineRenderer = GetOrAddComponent<LineRenderer>(ringObject);
            Undo.RecordObject(lineRenderer, "Configure ProgressRing LineRenderer");

            lineRenderer.useWorldSpace = false;
            lineRenderer.loop = false;
            lineRenderer.alignment = LineAlignment.TransformZ;
            lineRenderer.numCapVertices = 6;
            lineRenderer.numCornerVertices = 4;
            lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.startWidth = 0.055f;
            lineRenderer.endWidth = 0.055f;

            SpriteRenderer starSpriteRenderer = targetStar.GetComponent<SpriteRenderer>();
            if (starSpriteRenderer != null)
            {
                lineRenderer.sortingLayerID = starSpriteRenderer.sortingLayerID;
                lineRenderer.sortingOrder = starSpriteRenderer.sortingOrder + 2;
            }
            else
            {
                lineRenderer.sortingOrder = 2;
            }

            Material defaultSpriteMat = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            if (defaultSpriteMat != null)
            {
                lineRenderer.sharedMaterial = defaultSpriteMat;
            }
            else
            {
                Shader fallbackShader = Shader.Find("Sprites/Default");
                if (fallbackShader != null && lineRenderer.sharedMaterial == null)
                {
                    lineRenderer.sharedMaterial = new Material(fallbackShader);
                }
            }

            SerializedObject ringSo = new SerializedObject(ring);
            SetObjectReference(ringSo, "_targetStar", targetStar);
            ringSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ring);
            EditorUtility.SetDirty(lineRenderer);

            completedItems.Add($"TargetStar/{ringObject.name}: StarProgressRing + LineRenderer 세팅 및 연결");
        }

        private static HUDController EnsureHUDCanvasAndController(List<string> completedItems)
        {
            HUDController hudController = UnityEngine.Object.FindFirstObjectByType<HUDController>(FindObjectsInactive.Include);
            Canvas targetCanvas = hudController != null ? hudController.GetComponent<Canvas>() : null;

            if (targetCanvas == null)
            {
                Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < canvases.Length; i++)
                {
                    if (canvases[i] != null && string.Equals(canvases[i].name.Trim(), "HUDCanvas", StringComparison.OrdinalIgnoreCase))
                    {
                        targetCanvas = canvases[i];
                        break;
                    }
                }

                if (targetCanvas == null && canvases.Length > 0)
                {
                    targetCanvas = canvases[0];
                }
            }

            if (targetCanvas == null)
            {
                GameObject canvasObj = new GameObject("HUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                Undo.RegisterCreatedObjectUndo(canvasObj, "Create HUDCanvas");
                targetCanvas = canvasObj.GetComponent<Canvas>();
                targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            CanvasScaler scaler = GetOrAddComponent<CanvasScaler>(targetCanvas.gameObject);
            Undo.RecordObject(scaler, "Configure HUDCanvas CanvasScaler");
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            EditorUtility.SetDirty(scaler);

            if (hudController == null)
            {
                hudController = GetOrAddComponent<HUDController>(targetCanvas.gameObject);
            }

            completedItems.Add($"{targetCanvas.name}: CanvasScaler 1080x1920 (9:16 Match 0.5) 확인");
            return hudController;
        }

        private static void DeactivateLegacyHudChildren(Transform canvasTransform, List<string> completedItems)
        {
            int deactivatedCount = 0;
            for (int i = 0; i < canvasTransform.childCount; i++)
            {
                Transform child = canvasTransform.GetChild(i);
                string trimmedName = child.name.Trim();
                if (!LegacyHudChildNames.Contains(trimmedName))
                {
                    continue;
                }

                if (child.gameObject.activeSelf)
                {
                    Undo.RecordObject(child.gameObject, "Deactivate Legacy HUD Element");
                    child.gameObject.SetActive(false);
                    EditorUtility.SetDirty(child.gameObject);
                    deactivatedCount++;
                }
            }

            if (deactivatedCount > 0)
            {
                completedItems.Add($"구버전 HUD 오브젝트 {deactivatedCount}개 비파괴 비활성화 (EncyclopediaPanel 보존)");
            }
        }

        private static RectTransform BuildSafeAreaContainer(Transform parent, string containerName)
        {
            RectTransform safeRect = FindOrCreateUIObject(parent, containerName);
            safeRect.SetAsLastSibling();
            SetStretchRect(safeRect, Vector2.zero, Vector2.zero);

            Image strayImage = safeRect.GetComponent<Image>();
            if (strayImage != null)
            {
                Undo.DestroyObjectImmediate(strayImage);
            }

            SafeAreaFitter fitter = GetOrAddComponent<SafeAreaFitter>(safeRect.gameObject);
            EditorUtility.SetDirty(fitter);
            return safeRect;
        }

        private static TopHudRefs BuildTopProgressHud(
            Transform parentTransform,
            Transform legacyCanvasTransform,
            Sprite uiPanelSprite,
            Sprite circleSprite,
            TMP_FontAsset fontAsset,
            List<string> completedItems)
        {
            RectTransform topHud = FindOrReparentUIObject(parentTransform, legacyCanvasTransform, "TopProgressHUD");
            topHud.SetAsLastSibling();
            SetTopStretchRect(topHud, 270f, 16f, 0f, 0f);

            // 1. 최상단 우측 액션 바 (StarDust 필 + [도감] + [설정])
            RectTransform actionRow = FindOrCreateUIObject(topHud, "TopActionRow");
            SetTopStretchRect(actionRow, 80f, 0f, 32f, 32f);

            // 1-1. StarDust 필 (우측 버튼 2개 왼쪽)
            RectTransform starDustBadge = FindOrCreateUIObject(actionRow, "StarDustBadge");
            SetAnchoredRect(starDustBadge, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(226f, 66f));
            ConfigureImage(starDustBadge.gameObject, uiPanelSprite, BadgeDarkBg, Image.Type.Sliced, raycastTarget: false);

            RectTransform starDustIcon = FindOrCreateUIObject(starDustBadge, "StarDustIcon");
            SetAnchoredRect(starDustIcon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(26f, 26f));
            ConfigureImage(starDustIcon.gameObject, circleSprite, GoldAccent, Image.Type.Simple, raycastTarget: false, preserveAspect: true);

            TMP_Text starDustValueText = CreateOrUpdateText(
                starDustBadge,
                "StarDustValueText",
                "0",
                fontAsset,
                34f,
                20f,
                36f,
                FontStyles.Bold,
                GoldTextColor,
                TextAlignmentOptions.Right);
            SetStretchRect(starDustValueText.rectTransform, new Vector2(52f, 6f), new Vector2(-20f, -6f));

            // 1-2. [도감] 버튼
            Button encyclopediaButton = CreateStyledButton(
                actionRow,
                "EncyclopediaIconButton",
                "도감",
                uiPanelSprite,
                fontAsset,
                IconButtonBlueBg,
                Color.white,
                24f,
                out _);
            SetAnchoredRect(encyclopediaButton.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-90f, 0f), new Vector2(78f, 68f));

            // 1-3. [설정] 버튼
            Button settingsButton = CreateStyledButton(
                actionRow,
                "SettingsIconButton",
                "설정",
                uiPanelSprite,
                fontAsset,
                IconButtonSlateBg,
                Color.white,
                24f,
                out _);
            SetAnchoredRect(settingsButton.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(78f, 68f));

            // 2. 중앙 Helix Jump 스테이지 진행 바 ([현재] ━━(Slider)━━ [다음])
            RectTransform progressRow = FindOrCreateUIObject(topHud, "StageProgressRow");
            SetAnchoredRect(progressRow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(680f, 84f));

            // 좌측 현재 스테이지 원형 배지
            RectTransform currentBadge = FindOrCreateUIObject(progressRow, "CurrentStageBadge");
            SetAnchoredRect(currentBadge, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(42f, 0f), new Vector2(78f, 78f));
            ConfigureImage(currentBadge.gameObject, circleSprite, StageCurrentBadgeColor, Image.Type.Simple, raycastTarget: false, preserveAspect: true);

            TMP_Text currentBadgeText = CreateOrUpdateText(
                currentBadge,
                "CurrentStageNumberText",
                "1",
                fontAsset,
                38f,
                22f,
                40f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center);
            SetStretchRect(currentBadgeText.rectTransform, Vector2.zero, Vector2.zero);

            // 중앙 프로그레스 슬라이더
            Slider progressSlider = CreateReadOnlyProgressSlider(
                progressRow,
                "StageProgressSlider",
                uiPanelSprite,
                SliderTrackColor,
                SliderFillCyan);
            RectTransform sliderRect = progressSlider.GetComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0f, 0.5f);
            sliderRect.anchorMax = new Vector2(1f, 0.5f);
            sliderRect.pivot = new Vector2(0.5f, 0.5f);
            sliderRect.offsetMin = new Vector2(92f, -15f);
            sliderRect.offsetMax = new Vector2(-92f, 15f);

            // 우측 다음 스테이지 원형 배지
            RectTransform nextBadge = FindOrCreateUIObject(progressRow, "NextStageBadge");
            SetAnchoredRect(nextBadge, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-42f, 0f), new Vector2(78f, 78f));
            ConfigureImage(nextBadge.gameObject, circleSprite, StageNextBadgeColor, Image.Type.Simple, raycastTarget: false, preserveAspect: true);

            TMP_Text nextBadgeText = CreateOrUpdateText(
                nextBadge,
                "NextStageNumberText",
                "2",
                fontAsset,
                36f,
                22f,
                38f,
                FontStyles.Bold,
                new Color(0.78f, 0.88f, 0.98f, 1f),
                TextAlignmentOptions.Center);
            SetStretchRect(nextBadgeText.rectTransform, Vector2.zero, Vector2.zero);

            // 3. 진행 바 아래 별 이름 및 천체 유형 서브타이틀
            RectTransform subtitleRow = FindOrCreateUIObject(topHud, "StarSubtitleRow");
            SetAnchoredRect(subtitleRow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -186f), new Vector2(840f, 74f));

            TMP_Text stageTitleText = CreateOrUpdateText(
                subtitleRow,
                "StageStarNameText",
                "프록시마 센타우리",
                fontAsset,
                32f,
                20f,
                34f,
                FontStyles.Bold,
                new Color(0.95f, 0.98f, 1f, 0.96f),
                TextAlignmentOptions.Center);
            SetAnchoredRect(stageTitleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(820f, 40f));

            TMP_Text starTierText = CreateOrUpdateText(
                subtitleRow,
                "StarTierSubtitleText",
                "적색왜성",
                fontAsset,
                22f,
                14f,
                24f,
                FontStyles.Normal,
                new Color(0.68f, 0.82f, 0.98f, 0.85f),
                TextAlignmentOptions.Center);
            SetAnchoredRect(starTierText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(620f, 28f));

            completedItems.Add("TopProgressHUD 생성 (우상단 재화/도감/설정 + Helix Jump 상단 스테이지 진행 바)");

            return new TopHudRefs
            {
                StarDustText = starDustValueText,
                EncyclopediaButton = encyclopediaButton,
                SettingsButton = settingsButton,
                CurrentStageBadgeText = currentBadgeText,
                NextStageBadgeText = nextBadgeText,
                ProgressSlider = progressSlider,
                StageTitleText = stageTitleText,
                StarTierText = starTierText
            };
        }

        private static AmmoIconBarUI BuildAmmoIconBar(
            Transform parentTransform,
            Transform legacyCanvasTransform,
            GameManager gameManager,
            Sprite circleSprite,
            TMP_FontAsset fontAsset,
            List<string> completedItems)
        {
            RectTransform barRoot = FindOrReparentUIObject(parentTransform, legacyCanvasTransform, "AmmoIconBar");
            barRoot.SetAsLastSibling();
            SetAnchoredRect(barRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(860f, 64f));

            AmmoIconBarUI ammoIconBar = GetOrAddComponent<AmmoIconBarUI>(barRoot.gameObject);

            RectTransform iconsContainer = FindOrCreateUIObject(barRoot, "IconsContainer");
            SetAnchoredRect(iconsContainer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 48f));

            HorizontalLayoutGroup layout = GetOrAddComponent<HorizontalLayoutGroup>(iconsContainer.gameObject);
            Undo.RecordObject(layout, "Configure AmmoIconBar Layout");
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 12f;
            layout.padding = new RectOffset(8, 8, 4, 4);
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = GetOrAddComponent<ContentSizeFitter>(iconsContainer.gameObject);
            Undo.RecordObject(fitter, "Configure AmmoIconBar Fitter");
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            Image firstIconTemplate = null;
            for (int i = 0; i < PrebuiltAmmoIconCount; i++)
            {
                string iconName = $"AmmoIcon_{i + 1:00}";
                RectTransform iconRect = FindOrCreateUIObject(iconsContainer, iconName);
                iconRect.sizeDelta = new Vector2(36f, 36f);
                iconRect.localScale = Vector3.one;

                Image iconImage = ConfigureImage(
                    iconRect.gameObject,
                    circleSprite,
                    AmmoIconColor,
                    Image.Type.Simple,
                    raycastTarget: false,
                    preserveAspect: true);

                if (i == 0)
                {
                    firstIconTemplate = iconImage;
                }

                // 에디터 미리보기 시 5개만 깔끔하게 표시 (런타임 Awake에서 15개 모두 풀링 후 CurrentAmmo에 동기화)
                iconRect.gameObject.SetActive(i < 5);
            }

            TMP_Text overflowText = CreateOrUpdateText(
                iconsContainer,
                "OverflowText",
                "+0",
                fontAsset,
                28f,
                18f,
                30f,
                FontStyles.Bold,
                AmmoIconColor,
                TextAlignmentOptions.Left);
            overflowText.rectTransform.sizeDelta = new Vector2(64f, 40f);
            overflowText.transform.SetAsLastSibling();
            overflowText.gameObject.SetActive(false);

            SerializedObject barSo = new SerializedObject(ammoIconBar);
            SetObjectReference(barSo, "_gameManager", gameManager);
            SetObjectReference(barSo, "_iconContainer", iconsContainer);
            SetObjectReference(barSo, "_iconTemplate", firstIconTemplate);
            SetObjectReference(barSo, "_overflowText", overflowText);
            SetIntProperty(barSo, "_maxIconSlots", PrebuiltAmmoIconCount);
            barSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ammoIconBar);

            completedItems.Add($"AmmoIconBar 생성 (하단 운석 아이콘 {PrebuiltAmmoIconCount}개 사전 풀링 및 연결)");
            return ammoIconBar;
        }

        private static LobbyRefs BuildLobbyOverlay(
            Transform parentTransform,
            Transform legacyCanvasTransform,
            UpgradeManager upgradeManager,
            Sprite uiPanelSprite,
            TMP_FontAsset fontAsset,
            List<string> completedItems)
        {
            // 심리스 로비 핵심: 루트와 컨테이너에는 절대로 raycastTarget Image를 붙이지 않는다!
            RectTransform lobbyRoot = FindOrReparentUIObject(parentTransform, legacyCanvasTransform, "LobbyOverlay");
            lobbyRoot.SetAsLastSibling();
            SetStretchRect(lobbyRoot, Vector2.zero, Vector2.zero);

            Image strayRootImage = lobbyRoot.GetComponent<Image>();
            if (strayRootImage != null)
            {
                Undo.DestroyObjectImmediate(strayRootImage);
            }

            CanvasGroup overlayGroup = GetOrAddComponent<CanvasGroup>(lobbyRoot.gameObject);
            Undo.RecordObject(overlayGroup, "Configure Lobby CanvasGroup");
            overlayGroup.alpha = 1f;
            overlayGroup.interactable = true;
            overlayGroup.blocksRaycasts = true;

            RectTransform slideContent = FindOrCreateUIObject(lobbyRoot, "LobbySlideContent");
            SetStretchRect(slideContent, Vector2.zero, Vector2.zero);

            // 1. 로비 게임 타이틀 로고 (상단 진행 바 아래, 별 위쪽 여백)
            RectTransform titleGroup = FindOrCreateUIObject(slideContent, "TitleLogoGroup");
            SetAnchoredRect(titleGroup, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(920f, 146f));

            TMP_Text titleText = CreateOrUpdateText(
                titleGroup,
                "TitleText",
                "STAR FORGER",
                fontAsset,
                84f,
                48f,
                88f,
                FontStyles.Bold,
                new Color(0.96f, 0.99f, 1f, 1f),
                TextAlignmentOptions.Center);
            SetAnchoredRect(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(900f, 98f));

            TMP_Text subtitleText = CreateOrUpdateText(
                titleGroup,
                "SubtitleText",
                "GRAVITY SLINGSHOT",
                fontAsset,
                26f,
                16f,
                28f,
                FontStyles.Bold,
                new Color(0.42f, 0.86f, 1f, 0.88f),
                TextAlignmentOptions.Center);
            subtitleText.characterSpacing = 10f;
            SetAnchoredRect(subtitleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -102f), new Vector2(700f, 36f));

            // 2. 드래그 가이드 (하단 업그레이드 위, raycastTarget = false로 어디든 터치 즉시 발사 조준)
            RectTransform dragGuide = FindOrCreateUIObject(slideContent, "DragGuide");
            SetAnchoredRect(dragGuide, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 400f), new Vector2(720f, 92f));

            TMP_Text dragHeadline = CreateOrUpdateText(
                dragGuide,
                "DragGuideHeadline",
                "▼  DRAG TO LAUNCH  ▼",
                fontAsset,
                36f,
                22f,
                38f,
                FontStyles.Bold,
                new Color(0.82f, 0.97f, 1f, 0.96f),
                TextAlignmentOptions.Center);
            SetAnchoredRect(dragHeadline.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(700f, 48f));

            TMP_Text dragHint = CreateOrUpdateText(
                dragGuide,
                "DragGuideSubHint",
                "화면을 아래로 당겨 별을 향해 발사하세요",
                fontAsset,
                22f,
                14f,
                24f,
                FontStyles.Normal,
                new Color(0.80f, 0.88f, 0.96f, 0.74f),
                TextAlignmentOptions.Center);
            SetAnchoredRect(dragHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(700f, 34f));

            // 3. 로비 하단 3종 영구 업그레이드 패널
            UpgradePanelUI lobbyUpgradePanel = BuildUpgradePanel(
                slideContent,
                "LobbyUpgradePanel",
                upgradeManager,
                uiPanelSprite,
                fontAsset);
            RectTransform upgradeRect = lobbyUpgradePanel.GetComponent<RectTransform>();
            SetAnchoredRect(upgradeRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(996f, 214f));

            lobbyRoot.gameObject.SetActive(true);
            completedItems.Add("LobbyOverlay 생성 (비차단 심리스 드래그 구조 + 타이틀 + 드래그 가이드 + 3종 업그레이드)");

            return new LobbyRefs
            {
                OverlayGroup = overlayGroup,
                SlideContent = slideContent,
                DragGuide = dragGuide,
                LobbyUpgradePanel = lobbyUpgradePanel
            };
        }

        private static ResultPanelUI BuildDopamineResultPanel(
            Transform canvasTransform,
            GameManager gameManager,
            UpgradeManager upgradeManager,
            Sprite uiPanelSprite,
            TMP_FontAsset fontAsset,
            List<string> completedItems)
        {
            RectTransform root = FindOrCreateUIObject(canvasTransform, "DopamineResultPanel");
            root.SetAsLastSibling();
            SetStretchRect(root, Vector2.zero, Vector2.zero);

            ConfigureImage(root.gameObject, null, ModalDimColor, Image.Type.Simple, raycastTarget: true);

            CanvasGroup canvasGroup = GetOrAddComponent<CanvasGroup>(root.gameObject);
            Undo.RecordObject(canvasGroup, "Configure ResultPanel CanvasGroup");
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;

            ResultPanelUI resultPanel = GetOrAddComponent<ResultPanelUI>(root.gameObject);
            RectTransform safeContent = BuildSafeAreaContainer(root, "SafeAreaContent");

            // === 1. 클리어 뷰 (ClearView) ===
            RectTransform clearGroup = FindOrReparentUIObject(safeContent, root, "ClearView");
            SetAnchoredRect(clearGroup, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(920f, 940f));
            ConfigureImage(clearGroup.gameObject, uiPanelSprite, ModalCardColor, Image.Type.Sliced, raycastTarget: true);

            TMP_Text clearStageLabel = CreateOrUpdateText(
                clearGroup,
                "ClearStageLabelText",
                "STAGE 1",
                fontAsset,
                38f,
                24f,
                40f,
                FontStyles.Bold,
                new Color(0.45f, 0.86f, 1f, 1f),
                TextAlignmentOptions.Center);
            SetAnchoredRect(clearStageLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(720f, 52f));

            TMP_Text clearTitle = CreateOrUpdateText(
                clearGroup,
                "ClearTitleText",
                "EVOLVED!",
                fontAsset,
                92f,
                54f,
                96f,
                FontStyles.Bold,
                GoldAccent,
                TextAlignmentOptions.Center);
            SetAnchoredRect(clearTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -154f), new Vector2(840f, 118f));

            TMP_Text clearStarName = CreateOrUpdateText(
                clearGroup,
                "ClearStarNameText",
                "프록시마 센타우리",
                fontAsset,
                42f,
                24f,
                46f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center);
            SetAnchoredRect(clearStarName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -296f), new Vector2(820f, 60f));

            // 보상 카운팅 강조 카드
            RectTransform rewardBox = FindOrCreateUIObject(clearGroup, "ClearRewardBox");
            SetAnchoredRect(rewardBox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -16f), new Vector2(680f, 140f));
            ConfigureImage(rewardBox.gameObject, uiPanelSprite, new Color(0.16f, 0.21f, 0.34f, 0.96f), Image.Type.Sliced, raycastTarget: false);

            TMP_Text clearRewardText = CreateOrUpdateText(
                rewardBox,
                "ClearRewardText",
                "+75 StarDust",
                fontAsset,
                56f,
                32f,
                60f,
                FontStyles.Bold,
                GoldTextColor,
                TextAlignmentOptions.Center);
            SetStretchRect(clearRewardText.rectTransform, new Vector2(20f, 12f), new Vector2(-20f, -12f));

            // 큼지막한 초록색 [NEXT] 버튼
            Button nextButton = CreateStyledButton(
                clearGroup,
                "NextButton",
                "NEXT",
                uiPanelSprite,
                fontAsset,
                ClearGreenButton,
                Color.white,
                56f,
                out TMP_Text nextButtonText);
            SetAnchoredRect(nextButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 88f), new Vector2(660f, 142f));

            // === 2. 실패 뷰 (FailView) ===
            RectTransform failGroup = FindOrReparentUIObject(safeContent, root, "FailView");
            SetAnchoredRect(failGroup, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(980f, 1080f));
            ConfigureImage(failGroup.gameObject, uiPanelSprite, ModalCardColor, Image.Type.Sliced, raycastTarget: true);

            TMP_Text failBadge = CreateOrUpdateText(
                failGroup,
                "FailHeaderBadge",
                "ASTEROIDS DEPLETED",
                fontAsset,
                30f,
                18f,
                32f,
                FontStyles.Bold,
                new Color(1f, 0.48f, 0.48f, 0.94f),
                TextAlignmentOptions.Center);
            SetAnchoredRect(failBadge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(780f, 44f));

            TMP_Text failProgressText = CreateOrUpdateText(
                failGroup,
                "FailProgressText",
                "진화 75% 달성!",
                fontAsset,
                64f,
                36f,
                68f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center);
            SetAnchoredRect(failProgressText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(880f, 86f));

            Slider failProgressSlider = CreateReadOnlyProgressSlider(
                failGroup,
                "FailProgressSlider",
                uiPanelSprite,
                SliderTrackColor,
                SliderFillAmber);
            SetAnchoredRect(failProgressSlider.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -242f), new Vector2(780f, 42f));

            TMP_Text failRewardText = CreateOrUpdateText(
                failGroup,
                "FailRewardText",
                "+25 StarDust",
                fontAsset,
                38f,
                22f,
                40f,
                FontStyles.Bold,
                GoldTextColor,
                TextAlignmentOptions.Center);
            SetAnchoredRect(failRewardText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -316f), new Vector2(640f, 52f));

            TMP_Text upgradePromptText = CreateOrUpdateText(
                failGroup,
                "UpgradePromptText",
                "강화 후 다시 도전하세요!",
                fontAsset,
                28f,
                18f,
                30f,
                FontStyles.Normal,
                new Color(0.74f, 0.84f, 0.98f, 0.9f),
                TextAlignmentOptions.Center);
            SetAnchoredRect(upgradePromptText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -412f), new Vector2(720f, 40f));

            // 실패 화면 인라인 3종 업그레이드 패널
            UpgradePanelUI failUpgradePanel = BuildUpgradePanel(
                failGroup,
                "FailUpgradePanel",
                upgradeManager,
                uiPanelSprite,
                fontAsset);
            SetAnchoredRect(failUpgradePanel.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -472f), new Vector2(920f, 224f));

            // 큼지막한 [RETRY] 버튼
            Button retryButton = CreateStyledButton(
                failGroup,
                "RetryButton",
                "RETRY",
                uiPanelSprite,
                fontAsset,
                RetryBlueButton,
                Color.white,
                50f,
                out _);
            SetAnchoredRect(retryButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(620f, 134f));

            // ResultPanelUI SerializedObject 일괄 연결
            SerializedObject resultSo = new SerializedObject(resultPanel);
            SetObjectReference(resultSo, "_gameManager", gameManager);
            SetObjectReference(resultSo, "_panelRoot", root.gameObject);
            SetObjectReference(resultSo, "_canvasGroup", canvasGroup);
            SetObjectReference(resultSo, "_clearGroup", clearGroup.gameObject);
            SetObjectReference(resultSo, "_clearStageLabelText", clearStageLabel);
            SetObjectReference(resultSo, "_clearTitleText", clearTitle);
            SetObjectReference(resultSo, "_clearStarNameText", clearStarName);
            SetObjectReference(resultSo, "_clearRewardText", clearRewardText);
            SetObjectReference(resultSo, "_nextButton", nextButton);
            SetObjectReference(resultSo, "_nextButtonText", nextButtonText);
            SetObjectReference(resultSo, "_failGroup", failGroup.gameObject);
            SetObjectReference(resultSo, "_failProgressText", failProgressText);
            SetObjectReference(resultSo, "_failProgressSlider", failProgressSlider);
            SetObjectReference(resultSo, "_failRewardText", failRewardText);
            SetObjectReference(resultSo, "_failUpgradePanel", failUpgradePanel);
            SetObjectReference(resultSo, "_retryButton", retryButton);
            resultSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(resultPanel);

            // 초기 비활성
            clearGroup.gameObject.SetActive(true);
            failGroup.gameObject.SetActive(false);
            root.gameObject.SetActive(false);

            completedItems.Add("DopamineResultPanel 생성 (ClearView 보상 카운팅/대형 NEXT + FailView 진화% 게이지/인라인 업그레이드/RETRY)");
            return resultPanel;
        }

        private static SettingsPanelUI BuildSettingsPanel(
            Transform canvasTransform,
            GameManager gameManager,
            UpgradeManager upgradeManager,
            AudioManager audioManager,
            FeedbackManager feedbackManager,
            Sprite uiPanelSprite,
            TMP_FontAsset fontAsset,
            List<string> completedItems)
        {
            RectTransform root = FindOrCreateUIObject(canvasTransform, "SettingsPanel");
            root.SetAsLastSibling();
            SetStretchRect(root, Vector2.zero, Vector2.zero);
            ConfigureImage(root.gameObject, null, ModalDimColor, Image.Type.Simple, raycastTarget: true);

            SettingsPanelUI settingsPanel = GetOrAddComponent<SettingsPanelUI>(root.gameObject);
            RectTransform safeContent = BuildSafeAreaContainer(root, "SafeAreaContent");

            RectTransform card = FindOrReparentUIObject(safeContent, root, "SettingsCard");
            SetAnchoredRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 760f));
            ConfigureImage(card.gameObject, uiPanelSprite, ModalCardColor, Image.Type.Sliced, raycastTarget: true);

            TMP_Text headerTitle = CreateOrUpdateText(
                card,
                "SettingsHeaderText",
                "설정",
                fontAsset,
                48f,
                28f,
                52f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center);
            SetAnchoredRect(headerTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(460f, 64f));

            Button closeButton = CreateStyledButton(
                card,
                "CloseButton",
                "X",
                uiPanelSprite,
                fontAsset,
                new Color(0.24f, 0.28f, 0.38f, 1f),
                Color.white,
                34f,
                out _);
            SetAnchoredRect(closeButton.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -36f), new Vector2(76f, 76f));

            // 사운드 ON/OFF 버튼
            Button soundButton = CreateStyledButton(
                card,
                "SoundToggleButton",
                "사운드: ON",
                uiPanelSprite,
                fontAsset,
                new Color(0.16f, 0.72f, 0.42f, 1f),
                Color.white,
                38f,
                out TMP_Text soundStateText);
            SetAnchoredRect(soundButton.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -184f), new Vector2(660f, 112f));

            // 진동(Haptic) ON/OFF 버튼
            Button hapticButton = CreateStyledButton(
                card,
                "HapticToggleButton",
                "진동: ON",
                uiPanelSprite,
                fontAsset,
                new Color(0.16f, 0.72f, 0.42f, 1f),
                Color.white,
                38f,
                out TMP_Text hapticStateText);
            SetAnchoredRect(hapticButton.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(660f, 112f));

            // 구분선
            RectTransform divider = FindOrCreateUIObject(card, "Divider");
            SetAnchoredRect(divider, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -496f), new Vector2(640f, 3f));
            ConfigureImage(divider.gameObject, null, new Color(1f, 1f, 1f, 0.14f), Image.Type.Simple, raycastTarget: false);

            // 데이터 초기화 버튼 (2회 클릭 안전 확인)
            Button resetButton = CreateStyledButton(
                card,
                "ResetDataButton",
                "데이터 초기화",
                uiPanelSprite,
                fontAsset,
                new Color(0.38f, 0.20f, 0.24f, 1f),
                new Color(1f, 0.88f, 0.88f, 1f),
                34f,
                out TMP_Text resetButtonText);
            SetAnchoredRect(resetButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(660f, 108f));

            SerializedObject settingsSo = new SerializedObject(settingsPanel);
            SetObjectReference(settingsSo, "_gameManager", gameManager);
            SetObjectReference(settingsSo, "_upgradeManager", upgradeManager);
            SetObjectReference(settingsSo, "_audioManager", audioManager);
            SetObjectReference(settingsSo, "_feedbackManager", feedbackManager);
            SetObjectReference(settingsSo, "_panelRoot", root.gameObject);
            SetObjectReference(settingsSo, "_soundToggleButton", soundButton);
            SetObjectReference(settingsSo, "_soundStateText", soundStateText);
            SetObjectReference(settingsSo, "_soundToggleBackground", soundButton.GetComponent<Image>());
            SetObjectReference(settingsSo, "_hapticToggleButton", hapticButton);
            SetObjectReference(settingsSo, "_hapticStateText", hapticStateText);
            SetObjectReference(settingsSo, "_hapticToggleBackground", hapticButton.GetComponent<Image>());
            SetObjectReference(settingsSo, "_resetDataButton", resetButton);
            SetObjectReference(settingsSo, "_resetButtonText", resetButtonText);
            SetObjectReference(settingsSo, "_resetButtonBackground", resetButton.GetComponent<Image>());
            SetObjectReference(settingsSo, "_closeButton", closeButton);
            settingsSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settingsPanel);

            root.gameObject.SetActive(false);
            completedItems.Add("SettingsPanel 생성 (사운드/진동 토글 + 2회 확인 데이터 초기화 + 닫기)");
            return settingsPanel;
        }

        private static UpgradePanelUI BuildUpgradePanel(
            Transform parent,
            string panelName,
            UpgradeManager upgradeManager,
            Sprite uiPanelSprite,
            TMP_FontAsset fontAsset)
        {
            RectTransform panelRect = FindOrCreateUIObject(parent, panelName);
            UpgradePanelUI upgradePanel = GetOrAddComponent<UpgradePanelUI>(panelRect.gameObject);

            HorizontalLayoutGroup layout = GetOrAddComponent<HorizontalLayoutGroup>(panelRect.gameObject);
            Undo.RecordObject(layout, $"Configure {panelName} HorizontalLayoutGroup");
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            UpgradeSlotRefs massSlot = BuildUpgradeCard(
                panelRect,
                "MassUpgradeCard",
                "질량 강화",
                "Lv.1",
                "10 → 15",
                "30",
                new Color(0.24f, 0.78f, 1.00f, 1f),
                uiPanelSprite,
                fontAsset);

            UpgradeSlotRefs ammoSlot = BuildUpgradeCard(
                panelRect,
                "AmmoUpgradeCard",
                "운석 보유량",
                "Lv.1",
                "+0 → +1",
                "50",
                new Color(0.24f, 0.86f, 0.56f, 1f),
                uiPanelSprite,
                fontAsset);

            UpgradeSlotRefs multiShotSlot = BuildUpgradeCard(
                panelRect,
                "MultiShotUpgradeCard",
                "멀티 샷",
                "Lv.1",
                "1발 → 2발",
                "100",
                GoldAccent,
                uiPanelSprite,
                fontAsset);

            SerializedObject panelSo = new SerializedObject(upgradePanel);
            SetObjectReference(panelSo, "_upgradeManager", upgradeManager);
            WireUpgradeSlot(panelSo, "_massSlot", massSlot);
            WireUpgradeSlot(panelSo, "_ammoSlot", ammoSlot);
            WireUpgradeSlot(panelSo, "_multiShotSlot", multiShotSlot);
            panelSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(upgradePanel);

            return upgradePanel;
        }

        private struct UpgradeSlotRefs
        {
            public Button Button;
            public TMP_Text LevelText;
            public TMP_Text EffectText;
            public TMP_Text CostText;
        }

        private static UpgradeSlotRefs BuildUpgradeCard(
            Transform parent,
            string cardName,
            string displayTitle,
            string defaultLevel,
            string defaultEffect,
            string defaultCost,
            Color accentColor,
            Sprite uiPanelSprite,
            TMP_FontAsset fontAsset)
        {
            RectTransform cardRect = FindOrCreateUIObject(parent, cardName);
            Image cardImage = ConfigureImage(cardRect.gameObject, uiPanelSprite, UpgradeCardBg, Image.Type.Sliced, raycastTarget: true);

            Button button = GetOrAddComponent<Button>(cardRect.gameObject);
            Undo.RecordObject(button, $"Configure {cardName} Button");
            button.targetGraphic = cardImage;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.pressedColor = new Color(0.82f, 0.86f, 0.92f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.58f, 0.65f, 0.65f);
            button.colors = colors;

            // 상단 컬러 포인트 바
            RectTransform accentBar = FindOrCreateUIObject(cardRect, "AccentBar");
            SetTopStretchRect(accentBar, 10f, 0f, 0f, 0f);
            ConfigureImage(accentBar.gameObject, uiPanelSprite, accentColor, Image.Type.Sliced, raycastTarget: false);

            // 제목 텍스트
            TMP_Text titleText = CreateOrUpdateText(
                cardRect,
                "TitleText",
                displayTitle,
                fontAsset,
                28f,
                18f,
                30f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center);
            SetAnchoredRect(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(-16f, 38f));

            // 레벨 텍스트
            TMP_Text levelText = CreateOrUpdateText(
                cardRect,
                "LevelText",
                defaultLevel,
                fontAsset,
                22f,
                14f,
                24f,
                FontStyles.Bold,
                accentColor,
                TextAlignmentOptions.Center);
            SetAnchoredRect(levelText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(-16f, 30f));

            // 수치 변화 텍스트 (예: 10 → 15)
            TMP_Text effectText = CreateOrUpdateText(
                cardRect,
                "EffectText",
                defaultEffect,
                fontAsset,
                24f,
                15f,
                26f,
                FontStyles.Normal,
                new Color(0.86f, 0.92f, 0.98f, 0.95f),
                TextAlignmentOptions.Center);
            SetAnchoredRect(effectText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(-16f, 34f));

            // 하단 비용 필
            RectTransform costPill = FindOrCreateUIObject(cardRect, "CostPill");
            costPill.anchorMin = new Vector2(0f, 0f);
            costPill.anchorMax = new Vector2(1f, 0f);
            costPill.pivot = new Vector2(0.5f, 0f);
            costPill.offsetMin = new Vector2(14f, 14f);
            costPill.offsetMax = new Vector2(-14f, 60f);
            ConfigureImage(costPill.gameObject, uiPanelSprite, UpgradeCostPillBg, Image.Type.Sliced, raycastTarget: false);

            TMP_Text costText = CreateOrUpdateText(
                costPill,
                "CostText",
                defaultCost,
                fontAsset,
                28f,
                18f,
                30f,
                FontStyles.Bold,
                GoldTextColor,
                TextAlignmentOptions.Center);
            SetStretchRect(costText.rectTransform, new Vector2(8f, 2f), new Vector2(-8f, -2f));

            return new UpgradeSlotRefs
            {
                Button = button,
                LevelText = levelText,
                EffectText = effectText,
                CostText = costText
            };
        }

        private static void WireUpgradeSlot(SerializedObject panelSo, string slotFieldName, UpgradeSlotRefs slotRefs)
        {
            SerializedProperty slotProp = panelSo.FindProperty(slotFieldName);
            if (slotProp == null)
            {
                return;
            }

            SetSubObjectReference(slotProp, "button", slotRefs.Button);
            SetSubObjectReference(slotProp, "levelText", slotRefs.LevelText);
            SetSubObjectReference(slotProp, "effectText", slotRefs.EffectText);
            SetSubObjectReference(slotProp, "costText", slotRefs.CostText);
        }

        private static void WireHudController(
            HUDController hudController,
            GameManager gameManager,
            TargetStar targetStar,
            UpgradeManager upgradeManager,
            TopHudRefs topHudRefs,
            AmmoIconBarUI ammoIconBar,
            LobbyRefs lobbyRefs,
            EncyclopediaPanelUI encyclopediaPanel,
            SettingsPanelUI settingsPanel,
            ResultPanelUI resultPanel,
            List<string> completedItems,
            List<string> warnings)
        {
            SerializedObject hudSo = new SerializedObject(hudController);

            SetObjectReference(hudSo, "_gameManager", gameManager);
            SetObjectReference(hudSo, "_targetStar", targetStar);
            SetObjectReference(hudSo, "_upgradeManager", upgradeManager);

            // 상단 HUD & Helix Jump 진행 바
            SetObjectReference(hudSo, "_stageTitleText", topHudRefs.StageTitleText);
            SetObjectReference(hudSo, "_starTierText", topHudRefs.StarTierText);
            SetObjectReference(hudSo, "_starDustText", topHudRefs.StarDustText);
            SetStringProperty(hudSo, "_starDustFormat", "{0}");
            SetObjectReference(hudSo, "_currentStageBadgeText", topHudRefs.CurrentStageBadgeText);
            SetObjectReference(hudSo, "_nextStageBadgeText", topHudRefs.NextStageBadgeText);
            SetObjectReference(hudSo, "_massSlider", topHudRefs.ProgressSlider);

            // 아이콘형 운석 바 우선 사용 (구버전 텍스트 참조 정리)
            SetObjectReference(hudSo, "_ammoIconBar", ammoIconBar);
            SetObjectReference(hudSo, "_ammoText", null);
            SetObjectReference(hudSo, "_massScoreText", null);

            // 심리스 로비
            SetObjectReference(hudSo, "_lobbyOverlayGroup", lobbyRefs.OverlayGroup);
            SetObjectReference(hudSo, "_lobbySlideTarget", lobbyRefs.SlideContent);
            SetObjectReference(hudSo, "_lobbyUpgradePanel", lobbyRefs.LobbyUpgradePanel);
            SetObjectReference(hudSo, "_dragGuideTransform", lobbyRefs.DragGuide);

            // 도감 & 설정 모달
            SetObjectReference(hudSo, "_encyclopediaButton", topHudRefs.EncyclopediaButton);
            SetObjectReference(hudSo, "_encyclopediaPanel", encyclopediaPanel);
            SetObjectReference(hudSo, "_settingsButton", topHudRefs.SettingsButton);
            SetObjectReference(hudSo, "_settingsPanel", settingsPanel);

            // 도파민 결과 패널 우선 사용 (구버전 결과 패널 참조 정리)
            SetObjectReference(hudSo, "_dopamineResultPanel", resultPanel);
            SetObjectReference(hudSo, "_resultPanel", null);

            hudSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hudController);

            if (encyclopediaPanel == null)
            {
                warnings.Add("씬에서 EncyclopediaPanelUI를 찾지 못해 _encyclopediaPanel이 비어 있습니다.");
            }

            completedItems.Add("HUDController 모든 신규/모달/로비/결과 참조 일괄 연결 완료");
        }

        private static Slider CreateReadOnlyProgressSlider(
            Transform parent,
            string sliderName,
            Sprite uiPanelSprite,
            Color backgroundColor,
            Color fillColor)
        {
            RectTransform sliderRect = FindOrCreateUIObject(parent, sliderName);
            Slider slider = GetOrAddComponent<Slider>(sliderRect.gameObject);

            RectTransform backgroundRect = FindOrCreateUIObject(sliderRect, "Background");
            SetStretchRect(backgroundRect, Vector2.zero, Vector2.zero);
            ConfigureImage(backgroundRect.gameObject, uiPanelSprite, backgroundColor, Image.Type.Sliced, raycastTarget: false);

            RectTransform fillAreaRect = FindOrCreateUIObject(sliderRect, "Fill Area");
            SetStretchRect(fillAreaRect, new Vector2(4f, 4f), new Vector2(-4f, -4f));

            RectTransform fillRect = FindOrCreateUIObject(fillAreaRect, "Fill");
            SetStretchRect(fillRect, Vector2.zero, Vector2.zero);
            Image fillImage = ConfigureImage(fillRect.gameObject, uiPanelSprite, fillColor, Image.Type.Sliced, raycastTarget: false);

            Undo.RecordObject(slider, $"Configure {sliderName}");
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.fillRect = fillRect;
            slider.handleRect = null;
            slider.targetGraphic = fillImage;
            slider.value = 0f;
            EditorUtility.SetDirty(slider);

            return slider;
        }

        private static Button CreateStyledButton(
            Transform parent,
            string buttonName,
            string label,
            Sprite uiPanelSprite,
            TMP_FontAsset fontAsset,
            Color backgroundColor,
            Color textColor,
            float fontSize,
            out TMP_Text labelText)
        {
            RectTransform rect = FindOrCreateUIObject(parent, buttonName);
            Image bgImage = ConfigureImage(rect.gameObject, uiPanelSprite, backgroundColor, Image.Type.Sliced, raycastTarget: true);

            Button button = GetOrAddComponent<Button>(rect.gameObject);
            Undo.RecordObject(button, $"Configure {buttonName}");
            button.targetGraphic = bgImage;

            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            colors.pressedColor = new Color(0.82f, 0.85f, 0.90f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.58f, 0.65f, 0.65f);
            button.colors = colors;

            labelText = CreateOrUpdateText(
                rect,
                "Label",
                label,
                fontAsset,
                fontSize,
                Mathf.Max(14f, fontSize * 0.55f),
                fontSize + 2f,
                FontStyles.Bold,
                textColor,
                TextAlignmentOptions.Center);
            SetStretchRect(labelText.rectTransform, new Vector2(12f, 6f), new Vector2(-12f, -6f));

            return button;
        }

        private static TMP_Text CreateOrUpdateText(
            Transform parent,
            string objectName,
            string initialText,
            TMP_FontAsset fontAsset,
            float fontSize,
            float minAutoSize,
            float maxAutoSize,
            FontStyles fontStyle,
            Color textColor,
            TextAlignmentOptions alignment)
        {
            RectTransform rect = FindOrCreateUIObject(parent, objectName);
            TextMeshProUGUI tmp = GetOrAddComponent<TextMeshProUGUI>(rect.gameObject);
            Undo.RecordObject(tmp, $"Configure {objectName}");

            tmp.text = initialText;
            tmp.fontSize = fontSize;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = minAutoSize;
            tmp.fontSizeMax = maxAutoSize;
            tmp.fontStyle = fontStyle;
            tmp.color = textColor;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;

            if (fontAsset != null)
            {
                tmp.font = fontAsset;
                if (fontAsset.material != null)
                {
                    tmp.fontSharedMaterial = fontAsset.material;
                }
            }

            EditorUtility.SetDirty(tmp);
            return tmp;
        }

        private static Image ConfigureImage(
            GameObject target,
            Sprite sprite,
            Color color,
            Image.Type imageType,
            bool raycastTarget,
            bool preserveAspect = false)
        {
            Image image = GetOrAddComponent<Image>(target);
            Undo.RecordObject(image, $"Configure Image {target.name}");
            image.sprite = sprite;
            image.color = color;
            image.type = sprite != null ? imageType : Image.Type.Simple;
            image.preserveAspect = preserveAspect;
            image.raycastTarget = raycastTarget;
            EditorUtility.SetDirty(image);
            return image;
        }

        private static RectTransform FindOrReparentUIObject(Transform desiredParent, Transform legacyFallbackParent, string objectName)
        {
            Transform existing = desiredParent.Find(objectName);
            if (existing == null && legacyFallbackParent != null && legacyFallbackParent != desiredParent)
            {
                Transform legacy = legacyFallbackParent.Find(objectName);
                if (legacy != null)
                {
                    Undo.SetTransformParent(legacy, desiredParent, false, $"Move {objectName} to {desiredParent.name}");
                    existing = legacy;
                }
            }

            if (existing != null)
            {
                RectTransform existingRect = GetOrAddComponent<RectTransform>(existing.gameObject);
                existingRect.localScale = Vector3.one;
                existingRect.localRotation = Quaternion.identity;
                Vector3 pos3D = existingRect.anchoredPosition3D;
                pos3D.z = 0f;
                existingRect.anchoredPosition3D = pos3D;
                return existingRect;
            }

            return FindOrCreateUIObject(desiredParent, objectName);
        }

        private static RectTransform FindOrCreateUIObject(Transform parent, string objectName)
        {
            Transform existing = parent.Find(objectName);
            if (existing != null)
            {
                RectTransform existingRect = GetOrAddComponent<RectTransform>(existing.gameObject);
                existingRect.localScale = Vector3.one;
                return existingRect;
            }

            GameObject created = new GameObject(objectName, typeof(RectTransform));
            created.layer = parent.gameObject.layer;
            created.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(created, $"Create {objectName}");

            RectTransform rect = created.GetComponent<RectTransform>();
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            return rect;
        }

        private static T GetOrAddComponent<T>(GameObject target) where T : Component
        {
            T component = target.GetComponent<T>();
            if (component == null)
            {
                component = Undo.AddComponent<T>(target);
            }

            return component;
        }

        private static void SetStretchRect(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            Undo.RecordObject(rect, $"Set Stretch Rect {rect.name}");
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            rect.localScale = Vector3.one;
        }

        private static void SetTopStretchRect(RectTransform rect, float height, float topInset, float leftInset, float rightInset)
        {
            Undo.RecordObject(rect, $"Set Top Stretch Rect {rect.name}");
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(leftInset, -topInset - height);
            rect.offsetMax = new Vector2(-rightInset, -topInset);
            rect.localScale = Vector3.one;
        }

        private static void SetAnchoredRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            Undo.RecordObject(rect, $"Set Anchored Rect {rect.name}");
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
            rect.localScale = Vector3.one;
        }

        private static Sprite ResolveCircleSprite()
        {
            string guidPath = AssetDatabase.GUIDToAssetPath(BuiltinCircleSpriteGuid);
            if (!string.IsNullOrEmpty(guidPath))
            {
                Sprite projectCircle = AssetDatabase.LoadAssetAtPath<Sprite>(guidPath);
                if (projectCircle != null)
                {
                    return projectCircle;
                }
            }

            return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        }

        private static TMP_FontAsset ResolvePreferredFontAsset()
        {
            string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { ProjectAssetsRoot });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                TMP_FontAsset asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (asset != null)
                {
                    return asset;
                }
            }

            return TMP_Settings.defaultFontAsset;
        }

        private static void SetObjectReference(SerializedObject serializedObject, string propertyName, UnityEngine.Object targetValue)
        {
            SerializedProperty prop = serializedObject.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = targetValue;
            }
        }

        private static void SetSubObjectReference(SerializedProperty parentProp, string childPropertyName, UnityEngine.Object targetValue)
        {
            SerializedProperty childProp = parentProp.FindPropertyRelative(childPropertyName);
            if (childProp != null)
            {
                childProp.objectReferenceValue = targetValue;
            }
        }

        private static void SetIntProperty(SerializedObject serializedObject, string propertyName, int value)
        {
            SerializedProperty prop = serializedObject.FindProperty(propertyName);
            if (prop != null)
            {
                prop.intValue = value;
            }
        }

        private static void SetStringProperty(SerializedObject serializedObject, string propertyName, string value)
        {
            SerializedProperty prop = serializedObject.FindProperty(propertyName);
            if (prop != null)
            {
                prop.stringValue = value;
            }
        }

        private static void LogSummary(List<string> completedItems, List<string> warnings)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(512);
            sb.AppendLine("[HyperCasualUIPackager] 하이퍼캐주얼 UI 자동 패키징이 완료되었습니다. (Ctrl + S로 씬 저장 필요)");

            for (int i = 0; i < completedItems.Count; i++)
            {
                sb.Append("  ✓ ");
                sb.AppendLine(completedItems[i]);
            }

            if (warnings.Count > 0)
            {
                sb.AppendLine("  [확인 필요 항목]");
                for (int i = 0; i < warnings.Count; i++)
                {
                    sb.Append("  ! ");
                    sb.AppendLine(warnings[i]);
                }

                Debug.LogWarning(sb.ToString());
            }
            else
            {
                Debug.Log(sb.ToString());
            }
        }
    }
}
#endif
