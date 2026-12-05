#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using StarForger.Core;
using StarForger.Gameplay;
using StarForger.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StarForger.Editor
{
    /// <summary>
    /// 패치 2 UI 구축 및 실기기(세로로 긴 19.5:9~20:9 비율 + 안드로이드 3버튼 내비게이션 바)에서
    /// 발생하는 UI 글자 겹침·버튼 충돌·하단 바 침범·도감 배경 비침 문제를 원클릭으로 일괄 교정하는 에디터 도구입니다.
    /// </summary>
    public static class Patch2UIPackager
    {
        private const string ApplyPatch2MenuPath = "StarForger/Legacy/Patch 2/Apply Patch 2 UI (Thumb Zone, Virtual Encyclopedia, Splash, Exit)";
        private const string FixOverlapMenuPath = "StarForger/Legacy/Patch 2/Fix Patch 2 UI Overlap & Margins";
        private const string SetupChapterDropdownMenuPath = "StarForger/Legacy/Patch 2/Setup Chapter Dropdown UI";
        private const string BuiltinCircleSpriteGuid = "a86470a33a6bf42c4b3595704624658b";
        private const string ProjectAssetsRoot = "Assets/_Project";

        // SafeArea 및 공통 여백 기준 (1080x1920 Match 0.5, S25 Ultra 등 좁고 긴 비율 완전 호환)
        private const float DefaultMinBottomSafePaddingPx = 48f;
        private const float ScreenHorizontalMarginPx = 24f;
        private const float TopHudTopInsetPx = 16f;
        private const float TopActionHeightPx = 118f;
        private const float TopActionGapPx = 20f;
        private const float AmmoBarBottomMarginPx = 44f;
        private const float UpgradePanelBottomMarginPx = 24f;
        private const float UpgradePanelHeightPx = 210f;
        private const float UpgradeCardSpacingPx = 14f;
        private const float UpgradeCardTextInnerPaddingPx = 12f;
        private const float EncyclopediaCardGapAboveUpgradePx = 26f;

        // 천체 도감 5단 수직 분리 픽셀 규격 (SafeAreaContent 내부)
        private const float EncHeaderTopInsetPx = 16f;
        private const float EncHeaderHeightPx = 100f;
        private const float EncRow1ToRow2GapPx = 20f;
        private const float EncCategoryRowHeightPx = 72f;
        private const float EncRow2ToRow3GapPx = 16f;
        private const float EncFilterRowHeightPx = 60f;
        private const float EncRow3ToScrollGapPx = 16f;
        private const float EncScrollToDetailGapPx = 20f;
        private const float EncDetailBottomMarginPx = 16f;
        private const float EncDetailHeightPx = 450f;

        private static readonly string[] CategoryTabNames =
        {
            "Tab_All",
            "Tab_Dwarf",
            "Tab_MainSequence",
            "Tab_Giant",
            "Tab_Supergiant",
            "Tab_Exotic"
        };

        private static readonly string[] CategoryTabLabels =
        {
            "전체",
            "왜성",
            "주계열성",
            "거성",
            "초거성",
            "특이천체"
        };

        private static readonly Color SplashDeepSpaceColor = new Color(0.039f, 0.055f, 0.102f, 1.00f); // #0A0E1A (불투명)
        private static readonly Color EncyclopediaOpaqueBgColor = new Color(0.039f, 0.055f, 0.102f, 1.00f); // #0A0E1A (완전 불투명)
        private static readonly Color EncyclopediaDetailBgColor = new Color(0.08f, 0.11f, 0.20f, 0.99f);
        private static readonly Color EncyclopediaScrollBgColor = new Color(0.06f, 0.09f, 0.16f, 0.94f);
        private static readonly Color ModalDimColor = new Color(0.02f, 0.04f, 0.09f, 0.84f);
        private static readonly Color ModalCardColor = new Color(0.10f, 0.14f, 0.24f, 0.98f);
        private static readonly Color ThumbCardBgColor = new Color(0.13f, 0.23f, 0.44f, 0.96f);
        private static readonly Color ThumbCardAccentColor = new Color(0.32f, 0.78f, 1.00f, 1.00f);
        private static readonly Color RedDotColor = new Color(1.00f, 0.22f, 0.28f, 1.00f);
        private static readonly Color GoldAccent = new Color(1.00f, 0.86f, 0.26f, 1.00f);
        private static readonly Color GoldTextColor = new Color(1.00f, 0.93f, 0.64f, 1.00f);
        private static readonly Color TabSelectedColor = new Color(0.20f, 0.64f, 0.98f, 1.00f);
        private static readonly Color TabUnselectedColor = new Color(0.14f, 0.18f, 0.29f, 0.98f);
        private static readonly Color FilterOffColor = new Color(0.16f, 0.20f, 0.30f, 0.98f);
        private static readonly Color CancelButtonColor = new Color(0.22f, 0.28f, 0.40f, 1.00f);
        private static readonly Color ExitButtonColor = new Color(0.84f, 0.22f, 0.26f, 1.00f);
        private static readonly Color SliderTrackColor = new Color(0.10f, 0.15f, 0.26f, 0.92f);
        private static readonly Color SliderFillCyan = new Color(0.26f, 0.86f, 1.00f, 1.00f);

        private struct TopHudLayoutRefs
        {
            public Button SettingsButton;
            public CanvasGroup StageInfoGroup;
            public Image CurrentStageBadgeBackground;
        }

        private struct EncyclopediaDetailExtras
        {
            public TMP_Text ChapterRegionText;
            public GameObject BossBadge;
        }

        private struct ChapterDropdownRefs
        {
            public GameObject DropdownPanel;
            public Button DismissBlocker;
            public ScrollRect ScrollRect;
            public Transform Content;
            public Button ItemTemplate;
        }

        private struct ThumbEncyclopediaRefs
        {
            public Button Button;
            public RectTransform ButtonRect;
            public TMP_Text CollectionText;
            public GameObject RedDot;
        }

        [MenuItem(ApplyPatch2MenuPath, false, 510)]
        public static void ApplyPatch2UI()
        {
            RunPatch2Pipeline(includeFullModalBuild: true, logHeader: "패치 2 UI 자동 구축 및 여백/비겹침 보정이 완료되었습니다.");
        }

        [MenuItem(FixOverlapMenuPath, false, 511)]
        public static void FixPatch2UIOverlapAndMargins()
        {
            RunPatch2Pipeline(includeFullModalBuild: true, logHeader: "실기기 UI 겹침 · 여백 · 하단 바 · 도감 레이아웃 일괄 교정이 완료되었습니다.");
        }

        [MenuItem(SetupChapterDropdownMenuPath, false, 512)]
        public static void SetupChapterDropdownUI()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogError("[Patch2UIPackager] 유효한 활성 씬이 없습니다. MainGame 씬을 연 뒤 실행해 주세요.");
                return;
            }

            List<string> completedItems = new List<string>(12);
            List<string> warnings = new List<string>(4);

            Sprite uiPanelSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            TMP_FontAsset fontAsset = ResolvePreferredFontAsset();

            if (fontAsset != null)
            {
                completedItems.Add($"한글 TMP 폰트 자동 적용: {fontAsset.name}");
            }
            else
            {
                warnings.Add("TMP_FontAsset을 찾지 못했습니다. 실행 후 StarForger > Apply Korean TMP Font로 한글 폰트를 적용해 주세요.");
            }

            EncyclopediaPanelUI encyclopediaPanel = UnityEngine.Object.FindFirstObjectByType<EncyclopediaPanelUI>(FindObjectsInactive.Include);
            if (encyclopediaPanel == null)
            {
                Debug.LogError("[Patch2UIPackager] 씬에서 EncyclopediaPanelUI를 찾지 못했습니다.");
                return;
            }

            Transform panelTransform = encyclopediaPanel.transform;
            Transform safeContent = panelTransform.Find("SafeAreaContent");
            if (safeContent == null)
            {
                safeContent = panelTransform;
                warnings.Add("EncyclopediaPanel/SafeAreaContent가 없어 루트에 드롭다운을 배치했습니다. 'StarForger > Fix Patch 2 UI Overlap & Margins' 실행을 권장합니다.");
            }

            ChapterDropdownRefs dropdownRefs = BuildChapterDropdownHierarchy(safeContent, uiPanelSprite, fontAsset, completedItems);

            SerializedObject encSo = new SerializedObject(encyclopediaPanel);
            SetObjectReference(encSo, "_chapterDropdownPanel", dropdownRefs.DropdownPanel);
            SetObjectReference(encSo, "_dropdownDismissBlocker", dropdownRefs.DismissBlocker);
            SetObjectReference(encSo, "_chapterDropdownScrollRect", dropdownRefs.ScrollRect);
            SetObjectReference(encSo, "_chapterDropdownContent", dropdownRefs.Content);
            SetObjectReference(encSo, "_chapterDropdownItemTemplate", dropdownRefs.ItemTemplate);
            SetFloatProperty(encSo, "_chapterDropdownMaxHeight", 520f);
            encSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(encyclopediaPanel);
            completedItems.Add("EncyclopediaPanelUI 드롭다운 패널 · 투명 Blocker · ScrollRect · 아이템 템플릿 참조 연결 완료");

            // PendulumOrbit 조준 중 실시간 이동 Inspector 값 동기화
            SlingshotController slingshot = UnityEngine.Object.FindFirstObjectByType<SlingshotController>(FindObjectsInactive.Include);
            if (slingshot != null)
            {
                SerializedObject slingSo = new SerializedObject(slingshot);
                SetBoolProperty(slingSo, "_continuePendulumWhileAiming", true);
                SetFloatProperty(slingSo, "_pendulumAimSpeedMultiplier", 1f);
                slingSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(slingshot);
                completedItems.Add("SlingshotController PendulumOrbit 조준 중 실시간 이동(_continuePendulumWhileAiming=true, Multiplier=1.0) 동기화");
            }

            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();
            LogSummary("천체 도감 챕터 드롭다운 팝업 UI 자동 구축 및 연결이 완료되었습니다.", completedItems, warnings);
        }

        private static void RunPatch2Pipeline(bool includeFullModalBuild, string logHeader)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogError("[Patch2UIPackager] 유효한 활성 씬이 없습니다. MainGame 씬을 연 뒤 실행해 주세요.");
                return;
            }

            List<string> completedItems = new List<string>(28);
            List<string> warnings = new List<string>(8);

            Sprite uiPanelSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Sprite circleSprite = ResolveCircleSprite();
            TMP_FontAsset fontAsset = ResolvePreferredFontAsset();

            if (fontAsset != null)
            {
                completedItems.Add($"한글 TMP 폰트 자동 할당 준비: {fontAsset.name}");
            }
            else
            {
                warnings.Add("TMP_FontAsset을 찾지 못했습니다. 실행 후 StarForger > Apply Korean TMP Font로 한글 폰트를 적용해 주세요.");
            }

            GameManager gameManager = UnityEngine.Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            UpgradeManager upgradeManager = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>(FindObjectsInactive.Include);
            StageLoader stageLoader = UnityEngine.Object.FindFirstObjectByType<StageLoader>(FindObjectsInactive.Include);
            SlingshotController slingshotController = UnityEngine.Object.FindFirstObjectByType<SlingshotController>(FindObjectsInactive.Include);
            HUDController hudController = UnityEngine.Object.FindFirstObjectByType<HUDController>(FindObjectsInactive.Include);
            EncyclopediaPanelUI encyclopediaPanel = UnityEngine.Object.FindFirstObjectByType<EncyclopediaPanelUI>(FindObjectsInactive.Include);
            SettingsPanelUI settingsPanel = UnityEngine.Object.FindFirstObjectByType<SettingsPanelUI>(FindObjectsInactive.Include);

            if (hudController == null)
            {
                Debug.LogError("[Patch2UIPackager] 씬에서 HUDController(HUDCanvas)를 찾지 못했습니다. 먼저 'StarForger > Package Hyper-Casual UI'를 실행해 주세요.");
                return;
            }

            Transform canvasTransform = hudController.transform;
            Transform safeAreaRoot = EnsureSafeAreaRoot(canvasTransform, completedItems);

            // 1. 상단 HUD 교정 (StarDust & Settings 높이 118px/세로 중심 일치 + 20px 간격 + StageInfoGroup 분리)
            TopHudLayoutRefs topHudRefs = FixTopHudLayout(safeAreaRoot, canvasTransform, completedItems, warnings);

            // 2. 하단 AmmoIconBar 교정 (SafeAreaRoot 내부 보장 + 하단 44px 여백 + CanvasGroup 부착)
            CanvasGroup ammoBarGroup = FixAmmoIconBarLayout(safeAreaRoot, canvasTransform, completedItems, warnings);

            // 3. 로비 오버레이 교정 (TitleLogoGroup, 좌우 24px 업그레이드 패널, 내부 12px AutoSize, 천체 도감 좌측 24px 정렬, DragGuide)
            ThumbEncyclopediaRefs thumbEncyclopedia = FixLobbyAndThumbZoneLayout(
                safeAreaRoot,
                canvasTransform,
                uiPanelSprite,
                circleSprite,
                fontAsset,
                completedItems,
                warnings);

            // 실패 결과 패널 내부 인라인 업그레이드 카드 텍스트 패딩도 함께 보호
            FixInlineResultUpgradePanels(canvasTransform, completedItems);

            // 4. HUDController 참조 연결 (기존 SerializeField 보존)
            WireHudControllerPatch2(
                hudController,
                stageLoader,
                slingshotController,
                topHudRefs,
                ammoBarGroup,
                thumbEncyclopedia,
                completedItems);

            // 5. 천체 도감 교정 (풀스크린 불투명 배경 분리 + 내부 SafeAreaContent + 5단 절대 비겹침 + 가상화 스크롤)
            if (encyclopediaPanel != null)
            {
                UpgradeAndFixEncyclopediaLayout(
                    encyclopediaPanel,
                    uiPanelSprite,
                    circleSprite,
                    fontAsset,
                    completedItems,
                    warnings);
            }
            else
            {
                warnings.Add("씬에서 EncyclopediaPanelUI를 찾지 못해 천체 도감 레이아웃 교정을 건너뛰었습니다.");
            }

            // 6. 최상위 모달(ExitConfirmPanel / SplashLoadingPanel) 및 AppLifecycleManager 보장
            if (includeFullModalBuild)
            {
                ExitConfirmPanelUI exitConfirmPanel = BuildExitConfirmPanel(
                    canvasTransform,
                    uiPanelSprite,
                    fontAsset,
                    completedItems);

                SplashLoadingUI splashLoadingUI = BuildSplashLoadingPanel(
                    canvasTransform,
                    gameManager,
                    upgradeManager,
                    uiPanelSprite,
                    circleSprite,
                    fontAsset,
                    completedItems);

                SetupAppLifecycleManager(
                    gameManager,
                    upgradeManager,
                    encyclopediaPanel,
                    settingsPanel,
                    exitConfirmPanel,
                    splashLoadingUI,
                    completedItems);
            }

            // 7. 캔버스 내부 모든 SafeAreaFitter에 최소 하단 안전 패딩(48px) 일괄 적용
            ApplyMinBottomPaddingToAllSafeAreas(canvasTransform, completedItems);

            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();
            LogSummary(logHeader, completedItems, warnings);
        }

        private static Transform EnsureSafeAreaRoot(Transform canvasTransform, List<string> completedItems)
        {
            Transform existing = canvasTransform.Find("SafeAreaRoot");
            if (existing != null)
            {
                SafeAreaFitter existingFitter = GetOrAddComponent<SafeAreaFitter>(existing.gameObject);
                ConfigureSafeAreaFitter(existingFitter, DefaultMinBottomSafePaddingPx);
                return existing;
            }

            RectTransform safeRect = FindOrCreateUIObject(canvasTransform, "SafeAreaRoot");
            safeRect.SetAsFirstSibling();
            SetStretchRect(safeRect, Vector2.zero, Vector2.zero);
            SafeAreaFitter fitter = GetOrAddComponent<SafeAreaFitter>(safeRect.gameObject);
            ConfigureSafeAreaFitter(fitter, DefaultMinBottomSafePaddingPx);
            completedItems.Add($"SafeAreaRoot 컨테이너 보완 및 SafeAreaFitter(_minBottomPaddingPx={DefaultMinBottomSafePaddingPx:0}px) 부착");
            return safeRect;
        }

        private static TopHudLayoutRefs FixTopHudLayout(
            Transform safeAreaRoot,
            Transform canvasTransform,
            List<string> completedItems,
            List<string> warnings)
        {
            TopHudLayoutRefs refs = default;
            Transform topHud = FindChildWithFallback(safeAreaRoot, canvasTransform, "TopProgressHUD");
            if (topHud == null)
            {
                warnings.Add("TopProgressHUD를 찾지 못해 상단 HUD 교정을 건너뛰었습니다.");
                return refs;
            }

            EnsureParent(topHud, safeAreaRoot);
            RectTransform topHudRect = GetOrAddComponent<RectTransform>(topHud.gameObject);
            SetTopStretchRect(topHudRect, 316f, TopHudTopInsetPx, 0f, 0f);

            // 1. 우상단 액션 행: StarDust 알약 박스와 [설정] 버튼 높이(118px)·세로 중심(y=0) 완전 일치 + 20px 간격
            Transform actionRow = topHud.Find("TopActionRow");
            if (actionRow != null)
            {
                RectTransform actionRowRect = GetOrAddComponent<RectTransform>(actionRow.gameObject);
                SetTopStretchRect(actionRowRect, TopActionHeightPx, 0f, ScreenHorizontalMarginPx, ScreenHorizontalMarginPx);

                // 구버전 상단 소형 도감 버튼은 비활성 유지
                Transform oldEncButton = actionRow.Find("EncyclopediaIconButton");
                if (oldEncButton != null && oldEncButton.gameObject.activeSelf)
                {
                    Undo.RecordObject(oldEncButton.gameObject, "Deactivate Legacy Top Encyclopedia Button");
                    oldEncButton.gameObject.SetActive(false);
                    EditorUtility.SetDirty(oldEncButton.gameObject);
                }

                // [설정] 버튼: 118 x 118 px, 우측 끝 세로 중앙
                Transform settingsTf = actionRow.Find("SettingsIconButton");
                if (settingsTf != null)
                {
                    RectTransform settingsRect = GetOrAddComponent<RectTransform>(settingsTf.gameObject);
                    SetAnchoredRect(
                        settingsRect,
                        new Vector2(1f, 0.5f),
                        new Vector2(1f, 0.5f),
                        new Vector2(1f, 0.5f),
                        Vector2.zero,
                        new Vector2(TopActionHeightPx, TopActionHeightPx));
                    refs.SettingsButton = settingsTf.GetComponent<Button>();

                    TMP_Text settingsLabel = settingsTf.GetComponentInChildren<TMP_Text>(true);
                    if (settingsLabel != null)
                    {
                        Undo.RecordObject(settingsLabel, "Configure Settings Label");
                        settingsLabel.enableAutoSizing = true;
                        settingsLabel.fontSize = 30f;
                        settingsLabel.fontSizeMin = 20f;
                        settingsLabel.fontSizeMax = 32f;
                        settingsLabel.textWrappingMode = TextWrappingModes.NoWrap;
                        EditorUtility.SetDirty(settingsLabel);
                    }
                }

                // StarDust 알약 박스: 높이 118px(설정 버튼과 동일), 세로 중심 y=0, 가로 간격 20px (-138px)
                Transform starDustTf = actionRow.Find("StarDustBadge");
                if (starDustTf != null)
                {
                    RectTransform starDustRect = GetOrAddComponent<RectTransform>(starDustTf.gameObject);
                    SetAnchoredRect(
                        starDustRect,
                        new Vector2(1f, 0.5f),
                        new Vector2(1f, 0.5f),
                        new Vector2(1f, 0.5f),
                        new Vector2(-(TopActionHeightPx + TopActionGapPx), 0f),
                        new Vector2(248f, TopActionHeightPx));

                    Transform iconTf = starDustTf.Find("StarDustIcon");
                    if (iconTf != null)
                    {
                        RectTransform iconRect = GetOrAddComponent<RectTransform>(iconTf.gameObject);
                        SetAnchoredRect(iconRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(36f, 36f));
                    }

                    Transform valueTf = starDustTf.Find("StarDustValueText");
                    if (valueTf != null)
                    {
                        TMP_Text valueText = valueTf.GetComponent<TMP_Text>();
                        if (valueText != null)
                        {
                            SetStretchRect(valueText.rectTransform, new Vector2(68f, 10f), new Vector2(-22f, -10f));
                            Undo.RecordObject(valueText, "Configure StarDust Value Text");
                            valueText.enableAutoSizing = true;
                            valueText.fontSize = 36f;
                            valueText.fontSizeMin = 20f;
                            valueText.fontSizeMax = 40f;
                            valueText.textWrappingMode = TextWrappingModes.NoWrap;
                            EditorUtility.SetDirty(valueText);
                        }
                    }
                }
            }

            // 2. StageInfoGroup (CanvasGroup)으로 진행 바와 별 이름 묶기 -> Lobby에서 alpha=0, Playing에서 페이드 인
            RectTransform stageInfoGroupRect = FindOrCreateUIObject(topHud, "StageInfoGroup");
            SetTopStretchRect(stageInfoGroupRect, 176f, TopActionHeightPx + 18f, ScreenHorizontalMarginPx, ScreenHorizontalMarginPx);

            CanvasGroup stageInfoGroup = GetOrAddComponent<CanvasGroup>(stageInfoGroupRect.gameObject);
            Undo.RecordObject(stageInfoGroup, "Configure StageInfoGroup CanvasGroup");
            stageInfoGroup.alpha = 0f; // 초기 상태(Lobby)에서는 숨김, Playing 진입 시 HUDController가 페이드 인
            stageInfoGroup.interactable = false;
            stageInfoGroup.blocksRaycasts = false;
            EditorUtility.SetDirty(stageInfoGroup);
            refs.StageInfoGroup = stageInfoGroup;

            Transform progressRow = FindChildWithFallback(stageInfoGroupRect, topHud, "StageProgressRow");
            if (progressRow != null)
            {
                EnsureParent(progressRow, stageInfoGroupRect);
                RectTransform progressRect = GetOrAddComponent<RectTransform>(progressRow.gameObject);
                SetAnchoredRect(progressRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(680f, 84f));

                Transform currentBadgeTf = progressRow.Find("CurrentStageBadge");
                if (currentBadgeTf != null)
                {
                    refs.CurrentStageBadgeBackground = currentBadgeTf.GetComponent<Image>();
                }
            }

            Transform subtitleRow = FindChildWithFallback(stageInfoGroupRect, topHud, "StarSubtitleRow");
            if (subtitleRow != null)
            {
                EnsureParent(subtitleRow, stageInfoGroupRect);
                RectTransform subtitleRect = GetOrAddComponent<RectTransform>(subtitleRow.gameObject);
                SetAnchoredRect(subtitleRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(840f, 76f));
            }

            completedItems.Add("상단 HUD 교정: StarDust·설정 버튼 높이(118px)/세로 중심 일치(간격 20px) + StageInfoGroup(Lobby 숨김/Playing 페이드 인) 분리");
            return refs;
        }

        private static CanvasGroup FixAmmoIconBarLayout(
            Transform safeAreaRoot,
            Transform canvasTransform,
            List<string> completedItems,
            List<string> warnings)
        {
            Transform ammoBarTf = FindChildWithFallback(safeAreaRoot, canvasTransform, "AmmoIconBar");
            if (ammoBarTf == null)
            {
                AmmoIconBarUI foundBar = UnityEngine.Object.FindFirstObjectByType<AmmoIconBarUI>(FindObjectsInactive.Include);
                if (foundBar != null)
                {
                    ammoBarTf = foundBar.transform;
                }
            }

            if (ammoBarTf == null)
            {
                warnings.Add("AmmoIconBar를 찾지 못해 하단 여백 교정을 건너뛰었습니다.");
                return null;
            }

            EnsureParent(ammoBarTf, safeAreaRoot);
            RectTransform barRect = GetOrAddComponent<RectTransform>(ammoBarTf.gameObject);
            SetAnchoredRect(
                barRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, AmmoBarBottomMarginPx),
                new Vector2(860f, 64f));

            CanvasGroup ammoGroup = GetOrAddComponent<CanvasGroup>(ammoBarTf.gameObject);
            Undo.RecordObject(ammoGroup, "Configure AmmoIconBar CanvasGroup");
            ammoGroup.alpha = 0f; // 로비에서는 숨기고 Playing 진입 시 HUDController가 페이드 인
            ammoGroup.interactable = false;
            ammoGroup.blocksRaycasts = false;
            EditorUtility.SetDirty(ammoGroup);

            completedItems.Add($"AmmoIconBar 교정: SafeAreaRoot 내부 배치 + 하단 {AmmoBarBottomMarginPx:0}px 추가 여백 + Lobby 숨김/Playing 전환 CanvasGroup 부착");
            return ammoGroup;
        }

        private static ThumbEncyclopediaRefs FixLobbyAndThumbZoneLayout(
            Transform safeAreaRoot,
            Transform canvasTransform,
            Sprite uiPanelSprite,
            Sprite circleSprite,
            TMP_FontAsset fontAsset,
            List<string> completedItems,
            List<string> warnings)
        {
            ThumbEncyclopediaRefs refs = default;

            Transform lobbyOverlay = FindChildWithFallback(safeAreaRoot, canvasTransform, "LobbyOverlay");
            if (lobbyOverlay == null)
            {
                warnings.Add("LobbyOverlay를 찾지 못해 로비 레이아웃 및 엄지 영역 도감 버튼 교정을 건너뛰었습니다.");
                return refs;
            }

            EnsureParent(lobbyOverlay, safeAreaRoot);
            RectTransform lobbyRect = GetOrAddComponent<RectTransform>(lobbyOverlay.gameObject);
            SetStretchRect(lobbyRect, Vector2.zero, Vector2.zero);

            Transform slideContent = lobbyOverlay.Find("LobbySlideContent");
            if (slideContent == null)
            {
                slideContent = lobbyOverlay;
            }
            else
            {
                SetStretchRect(GetOrAddComponent<RectTransform>(slideContent.gameObject), Vector2.zero, Vector2.zero);
            }

            // 1. 로비 타이틀 그룹: TopActionRow(0~118px) 아래 여유 공간에 배치 (Lobby 중 StageInfoGroup은 alpha=0이므로 절대 겹침 없음)
            Transform titleGroupTf = slideContent.Find("TitleLogoGroup");
            if (titleGroupTf != null)
            {
                RectTransform titleGroupRect = GetOrAddComponent<RectTransform>(titleGroupTf.gameObject);
                SetTopStretchRect(titleGroupRect, 144f, TopHudTopInsetPx + TopActionHeightPx + 24f, ScreenHorizontalMarginPx, ScreenHorizontalMarginPx);

                Transform titleTextTf = titleGroupTf.Find("TitleText");
                if (titleTextTf != null)
                {
                    RectTransform titleTextRect = GetOrAddComponent<RectTransform>(titleTextTf.gameObject);
                    SetTopStretchRect(titleTextRect, 94f, 0f, 0f, 0f);
                }

                Transform subTextTf = titleGroupTf.Find("SubtitleText");
                if (subTextTf != null)
                {
                    RectTransform subTextRect = GetOrAddComponent<RectTransform>(subTextTf.gameObject);
                    SetTopStretchRect(subTextRect, 38f, 100f, 0f, 0f);
                }
            }

            // 2. 하단 3종 업그레이드 패널: 좌우 24px 바깥 여백(Stretch) + 카드 간 14px 간격 + 카드 내부 텍스트 12px 패딩 & AutoSize
            Transform upgradePanelTf = slideContent.Find("LobbyUpgradePanel");
            if (upgradePanelTf != null)
            {
                RectTransform upgradeRect = GetOrAddComponent<RectTransform>(upgradePanelTf.gameObject);
                SetBottomStretchRect(upgradeRect, UpgradePanelHeightPx, UpgradePanelBottomMarginPx, ScreenHorizontalMarginPx, ScreenHorizontalMarginPx);
                FixUpgradePanelCards(upgradePanelTf, UpgradeCardSpacingPx, applyOuterPadding: false);
            }

            // 3. 좌측 하단 엄지 영역 [천체 도감] 카드: 좌측 24px 정렬 + 업그레이드 패널 상단과 26px(>=24px) 간격
            float encBottomY = UpgradePanelBottomMarginPx + UpgradePanelHeightPx + EncyclopediaCardGapAboveUpgradePx; // 24 + 210 + 26 = 260px
            RectTransform cardRect = FindOrCreateUIObject(slideContent, "LobbyEncyclopediaButton");
            SetAnchoredRect(
                cardRect,
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(ScreenHorizontalMarginPx, encBottomY),
                new Vector2(252f, 118f));
            Image cardImage = ConfigureImage(cardRect.gameObject, uiPanelSprite, ThumbCardBgColor, Image.Type.Sliced, raycastTarget: true);

            Button button = GetOrAddComponent<Button>(cardRect.gameObject);
            Undo.RecordObject(button, "Configure Thumb Encyclopedia Button");
            button.targetGraphic = cardImage;
            ConfigureButtonColors(button);

            RectTransform accentBar = FindOrCreateUIObject(cardRect, "AccentBar");
            SetTopStretchRect(accentBar, 8f, 0f, 0f, 0f);
            ConfigureImage(accentBar.gameObject, uiPanelSprite, ThumbCardAccentColor, Image.Type.Sliced, raycastTarget: false);

            RectTransform starIcon = FindOrCreateUIObject(cardRect, "StarSymbol");
            SetAnchoredRect(starIcon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, -2f), new Vector2(46f, 46f));
            ConfigureImage(starIcon.gameObject, circleSprite, GoldAccent, Image.Type.Simple, raycastTarget: false, preserveAspect: true);

            TMP_Text titleText = CreateOrUpdateText(
                cardRect,
                "TitleText",
                "천체 도감",
                fontAsset,
                30f,
                20f,
                32f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Left,
                TextWrappingModes.NoWrap);
            SetAnchoredRect(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(36f, -20f), new Vector2(-92f, 42f));

            TMP_Text collectionText = CreateOrUpdateText(
                cardRect,
                "CollectionRatioText",
                "0 / 5",
                fontAsset,
                24f,
                16f,
                26f,
                FontStyles.Bold,
                GoldTextColor,
                TextAlignmentOptions.Left,
                TextWrappingModes.NoWrap);
            SetAnchoredRect(collectionText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(36f, 16f), new Vector2(-92f, 34f));

            RectTransform redDotRect = FindOrCreateUIObject(cardRect, "RedDotBadge");
            SetAnchoredRect(redDotRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-10f, -10f), new Vector2(30f, 30f));
            ConfigureImage(redDotRect.gameObject, circleSprite, RedDotColor, Image.Type.Simple, raycastTarget: false, preserveAspect: true);
            redDotRect.gameObject.SetActive(false);

            // 4. DragGuide 기본 위치 보정 (런타임에는 HUDController가 LaunchOrigin 바로 위 +82px로 동적 자동 배치)
            Transform dragGuide = slideContent.Find("DragGuide");
            if (dragGuide != null)
            {
                RectTransform dragRect = GetOrAddComponent<RectTransform>(dragGuide.gameObject);
                SetAnchoredRect(dragRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 476f), new Vector2(760f, 86f));

                Transform headlineTf = dragGuide.Find("DragGuideHeadline");
                if (headlineTf != null)
                {
                    RectTransform headlineRect = GetOrAddComponent<RectTransform>(headlineTf.gameObject);
                    SetTopStretchRect(headlineRect, 46f, 0f, 12f, 12f);
                }

                Transform subHintTf = dragGuide.Find("DragGuideSubHint");
                if (subHintTf != null)
                {
                    RectTransform subHintRect = GetOrAddComponent<RectTransform>(subHintTf.gameObject);
                    SetBottomStretchRect(subHintRect, 34f, 0f, 12f, 12f);
                }
            }

            completedItems.Add($"로비 교정: 업그레이드 패널 좌우 {ScreenHorizontalMarginPx:0}px 여백·카드 간격 {UpgradeCardSpacingPx:0}px·내부 {UpgradeCardTextInnerPaddingPx:0}px 패딩(AutoSize), 천체 도감 좌측 {ScreenHorizontalMarginPx:0}px 정렬(업그레이드 상단 +{EncyclopediaCardGapAboveUpgradePx:0}px)");

            refs.Button = button;
            refs.ButtonRect = cardRect;
            refs.CollectionText = collectionText;
            refs.RedDot = redDotRect.gameObject;
            return refs;
        }

        private static void FixInlineResultUpgradePanels(Transform canvasTransform, List<string> completedItems)
        {
            UpgradePanelUI[] panels = canvasTransform.GetComponentsInChildren<UpgradePanelUI>(true);
            int adjusted = 0;
            for (int i = 0; i < panels.Length; i++)
            {
                if (panels[i] == null || string.Equals(panels[i].name, "LobbyUpgradePanel", StringComparison.Ordinal))
                {
                    continue;
                }

                FixUpgradePanelCards(panels[i].transform, UpgradeCardSpacingPx, applyOuterPadding: true);
                adjusted++;
            }

            if (adjusted > 0)
            {
                completedItems.Add($"결과 팝업 내 인라인 업그레이드 패널 {adjusted}개 카드 여백·AutoSize 동기화");
            }
        }

        private static void FixUpgradePanelCards(Transform upgradePanelTf, float cardSpacing, bool applyOuterPadding)
        {
            HorizontalLayoutGroup layout = GetOrAddComponent<HorizontalLayoutGroup>(upgradePanelTf.gameObject);
            Undo.RecordObject(layout, $"Fix {upgradePanelTf.name} HorizontalLayoutGroup");
            layout.padding = applyOuterPadding ? new RectOffset(12, 12, 0, 0) : new RectOffset(0, 0, 0, 0);
            layout.spacing = cardSpacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            EditorUtility.SetDirty(layout);

            for (int i = 0; i < upgradePanelTf.childCount; i++)
            {
                Transform cardTf = upgradePanelTf.GetChild(i);
                if (cardTf == null)
                {
                    continue;
                }

                Transform accentTf = cardTf.Find("AccentBar");
                if (accentTf != null)
                {
                    SetTopStretchRect(GetOrAddComponent<RectTransform>(accentTf.gameObject), 8f, 0f, 0f, 0f);
                }

                ConfigureUpgradeCardText(cardTf.Find("TitleText"), topInset: 16f, height: 34f, minSize: 16f, maxSize: 28f);
                ConfigureUpgradeCardText(cardTf.Find("LevelText"), topInset: 52f, height: 28f, minSize: 14f, maxSize: 22f);
                ConfigureUpgradeCardText(cardTf.Find("EffectText"), topInset: 84f, height: 36f, minSize: 13f, maxSize: 24f);

                Transform costPillTf = cardTf.Find("CostPill");
                if (costPillTf != null)
                {
                    RectTransform pillRect = GetOrAddComponent<RectTransform>(costPillTf.gameObject);
                    SetBottomStretchRect(pillRect, 50f, 14f, UpgradeCardTextInnerPaddingPx, UpgradeCardTextInnerPaddingPx);

                    Transform costTextTf = costPillTf.Find("CostText");
                    if (costTextTf != null)
                    {
                        TMP_Text costText = costTextTf.GetComponent<TMP_Text>();
                        if (costText != null)
                        {
                            SetStretchRect(
                                costText.rectTransform,
                                new Vector2(UpgradeCardTextInnerPaddingPx, 4f),
                                new Vector2(-UpgradeCardTextInnerPaddingPx, -4f));
                            Undo.RecordObject(costText, "Configure Upgrade CostText");
                            costText.enableAutoSizing = true;
                            costText.fontSizeMin = 16f;
                            costText.fontSizeMax = 28f;
                            costText.textWrappingMode = TextWrappingModes.NoWrap;
                            costText.overflowMode = TextOverflowModes.Ellipsis;
                            EditorUtility.SetDirty(costText);
                        }
                    }
                }
            }
        }

        private static void ConfigureUpgradeCardText(Transform textTf, float topInset, float height, float minSize, float maxSize)
        {
            if (textTf == null)
            {
                return;
            }

            TMP_Text tmp = textTf.GetComponent<TMP_Text>();
            if (tmp == null)
            {
                return;
            }

            SetTopStretchRect(tmp.rectTransform, height, topInset, UpgradeCardTextInnerPaddingPx, UpgradeCardTextInnerPaddingPx);
            Undo.RecordObject(tmp, $"Configure Upgrade {textTf.name}");
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = minSize;
            tmp.fontSizeMax = maxSize;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            EditorUtility.SetDirty(tmp);
        }

        private static void WireHudControllerPatch2(
            HUDController hudController,
            StageLoader stageLoader,
            SlingshotController slingshotController,
            TopHudLayoutRefs topHudRefs,
            CanvasGroup ammoBarGroup,
            ThumbEncyclopediaRefs thumbEncyclopedia,
            List<string> completedItems)
        {
            SerializedObject hudSo = new SerializedObject(hudController);

            if (stageLoader != null)
            {
                SetObjectReference(hudSo, "_stageLoader", stageLoader);
            }

            if (topHudRefs.SettingsButton != null)
            {
                SetObjectReference(hudSo, "_settingsButton", topHudRefs.SettingsButton);
            }

            if (topHudRefs.StageInfoGroup != null)
            {
                SetObjectReference(hudSo, "_stageInfoGroup", topHudRefs.StageInfoGroup);
            }

            if (topHudRefs.CurrentStageBadgeBackground != null)
            {
                SetObjectReference(hudSo, "_currentStageBadgeBackground", topHudRefs.CurrentStageBadgeBackground);
            }

            if (ammoBarGroup != null)
            {
                SetObjectReference(hudSo, "_ammoBarCanvasGroup", ammoBarGroup);
            }

            if (thumbEncyclopedia.Button != null)
            {
                SetObjectReference(hudSo, "_encyclopediaButton", thumbEncyclopedia.Button);
            }

            if (thumbEncyclopedia.ButtonRect != null)
            {
                SetObjectReference(hudSo, "_lobbyEncyclopediaRect", thumbEncyclopedia.ButtonRect);
            }

            if (thumbEncyclopedia.CollectionText != null)
            {
                SetObjectReference(hudSo, "_encyclopediaCollectionText", thumbEncyclopedia.CollectionText);
            }

            if (thumbEncyclopedia.RedDot != null)
            {
                SetObjectReference(hudSo, "_encyclopediaRedDot", thumbEncyclopedia.RedDot);
            }

            if (slingshotController != null && slingshotController.LaunchOrigin != null)
            {
                SetObjectReference(hudSo, "_launchOriginTransform", slingshotController.LaunchOrigin);
            }

            SetFloatProperty(hudSo, "_dragGuideBobAmplitude", 12f);
            SetFloatProperty(hudSo, "_dragGuideOffsetAboveLaunchOrigin", 82f);
            SetFloatProperty(hudSo, "_dragGuideMinGapAboveEncyclopedia", 36f);

            hudSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hudController);
            completedItems.Add("HUDController 연결 완료 (StageInfoGroup · AmmoBarCanvasGroup · LaunchOrigin 기준 DragGuide 자동 배치 +82px / 도감 최소 36px 간격)");
        }

        private static void UpgradeAndFixEncyclopediaLayout(
            EncyclopediaPanelUI encyclopediaPanel,
            Sprite uiPanelSprite,
            Sprite circleSprite,
            TMP_FontAsset fontAsset,
            List<string> completedItems,
            List<string> warnings)
        {
            Transform panelTransform = encyclopediaPanel.transform;
            RectTransform panelRect = GetOrAddComponent<RectTransform>(panelTransform.gameObject);

            // 1. 풀스크린 불투명 배경 분리: 루트에서 SafeAreaFitter를 제거하고 화면 100% 덮는 완전 불투명 다크 네이비 배치
            SafeAreaFitter rootSafeArea = panelTransform.GetComponent<SafeAreaFitter>();
            if (rootSafeArea != null)
            {
                Undo.DestroyObjectImmediate(rootSafeArea);
            }

            SetStretchRect(panelRect, Vector2.zero, Vector2.zero);
            panelRect.SetAsLastSibling();
            ConfigureImage(panelTransform.gameObject, null, EncyclopediaOpaqueBgColor, Image.Type.Simple, raycastTarget: true);

            // 2. 내부 SafeAreaContent 컨테이너 (실제 도감 콘텐츠 전용)
            RectTransform safeContent = FindOrCreateUIObject(panelTransform, "SafeAreaContent");
            safeContent.SetAsFirstSibling();
            SetStretchRect(safeContent, Vector2.zero, Vector2.zero);
            SafeAreaFitter contentSafeArea = GetOrAddComponent<SafeAreaFitter>(safeContent.gameObject);
            ConfigureSafeAreaFitter(contentSafeArea, DefaultMinBottomSafePaddingPx);

            // 3. Row 1: Header (상단 여백 16px, 높이 100px, 좌우 여백 24px)
            Transform headerTf = FindChildWithFallback(safeContent, panelTransform, "Header");
            RectTransform headerRect = headerTf != null
                ? GetOrAddComponent<RectTransform>(headerTf.gameObject)
                : FindOrCreateUIObject(safeContent, "Header");
            EnsureParent(headerRect, safeContent);
            SetTopStretchRect(headerRect, EncHeaderHeightPx, EncHeaderTopInsetPx, ScreenHorizontalMarginPx, ScreenHorizontalMarginPx);

            TMP_Text collectionCountText = FindComponentInChild<TMP_Text>(headerRect, "CollectionCountText");
            if (collectionCountText != null)
            {
                SetStretchRect(collectionCountText.rectTransform, new Vector2(4f, 0f), new Vector2(-168f, 0f));
                Undo.RecordObject(collectionCountText, "Configure Encyclopedia CollectionCountText");
                collectionCountText.alignment = TextAlignmentOptions.Left;
                collectionCountText.enableAutoSizing = true;
                collectionCountText.fontSize = 38f;
                collectionCountText.fontSizeMin = 24f;
                collectionCountText.fontSizeMax = 42f;
                collectionCountText.fontStyle = FontStyles.Bold;
                collectionCountText.color = new Color(0.95f, 0.97f, 1f, 1f);
                collectionCountText.textWrappingMode = TextWrappingModes.NoWrap;
                collectionCountText.overflowMode = TextOverflowModes.Ellipsis;
                ApplyFontIfValid(collectionCountText, fontAsset);
                EditorUtility.SetDirty(collectionCountText);
            }

            Button closeButton = FindComponentInChild<Button>(headerRect, "CloseButton");
            if (closeButton != null)
            {
                RectTransform closeRect = GetOrAddComponent<RectTransform>(closeButton.gameObject);
                SetAnchoredRect(closeRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(150f, 84f));
                ConfigureImage(closeButton.gameObject, uiPanelSprite, new Color(0.24f, 0.28f, 0.42f, 1f), Image.Type.Sliced, raycastTarget: true);
                ConfigureButtonColors(closeButton);

                TMP_Text closeLabel = closeButton.GetComponentInChildren<TMP_Text>(true);
                if (closeLabel != null)
                {
                    SetStretchRect(closeLabel.rectTransform, new Vector2(10f, 4f), new Vector2(-10f, -4f));
                    Undo.RecordObject(closeLabel, "Configure Encyclopedia Close Label");
                    closeLabel.text = "닫기";
                    closeLabel.enableAutoSizing = true;
                    closeLabel.fontSize = 30f;
                    closeLabel.fontSizeMin = 20f;
                    closeLabel.fontSizeMax = 32f;
                    closeLabel.fontStyle = FontStyles.Bold;
                    closeLabel.color = Color.white;
                    closeLabel.alignment = TextAlignmentOptions.Center;
                    closeLabel.textWrappingMode = TextWrappingModes.NoWrap;
                    ApplyFontIfValid(closeLabel, fontAsset);
                    EditorUtility.SetDirty(closeLabel);
                }
            }

            // 4. Row 2 (카테고리 탭 72px) + Row 3 (발견 필터 60px) -> FilterBar (Row 1 아래 20px, 총 높이 148px)
            float filterBarTop = EncHeaderTopInsetPx + EncHeaderHeightPx + EncRow1ToRow2GapPx; // 16 + 100 + 20 = 136px
            float filterBarHeight = EncCategoryRowHeightPx + EncRow2ToRow3GapPx + EncFilterRowHeightPx; // 72 + 16 + 60 = 148px

            Transform existingFilterBar = FindChildWithFallback(safeContent, panelTransform, "FilterBar");
            RectTransform filterBar = existingFilterBar != null
                ? GetOrAddComponent<RectTransform>(existingFilterBar.gameObject)
                : FindOrCreateUIObject(safeContent, "FilterBar");
            EnsureParent(filterBar, safeContent);
            SetTopStretchRect(filterBar, filterBarHeight, filterBarTop, ScreenHorizontalMarginPx, ScreenHorizontalMarginPx);

            // Row 2: CategoryTabRow (높이 72px, spacing 8, childForceExpandWidth true, autoSize 18~28)
            RectTransform categoryRow = FindOrCreateUIObject(filterBar, "CategoryTabRow");
            SetTopStretchRect(categoryRow, EncCategoryRowHeightPx, 0f, 0f, 0f);

            HorizontalLayoutGroup tabLayout = GetOrAddComponent<HorizontalLayoutGroup>(categoryRow.gameObject);
            Undo.RecordObject(tabLayout, "Configure Encyclopedia CategoryTabRow Layout");
            tabLayout.spacing = 8f;
            tabLayout.padding = new RectOffset(0, 0, 0, 0);
            tabLayout.childAlignment = TextAnchor.MiddleCenter;
            tabLayout.childControlWidth = true;
            tabLayout.childControlHeight = true;
            tabLayout.childForceExpandWidth = true;
            tabLayout.childForceExpandHeight = true;
            EditorUtility.SetDirty(tabLayout);

            Button[] tabButtons = new Button[CategoryTabNames.Length];
            Image[] tabBackgrounds = new Image[CategoryTabNames.Length];

            for (int i = 0; i < CategoryTabNames.Length; i++)
            {
                Color bgColor = i == 0 ? TabSelectedColor : TabUnselectedColor;
                Button tabBtn = CreateStyledButton(
                    categoryRow,
                    CategoryTabNames[i],
                    CategoryTabLabels[i],
                    uiPanelSprite,
                    fontAsset,
                    bgColor,
                    Color.white,
                    24f,
                    out TMP_Text tabLabel,
                    minAutoSize: 18f,
                    maxAutoSize: 28f,
                    textWrappingMode: TextWrappingModes.NoWrap,
                    horizontalInset: 6f);
                tabButtons[i] = tabBtn;
                tabBackgrounds[i] = tabBtn.GetComponent<Image>();
                if (tabLabel != null)
                {
                    tabLabel.overflowMode = TextOverflowModes.Ellipsis;
                }
            }

            // Row 3: SubFilterRow (Row 2 아래 16px, 높이 60px) — 좌측 [발견한 별만 보기] + 우측 [전체 챕터 ▼] 비겹침 분할
            RectTransform subFilterRow = FindOrCreateUIObject(filterBar, "SubFilterRow");
            SetTopStretchRect(subFilterRow, EncFilterRowHeightPx, EncCategoryRowHeightPx + EncRow2ToRow3GapPx, 0f, 0f);

            Button discoveredBtn = CreateStyledButton(
                subFilterRow,
                "DiscoveredOnlyButton",
                "☐ 발견한 별만 보기",
                uiPanelSprite,
                fontAsset,
                FilterOffColor,
                Color.white,
                22f,
                out TMP_Text discoveredLabelText,
                minAutoSize: 16f,
                maxAutoSize: 24f,
                textWrappingMode: TextWrappingModes.NoWrap,
                horizontalInset: 10f);
            RectTransform discoveredRect = discoveredBtn.GetComponent<RectTransform>();
            Undo.RecordObject(discoveredRect, "Configure DiscoveredOnlyButton Split Rect");
            discoveredRect.anchorMin = new Vector2(0f, 0f);
            discoveredRect.anchorMax = new Vector2(0.44f, 1f);
            discoveredRect.pivot = new Vector2(0.5f, 0.5f);
            discoveredRect.offsetMin = Vector2.zero;
            discoveredRect.offsetMax = new Vector2(-6f, 0f);
            discoveredRect.localScale = Vector3.one;

            Button chapterFilterBtn = CreateStyledButton(
                subFilterRow,
                "ChapterFilterButton",
                "전체 챕터 ▼",
                uiPanelSprite,
                fontAsset,
                FilterOffColor,
                Color.white,
                22f,
                out TMP_Text chapterFilterLabelText,
                minAutoSize: 16f,
                maxAutoSize: 24f,
                textWrappingMode: TextWrappingModes.NoWrap,
                horizontalInset: 12f);
            RectTransform chapterBtnRect = chapterFilterBtn.GetComponent<RectTransform>();
            Undo.RecordObject(chapterBtnRect, "Configure ChapterFilterButton Split Rect");
            chapterBtnRect.anchorMin = new Vector2(0.44f, 0f);
            chapterBtnRect.anchorMax = new Vector2(1f, 1f);
            chapterBtnRect.pivot = new Vector2(0.5f, 0.5f);
            chapterBtnRect.offsetMin = new Vector2(6f, 0f);
            chapterBtnRect.offsetMax = Vector2.zero;
            chapterBtnRect.localScale = Vector3.one;

            // 5. Row 5: DetailPanel (하단 고정 높이 450px, 내부 좌우 24px 패딩, 소속 구역·별자리 + [BOSS] 배지 + 설명/도전 버튼 완전 분리)
            EncyclopediaDetailExtras detailExtras = default;
            Transform detailTf = FindChildWithFallback(safeContent, panelTransform, "DetailPanel");
            if (detailTf != null)
            {
                EnsureParent(detailTf, safeContent);
                detailExtras = FixEncyclopediaDetailPanel(detailTf, uiPanelSprite, circleSprite, fontAsset);
            }
            else
            {
                warnings.Add("EncyclopediaPanel 내부에서 DetailPanel을 찾지 못했습니다.");
            }

            // 6. Row 4: StarScrollView (Row 3 아래 16px ~ DetailPanel 위 20px 가변 스트레치)
            Transform scrollTf = FindChildWithFallback(safeContent, panelTransform, "StarScrollView");
            ScrollRect scrollRect = scrollTf != null
                ? scrollTf.GetComponent<ScrollRect>()
                : encyclopediaPanel.GetComponentInChildren<ScrollRect>(true);
            TMP_Text emptyStateText = null;
            Transform contentTransform = null;

            float scrollTopInset = filterBarTop + filterBarHeight + EncRow3ToScrollGapPx; // 136 + 148 + 16 = 300px
            float scrollBottomInset = EncDetailBottomMarginPx + EncDetailHeightPx + EncScrollToDetailGapPx; // 16 + 450 + 20 = 486px

            if (scrollRect != null)
            {
                EnsureParent(scrollRect.transform, safeContent);
                RectTransform scrollRectTransform = GetOrAddComponent<RectTransform>(scrollRect.gameObject);
                SetStretchRect(
                    scrollRectTransform,
                    new Vector2(ScreenHorizontalMarginPx, scrollBottomInset),
                    new Vector2(-ScreenHorizontalMarginPx, -scrollTopInset));

                Image scrollBg = scrollRect.GetComponent<Image>();
                if (scrollBg != null)
                {
                    Undo.RecordObject(scrollBg, "Configure StarScrollView Background");
                    scrollBg.color = EncyclopediaScrollBgColor;
                    EditorUtility.SetDirty(scrollBg);
                }

                contentTransform = scrollRect.content;
                if (contentTransform != null)
                {
                    GridLayoutGroup grid = contentTransform.GetComponent<GridLayoutGroup>();
                    if (grid != null)
                    {
                        Undo.DestroyObjectImmediate(grid);
                    }

                    ContentSizeFitter fitter = contentTransform.GetComponent<ContentSizeFitter>();
                    if (fitter != null)
                    {
                        Undo.DestroyObjectImmediate(fitter);
                    }

                    RectTransform contentRect = GetOrAddComponent<RectTransform>(contentTransform.gameObject);
                    Undo.RecordObject(contentRect, "Configure Virtualized Content RectTransform");
                    contentRect.anchorMin = new Vector2(0f, 1f);
                    contentRect.anchorMax = new Vector2(1f, 1f);
                    contentRect.pivot = new Vector2(0.5f, 1f);
                    contentRect.anchoredPosition = Vector2.zero;
                    contentRect.sizeDelta = new Vector2(0f, 600f);
                }

                Transform emptyParent = scrollRect.viewport != null ? scrollRect.viewport : scrollRect.transform;
                emptyStateText = CreateOrUpdateText(
                    emptyParent,
                    "EmptyStateText",
                    "아직 발견한 천체가 없습니다.",
                    fontAsset,
                    32f,
                    20f,
                    36f,
                    FontStyles.Bold,
                    new Color(0.68f, 0.76f, 0.88f, 0.92f),
                    TextAlignmentOptions.Center,
                    TextWrappingModes.Normal);
                SetAnchoredRect(emptyStateText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-48f, 96f));
                emptyStateText.gameObject.SetActive(false);
            }
            else
            {
                warnings.Add("EncyclopediaPanel 내부에서 ScrollRect를 찾지 못했습니다.");
            }

            // 6-2. 챕터 선택 드롭다운 팝업 및 투명 바깥 영역 닫기 Blocker 구축 (최상위 형제 순서)
            ChapterDropdownRefs dropdownRefs = BuildChapterDropdownHierarchy(safeContent, uiPanelSprite, fontAsset, completedItems);

            // 7. SerializedObject 참조 연결 (기존 참조 유지 + 가상화/필터/드롭다운 파라미터 설정)
            SerializedObject encSo = new SerializedObject(encyclopediaPanel);
            SetObjectReference(encSo, "_panelRoot", encyclopediaPanel.gameObject);
            if (closeButton != null)
            {
                SetObjectReference(encSo, "_closeButton", closeButton);
            }
            if (collectionCountText != null)
            {
                SetObjectReference(encSo, "_collectionCountText", collectionCountText);
            }

            SetObjectReferenceArray(encSo, "_categoryTabButtons", tabButtons);
            SetObjectReferenceArray(encSo, "_categoryTabBackgrounds", tabBackgrounds);
            SetObjectReference(encSo, "_discoveredOnlyButton", discoveredBtn);
            SetObjectReference(encSo, "_discoveredOnlyBackground", discoveredBtn.GetComponent<Image>());
            SetObjectReference(encSo, "_discoveredOnlyLabelText", discoveredLabelText);
            SetObjectReference(encSo, "_chapterFilterButton", chapterFilterBtn);
            SetObjectReference(encSo, "_chapterFilterBackground", chapterFilterBtn.GetComponent<Image>());
            SetObjectReference(encSo, "_chapterFilterLabelText", chapterFilterLabelText);
            SetObjectReference(encSo, "_chapterDropdownPanel", dropdownRefs.DropdownPanel);
            SetObjectReference(encSo, "_dropdownDismissBlocker", dropdownRefs.DismissBlocker);
            SetObjectReference(encSo, "_chapterDropdownScrollRect", dropdownRefs.ScrollRect);
            SetObjectReference(encSo, "_chapterDropdownContent", dropdownRefs.Content);
            SetObjectReference(encSo, "_chapterDropdownItemTemplate", dropdownRefs.ItemTemplate);
            SetFloatProperty(encSo, "_chapterDropdownMaxHeight", 520f);
            SetObjectReference(encSo, "_detailChapterRegionText", detailExtras.ChapterRegionText);
            SetObjectReference(encSo, "_detailBossBadge", detailExtras.BossBadge);
            SetObjectReference(encSo, "_emptyStateText", emptyStateText);

            if (scrollRect != null)
            {
                SetObjectReference(encSo, "_scrollRect", scrollRect);
            }

            if (contentTransform != null)
            {
                SetObjectReference(encSo, "_slotContainer", contentTransform);
            }

            if (detailTf != null)
            {
                SetObjectReference(encSo, "_detailRoot", detailTf.gameObject);
            }

            SetIntProperty(encSo, "_columnCount", 3);
            SetIntProperty(encSo, "_poolRowCount", 7);
            SetFloatProperty(encSo, "_cellWidth", 272f);
            SetFloatProperty(encSo, "_cellHeight", 310f);
            SetFloatProperty(encSo, "_spacingX", 18f);
            SetFloatProperty(encSo, "_spacingY", 20f);
            SetFloatProperty(encSo, "_paddingHorizontal", 16f);

            encSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(encyclopediaPanel);

            completedItems.Add($"천체 도감 교정 완료: 풀스크린 완전 불투명 배경(#0A0E1A) + 내부 SafeAreaContent + 5단 비겹침(Header 100 / Tab 72 / Filter 60 / Scroll -{scrollTopInset:0}..+{scrollBottomInset:0} / Detail {EncDetailHeightPx:0}px)");
        }

        private static ChapterDropdownRefs BuildChapterDropdownHierarchy(
            Transform parentContainer,
            Sprite uiPanelSprite,
            TMP_FontAsset fontAsset,
            List<string> completedItems)
        {
            // 1. 바깥 영역 터치 닫기용 전체 화면 투명 Blocker (드롭다운 바로 뒤 형제 순서)
            RectTransform blockerRect = FindOrCreateUIObject(parentContainer, "ChapterDropdownDismissBlocker");
            SetStretchRect(blockerRect, Vector2.zero, Vector2.zero);
            Image blockerImage = ConfigureImage(blockerRect.gameObject, null, new Color(0.01f, 0.02f, 0.05f, 0.28f), Image.Type.Simple, raycastTarget: true);

            Button blockerButton = GetOrAddComponent<Button>(blockerRect.gameObject);
            Undo.RecordObject(blockerButton, "Configure ChapterDropdownDismissBlocker Button");
            blockerButton.targetGraphic = blockerImage;
            blockerButton.transition = Selectable.Transition.None;
            EditorUtility.SetDirty(blockerButton);

            // 2. 드롭다운 패널 루트 (Row 3 챕터 필터 버튼 바로 아래 y=-290px, 우측 정렬, 최대 높이 520px)
            float dropdownTopInset = EncHeaderTopInsetPx + EncHeaderHeightPx + EncRow1ToRow2GapPx + EncCategoryRowHeightPx + EncRow2ToRow3GapPx + EncFilterRowHeightPx + 6f; // 290px
            RectTransform dropdownRect = FindOrCreateUIObject(parentContainer, "ChapterDropdownPanel");
            Undo.RecordObject(dropdownRect, "Configure ChapterDropdownPanel Rect");
            dropdownRect.anchorMin = new Vector2(0.32f, 1f);
            dropdownRect.anchorMax = new Vector2(1f, 1f);
            dropdownRect.pivot = new Vector2(0.5f, 1f);
            dropdownRect.offsetMin = new Vector2(0f, -dropdownTopInset - 520f);
            dropdownRect.offsetMax = new Vector2(-ScreenHorizontalMarginPx, -dropdownTopInset);
            dropdownRect.localScale = Vector3.one;

            ConfigureImage(dropdownRect.gameObject, uiPanelSprite, new Color(0.07f, 0.11f, 0.21f, 0.99f), Image.Type.Sliced, raycastTarget: true);
            Outline outline = GetOrAddComponent<Outline>(dropdownRect.gameObject);
            Undo.RecordObject(outline, "Configure ChapterDropdownPanel Outline");
            outline.effectColor = new Color(0.28f, 0.72f, 1f, 0.48f);
            outline.effectDistance = new Vector2(2f, -2f);
            EditorUtility.SetDirty(outline);

            // 3. 세로 ScrollRect + Viewport(RectMask2D) + Content(VerticalLayoutGroup + ContentSizeFitter)
            ScrollRect scrollRect = GetOrAddComponent<ScrollRect>(dropdownRect.gameObject);

            RectTransform viewportRect = FindOrCreateUIObject(dropdownRect, "Viewport");
            SetStretchRect(viewportRect, new Vector2(6f, 6f), new Vector2(-6f, -6f));
            ConfigureImage(viewportRect.gameObject, null, new Color(0f, 0f, 0f, 0f), Image.Type.Simple, raycastTarget: true);
            GetOrAddComponent<RectMask2D>(viewportRect.gameObject);

            RectTransform contentRect = FindOrCreateUIObject(viewportRect, "Content");
            Undo.RecordObject(contentRect, "Configure ChapterDropdown Content Rect");
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, 400f);
            contentRect.localScale = Vector3.one;

            VerticalLayoutGroup vLayout = GetOrAddComponent<VerticalLayoutGroup>(contentRect.gameObject);
            Undo.RecordObject(vLayout, "Configure ChapterDropdown VerticalLayoutGroup");
            vLayout.padding = new RectOffset(8, 8, 8, 8);
            vLayout.spacing = 6f;
            vLayout.childAlignment = TextAnchor.UpperCenter;
            vLayout.childControlWidth = true;
            vLayout.childControlHeight = false;
            vLayout.childForceExpandWidth = true;
            vLayout.childForceExpandHeight = false;
            EditorUtility.SetDirty(vLayout);

            ContentSizeFitter sizeFitter = GetOrAddComponent<ContentSizeFitter>(contentRect.gameObject);
            Undo.RecordObject(sizeFitter, "Configure ChapterDropdown ContentSizeFitter");
            sizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            sizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            EditorUtility.SetDirty(sizeFitter);

            Undo.RecordObject(scrollRect, "Configure ChapterDropdown ScrollRect");
            scrollRect.viewport = viewportRect;
            scrollRect.content = contentRect;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.elasticity = 0.08f;
            scrollRect.inertia = true;
            scrollRect.decelerationRate = 0.135f;
            scrollRect.scrollSensitivity = 25f;
            EditorUtility.SetDirty(scrollRect);

            // 4. 챕터 항목 복제용 템플릿 버튼 (초기 비활성, LabelText + ProgressText 184px 비잘림 확보)
            RectTransform itemRect = FindOrCreateUIObject(contentRect, "ChapterDropdownItemTemplate");
            Undo.RecordObject(itemRect, "Configure ChapterDropdownItemTemplate Rect");
            itemRect.anchorMin = new Vector2(0f, 1f);
            itemRect.anchorMax = new Vector2(1f, 1f);
            itemRect.pivot = new Vector2(0.5f, 1f);
            itemRect.sizeDelta = new Vector2(0f, 68f);
            itemRect.localScale = Vector3.one;

            LayoutElement itemLayout = GetOrAddComponent<LayoutElement>(itemRect.gameObject);
            Undo.RecordObject(itemLayout, "Configure ChapterDropdownItemTemplate LayoutElement");
            itemLayout.minHeight = 68f;
            itemLayout.preferredHeight = 68f;
            EditorUtility.SetDirty(itemLayout);

            Image itemBg = ConfigureImage(itemRect.gameObject, uiPanelSprite, new Color(0.12f, 0.16f, 0.26f, 0.98f), Image.Type.Sliced, raycastTarget: true);
            Button itemButton = GetOrAddComponent<Button>(itemRect.gameObject);
            Undo.RecordObject(itemButton, "Configure ChapterDropdownItemTemplate Button");
            itemButton.targetGraphic = itemBg;
            ConfigureButtonColors(itemButton);
            EditorUtility.SetDirty(itemButton);

            TMP_Text labelText = CreateOrUpdateText(
                itemRect,
                "LabelText",
                "Ch.01 가까운 이웃",
                fontAsset,
                22f,
                16f,
                24f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Left,
                TextWrappingModes.NoWrap);
            SetStretchRect(labelText.rectTransform, new Vector2(18f, 6f), new Vector2(-208f, -6f));

            TMP_Text progressText = CreateOrUpdateText(
                itemRect,
                "ProgressText",
                "10/10 ★",
                fontAsset,
                20f,
                14f,
                22f,
                FontStyles.Bold,
                new Color(0.74f, 0.86f, 0.98f, 0.92f),
                TextAlignmentOptions.Right,
                TextWrappingModes.NoWrap);
            progressText.overflowMode = TextOverflowModes.Overflow;
            Undo.RecordObject(progressText.rectTransform, "Configure Dropdown ProgressText Rect");
            progressText.rectTransform.anchorMin = new Vector2(1f, 0f);
            progressText.rectTransform.anchorMax = new Vector2(1f, 1f);
            progressText.rectTransform.pivot = new Vector2(1f, 0.5f);
            progressText.rectTransform.offsetMin = new Vector2(-200f, 6f);
            progressText.rectTransform.offsetMax = new Vector2(-16f, -6f);
            progressText.rectTransform.localScale = Vector3.one;

            // 형제 순서 보장: Blocker 뒤 -> Dropdown 최상위, 모두 초기 비활성
            blockerRect.SetAsLastSibling();
            dropdownRect.SetAsLastSibling();

            itemRect.gameObject.SetActive(false);
            dropdownRect.gameObject.SetActive(false);
            blockerRect.gameObject.SetActive(false);

            completedItems.Add("챕터 선택 드롭다운 팝업 구축 (ScrollRect 최대 높이 520px · 챕터명/수집률 템플릿 · 바깥 터치 닫기 Blocker)");

            return new ChapterDropdownRefs
            {
                DropdownPanel = dropdownRect.gameObject,
                DismissBlocker = blockerButton,
                ScrollRect = scrollRect,
                Content = contentRect,
                ItemTemplate = itemButton
            };
        }

        private static EncyclopediaDetailExtras FixEncyclopediaDetailPanel(
            Transform detailTf,
            Sprite uiPanelSprite,
            Sprite circleSprite,
            TMP_FontAsset fontAsset)
        {
            EncyclopediaDetailExtras extras = default;
            RectTransform detailRect = GetOrAddComponent<RectTransform>(detailTf.gameObject);
            SetBottomStretchRect(detailRect, EncDetailHeightPx, EncDetailBottomMarginPx, ScreenHorizontalMarginPx, ScreenHorizontalMarginPx);
            ConfigureImage(detailTf.gameObject, uiPanelSprite, EncyclopediaDetailBgColor, Image.Type.Sliced, raycastTarget: true);

            const float padX = 24f;

            // 좌측 별 프리뷰 이미지 (180x180, 상단 -22px)
            Image detailStarImage = FindComponentInChild<Image>(detailTf, "DetailStarImage");
            if (detailStarImage != null)
            {
                SetAnchoredRect(
                    detailStarImage.rectTransform,
                    new Vector2(0f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(padX, -22f),
                    new Vector2(180f, 180f));
                if (detailStarImage.sprite == null && circleSprite != null)
                {
                    detailStarImage.sprite = circleSprite;
                }
                detailStarImage.preserveAspect = true;
                detailStarImage.raycastTarget = false;
                EditorUtility.SetDirty(detailStarImage);
            }

            // 우측 상단 [BOSS] 배지 (보스 별 선택 시만 활성화, 이름 텍스트와 우측 12px 분리)
            RectTransform bossBadgeRect = FindOrCreateUIObject(detailTf, "DetailBossBadge");
            SetAnchoredRect(bossBadgeRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-padX, -18f), new Vector2(96f, 34f));
            ConfigureImage(bossBadgeRect.gameObject, uiPanelSprite, new Color(0.95f, 0.60f, 0.14f, 1f), Image.Type.Sliced, raycastTarget: false);

            TMP_Text bossBadgeText = CreateOrUpdateText(
                bossBadgeRect,
                "BossLabel",
                "BOSS",
                fontAsset,
                20f,
                14f,
                22f,
                FontStyles.Bold,
                new Color(0.08f, 0.08f, 0.12f, 1f),
                TextAlignmentOptions.Center,
                TextWrappingModes.NoWrap);
            SetStretchRect(bossBadgeText.rectTransform, new Vector2(6f, 2f), new Vector2(-6f, -2f));
            bossBadgeRect.gameObject.SetActive(false);
            extras.BossBadge = bossBadgeRect.gameObject;

            // 우측 메타데이터 6행 (최소 발사 중복 줄 제거 → 여유로운 행간 & 설명 본문과 22px 분리)
            const float metaLeft = 228f;
            ConfigureDetailRowText(FindComponentInChild<TMP_Text>(detailTf, "DetailStarNameText"), fontAsset, 14f, 42f, metaLeft, padX + 108f, 22f, 36f, FontStyles.Bold, new Color(0.97f, 0.98f, 1f, 1f));

            TMP_Text chapterRegionText = CreateOrUpdateText(
                detailTf,
                "DetailChapterRegionText",
                "태양계 이웃 · 센타우루스자리",
                fontAsset,
                22f,
                15f,
                23f,
                FontStyles.Bold,
                new Color(0.76f, 0.84f, 1f, 0.95f),
                TextAlignmentOptions.Left,
                TextWrappingModes.NoWrap);
            SetTopStretchRect(chapterRegionText.rectTransform, 28f, 60f, metaLeft, padX);
            extras.ChapterRegionText = chapterRegionText;

            ConfigureDetailRowText(FindComponentInChild<TMP_Text>(detailTf, "DetailTierText"), fontAsset, 94f, 28f, metaLeft, padX, 15f, 23f, FontStyles.Bold, new Color(0.56f, 0.86f, 1f, 1f));
            ConfigureDetailRowText(FindComponentInChild<TMP_Text>(detailTf, "DetailCatalogIdText"), fontAsset, 128f, 26f, metaLeft, padX, 14f, 21f, FontStyles.Normal, new Color(0.84f, 0.88f, 0.95f, 1f));
            ConfigureDetailRowText(FindComponentInChild<TMP_Text>(detailTf, "DetailSpectralTypeText"), fontAsset, 158f, 26f, metaLeft, padX, 14f, 21f, FontStyles.Normal, new Color(0.84f, 0.88f, 0.95f, 1f));
            ConfigureDetailRowText(FindComponentInChild<TMP_Text>(detailTf, "DetailDistanceText"), fontAsset, 188f, 26f, metaLeft, padX, 14f, 21f, FontStyles.Normal, new Color(0.84f, 0.88f, 0.95f, 1f));

            TMP_Text legacyBestRecord = FindComponentInChild<TMP_Text>(detailTf, "DetailBestRecordText");
            if (legacyBestRecord != null)
            {
                legacyBestRecord.gameObject.SetActive(false);
            }

            // 중단 천문 설명/미해금 안내 영역 (상단 -236px -> 마지막 메타 행(-214px)과 22px 여백 분리, 하단 버튼과 14px 분리)
            TMP_Text detailDescriptionText = FindComponentInChild<TMP_Text>(detailTf, "DetailDescriptionText");
            if (detailDescriptionText != null)
            {
                SetStretchRect(detailDescriptionText.rectTransform, new Vector2(padX, 112f), new Vector2(-padX, -236f));
                Undo.RecordObject(detailDescriptionText, "Configure DetailDescriptionText");
                detailDescriptionText.enableAutoSizing = true;
                detailDescriptionText.fontSize = 22f;
                detailDescriptionText.fontSizeMin = 15f;
                detailDescriptionText.fontSizeMax = 23f;
                detailDescriptionText.alignment = TextAlignmentOptions.TopLeft;
                detailDescriptionText.color = new Color(0.90f, 0.93f, 0.98f, 1f);
                detailDescriptionText.fontStyle = FontStyles.Normal;
                detailDescriptionText.textWrappingMode = TextWrappingModes.Normal;
                detailDescriptionText.overflowMode = TextOverflowModes.Ellipsis;
                detailDescriptionText.raycastTarget = false;
                ApplyFontIfValid(detailDescriptionText, fontAsset);
                EditorUtility.SetDirty(detailDescriptionText);
            }

            // 하단 [이 별 도전하기] 버튼 영역 (하단 18px ~ 98px -> 높이 80px, 설명 영역 하단 114px와 16px 간격)
            Button challengeButton = FindComponentInChild<Button>(detailTf, "ChallengeButton");
            if (challengeButton != null)
            {
                RectTransform btnRect = GetOrAddComponent<RectTransform>(challengeButton.gameObject);
                SetBottomStretchRect(btnRect, 80f, 18f, padX, padX);
                ConfigureImage(challengeButton.gameObject, uiPanelSprite, new Color(0.20f, 0.53f, 0.94f, 1f), Image.Type.Sliced, raycastTarget: true);
                ConfigureButtonColors(challengeButton);

                TMP_Text btnLabel = challengeButton.GetComponentInChildren<TMP_Text>(true);
                if (btnLabel != null)
                {
                    SetStretchRect(btnLabel.rectTransform, new Vector2(16f, 6f), new Vector2(-16f, -6f));
                    Undo.RecordObject(btnLabel, "Configure ChallengeButton Label");
                    btnLabel.text = "이 별 도전하기";
                    btnLabel.enableAutoSizing = true;
                    btnLabel.fontSize = 30f;
                    btnLabel.fontSizeMin = 20f;
                    btnLabel.fontSizeMax = 34f;
                    btnLabel.fontStyle = FontStyles.Bold;
                    btnLabel.color = Color.white;
                    btnLabel.alignment = TextAlignmentOptions.Center;
                    btnLabel.textWrappingMode = TextWrappingModes.NoWrap;
                    ApplyFontIfValid(btnLabel, fontAsset);
                    EditorUtility.SetDirty(btnLabel);
                }
            }

            return extras;
        }

        private static void ConfigureDetailRowText(
            TMP_Text tmp,
            TMP_FontAsset fontAsset,
            float topInset,
            float height,
            float leftInset,
            float rightInset,
            float minSize,
            float maxSize,
            FontStyles style,
            Color color)
        {
            if (tmp == null)
            {
                return;
            }

            SetTopStretchRect(tmp.rectTransform, height, topInset, leftInset, rightInset);
            Undo.RecordObject(tmp, $"Configure {tmp.name}");
            tmp.enableAutoSizing = true;
            tmp.fontSize = maxSize - 2f;
            tmp.fontSizeMin = minSize;
            tmp.fontSizeMax = maxSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Left;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            ApplyFontIfValid(tmp, fontAsset);
            EditorUtility.SetDirty(tmp);
        }

        private static ExitConfirmPanelUI BuildExitConfirmPanel(
            Transform canvasTransform,
            Sprite uiPanelSprite,
            TMP_FontAsset fontAsset,
            List<string> completedItems)
        {
            RectTransform root = FindOrCreateUIObject(canvasTransform, "ExitConfirmPanel");
            root.SetAsLastSibling();
            SetStretchRect(root, Vector2.zero, Vector2.zero);
            ConfigureImage(root.gameObject, null, ModalDimColor, Image.Type.Simple, raycastTarget: true);

            ExitConfirmPanelUI exitPanel = GetOrAddComponent<ExitConfirmPanelUI>(root.gameObject);

            RectTransform safeContent = FindOrCreateUIObject(root, "SafeAreaContent");
            SetStretchRect(safeContent, Vector2.zero, Vector2.zero);
            ConfigureSafeAreaFitter(GetOrAddComponent<SafeAreaFitter>(safeContent.gameObject), DefaultMinBottomSafePaddingPx);

            RectTransform card = FindOrCreateUIObject(safeContent, "ExitConfirmCard");
            SetAnchoredRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 440f));
            ConfigureImage(card.gameObject, uiPanelSprite, ModalCardColor, Image.Type.Sliced, raycastTarget: true);

            TMP_Text titleText = CreateOrUpdateText(
                card,
                "ExitTitleText",
                "게임 종료",
                fontAsset,
                44f,
                28f,
                48f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center);
            SetAnchoredRect(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(640f, 58f));

            TMP_Text messageText = CreateOrUpdateText(
                card,
                "ExitMessageText",
                "게임을 종료하시겠습니까?",
                fontAsset,
                34f,
                22f,
                38f,
                FontStyles.Normal,
                new Color(0.86f, 0.91f, 0.98f, 0.96f),
                TextAlignmentOptions.Center);
            SetAnchoredRect(messageText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(680f, 76f));

            Button cancelButton = CreateStyledButton(
                card,
                "CancelButton",
                "취소",
                uiPanelSprite,
                fontAsset,
                CancelButtonColor,
                Color.white,
                36f,
                out _);
            SetAnchoredRect(cancelButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-175f, 56f), new Vector2(310f, 108f));

            Button exitButton = CreateStyledButton(
                card,
                "ExitButton",
                "종료",
                uiPanelSprite,
                fontAsset,
                ExitButtonColor,
                Color.white,
                36f,
                out _);
            SetAnchoredRect(exitButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(175f, 56f), new Vector2(310f, 108f));

            SerializedObject exitSo = new SerializedObject(exitPanel);
            SetObjectReference(exitSo, "_panelRoot", root.gameObject);
            SetObjectReference(exitSo, "_messageText", messageText);
            SetObjectReference(exitSo, "_cancelButton", cancelButton);
            SetObjectReference(exitSo, "_exitButton", exitButton);
            exitSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(exitPanel);

            root.gameObject.SetActive(false);
            completedItems.Add("ExitConfirmPanel 최상위 모달 확인 및 연결 완료");
            return exitPanel;
        }

        private static SplashLoadingUI BuildSplashLoadingPanel(
            Transform canvasTransform,
            GameManager gameManager,
            UpgradeManager upgradeManager,
            Sprite uiPanelSprite,
            Sprite circleSprite,
            TMP_FontAsset fontAsset,
            List<string> completedItems)
        {
            RectTransform root = FindOrCreateUIObject(canvasTransform, "SplashLoadingPanel");
            root.SetAsLastSibling();
            SetStretchRect(root, Vector2.zero, Vector2.zero);
            ConfigureImage(root.gameObject, null, SplashDeepSpaceColor, Image.Type.Simple, raycastTarget: true);

            CanvasGroup canvasGroup = GetOrAddComponent<CanvasGroup>(root.gameObject);
            Undo.RecordObject(canvasGroup, "Configure SplashLoading CanvasGroup");
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;

            SplashLoadingUI splashUI = GetOrAddComponent<SplashLoadingUI>(root.gameObject);

            RectTransform safeContent = FindOrCreateUIObject(root, "SafeAreaContent");
            SetStretchRect(safeContent, Vector2.zero, Vector2.zero);
            ConfigureSafeAreaFitter(GetOrAddComponent<SafeAreaFitter>(safeContent.gameObject), DefaultMinBottomSafePaddingPx);

            RectTransform emblem = FindOrCreateUIObject(safeContent, "StarEmblem");
            SetAnchoredRect(emblem, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(220f, 220f));

            RectTransform outerHalo = FindOrCreateUIObject(emblem, "OuterOrbitHalo");
            SetAnchoredRect(outerHalo, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(210f, 210f));
            ConfigureImage(outerHalo.gameObject, circleSprite, new Color(0.28f, 0.78f, 1f, 0.14f), Image.Type.Simple, raycastTarget: false, preserveAspect: true);

            RectTransform starCore = FindOrCreateUIObject(emblem, "StarCore");
            SetAnchoredRect(starCore, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
            ConfigureImage(starCore.gameObject, circleSprite, GoldAccent, Image.Type.Simple, raycastTarget: false, preserveAspect: true);

            RectTransform orbitingMoon = FindOrCreateUIObject(emblem, "OrbitingSatelliteDot");
            SetAnchoredRect(orbitingMoon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(94f, 0f), new Vector2(26f, 26f));
            ConfigureImage(orbitingMoon.gameObject, circleSprite, SliderFillCyan, Image.Type.Simple, raycastTarget: false, preserveAspect: true);

            TMP_Text titleText = CreateOrUpdateText(
                safeContent,
                "SplashTitleText",
                "STAR FORGER",
                fontAsset,
                86f,
                50f,
                92f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center);
            SetAnchoredRect(titleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(920f, 110f));

            TMP_Text subtitleText = CreateOrUpdateText(
                safeContent,
                "SplashSubtitleText",
                "GRAVITY SLINGSHOT",
                fontAsset,
                28f,
                16f,
                30f,
                FontStyles.Bold,
                new Color(0.45f, 0.86f, 1f, 0.88f),
                TextAlignmentOptions.Center);
            subtitleText.characterSpacing = 10f;
            SetAnchoredRect(subtitleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -92f), new Vector2(720f, 40f));

            Slider progressSlider = CreateReadOnlyProgressSlider(
                safeContent,
                "LoadingProgressSlider",
                uiPanelSprite,
                SliderTrackColor,
                SliderFillCyan);
            SetAnchoredRect(progressSlider.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 224f), new Vector2(680f, 26f));

            TMP_Text statusText = CreateOrUpdateText(
                safeContent,
                "LoadingStatusText",
                "성간 데이터 불러오는 중...",
                fontAsset,
                28f,
                18f,
                30f,
                FontStyles.Normal,
                new Color(0.76f, 0.86f, 0.98f, 0.92f),
                TextAlignmentOptions.Center);
            SetAnchoredRect(statusText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 154f), new Vector2(760f, 44f));

            SerializedObject splashSo = new SerializedObject(splashUI);
            SetObjectReference(splashSo, "_gameManager", gameManager);
            SetObjectReference(splashSo, "_upgradeManager", upgradeManager);
            SetObjectReference(splashSo, "_panelRoot", root.gameObject);
            SetObjectReference(splashSo, "_canvasGroup", canvasGroup);
            SetObjectReference(splashSo, "_emblemTransform", emblem);
            SetObjectReference(splashSo, "_progressSlider", progressSlider);
            SetObjectReference(splashSo, "_statusText", statusText);
            splashSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(splashUI);

            root.gameObject.SetActive(true);
            completedItems.Add("SplashLoadingPanel 최상위 부트 오버레이 확인 및 연결 완료");
            return splashUI;
        }

        private static void SetupAppLifecycleManager(
            GameManager gameManager,
            UpgradeManager upgradeManager,
            EncyclopediaPanelUI encyclopediaPanel,
            SettingsPanelUI settingsPanel,
            ExitConfirmPanelUI exitConfirmPanel,
            SplashLoadingUI splashLoadingUI,
            List<string> completedItems)
        {
            AppLifecycleManager lifecycle = UnityEngine.Object.FindFirstObjectByType<AppLifecycleManager>(FindObjectsInactive.Include);
            if (lifecycle == null)
            {
                GameObject container = GameObject.Find("PolishManagers");
                GameObject obj = new GameObject("AppLifecycleManager");
                if (container != null)
                {
                    obj.transform.SetParent(container.transform, false);
                }

                Undo.RegisterCreatedObjectUndo(obj, "Create AppLifecycleManager");
                lifecycle = Undo.AddComponent<AppLifecycleManager>(obj);
            }

            SerializedObject lifecycleSo = new SerializedObject(lifecycle);
            SetObjectReference(lifecycleSo, "_gameManager", gameManager);
            SetObjectReference(lifecycleSo, "_upgradeManager", upgradeManager);
            SetObjectReference(lifecycleSo, "_encyclopediaPanel", encyclopediaPanel);
            SetObjectReference(lifecycleSo, "_settingsPanel", settingsPanel);
            SetObjectReference(lifecycleSo, "_exitConfirmPanel", exitConfirmPanel);
            SetObjectReference(lifecycleSo, "_splashLoadingUI", splashLoadingUI);
            lifecycleSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(lifecycle);

            completedItems.Add("AppLifecycleManager 자동 저장 · 안드로이드 Back 스택 참조 연결 확인 완료");
        }

        private static void ApplyMinBottomPaddingToAllSafeAreas(Transform canvasTransform, List<string> completedItems)
        {
            SafeAreaFitter[] fitters = canvasTransform.GetComponentsInChildren<SafeAreaFitter>(true);
            for (int i = 0; i < fitters.Length; i++)
            {
                if (fitters[i] != null)
                {
                    ConfigureSafeAreaFitter(fitters[i], DefaultMinBottomSafePaddingPx);
                }
            }

            completedItems.Add($"전체 SafeAreaFitter {fitters.Length}개에 최소 하단 안전 패딩(_minBottomPaddingPx={DefaultMinBottomSafePaddingPx:0}px) 적용");
        }

        private static void ConfigureSafeAreaFitter(SafeAreaFitter fitter, float minBottomPaddingPx)
        {
            if (fitter == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(fitter);
            SetBoolProperty(so, "_conformTop", true);
            SetBoolProperty(so, "_conformBottom", true);
            SetBoolProperty(so, "_conformLeft", true);
            SetBoolProperty(so, "_conformRight", true);
            SetFloatProperty(so, "_minBottomPaddingPx", minBottomPaddingPx);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(fitter);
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
            SetStretchRect(fillAreaRect, new Vector2(3f, 3f), new Vector2(-3f, -3f));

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
            out TMP_Text labelText,
            float minAutoSize = -1f,
            float maxAutoSize = -1f,
            TextWrappingModes textWrappingMode = TextWrappingModes.Normal,
            float horizontalInset = 10f)
        {
            RectTransform rect = FindOrCreateUIObject(parent, buttonName);
            Image bgImage = ConfigureImage(rect.gameObject, uiPanelSprite, backgroundColor, Image.Type.Sliced, raycastTarget: true);

            Button button = GetOrAddComponent<Button>(rect.gameObject);
            Undo.RecordObject(button, $"Configure {buttonName}");
            button.targetGraphic = bgImage;
            ConfigureButtonColors(button);

            float resolvedMin = minAutoSize > 0f ? minAutoSize : Mathf.Max(14f, fontSize * 0.55f);
            float resolvedMax = maxAutoSize > 0f ? maxAutoSize : fontSize + 2f;

            labelText = CreateOrUpdateText(
                rect,
                "Label",
                label,
                fontAsset,
                fontSize,
                resolvedMin,
                resolvedMax,
                FontStyles.Bold,
                textColor,
                TextAlignmentOptions.Center,
                textWrappingMode);
            SetStretchRect(labelText.rectTransform, new Vector2(horizontalInset, 4f), new Vector2(-horizontalInset, -4f));
            return button;
        }

        private static void ConfigureButtonColors(Button button)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            colors.pressedColor = new Color(0.82f, 0.85f, 0.90f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.58f, 0.65f, 0.65f);
            button.colors = colors;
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
            TextAlignmentOptions alignment,
            TextWrappingModes wrappingMode = TextWrappingModes.Normal)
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
            tmp.textWrappingMode = wrappingMode;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;

            ApplyFontIfValid(tmp, fontAsset);

            EditorUtility.SetDirty(tmp);
            return tmp;
        }

        private static void ApplyFontIfValid(TMP_Text tmp, TMP_FontAsset fontAsset)
        {
            if (tmp == null || fontAsset == null)
            {
                return;
            }

            tmp.font = fontAsset;
            if (fontAsset.material != null)
            {
                tmp.fontSharedMaterial = fontAsset.material;
            }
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

        private static void EnsureParent(Transform child, Transform targetParent)
        {
            if (child == null || targetParent == null || child.parent == targetParent)
            {
                return;
            }

            Undo.SetTransformParent(child, targetParent, $"Reparent {child.name} to {targetParent.name}");
            child.localScale = Vector3.one;
            child.localRotation = Quaternion.identity;
            RectTransform rect = child as RectTransform;
            if (rect != null)
            {
                Vector3 pos = rect.anchoredPosition3D;
                pos.z = 0f;
                rect.anchoredPosition3D = pos;
            }
        }

        private static Transform FindChildWithFallback(Transform primaryParent, Transform fallbackParent, string childName)
        {
            Transform found = primaryParent != null ? primaryParent.Find(childName) : null;
            if (found != null)
            {
                return found;
            }

            return fallbackParent != null ? fallbackParent.Find(childName) : null;
        }

        private static T FindComponentInChild<T>(Transform parent, string childName) where T : Component
        {
            if (parent == null)
            {
                return null;
            }

            Transform direct = parent.Find(childName);
            if (direct != null)
            {
                T comp = direct.GetComponent<T>();
                if (comp != null)
                {
                    return comp;
                }
            }

            T[] all = parent.GetComponentsInChildren<T>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && string.Equals(all[i].name.Trim(), childName, StringComparison.OrdinalIgnoreCase))
                {
                    return all[i];
                }
            }

            return null;
        }

        private static RectTransform FindOrCreateUIObject(Transform parent, string objectName)
        {
            Transform existing = parent.Find(objectName);
            if (existing != null)
            {
                RectTransform existingRect = GetOrAddComponent<RectTransform>(existing.gameObject);
                existingRect.localScale = Vector3.one;
                existingRect.localRotation = Quaternion.identity;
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

        private static void SetBottomStretchRect(RectTransform rect, float height, float bottomInset, float leftInset, float rightInset)
        {
            Undo.RecordObject(rect, $"Set Bottom Stretch Rect {rect.name}");
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.offsetMin = new Vector2(leftInset, bottomInset);
            rect.offsetMax = new Vector2(-rightInset, bottomInset + height);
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
            if (TMP_Settings.defaultFontAsset != null)
            {
                return TMP_Settings.defaultFontAsset;
            }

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

            return null;
        }

        private static void SetObjectReference(SerializedObject serializedObject, string propertyName, UnityEngine.Object targetValue)
        {
            SerializedProperty prop = serializedObject.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = targetValue;
            }
        }

        private static void SetObjectReferenceArray<T>(SerializedObject serializedObject, string propertyName, T[] values) where T : UnityEngine.Object
        {
            SerializedProperty prop = serializedObject.FindProperty(propertyName);
            if (prop == null || !prop.isArray)
            {
                return;
            }

            int count = values != null ? values.Length : 0;
            prop.arraySize = count;
            for (int i = 0; i < count; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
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

        private static void SetFloatProperty(SerializedObject serializedObject, string propertyName, float value)
        {
            SerializedProperty prop = serializedObject.FindProperty(propertyName);
            if (prop != null)
            {
                prop.floatValue = value;
            }
        }

        private static void SetBoolProperty(SerializedObject serializedObject, string propertyName, bool value)
        {
            SerializedProperty prop = serializedObject.FindProperty(propertyName);
            if (prop != null)
            {
                prop.boolValue = value;
            }
        }

        private static void LogSummary(string header, List<string> completedItems, List<string> warnings)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(768);
            sb.Append("[Patch2UIPackager] ");
            sb.AppendLine(header);
            sb.AppendLine("  (Ctrl + S로 MainGame 씬을 저장해 주세요)");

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
