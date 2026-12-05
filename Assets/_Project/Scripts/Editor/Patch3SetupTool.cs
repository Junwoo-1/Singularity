#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using StarForger.Celestial;
using StarForger.Celestial.Gimmicks;
using StarForger.Core;
using StarForger.Data;
using StarForger.Gameplay;
using StarForger.UI;
using StarForger.Visuals;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StarForger.Editor
{
    /// <summary>
    /// 패치 3(360° 공전 카메라 리그, 패럴랙스 별빛 배경, 4대 특수 천체 기믹, 3성 마스터리 UI,
    /// 운석 스킨 격납고 버튼 & 팝업)을 MainGame 씬과 도감 슬롯 프리팹에 원클릭으로 자동 구축·연결하는 에디터 도구입니다.
    /// 반복 실행해도 중복 생성되지 않도록 멱등(Idempotent)하게 동작합니다.
    /// </summary>
    public static class Patch3SetupTool
    {
        private const string MenuPath = "StarForger/Legacy/Patch 3/Apply Patch 3 Setup & Wire Scene";
        private const string BuiltinCircleSpriteGuid = "a86470a33a6bf42c4b3595704624658b";
        private const string EncyclopediaSlotPrefabPath = "Assets/_Project/Prefabs/UI/EncyclopediaSlotUI.prefab";
        private const float DefaultMinBottomSafePaddingPx = 48f;

        private static readonly Color ModalDimColor = new Color(0.02f, 0.04f, 0.09f, 0.86f);
        private static readonly Color ModalCardColor = new Color(0.07f, 0.10f, 0.19f, 0.99f);
        private static readonly Color SkinCardBgColor = new Color(0.10f, 0.14f, 0.24f, 0.96f);
        private static readonly Color SkinThumbBgColor = new Color(0.22f, 0.15f, 0.42f, 0.96f);
        private static readonly Color SkinThumbAccentColor = new Color(0.76f, 0.48f, 1.00f, 1.00f);
        private static readonly Color GoldColor = new Color(1.00f, 0.85f, 0.24f, 1.00f);
        private static readonly Color SoftGoldColor = new Color(1.00f, 0.92f, 0.56f, 1.00f);
        private static readonly Color MutedCyanColor = new Color(0.72f, 0.85f, 0.98f, 0.92f);
        private static readonly Color CloseButtonColor = new Color(0.24f, 0.30f, 0.42f, 1.00f);

        [MenuItem(MenuPath, false, 520)]
        public static void ApplyPatch3Setup()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogError("[Patch3SetupTool] 유효한 활성 씬이 없습니다. MainGame 씬을 연 뒤 실행해 주세요.");
                return;
            }

            List<string> completed = new List<string>(24);
            List<string> warnings = new List<string>(8);

            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Sprite circleSprite = ResolveCircleSprite();
            TMP_FontAsset fontAsset = ResolvePreferredFontAsset();

            if (fontAsset != null)
            {
                completed.Add($"한글 TMP 폰트 자동 탐색 및 적용 준비: {fontAsset.name}");
            }
            else
            {
                warnings.Add("프로젝트 한글 TMP_FontAsset을 찾지 못했습니다. 실행 후 StarForger > Apply Korean TMP Font를 실행해 주세요.");
            }

            GameManager gameManager = UnityEngine.Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            UpgradeManager upgradeManager = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>(FindObjectsInactive.Include);
            StageLoader stageLoader = UnityEngine.Object.FindFirstObjectByType<StageLoader>(FindObjectsInactive.Include);
            SlingshotController slingshot = UnityEngine.Object.FindFirstObjectByType<SlingshotController>(FindObjectsInactive.Include);
            FeedbackManager feedbackManager = UnityEngine.Object.FindFirstObjectByType<FeedbackManager>(FindObjectsInactive.Include);
            HUDController hudController = UnityEngine.Object.FindFirstObjectByType<HUDController>(FindObjectsInactive.Include);
            ResultPanelUI resultPanel = UnityEngine.Object.FindFirstObjectByType<ResultPanelUI>(FindObjectsInactive.Include);
            EncyclopediaPanelUI encyclopediaPanel = UnityEngine.Object.FindFirstObjectByType<EncyclopediaPanelUI>(FindObjectsInactive.Include);
            AppLifecycleManager lifecycleManager = UnityEngine.Object.FindFirstObjectByType<AppLifecycleManager>(FindObjectsInactive.Include);

            // 1. 2단 카메라 리그(CameraRig + OrbitalCameraController) 구축 및 Main Camera 래핑
            Camera mainCamera = ResolveMainCamera();
            OrbitalCameraController orbitalCam = SetupCameraRig(mainCamera, slingshot, gameManager, feedbackManager, completed, warnings);

            // 2. 2D 도트 패럴랙스 우주 별빛 배경(StarfieldBackground) 구축
            SetupStarfieldBackground(mainCamera, completed);

            // 3. 4대 특수 천체 기믹(ArcShield / BinaryStar / BlackHole / Wormhole) StageLoader 하위 생성 및 연결
            SetupFourGimmicksOnStageLoader(stageLoader, orbitalCam, completed, warnings);

            // 4. 3성 마스터리 UI 추가 (ResultPanelUI + EncyclopediaSlotUI.prefab + EncyclopediaPanelUI 패시브 배너)
            SetupResultPanelMasteryStars(resultPanel, fontAsset, completed, warnings);
            SetupEncyclopediaSlotPrefabStars(fontAsset, completed, warnings);
            SetupEncyclopediaPassiveBanner(encyclopediaPanel, fontAsset, completed, warnings);

            // 5. 로비 우측 하단 [스킨] 대칭 버튼 + 운석 스킨 격납고(SkinShopPanel) 구축 및 HUD/AppLifecycle 연결
            SetupSkinShopUI(
                hudController,
                upgradeManager,
                gameManager,
                lifecycleManager,
                uiSprite,
                circleSprite,
                fontAsset,
                completed,
                warnings);

            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();
            LogSummary(completed, warnings);
        }

        private static OrbitalCameraController SetupCameraRig(
            Camera mainCamera,
            SlingshotController slingshot,
            GameManager gameManager,
            FeedbackManager feedbackManager,
            List<string> completed,
            List<string> warnings)
        {
            if (mainCamera == null)
            {
                warnings.Add("씬에서 Main Camera를 찾지 못해 CameraRig 구축을 건너뛰었습니다.");
                return null;
            }

            Transform camTf = mainCamera.transform;
            OrbitalCameraController orbitalCam = UnityEngine.Object.FindFirstObjectByType<OrbitalCameraController>(FindObjectsInactive.Include);
            Transform rigTf;

            if (orbitalCam != null)
            {
                rigTf = orbitalCam.transform;
            }
            else if (camTf.parent != null && string.Equals(camTf.parent.name, "CameraRig", StringComparison.Ordinal))
            {
                rigTf = camTf.parent;
                orbitalCam = GetOrAddComponent<OrbitalCameraController>(rigTf.gameObject);
            }
            else
            {
                GameObject rigObj = new GameObject("CameraRig");
                Undo.RegisterCreatedObjectUndo(rigObj, "Create CameraRig");
                rigTf = rigObj.transform;
                Vector3 camPos = camTf.position;
                rigTf.position = new Vector3(0f, 0f, camPos.z < -0.1f ? camPos.z : -10f);
                rigTf.rotation = Quaternion.identity;
                rigTf.localScale = Vector3.one;
                orbitalCam = rigObj.AddComponent<OrbitalCameraController>();
            }

            if (camTf.parent != rigTf)
            {
                Vector3 worldZPos = camTf.position;
                if (Mathf.Approximately(rigTf.position.z, 0f) && worldZPos.z < -0.1f)
                {
                    Undo.RecordObject(rigTf, "Sync CameraRig Z");
                    rigTf.position = new Vector3(0f, 0f, worldZPos.z);
                }

                Undo.SetTransformParent(camTf, rigTf, "Parent Main Camera under CameraRig");
            }

            Undo.RecordObject(camTf, "Reset Child Main Camera Local Transform");
            camTf.localPosition = Vector3.zero;
            camTf.localRotation = Quaternion.identity;
            camTf.localScale = Vector3.one;
            EditorUtility.SetDirty(camTf);

            // CameraViewportFitter 보존 확인
            GetOrAddComponent<CameraViewportFitter>(mainCamera.gameObject);

            // OrbitalCameraController 참조 연결
            SerializedObject orbSo = new SerializedObject(orbitalCam);
            SetObjectReference(orbSo, "_slingshotController", slingshot);
            SetObjectReference(orbSo, "_gameManager", gameManager);
            SetObjectReference(orbSo, "_childCameraTransform", camTf);
            SetFloatProperty(orbSo, "_starScreenOffsetY", 1.6f);
            orbSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(orbitalCam);

            // FeedbackManager가 자식 Main Camera를 가리키도록 보장
            if (feedbackManager != null)
            {
                SerializedObject fbSo = new SerializedObject(feedbackManager);
                SetObjectReference(fbSo, "_mainCamera", mainCamera);
                fbSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(feedbackManager);
            }

            completed.Add("2단 카메라 리그 구축: CameraRig(OrbitalCameraController) → Main Camera(localPosition=0, CameraViewportFitter/FeedbackManager 호환)");
            return orbitalCam;
        }

        private static void SetupStarfieldBackground(Camera mainCamera, List<string> completed)
        {
            StarfieldBackground starfield = UnityEngine.Object.FindFirstObjectByType<StarfieldBackground>(FindObjectsInactive.Include);
            if (starfield == null)
            {
                GameObject bgObj = new GameObject("StarfieldBackground");
                Undo.RegisterCreatedObjectUndo(bgObj, "Create StarfieldBackground");
                bgObj.transform.position = Vector3.zero;
                bgObj.transform.rotation = Quaternion.identity;
                bgObj.transform.localScale = Vector3.one;
                starfield = bgObj.AddComponent<StarfieldBackground>();
            }

            SerializedObject sfSo = new SerializedObject(starfield);
            SetObjectReference(sfSo, "_mainCamera", mainCamera);
            sfSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(starfield);
            completed.Add("StarfieldBackground(3단 깊이 패럴랙스 도트 별빛 105개) 배치 및 Main Camera 연결");
        }

        private static void SetupFourGimmicksOnStageLoader(
            StageLoader stageLoader,
            OrbitalCameraController orbitalCam,
            List<string> completed,
            List<string> warnings)
        {
            if (stageLoader == null)
            {
                warnings.Add("씬에서 StageLoader를 찾지 못해 4대 기믹 연결을 건너뛰었습니다.");
                return;
            }

            Transform loaderTf = stageLoader.transform;

            ArcShieldGimmick arcShield = FindOrCreateInactiveGimmick<ArcShieldGimmick>(loaderTf, "Gimmick_ArcShield");
            BinaryStarGimmick binaryStar = FindOrCreateInactiveGimmick<BinaryStarGimmick>(loaderTf, "Gimmick_BinaryStar");
            BlackHoleGimmick blackHole = FindOrCreateInactiveGimmick<BlackHoleGimmick>(loaderTf, "Gimmick_BlackHole");
            GetOrAddComponent<GravitySource>(blackHole.gameObject);
            WormholeGimmick wormhole = FindOrCreateInactiveGimmick<WormholeGimmick>(loaderTf, "Gimmick_Wormhole");

            SerializedObject loaderSo = new SerializedObject(stageLoader);
            SetObjectReference(loaderSo, "_orbitalCameraController", orbitalCam);
            SetObjectReference(loaderSo, "_arcShieldGimmick", arcShield);
            SetObjectReference(loaderSo, "_binaryStarGimmick", binaryStar);
            SetObjectReference(loaderSo, "_blackHoleGimmick", blackHole);
            SetObjectReference(loaderSo, "_wormholeGimmick", wormhole);
            loaderSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(stageLoader);

            completed.Add("4대 특수 천체 기믹(ArcShield / BinaryStar / BlackHole / Wormhole) StageLoader 하위 생성 및 참조 연결 완료");
        }

        private static T FindOrCreateInactiveGimmick<T>(Transform parent, string objName) where T : Component
        {
            T existing = parent.GetComponentInChildren<T>(true);
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                Transform child = parent.Find(objName);
                if (child != null)
                {
                    go = child.gameObject;
                }
                else
                {
                    go = new GameObject(objName);
                    Undo.RegisterCreatedObjectUndo(go, $"Create {objName}");
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = Vector3.zero;
                    go.transform.localRotation = Quaternion.identity;
                    go.transform.localScale = Vector3.one;
                }

                existing = GetOrAddComponent<T>(go);
            }

            if (go.activeSelf)
            {
                Undo.RecordObject(go, $"Deactivate {objName} Initial State");
                go.SetActive(false);
                EditorUtility.SetDirty(go);
            }

            return existing;
        }

        private static void SetupResultPanelMasteryStars(
            ResultPanelUI resultPanel,
            TMP_FontAsset fontAsset,
            List<string> completed,
            List<string> warnings)
        {
            if (resultPanel == null)
            {
                warnings.Add("ResultPanelUI를 찾지 못해 클리어 3성 표시 추가를 건너뛰었습니다.");
                return;
            }

            SerializedObject resSo = new SerializedObject(resultPanel);
            SerializedProperty clearGroupProp = resSo.FindProperty("_clearGroup");
            GameObject clearGroup = clearGroupProp != null ? clearGroupProp.objectReferenceValue as GameObject : null;
            if (clearGroup == null)
            {
                Transform found = resultPanel.transform.Find("SafeAreaContent/ClearView") ?? resultPanel.transform.Find("ClearView");
                clearGroup = found != null ? found.gameObject : resultPanel.gameObject;
            }

            Transform clearTf = clearGroup.transform;

            // 1. 대형 3성 별점 텍스트 (★ ★ ★)
            TMP_Text starsText = FindOrCreateTMP(
                clearTf,
                "ClearStarsText",
                "★ ★ ★",
                fontAsset,
                64f,
                40f,
                72f,
                FontStyles.Bold,
                GoldColor,
                TextAlignmentOptions.Center);
            SetAnchoredRect(
                starsText.rectTransform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -304f),
                new Vector2(560f, 84f));

            // 2. 마스터리 보너스 알림 텍스트 (보상 박스 하단 외부 24px 분리)
            TMP_Text bonusText = FindOrCreateTMP(
                clearTf,
                "ClearMasteryBonusText",
                "NEW 마스터리 보너스 +90 StarDust!",
                fontAsset,
                26f,
                18f,
                28f,
                FontStyles.Bold,
                SoftGoldColor,
                TextAlignmentOptions.Center);
            SetAnchoredRect(
                bonusText.rectTransform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -570f),
                new Vector2(740f, 44f));
            bonusText.gameObject.SetActive(false);

            SetObjectReference(resSo, "_clearStarsText", starsText);
            SetObjectReference(resSo, "_clearMasteryBonusText", bonusText);
            resSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(resultPanel);

            completed.Add("ResultPanelUI 클리어 화면 3성 마스터리 별점(ClearStarsText) 및 보너스 알림 텍스트 추가·연결");
        }

        private static void SetupEncyclopediaSlotPrefabStars(
            TMP_FontAsset fontAsset,
            List<string> completed,
            List<string> warnings)
        {
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(EncyclopediaSlotPrefabPath);
            if (prefabAsset == null)
            {
                warnings.Add($"EncyclopediaSlotUI 프리팹을 찾지 못했습니다: {EncyclopediaSlotPrefabPath}");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(EncyclopediaSlotPrefabPath);
            try
            {
                EncyclopediaSlotUI slotComp = root.GetComponent<EncyclopediaSlotUI>();
                if (slotComp == null)
                {
                    warnings.Add("EncyclopediaSlotUI 프리팹 루트에 EncyclopediaSlotUI 컴포넌트가 없습니다.");
                    return;
                }

                TMP_Text starsText = FindOrCreateTMP(
                    root.transform,
                    "StarsText",
                    "★ ★ ★",
                    fontAsset,
                    22f,
                    14f,
                    24f,
                    FontStyles.Bold,
                    GoldColor,
                    TextAlignmentOptions.Center);
                starsText.gameObject.layer = root.layer;

                // 별 아이콘과 별 이름 사이 중앙에 배치해 우측 상단 [최소 X발] 배지와의 겹침 원천 차단
                SetAnchoredRect(
                    starsText.rectTransform,
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 86f),
                    new Vector2(-24f, 30f));

                SerializedObject slotSo = new SerializedObject(slotComp);
                SetObjectReference(slotSo, "_starsText", starsText);
                slotSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(slotComp);

                PrefabUtility.SaveAsPrefabAsset(root, EncyclopediaSlotPrefabPath);
                completed.Add("EncyclopediaSlotUI.prefab 우측 상단 3성 표시(StarsText) 추가 및 프리팹 저장 완료");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void SetupEncyclopediaPassiveBanner(
            EncyclopediaPanelUI encyclopediaPanel,
            TMP_FontAsset fontAsset,
            List<string> completed,
            List<string> warnings)
        {
            if (encyclopediaPanel == null)
            {
                warnings.Add("EncyclopediaPanelUI를 찾지 못해 챕터 패시브 상태 배너 연결을 건너뛰었습니다.");
                return;
            }

            Transform panelTf = encyclopediaPanel.transform;
            Transform safeContent = panelTf.Find("SafeAreaContent") ?? panelTf;
            Transform headerTf = safeContent.Find("Header") ?? safeContent;

            TMP_Text passiveText = FindOrCreateTMP(
                headerTf,
                "ChapterPassiveStatusText",
                "누적 ★0 · 챕터 10/10 완성 시 영구 보너스 활성",
                fontAsset,
                21f,
                14f,
                22f,
                FontStyles.Normal,
                MutedCyanColor,
                TextAlignmentOptions.Left);

            // Header 하단 좌측 영역(닫기 버튼 우측 120px 회피)에 깔끔히 배치
            SetAnchoredRect(
                passiveText.rectTransform,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 0f),
                new Vector2(20f, 4f),
                new Vector2(-150f, 30f));

            SerializedObject encSo = new SerializedObject(encyclopediaPanel);
            SetObjectReference(encSo, "_chapterPassiveStatusText", passiveText);
            encSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(encyclopediaPanel);

            completed.Add("EncyclopediaPanelUI 헤더 챕터 패시브 활성 상태 텍스트(ChapterPassiveStatusText) 추가·연결");
        }

        private static void SetupSkinShopUI(
            HUDController hudController,
            UpgradeManager upgradeManager,
            GameManager gameManager,
            AppLifecycleManager lifecycleManager,
            Sprite uiSprite,
            Sprite circleSprite,
            TMP_FontAsset fontAsset,
            List<string> completed,
            List<string> warnings)
        {
            if (hudController == null)
            {
                warnings.Add("HUDController(HUDCanvas)를 찾지 못해 운석 스킨 UI 구축을 건너뛰었습니다.");
                return;
            }

            Transform canvasTf = hudController.transform;
            Transform safeAreaRoot = canvasTf.Find("SafeAreaRoot") ?? canvasTf;

            // 1. 로비 우측 하단 [스킨] 배지 버튼 (좌측 하단 LobbyEncyclopediaButton과 완벽 좌우 대칭, 절대 비겹침)
            Transform lobbyOverlay = safeAreaRoot.Find("LobbyOverlay") ?? canvasTf.Find("LobbyOverlay");
            Button skinShopButton = null;
            TMP_Text equippedSubtitle = null;

            if (lobbyOverlay != null)
            {
                Transform slideContent = lobbyOverlay.Find("LobbySlideContent") ?? lobbyOverlay;
                RectTransform btnRect = FindOrCreateUIObject(slideContent, "LobbySkinShopButton");
                // 좌측 LobbyEncyclopediaButton = anchor(0,0), pos(+24, +260), size(252, 118)
                // 우측 LobbySkinShopButton     = anchor(1,0), pos(-24, +260), size(252, 118)
                SetAnchoredRect(
                    btnRect,
                    new Vector2(1f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(-24f, 260f),
                    new Vector2(252f, 118f));

                Image bgImg = ConfigureImage(btnRect.gameObject, uiSprite, SkinThumbBgColor, Image.Type.Sliced, raycastTarget: true);
                skinShopButton = GetOrAddComponent<Button>(btnRect.gameObject);
                skinShopButton.targetGraphic = bgImg;

                RectTransform accentBar = FindOrCreateUIObject(btnRect, "AccentBar");
                SetAnchoredRect(accentBar, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 8f));
                ConfigureImage(accentBar.gameObject, uiSprite, SkinThumbAccentColor, Image.Type.Sliced, raycastTarget: false);

                RectTransform iconRect = FindOrCreateUIObject(btnRect, "SkinIcon");
                SetAnchoredRect(iconRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44f, -2f), new Vector2(48f, 48f));
                ConfigureImage(iconRect.gameObject, circleSprite, SkinThumbAccentColor, Image.Type.Simple, raycastTarget: false, preserveAspect: true);

                TMP_Text titleText = FindOrCreateTMP(
                    btnRect,
                    "TitleText",
                    "운석 스킨",
                    fontAsset,
                    28f,
                    18f,
                    30f,
                    FontStyles.Bold,
                    Color.white,
                    TextAlignmentOptions.Left);
                SetAnchoredRect(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(36f, -18f), new Vector2(-92f, 40f));

                equippedSubtitle = FindOrCreateTMP(
                    btnRect,
                    "EquippedSkinText",
                    "기본 운석",
                    fontAsset,
                    22f,
                    15f,
                    24f,
                    FontStyles.Bold,
                    SoftGoldColor,
                    TextAlignmentOptions.Left);
                SetAnchoredRect(equippedSubtitle.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(36f, 16f), new Vector2(-92f, 34f));

                completed.Add("로비 우측 하단 [운석 스킨] 엄지 영역 대칭 버튼 배치 (좌측 천체 도감 버튼과 대칭, 528px 중앙 여유)");
            }
            else
            {
                warnings.Add("LobbyOverlay를 찾지 못해 로비 [스킨] 버튼 생성을 건너뛰었습니다.");
            }

            // 2. SkinShopPanel 모달 구축 (2열 × 3행 = 6종 스킨 카드)
            RectTransform modalRoot = FindOrCreateUIObject(canvasTf, "SkinShopPanel");
            SetStretchRect(modalRoot, Vector2.zero, Vector2.zero);
            ConfigureImage(modalRoot.gameObject, uiSprite, ModalDimColor, Image.Type.Simple, raycastTarget: true);

            // ExitConfirmPanel / SplashLoadingPanel 아래에 배치해 최상위 오버레이 우선순위 보호
            PlaceBelowTopOverlays(canvasTf, modalRoot);

            RectTransform safeContent = FindOrCreateUIObject(modalRoot, "SafeAreaContent");
            SetStretchRect(safeContent, Vector2.zero, Vector2.zero);
            SafeAreaFitter safeFitter = GetOrAddComponent<SafeAreaFitter>(safeContent.gameObject);
            SerializedObject safeSo = new SerializedObject(safeFitter);
            SetFloatProperty(safeSo, "_minBottomPaddingPx", DefaultMinBottomSafePaddingPx);
            safeSo.ApplyModifiedPropertiesWithoutUndo();

            RectTransform cardContainer = FindOrCreateUIObject(safeContent, "ModalCard");
            SetStretchRect(cardContainer, new Vector2(28f, 96f), new Vector2(-28f, -96f));
            ConfigureImage(cardContainer.gameObject, uiSprite, ModalCardColor, Image.Type.Sliced, raycastTarget: true);

            // Header
            RectTransform headerRect = FindOrCreateUIObject(cardContainer, "Header");
            SetAnchoredRect(headerRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(-36f, 118f));

            TMP_Text modalTitle = FindOrCreateTMP(
                headerRect,
                "ModalTitleText",
                "운석 격납고 · 스킨",
                fontAsset,
                40f,
                26f,
                44f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Left);
            SetAnchoredRect(modalTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(8f, 0f), new Vector2(-120f, 54f));

            TMP_Text headerBalance = FindOrCreateTMP(
                headerRect,
                "HeaderBalanceText",
                "StarDust: 0   ·   누적 ★0",
                fontAsset,
                26f,
                18f,
                28f,
                FontStyles.Bold,
                GoldColor,
                TextAlignmentOptions.Left);
            SetAnchoredRect(headerBalance.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(8f, 8f), new Vector2(-120f, 40f));

            RectTransform closeRect = FindOrCreateUIObject(headerRect, "CloseButton");
            SetAnchoredRect(closeRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(92f, 92f));
            Image closeBg = ConfigureImage(closeRect.gameObject, uiSprite, CloseButtonColor, Image.Type.Sliced, raycastTarget: true);
            Button closeBtn = GetOrAddComponent<Button>(closeRect.gameObject);
            closeBtn.targetGraphic = closeBg;
            TMP_Text closeLabel = FindOrCreateTMP(closeRect, "CloseLabel", "✕", fontAsset, 36f, 24f, 40f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            SetStretchRect(closeLabel.rectTransform, Vector2.zero, Vector2.zero);

            // 2열 그리드 컨테이너 (6종 스킨 카드)
            RectTransform gridRect = FindOrCreateUIObject(cardContainer, "SkinCardsGrid");
            SetStretchRect(gridRect, new Vector2(24f, 28f), new Vector2(-24f, -152f));

            GridLayoutGroup grid = GetOrAddComponent<GridLayoutGroup>(gridRect.gameObject);
            grid.cellSize = new Vector2(448f, 340f);
            grid.spacing = new Vector2(22f, 22f);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;

            AsteroidSkinPreset[] presets = AsteroidSkinCatalog.Presets;
            SkinShopPanelUI skinShopComp = GetOrAddComponent<SkinShopPanelUI>(modalRoot.gameObject);
            SerializedObject shopSo = new SerializedObject(skinShopComp);
            SerializedProperty cardsProp = shopSo.FindProperty("_skinCards");
            cardsProp.arraySize = presets.Length;

            for (int i = 0; i < presets.Length; i++)
            {
                AsteroidSkinPreset preset = presets[i];
                RectTransform cardRect = FindOrCreateUIObject(gridRect, $"SkinCard_{i:D2}_{preset.Id}");
                Image cardBg = ConfigureImage(cardRect.gameObject, uiSprite, SkinCardBgColor, Image.Type.Sliced, raycastTarget: false);

                // 트레일 미리보기 스트립 + 운석 코어 원형 미리보기
                RectTransform trailPreviewRect = FindOrCreateUIObject(cardRect, "PreviewTrailImage");
                SetAnchoredRect(trailPreviewRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-28f, -52f), new Vector2(140f, 18f));
                Color trailSolid = preset.TrailHeadColor;
                trailSolid.a = 1f;
                Image trailImg = ConfigureImage(trailPreviewRect.gameObject, uiSprite, trailSolid, Image.Type.Sliced, raycastTarget: false);

                RectTransform corePreviewRect = FindOrCreateUIObject(cardRect, "PreviewCoreImage");
                SetAnchoredRect(corePreviewRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(46f, -34f), new Vector2(54f, 54f));
                Image coreImg = ConfigureImage(corePreviewRect.gameObject, circleSprite, preset.CoreColor, Image.Type.Simple, raycastTarget: false, preserveAspect: true);

                TMP_Text nameText = FindOrCreateTMP(
                    cardRect,
                    "NameText",
                    preset.DisplayName,
                    fontAsset,
                    30f,
                    20f,
                    32f,
                    FontStyles.Bold,
                    Color.white,
                    TextAlignmentOptions.Center);
                SetAnchoredRect(nameText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -108f), new Vector2(-24f, 42f));

                TMP_Text descText = FindOrCreateTMP(
                    cardRect,
                    "DescriptionText",
                    preset.Description,
                    fontAsset,
                    20f,
                    14f,
                    22f,
                    FontStyles.Normal,
                    MutedCyanColor,
                    TextAlignmentOptions.Center,
                    wrap: true);
                SetAnchoredRect(descText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -154f), new Vector2(-28f, 76f));

                RectTransform actionRect = FindOrCreateUIObject(cardRect, "ActionButton");
                SetAnchoredRect(actionRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(-32f, 70f));
                Image actionBg = ConfigureImage(actionRect.gameObject, uiSprite, new Color(0.20f, 0.62f, 0.96f, 1f), Image.Type.Sliced, raycastTarget: true);
                Button actionBtn = GetOrAddComponent<Button>(actionRect.gameObject);
                actionBtn.targetGraphic = actionBg;

                TMP_Text actionLabel = FindOrCreateTMP(
                    actionRect,
                    "ActionLabelText",
                    preset.StarDustCost <= 0 ? "장착중" : $"{preset.StarDustCost} Dust",
                    fontAsset,
                    26f,
                    18f,
                    28f,
                    FontStyles.Bold,
                    Color.white,
                    TextAlignmentOptions.Center);
                SetStretchRect(actionLabel.rectTransform, new Vector2(10f, 4f), new Vector2(-10f, -4f));

                SerializedProperty elem = cardsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("CardBackground").objectReferenceValue = cardBg;
                elem.FindPropertyRelative("PreviewCoreImage").objectReferenceValue = coreImg;
                elem.FindPropertyRelative("PreviewTrailImage").objectReferenceValue = trailImg;
                elem.FindPropertyRelative("NameText").objectReferenceValue = nameText;
                elem.FindPropertyRelative("DescriptionText").objectReferenceValue = descText;
                elem.FindPropertyRelative("ActionButton").objectReferenceValue = actionBtn;
                elem.FindPropertyRelative("ActionButtonBackground").objectReferenceValue = actionBg;
                elem.FindPropertyRelative("ActionLabelText").objectReferenceValue = actionLabel;
            }

            SetObjectReference(shopSo, "_upgradeManager", upgradeManager);
            SetObjectReference(shopSo, "_gameManager", gameManager);
            SetObjectReference(shopSo, "_panelRoot", modalRoot.gameObject);
            SetObjectReference(shopSo, "_closeButton", closeBtn);
            SetObjectReference(shopSo, "_headerBalanceText", headerBalance);
            shopSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(skinShopComp);

            modalRoot.gameObject.SetActive(false);

            // 3. HUDController 참조 연결
            SerializedObject hudSo = new SerializedObject(hudController);
            SetObjectReference(hudSo, "_skinShopButton", skinShopButton);
            SetObjectReference(hudSo, "_skinShopEquippedText", equippedSubtitle);
            SetObjectReference(hudSo, "_skinShopPanel", skinShopComp);
            hudSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hudController);

            // 4. AppLifecycleManager 뒤로가기 스택 등록
            if (lifecycleManager != null)
            {
                SerializedObject lifeSo = new SerializedObject(lifecycleManager);
                SetObjectReference(lifeSo, "_skinShopPanel", skinShopComp);
                lifeSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(lifecycleManager);
            }

            completed.Add("SkinShopPanel(6종 2열 그리드 운석 격납고) 생성, 한글 폰트 적용 및 HUDController·AppLifecycleManager 연결 완료");
        }

        private static void PlaceBelowTopOverlays(Transform canvasTf, Transform target)
        {
            int insertIndex = canvasTf.childCount - 1;
            for (int i = 0; i < canvasTf.childCount; i++)
            {
                Transform child = canvasTf.GetChild(i);
                if (child == target)
                {
                    continue;
                }

                if (string.Equals(child.name, "ExitConfirmPanel", StringComparison.Ordinal)
                    || string.Equals(child.name, "SplashLoadingPanel", StringComparison.Ordinal))
                {
                    insertIndex = Mathf.Min(insertIndex, i);
                }
            }

            target.SetSiblingIndex(Mathf.Clamp(insertIndex, 0, canvasTf.childCount - 1));
        }

        private static Camera ResolveMainCamera()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                return cam;
            }

            return UnityEngine.Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include);
        }

        private static Sprite ResolveCircleSprite()
        {
            string path = AssetDatabase.GUIDToAssetPath(BuiltinCircleSpriteGuid);
            if (!string.IsNullOrEmpty(path))
            {
                Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (s != null) return s;
            }

            return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        }

        private static TMP_FontAsset ResolvePreferredFontAsset()
        {
            string[] projectGuids = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets/_Project" });
            for (int i = 0; i < projectGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(projectGuids[i]);
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (font != null) return font;
            }

            string[] allGuids = AssetDatabase.FindAssets("t:TMP_FontAsset");
            for (int i = 0; i < allGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(allGuids[i]);
                if (path.IndexOf("Noto", StringComparison.OrdinalIgnoreCase) >= 0
                    || path.IndexOf("Pretendard", StringComparison.OrdinalIgnoreCase) >= 0
                    || path.IndexOf("Nanum", StringComparison.OrdinalIgnoreCase) >= 0
                    || path.IndexOf("Korean", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                    if (font != null) return font;
                }
            }

            return TMP_Settings.defaultFontAsset;
        }

        private static RectTransform FindOrCreateUIObject(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                return GetOrAddComponent<RectTransform>(existing.gameObject);
            }

            GameObject obj = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(obj, $"Create UI {name}");
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            return rect;
        }

        private static TMP_Text FindOrCreateTMP(
            Transform parent,
            string name,
            string text,
            TMP_FontAsset fontAsset,
            float fontSize,
            float minSize,
            float maxSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions alignment,
            bool wrap = false)
        {
            RectTransform rect = FindOrCreateUIObject(parent, name);
            TextMeshProUGUI tmp = GetOrAddComponent<TextMeshProUGUI>(rect.gameObject);
            Undo.RecordObject(tmp, $"Configure TMP {name}");
            if (fontAsset != null)
            {
                tmp.font = fontAsset;
            }
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = minSize;
            tmp.fontSizeMax = maxSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            EditorUtility.SetDirty(tmp);
            return tmp;
        }

        private static Image ConfigureImage(
            GameObject go,
            Sprite sprite,
            Color color,
            Image.Type imageType,
            bool raycastTarget,
            bool preserveAspect = false)
        {
            Image img = GetOrAddComponent<Image>(go);
            Undo.RecordObject(img, $"Configure Image {go.name}");
            if (sprite != null)
            {
                img.sprite = sprite;
            }
            img.color = color;
            img.type = imageType;
            img.raycastTarget = raycastTarget;
            img.preserveAspect = preserveAspect;
            EditorUtility.SetDirty(img);
            return img;
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            if (comp == null)
            {
                comp = Undo.AddComponent<T>(go);
            }
            return comp;
        }

        private static void SetStretchRect(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            Undo.RecordObject(rect, $"Stretch {rect.name}");
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            rect.localScale = Vector3.one;
            EditorUtility.SetDirty(rect);
        }

        private static void SetAnchoredRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            Undo.RecordObject(rect, $"Layout {rect.name}");
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = sizeDelta;
            rect.localScale = Vector3.one;
            EditorUtility.SetDirty(rect);
        }

        private static void SetObjectReference(SerializedObject so, string propName, UnityEngine.Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
            }
            else
            {
                Debug.LogWarning($"[Patch3SetupTool] 프로퍼티를 찾지 못했습니다: {so.targetObject.GetType().Name}.{propName}");
            }
        }

        private static void SetFloatProperty(SerializedObject so, string propName, float value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.floatValue = value;
            }
        }

        private static void LogSummary(List<string> completed, List<string> warnings)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(512);
            sb.AppendLine("[Patch3SetupTool] 패치 3 씬·기믹·마스터리·스킨 격납고 원클릭 셋업 완료!");
            for (int i = 0; i < completed.Count; i++)
            {
                sb.Append("  ✓ ").AppendLine(completed[i]);
            }

            for (int i = 0; i < warnings.Count; i++)
            {
                sb.Append("  ⚠ ").AppendLine(warnings[i]);
            }

            Debug.Log(sb.ToString());
        }
    }
}
#endif
