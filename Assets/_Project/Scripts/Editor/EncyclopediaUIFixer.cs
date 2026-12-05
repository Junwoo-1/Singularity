#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using StarForger.Celestial;
using StarForger.Core;
using StarForger.Data;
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
    /// 이미 생성된 EncyclopediaSlotUI 프리팹과 MainGame 씬의 EncyclopediaPanel / HUDController의
    /// RectTransform 레이아웃, ScrollRect/GridLayoutGroup 설정, 폰트 및 Inspector 참조를 자동 교정·연결하는 에디터 도구입니다.
    /// </summary>
    public static class EncyclopediaUIFixer
    {
        private const string MenuPath = "StarForger/Legacy/Fix & Wire Encyclopedia UI";
        private const string PrefabsSearchFolder = "Assets/_Project/Prefabs";
        private const string BuiltinCircleSpriteGuid = "a86470a33a6bf42c4b3595704624658b";

        [MenuItem(MenuPath, false, 501)]
        public static void FixAndWireEncyclopediaUI()
        {
            List<string> completedItems = new List<string>(32);
            List<string> missingFields = new List<string>(16);

            Sprite circleSprite = ResolveCircleSprite();
            Sprite uiPanelSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // 1. EncyclopediaSlotUI 프리팹 찾기, 레이아웃 교정 및 참조 연결
            string slotPrefabPath = FindSlotPrefabPath();
            EncyclopediaSlotUI slotPrefabAsset = null;

            if (!string.IsNullOrEmpty(slotPrefabPath))
            {
                FixSlotPrefab(slotPrefabPath, circleSprite, uiPanelSprite, completedItems, missingFields);
                slotPrefabAsset = AssetDatabase.LoadAssetAtPath<EncyclopediaSlotUI>(slotPrefabPath);
            }
            else
            {
                missingFields.Add("EncyclopediaSlotUI 프리팹 (Assets/_Project/Prefabs/ 내 미발견)");
            }

            // 2. 씬의 HUDController 및 EncyclopediaPanel 찾기 및 레이아웃/참조 교정
            Scene activeScene = SceneManager.GetActiveScene();
            HUDController hudController = UnityEngine.Object.FindFirstObjectByType<HUDController>(FindObjectsInactive.Include);
            EncyclopediaPanelUI encyclopediaPanel = UnityEngine.Object.FindFirstObjectByType<EncyclopediaPanelUI>(FindObjectsInactive.Include);

            if (encyclopediaPanel != null)
            {
                FixAndWireEncyclopediaPanel(
                    encyclopediaPanel,
                    slotPrefabAsset,
                    circleSprite,
                    uiPanelSprite,
                    completedItems,
                    missingFields);
            }
            else
            {
                missingFields.Add("씬 내 EncyclopediaPanelUI 컴포넌트");
            }

            if (hudController != null)
            {
                FixAndWireHUDController(hudController, encyclopediaPanel, uiPanelSprite, completedItems, missingFields);
            }
            else
            {
                missingFields.Add("씬 내 HUDController 컴포넌트");
            }

            if (activeScene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
            }

            AssetDatabase.SaveAssets();
            LogExecutionSummary(completedItems, missingFields);
        }

        private static void FixSlotPrefab(
            string prefabPath,
            Sprite circleSprite,
            Sprite uiPanelSprite,
            List<string> completedItems,
            List<string> missingFields)
        {
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                RectTransform rootRect = prefabRoot.GetComponent<RectTransform>();
                if (rootRect != null)
                {
                    rootRect.localScale = Vector3.one;
                    rootRect.sizeDelta = new Vector2(280f, 320f);
                }

                Image rootImage = prefabRoot.GetComponent<Image>();
                if (rootImage != null)
                {
                    if (rootImage.sprite == null && uiPanelSprite != null)
                    {
                        rootImage.sprite = uiPanelSprite;
                        rootImage.type = Image.Type.Sliced;
                    }

                    rootImage.color = new Color(0.16f, 0.20f, 0.31f, 0.96f);
                    rootImage.raycastTarget = true;
                }

                Button rootButton = prefabRoot.GetComponent<Button>() ?? prefabRoot.GetComponentInChildren<Button>(true);
                if (rootButton != null && rootImage != null)
                {
                    rootButton.targetGraphic = rootImage;
                }

                Transform rootTransform = prefabRoot.transform;
                Image starIcon = FindComponentInChild<Image>(rootTransform, "StarIcon");
                TMP_Text numberText = FindComponentInChild<TMP_Text>(rootTransform, "NumberText");
                TMP_Text nameText = FindComponentInChild<TMP_Text>(rootTransform, "NameText");
                TMP_Text bestRecordText = FindComponentInChild<TMP_Text>(rootTransform, "BestRecordText");
                Transform bestRecordBadgeTransform = FindChildByNormalizedName(rootTransform, "BestRecordBadge");
                Transform selectedHighlightTransform = FindChildByNormalizedName(rootTransform, "SelectedHighlight");

                // SelectedHighlight: 맨 뒤 배경으로 보내고 카드 전체 외곽을 감싸도록 정렬 (클릭 방해 방지)
                if (selectedHighlightTransform != null)
                {
                    selectedHighlightTransform.SetAsFirstSibling();
                    RectTransform highlightRect = selectedHighlightTransform.GetComponent<RectTransform>();
                    SetStretchRect(highlightRect, new Vector2(-4f, -4f), new Vector2(4f, 4f));

                    Image highlightImage = selectedHighlightTransform.GetComponent<Image>();
                    if (highlightImage != null)
                    {
                        if (highlightImage.sprite == null && uiPanelSprite != null)
                        {
                            highlightImage.sprite = uiPanelSprite;
                            highlightImage.type = Image.Type.Sliced;
                        }

                        highlightImage.color = new Color(0.32f, 0.78f, 1f, 0.38f);
                        highlightImage.raycastTarget = false;
                    }

                    selectedHighlightTransform.gameObject.SetActive(false);
                }

                // StarIcon: 중앙 상단 배치 및 원형 기본 스프라이트 보정
                if (starIcon != null)
                {
                    RectTransform iconRect = starIcon.rectTransform;
                    iconRect.anchorMin = new Vector2(0.5f, 0.5f);
                    iconRect.anchorMax = new Vector2(0.5f, 0.5f);
                    iconRect.pivot = new Vector2(0.5f, 0.5f);
                    iconRect.anchoredPosition = new Vector2(0f, 8f);
                    iconRect.sizeDelta = new Vector2(146f, 146f);
                    iconRect.localScale = Vector3.one;

                    if (starIcon.sprite == null && circleSprite != null)
                    {
                        starIcon.sprite = circleSprite;
                    }

                    starIcon.preserveAspect = true;
                    starIcon.raycastTarget = false;
                }

                // NumberText: 좌측 상단 여백 배치
                if (numberText != null)
                {
                    SetAnchoredRegion(
                        numberText.rectTransform,
                        new Vector2(0f, 1f),
                        new Vector2(0.52f, 1f),
                        new Vector2(14f, -46f),
                        new Vector2(-4f, -12f));

                    ConfigureText(
                        numberText,
                        fontSize: 21f,
                        minSize: 13f,
                        maxSize: 22f,
                        alignment: TextAlignmentOptions.Left,
                        color: new Color(0.75f, 0.84f, 0.98f, 1f),
                        fontStyle: FontStyles.Bold,
                        overflowMode: TextOverflowModes.Ellipsis);
                    numberText.raycastTarget = false;
                }

                // BestRecordBadge & BestRecordText: 우측 상단 뱃지로 묶어 깔끔히 배치
                if (bestRecordBadgeTransform != null)
                {
                    RectTransform badgeRect = bestRecordBadgeTransform.GetComponent<RectTransform>();
                    SetAnchoredRegion(
                        badgeRect,
                        new Vector2(0.52f, 1f),
                        new Vector2(1f, 1f),
                        new Vector2(4f, -46f),
                        new Vector2(-12f, -12f));

                    Image badgeImage = bestRecordBadgeTransform.GetComponent<Image>();
                    if (badgeImage != null)
                    {
                        if (badgeImage.sprite == null && uiPanelSprite != null)
                        {
                            badgeImage.sprite = uiPanelSprite;
                            badgeImage.type = Image.Type.Sliced;
                        }

                        badgeImage.color = new Color(0.96f, 0.74f, 0.22f, 0.94f);
                        badgeImage.raycastTarget = false;
                    }

                    if (bestRecordText != null)
                    {
                        if (bestRecordText.transform.parent != bestRecordBadgeTransform)
                        {
                            bestRecordText.transform.SetParent(bestRecordBadgeTransform, false);
                        }

                        SetStretchRect(bestRecordText.rectTransform, new Vector2(6f, 2f), new Vector2(-6f, -2f));
                        ConfigureText(
                            bestRecordText,
                            fontSize: 18f,
                            minSize: 11f,
                            maxSize: 20f,
                            alignment: TextAlignmentOptions.Center,
                            color: new Color(0.10f, 0.11f, 0.16f, 1f),
                            fontStyle: FontStyles.Bold,
                            overflowMode: TextOverflowModes.Ellipsis);
                        bestRecordText.raycastTarget = false;
                    }
                }
                else if (bestRecordText != null)
                {
                    SetAnchoredRegion(
                        bestRecordText.rectTransform,
                        new Vector2(0.52f, 1f),
                        new Vector2(1f, 1f),
                        new Vector2(4f, -46f),
                        new Vector2(-12f, -12f));
                    ConfigureText(
                        bestRecordText,
                        fontSize: 18f,
                        minSize: 11f,
                        maxSize: 20f,
                        alignment: TextAlignmentOptions.Right,
                        color: new Color(1f, 0.84f, 0.35f, 1f),
                        fontStyle: FontStyles.Bold,
                        overflowMode: TextOverflowModes.Ellipsis);
                    bestRecordText.raycastTarget = false;
                }

                // NameText: 하단 56px 영역에 좌우 여백과 함께 정렬
                if (nameText != null)
                {
                    SetAnchoredRegion(
                        nameText.rectTransform,
                        new Vector2(0f, 0f),
                        new Vector2(1f, 0f),
                        new Vector2(14f, 12f),
                        new Vector2(-14f, 68f));

                    ConfigureText(
                        nameText,
                        fontSize: 24f,
                        minSize: 14f,
                        maxSize: 26f,
                        alignment: TextAlignmentOptions.Center,
                        color: new Color(0.95f, 0.97f, 1f, 1f),
                        fontStyle: FontStyles.Bold,
                        overflowMode: TextOverflowModes.Ellipsis);
                    nameText.raycastTarget = false;
                }

                // 모든 하위 TMP_Text 폰트 누락 및 넘침 방지 최종 보정
                EnsureFallbackFontsInHierarchy(rootTransform);

                // SerializedObject로 EncyclopediaSlotUI 필드 자동 연결
                EncyclopediaSlotUI slotUI = prefabRoot.GetComponent<EncyclopediaSlotUI>();
                if (slotUI == null)
                {
                    slotUI = prefabRoot.AddComponent<EncyclopediaSlotUI>();
                }

                SerializedObject so = new SerializedObject(slotUI);
                AssignObjectReference(so, "_button", rootButton, "EncyclopediaSlotUI._button", completedItems, missingFields);
                AssignObjectReference(so, "_starIcon", starIcon, "EncyclopediaSlotUI._starIcon", completedItems, missingFields);
                AssignObjectReference(so, "_numberText", numberText, "EncyclopediaSlotUI._numberText", completedItems, missingFields);
                AssignObjectReference(so, "_nameText", nameText, "EncyclopediaSlotUI._nameText", completedItems, missingFields);
                AssignObjectReference(so, "_bestRecordText", bestRecordText, "EncyclopediaSlotUI._bestRecordText", completedItems, missingFields);
                AssignObjectReference(
                    so,
                    "_bestRecordBadge",
                    bestRecordBadgeTransform != null ? bestRecordBadgeTransform.gameObject : null,
                    "EncyclopediaSlotUI._bestRecordBadge",
                    completedItems,
                    missingFields);
                AssignObjectReference(
                    so,
                    "_selectedHighlight",
                    selectedHighlightTransform != null ? selectedHighlightTransform.gameObject : null,
                    "EncyclopediaSlotUI._selectedHighlight",
                    completedItems,
                    missingFields);
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath, out bool saveSuccess);
                if (saveSuccess)
                {
                    completedItems.Add($"프리팹 레이아웃/참조 저장 완료: {prefabPath}");
                }
                else
                {
                    missingFields.Add($"프리팹 저장 실패: {prefabPath}");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void FixAndWireEncyclopediaPanel(
            EncyclopediaPanelUI panelUI,
            EncyclopediaSlotUI slotPrefabAsset,
            Sprite circleSprite,
            Sprite uiPanelSprite,
            List<string> completedItems,
            List<string> missingFields)
        {
            Transform panelTransform = panelUI.transform;
            RectTransform panelRect = panelTransform.GetComponent<RectTransform>();
            SetStretchRect(panelRect, Vector2.zero, Vector2.zero);

            Image panelBg = panelTransform.GetComponent<Image>();
            if (panelBg != null)
            {
                panelBg.color = new Color(0.03f, 0.04f, 0.09f, 0.94f);
                panelBg.raycastTarget = true;
            }

            // 1. 상단 Header 영역 (세로 상단 91% ~ 100%)
            Transform headerTransform = FindChildByNormalizedName(panelTransform, "Header");
            TMP_Text collectionCountText = FindComponentInChild<TMP_Text>(headerTransform ?? panelTransform, "CollectionCountText");
            Button closeButton = FindComponentInChild<Button>(headerTransform ?? panelTransform, "CloseButton");

            if (headerTransform != null)
            {
                SetAnchoredRegion(
                    headerTransform.GetComponent<RectTransform>(),
                    new Vector2(0f, 0.91f),
                    new Vector2(1f, 1f),
                    new Vector2(32f, 0f),
                    new Vector2(-32f, -24f));

                if (collectionCountText != null)
                {
                    SetAnchoredRegion(
                        collectionCountText.rectTransform,
                        new Vector2(0f, 0f),
                        new Vector2(0.74f, 1f),
                        new Vector2(12f, 0f),
                        new Vector2(-12f, 0f));
                    ConfigureText(
                        collectionCountText,
                        fontSize: 40f,
                        minSize: 22f,
                        maxSize: 44f,
                        alignment: TextAlignmentOptions.Left,
                        color: new Color(0.95f, 0.97f, 1f, 1f),
                        fontStyle: FontStyles.Bold,
                        overflowMode: TextOverflowModes.Ellipsis);
                }

                if (closeButton != null)
                {
                    RectTransform closeRect = closeButton.GetComponent<RectTransform>();
                    SetAnchoredRegion(
                        closeRect,
                        new Vector2(0.76f, 0.14f),
                        new Vector2(1f, 0.86f),
                        Vector2.zero,
                        new Vector2(-8f, 0f));
                    StyleButton(closeButton, "닫기", new Color(0.24f, 0.28f, 0.42f, 1f), Color.white, 30f, 18f, 32f, uiPanelSprite);
                }

                completedItems.Add("EncyclopediaPanel/Header 레이아웃 및 폰트 정렬 완료");
            }

            // 2. 중앙 StarScrollView 영역 (세로 43% ~ 90%)
            Transform scrollTransform = FindChildByNormalizedName(panelTransform, "StarScrollView");
            ScrollRect scrollRect = scrollTransform != null ? scrollTransform.GetComponent<ScrollRect>() : panelTransform.GetComponentInChildren<ScrollRect>(true);
            Transform viewportTransform = scrollTransform != null ? FindChildByNormalizedName(scrollTransform, "Viewport") : null;
            Transform contentTransform = viewportTransform != null
                ? FindChildByNormalizedName(viewportTransform, "Content")
                : (scrollTransform != null ? FindChildByNormalizedName(scrollTransform, "Content") : null);

            if (scrollRect != null)
            {
                RectTransform scrollRectTransform = scrollRect.GetComponent<RectTransform>();
                SetAnchoredRegion(
                    scrollRectTransform,
                    new Vector2(0f, 0.43f),
                    new Vector2(1f, 0.90f),
                    new Vector2(32f, 8f),
                    new Vector2(-32f, -8f));

                Image scrollBg = scrollRect.GetComponent<Image>();
                if (scrollBg != null)
                {
                    scrollBg.color = new Color(0.08f, 0.10f, 0.18f, 0.85f);
                }

                Scrollbar horizontalScrollbar = FindComponentInChild<Scrollbar>(scrollRect.transform, "Scrollbar Horizontal");
                if (horizontalScrollbar != null)
                {
                    horizontalScrollbar.gameObject.SetActive(false);
                }

                Scrollbar verticalScrollbar = FindComponentInChild<Scrollbar>(scrollRect.transform, "Scrollbar Vertical");
                if (verticalScrollbar != null)
                {
                    RectTransform sbRect = verticalScrollbar.GetComponent<RectTransform>();
                    sbRect.anchorMin = new Vector2(1f, 0f);
                    sbRect.anchorMax = new Vector2(1f, 1f);
                    sbRect.pivot = new Vector2(1f, 1f);
                    sbRect.anchoredPosition = Vector2.zero;
                    sbRect.sizeDelta = new Vector2(16f, 0f);
                }

                RectTransform viewportRect = viewportTransform != null ? viewportTransform.GetComponent<RectTransform>() : scrollRect.viewport;
                if (viewportRect != null)
                {
                    viewportRect.anchorMin = Vector2.zero;
                    viewportRect.anchorMax = Vector2.one;
                    viewportRect.pivot = new Vector2(0f, 1f);
                    viewportRect.anchoredPosition = Vector2.zero;
                    viewportRect.sizeDelta = verticalScrollbar != null ? new Vector2(-20f, 0f) : Vector2.zero;
                    viewportRect.localScale = Vector3.one;
                }

                RectTransform contentRect = contentTransform != null ? contentTransform.GetComponent<RectTransform>() : scrollRect.content;
                if (contentRect != null)
                {
                    contentRect.anchorMin = new Vector2(0f, 1f);
                    contentRect.anchorMax = new Vector2(1f, 1f);
                    contentRect.pivot = new Vector2(0.5f, 1f);
                    contentRect.anchoredPosition = Vector2.zero;
                    contentRect.sizeDelta = Vector2.zero;
                    contentRect.localScale = Vector3.one;

                    GridLayoutGroup grid = contentRect.GetComponent<GridLayoutGroup>() ?? contentRect.gameObject.AddComponent<GridLayoutGroup>();
                    grid.padding = new RectOffset(16, 16, 16, 24);
                    grid.childAlignment = TextAnchor.UpperCenter;
                    grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
                    grid.startAxis = GridLayoutGroup.Axis.Horizontal;
                    grid.cellSize = new Vector2(280f, 320f);
                    grid.spacing = new Vector2(24f, 24f);
                    grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                    grid.constraintCount = 3;

                    ContentSizeFitter fitter = contentRect.GetComponent<ContentSizeFitter>() ?? contentRect.gameObject.AddComponent<ContentSizeFitter>();
                    fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                    fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                }

                scrollRect.horizontal = false;
                scrollRect.vertical = true;
                scrollRect.movementType = ScrollRect.MovementType.Elastic;
                scrollRect.elasticity = 0.1f;
                scrollRect.inertia = true;
                scrollRect.decelerationRate = 0.135f;
                scrollRect.scrollSensitivity = 25f;
                scrollRect.viewport = viewportRect;
                scrollRect.content = contentRect;
                scrollRect.horizontalScrollbar = null;
                scrollRect.verticalScrollbar = verticalScrollbar;
                scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

                completedItems.Add("StarScrollView ScrollRect(세로 전용/Elastic) 및 3열 GridLayoutGroup 세팅 완료");
            }

            // 3. 하단 DetailPanel 영역 (세로 2% ~ 42%)
            Transform detailTransform = FindChildByNormalizedName(panelTransform, "DetailPanel");
            Transform detailSearchRoot = detailTransform != null ? detailTransform : panelTransform;

            Image detailStarImage = FindComponentInChild<Image>(detailSearchRoot, "DetailStarImage");
            TMP_Text detailStarNameText = FindComponentInChild<TMP_Text>(detailSearchRoot, "DetailStarNameText");
            TMP_Text detailCatalogIdText = FindComponentInChild<TMP_Text>(detailSearchRoot, "DetailCatalogIdText");
            TMP_Text detailSpectralTypeText = FindComponentInChild<TMP_Text>(detailSearchRoot, "DetailSpectralTypeText");
            TMP_Text detailDistanceText = FindComponentInChild<TMP_Text>(detailSearchRoot, "DetailDistanceText");
            TMP_Text detailTierText = FindComponentInChild<TMP_Text>(detailSearchRoot, "DetailTierText");
            TMP_Text detailBestRecordText = FindComponentInChild<TMP_Text>(detailSearchRoot, "DetailBestRecordText");
            TMP_Text detailDescriptionText = FindComponentInChild<TMP_Text>(detailSearchRoot, "DetailDescriptionText");
            Button challengeButton = FindComponentInChild<Button>(detailSearchRoot, "ChallengeButton");

            if (detailTransform != null)
            {
                SetAnchoredRegion(
                    detailTransform.GetComponent<RectTransform>(),
                    new Vector2(0f, 0.02f),
                    new Vector2(1f, 0.42f),
                    new Vector2(32f, 0f),
                    new Vector2(-32f, 0f));

                Image detailBg = detailTransform.GetComponent<Image>();
                if (detailBg != null)
                {
                    detailBg.color = new Color(0.09f, 0.12f, 0.21f, 0.96f);
                }

                if (detailStarImage != null)
                {
                    SetAnchoredRegion(
                        detailStarImage.rectTransform,
                        new Vector2(0.03f, 0.50f),
                        new Vector2(0.33f, 0.94f),
                        Vector2.zero,
                        Vector2.zero);
                    if (detailStarImage.sprite == null && circleSprite != null)
                    {
                        detailStarImage.sprite = circleSprite;
                    }
                    detailStarImage.preserveAspect = true;
                    detailStarImage.raycastTarget = false;
                }

                ConfigureDetailText(detailStarNameText, new Vector2(0.36f, 0.85f), new Vector2(0.97f, 0.96f), 36f, 20f, 40f, new Color(0.97f, 0.98f, 1f, 1f), FontStyles.Bold);
                ConfigureDetailText(detailTierText, new Vector2(0.36f, 0.77f), new Vector2(0.97f, 0.85f), 24f, 15f, 26f, new Color(0.62f, 0.84f, 1f, 1f), FontStyles.Bold);
                ConfigureDetailText(detailCatalogIdText, new Vector2(0.36f, 0.69f), new Vector2(0.97f, 0.77f), 22f, 14f, 24f, new Color(0.84f, 0.88f, 0.95f, 1f), FontStyles.Normal);
                ConfigureDetailText(detailSpectralTypeText, new Vector2(0.36f, 0.62f), new Vector2(0.97f, 0.69f), 22f, 14f, 24f, new Color(0.84f, 0.88f, 0.95f, 1f), FontStyles.Normal);
                ConfigureDetailText(detailDistanceText, new Vector2(0.36f, 0.55f), new Vector2(0.97f, 0.62f), 22f, 14f, 24f, new Color(0.84f, 0.88f, 0.95f, 1f), FontStyles.Normal);
                ConfigureDetailText(detailBestRecordText, new Vector2(0.36f, 0.47f), new Vector2(0.97f, 0.55f), 24f, 15f, 26f, new Color(1f, 0.84f, 0.35f, 1f), FontStyles.Bold);

                if (detailDescriptionText != null)
                {
                    SetAnchoredRegion(
                        detailDescriptionText.rectTransform,
                        new Vector2(0.03f, 0.17f),
                        new Vector2(0.97f, 0.45f),
                        Vector2.zero,
                        Vector2.zero);
                    ConfigureText(
                        detailDescriptionText,
                        fontSize: 24f,
                        minSize: 15f,
                        maxSize: 26f,
                        alignment: TextAlignmentOptions.TopLeft,
                        color: new Color(0.90f, 0.93f, 0.98f, 1f),
                        fontStyle: FontStyles.Normal,
                        overflowMode: TextOverflowModes.Ellipsis);
                }

                if (challengeButton != null)
                {
                    SetAnchoredRegion(
                        challengeButton.GetComponent<RectTransform>(),
                        new Vector2(0.15f, 0.03f),
                        new Vector2(0.85f, 0.14f),
                        Vector2.zero,
                        Vector2.zero);
                    StyleButton(challengeButton, "이 별 도전하기", new Color(0.20f, 0.53f, 0.94f, 1f), Color.white, 30f, 20f, 34f, uiPanelSprite);
                }

                completedItems.Add("DetailPanel 상세 정보 텍스트 및 [이 별 도전하기] 버튼 배치 완료");
            }

            // 4. 패널 내 누락된 TMP_Text 폰트 최종 보정
            EnsureFallbackFontsInHierarchy(panelTransform);

            // 5. EncyclopediaPanelUI Inspector 참조 일괄 연결
            StageDatabase stageDatabase = FindStageDatabaseAsset();
            UpgradeManager upgradeManager = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>(FindObjectsInactive.Include);
            GameManager gameManager = UnityEngine.Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);

            SerializedObject panelSo = new SerializedObject(panelUI);
            AssignObjectReference(panelSo, "_stageDatabase", stageDatabase, "EncyclopediaPanelUI._stageDatabase", completedItems, missingFields);
            AssignObjectReference(panelSo, "_upgradeManager", upgradeManager, "EncyclopediaPanelUI._upgradeManager", completedItems, missingFields);
            AssignObjectReference(panelSo, "_gameManager", gameManager, "EncyclopediaPanelUI._gameManager", completedItems, missingFields);
            AssignObjectReference(panelSo, "_panelRoot", panelUI.gameObject, "EncyclopediaPanelUI._panelRoot", completedItems, missingFields);
            AssignObjectReference(panelSo, "_closeButton", closeButton, "EncyclopediaPanelUI._closeButton", completedItems, missingFields);
            AssignObjectReference(panelSo, "_collectionCountText", collectionCountText, "EncyclopediaPanelUI._collectionCountText", completedItems, missingFields);
            AssignObjectReference(panelSo, "_scrollRect", scrollRect, "EncyclopediaPanelUI._scrollRect", completedItems, missingFields);
            AssignObjectReference(panelSo, "_slotContainer", contentTransform != null ? contentTransform : scrollRect?.content, "EncyclopediaPanelUI._slotContainer", completedItems, missingFields);
            AssignObjectReference(panelSo, "_slotPrefab", slotPrefabAsset, "EncyclopediaPanelUI._slotPrefab", completedItems, missingFields);

            AssignObjectReference(
                panelSo,
                "_detailRoot",
                detailTransform != null ? detailTransform.gameObject : null,
                "EncyclopediaPanelUI._detailRoot",
                completedItems,
                missingFields);
            AssignObjectReference(panelSo, "_detailStarImage", detailStarImage, "EncyclopediaPanelUI._detailStarImage", completedItems, missingFields);
            AssignObjectReference(panelSo, "_detailStarNameText", detailStarNameText, "EncyclopediaPanelUI._detailStarNameText", completedItems, missingFields);
            AssignObjectReference(panelSo, "_detailCatalogIdText", detailCatalogIdText, "EncyclopediaPanelUI._detailCatalogIdText", completedItems, missingFields);
            AssignObjectReference(panelSo, "_detailSpectralTypeText", detailSpectralTypeText, "EncyclopediaPanelUI._detailSpectralTypeText", completedItems, missingFields);
            AssignObjectReference(panelSo, "_detailDistanceText", detailDistanceText, "EncyclopediaPanelUI._detailDistanceText", completedItems, missingFields);
            AssignObjectReference(panelSo, "_detailTierText", detailTierText, "EncyclopediaPanelUI._detailTierText", completedItems, missingFields);
            AssignObjectReference(panelSo, "_detailBestRecordText", detailBestRecordText, "EncyclopediaPanelUI._detailBestRecordText", completedItems, missingFields);
            AssignObjectReference(panelSo, "_detailDescriptionText", detailDescriptionText, "EncyclopediaPanelUI._detailDescriptionText", completedItems, missingFields);
            AssignObjectReference(panelSo, "_challengeButton", challengeButton, "EncyclopediaPanelUI._challengeButton", completedItems, missingFields);
            panelSo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(panelUI);
        }

        private static void FixAndWireHUDController(
            HUDController hudController,
            EncyclopediaPanelUI encyclopediaPanel,
            Sprite uiPanelSprite,
            List<string> completedItems,
            List<string> missingFields)
        {
            Button encyclopediaButton = FindComponentInChild<Button>(hudController.transform, "EncyclopediaButton");
            if (encyclopediaButton != null)
            {
                RectTransform btnRect = encyclopediaButton.GetComponent<RectTransform>();
                btnRect.anchorMin = new Vector2(0f, 1f);
                btnRect.anchorMax = new Vector2(0f, 1f);
                btnRect.pivot = new Vector2(0f, 1f);
                btnRect.anchoredPosition = new Vector2(36f, -52f);
                btnRect.sizeDelta = new Vector2(170f, 76f);
                btnRect.localScale = Vector3.one;

                StyleButton(encyclopediaButton, "도감", new Color(0.18f, 0.25f, 0.42f, 0.95f), Color.white, 30f, 18f, 32f, uiPanelSprite);
                completedItems.Add("HUDCanvas/EncyclopediaButton 상단 좌측 배치 및 [도감] 라벨 교정 완료");
            }

            SerializedObject hudSo = new SerializedObject(hudController);
            AssignObjectReference(hudSo, "_encyclopediaButton", encyclopediaButton, "HUDController._encyclopediaButton", completedItems, missingFields);
            AssignObjectReference(hudSo, "_encyclopediaPanel", encyclopediaPanel, "HUDController._encyclopediaPanel", completedItems, missingFields);
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(hudController);
        }

        private static string FindSlotPrefabPath()
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabsSearchFolder });
            string fallbackPath = null;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    continue;
                }

                if (prefab.GetComponent<EncyclopediaSlotUI>() != null)
                {
                    if (path.IndexOf("EncyclopediaSlot", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return path;
                    }

                    fallbackPath = path;
                }
                else if (fallbackPath == null && path.IndexOf("EncyclopediaSlot", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    fallbackPath = path;
                }
            }

            return fallbackPath;
        }

        private static StageDatabase FindStageDatabaseAsset()
        {
            string[] guids = AssetDatabase.FindAssets("t:StageDatabase");
            if (guids != null && guids.Length > 0)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[0]);
                return AssetDatabase.LoadAssetAtPath<StageDatabase>(assetPath);
            }

            return null;
        }

        private static Sprite ResolveCircleSprite()
        {
            TargetStar sceneStar = UnityEngine.Object.FindFirstObjectByType<TargetStar>(FindObjectsInactive.Include);
            if (sceneStar != null && sceneStar.TryGetComponent(out SpriteRenderer starRenderer) && starRenderer.sprite != null)
            {
                return starRenderer.sprite;
            }

            string guidPath = AssetDatabase.GUIDToAssetPath(BuiltinCircleSpriteGuid);
            if (!string.IsNullOrEmpty(guidPath))
            {
                Sprite guidSprite = AssetDatabase.LoadAssetAtPath<Sprite>(guidPath);
                if (guidSprite != null)
                {
                    return guidSprite;
                }
            }

            return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        }

        private static Transform FindChildByNormalizedName(Transform root, string targetName)
        {
            if (root == null)
            {
                return null;
            }

            Transform[] descendants = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < descendants.Length; i++)
            {
                Transform candidate = descendants[i];
                if (candidate == root)
                {
                    continue;
                }

                if (string.Equals(candidate.name.Trim(), targetName, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static T FindComponentInChild<T>(Transform root, string targetName) where T : Component
        {
            Transform child = FindChildByNormalizedName(root, targetName);
            return child != null ? child.GetComponent<T>() : null;
        }

        private static void SetStretchRect(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            if (rect == null)
            {
                return;
            }

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            rect.localScale = Vector3.one;
        }

        private static void SetAnchoredRegion(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            if (rect == null)
            {
                return;
            }

            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            rect.localScale = Vector3.one;
        }

        private static void EnsureFallbackFontsInHierarchy(Transform root)
        {
            if (root == null)
            {
                return;
            }

            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text tmp = texts[i];
                if (tmp == null)
                {
                    continue;
                }

                bool dirty = false;
                if (tmp.font == null && TMP_Settings.defaultFontAsset != null)
                {
                    tmp.font = TMP_Settings.defaultFontAsset;
                    dirty = true;
                }

                if (!tmp.enableAutoSizing)
                {
                    tmp.enableAutoSizing = true;
                    tmp.fontSizeMin = Mathf.Max(10f, tmp.fontSize * 0.55f);
                    tmp.fontSizeMax = Mathf.Max(tmp.fontSize, tmp.fontSizeMin + 2f);
                    dirty = true;
                }

                if (dirty)
                {
                    EditorUtility.SetDirty(tmp);
                }
            }
        }

        private static void ConfigureDetailText(
            TMP_Text tmp,
            Vector2 anchorMin,
            Vector2 anchorMax,
            float fontSize,
            float minSize,
            float maxSize,
            Color color,
            FontStyles fontStyle)
        {
            if (tmp == null)
            {
                return;
            }

            SetAnchoredRegion(tmp.rectTransform, anchorMin, anchorMax, Vector2.zero, Vector2.zero);
            ConfigureText(tmp, fontSize, minSize, maxSize, TextAlignmentOptions.Left, color, fontStyle, TextOverflowModes.Ellipsis);
        }

        private static void ConfigureText(
            TMP_Text tmp,
            float fontSize,
            float minSize,
            float maxSize,
            TextAlignmentOptions alignment,
            Color color,
            FontStyles fontStyle,
            TextOverflowModes overflowMode)
        {
            if (tmp == null)
            {
                return;
            }

            if (tmp.font == null && TMP_Settings.defaultFontAsset != null)
            {
                tmp.font = TMP_Settings.defaultFontAsset;
            }

            tmp.fontSize = fontSize;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = minSize;
            tmp.fontSizeMax = maxSize;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.fontStyle = fontStyle;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = overflowMode;
            EditorUtility.SetDirty(tmp);
        }

        private static void StyleButton(
            Button button,
            string label,
            Color backgroundColor,
            Color textColor,
            float fontSize,
            float minSize,
            float maxSize,
            Sprite fallbackSprite)
        {
            if (button == null)
            {
                return;
            }

            Image bg = button.GetComponent<Image>();
            if (bg != null)
            {
                if (bg.sprite == null && fallbackSprite != null)
                {
                    bg.sprite = fallbackSprite;
                    bg.type = Image.Type.Sliced;
                }

                bg.color = backgroundColor;
                button.targetGraphic = bg;
                EditorUtility.SetDirty(bg);
            }

            TMP_Text labelText = button.GetComponentInChildren<TMP_Text>(true);
            if (labelText != null)
            {
                SetStretchRect(labelText.rectTransform, new Vector2(8f, 4f), new Vector2(-8f, -4f));
                labelText.text = label;
                ConfigureText(labelText, fontSize, minSize, maxSize, TextAlignmentOptions.Center, textColor, FontStyles.Bold, TextOverflowModes.Ellipsis);
                labelText.raycastTarget = false;
            }

            EditorUtility.SetDirty(button);
        }

        private static void AssignObjectReference(
            SerializedObject serializedObject,
            string propertyName,
            UnityEngine.Object targetObject,
            string displayName,
            List<string> completedItems,
            List<string> missingFields)
        {
            SerializedProperty prop = serializedObject.FindProperty(propertyName);
            if (prop == null)
            {
                missingFields.Add($"{displayName} (SerializedProperty 미발견)");
                return;
            }

            if (targetObject != null)
            {
                prop.objectReferenceValue = targetObject;
                completedItems.Add($"{displayName} -> {targetObject.name}");
            }
            else
            {
                missingFields.Add(displayName);
            }
        }

        private static void LogExecutionSummary(List<string> completedItems, List<string> missingFields)
        {
            string completedSummary = completedItems.Count > 0
                ? string.Join("\n  - ", completedItems)
                : "(없음)";

            Debug.Log($"[EncyclopediaUIFixer] 연결 및 교정 완료된 항목 요약 ({completedItems.Count}건):\n  - {completedSummary}");

            if (missingFields.Count > 0)
            {
                string missingSummary = string.Join("\n  - ", missingFields);
                Debug.LogWarning($"[EncyclopediaUIFixer] 수동 확인이 필요한 필드명 ({missingFields.Count}건):\n  - {missingSummary}");
            }
            else
            {
                Debug.Log("[EncyclopediaUIFixer] 수동 확인이 필요한 필드명: 없음 (모든 필수 참조가 정상 연결되었습니다.)");
            }
        }
    }
}
#endif
