#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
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
    /// 패치 3.5 UI 겹침 일괄 교정(클리어 결과 카드, 도감 슬롯 3성/배지 분리, 도감 상세 메타 행간 및 본문 여백,
    /// 챕터 드롭다운 우측 진행률 폭 확장)과 타원 궤도 카메라·측면 발사각 제한 기본값을
    /// MainGame 씬 및 EncyclopediaSlotUI 프리팹에 원클릭 적용하는 멱등(Idempotent) 에디터 도구입니다.
    /// </summary>
    public static class Patch3PolishTool
    {
        private const string MenuPath = "StarForger/Legacy/Patch 3/Apply Patch 3.5 UI Fixes & Orbit Polish";
        private const string EncyclopediaSlotPrefabPath = "Assets/_Project/Prefabs/UI/EncyclopediaSlotUI.prefab";

        private static readonly Color GoldColor = new Color(1.00f, 0.85f, 0.24f, 1.00f);
        private static readonly Color SoftGoldColor = new Color(1.00f, 0.92f, 0.56f, 1.00f);
        private static readonly Color CyanStageColor = new Color(0.45f, 0.86f, 1.00f, 1.00f);
        private static readonly Color DividerColor = new Color(0.62f, 0.78f, 0.98f, 0.18f);

        [MenuItem(MenuPath, false, 521)]
        public static void ApplyPatch35Polish()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogError("[Patch3PolishTool] 유효한 활성 씬이 없습니다. MainGame 씬을 연 뒤 실행해 주세요.");
                return;
            }

            List<string> completed = new List<string>(16);
            List<string> warnings = new List<string>(8);

            TMP_FontAsset fontAsset = ResolvePreferredFontAsset();
            if (fontAsset != null)
            {
                completed.Add($"한글 TMP 폰트 확인: {fontAsset.name}");
            }
            else
            {
                warnings.Add("프로젝트 한글 TMP_FontAsset을 찾지 못했습니다. 필요 시 StarForger > Apply Korean TMP Font를 실행해 주세요.");
            }

            ResultPanelUI resultPanel = UnityEngine.Object.FindFirstObjectByType<ResultPanelUI>(FindObjectsInactive.Include);
            EncyclopediaPanelUI encyclopediaPanel = UnityEngine.Object.FindFirstObjectByType<EncyclopediaPanelUI>(FindObjectsInactive.Include);
            SlingshotController slingshot = UnityEngine.Object.FindFirstObjectByType<SlingshotController>(FindObjectsInactive.Include);
            OrbitalCameraController orbitalCam = UnityEngine.Object.FindFirstObjectByType<OrbitalCameraController>(FindObjectsInactive.Include);
            GameManager gameManager = UnityEngine.Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);

            // 1. 클리어 결과 창(ResultPanelUI ClearView) 7단 비겹침 수직 배치 교정
            PolishResultClearView(resultPanel, fontAsset, completed, warnings);

            // 2. 도감 슬롯 프리팹(EncyclopediaSlotUI.prefab) 상단 배지 분리 + 중앙 3성(★ ★ ★) 배치
            PolishEncyclopediaSlotPrefab(fontAsset, completed, warnings);

            // 3. 천체 도감 하단 상세 패널(DetailPanel) 중복 기록줄 제거 + 6행 메타 간격·설명 여백 교정
            PolishEncyclopediaDetailPanel(encyclopediaPanel, fontAsset, completed, warnings);

            // 4. 천체 도감 챕터 드롭다운 우측 진행률 폭 확장 (184px, 비잘림 보장)
            PolishEncyclopediaChapterDropdown(encyclopediaPanel, fontAsset, completed, warnings);

            // 5. 측면 발사각 제한(32°~105°) 및 타원 궤도 카메라 프레이밍 기본값 동기화
            PolishSlingshotAndOrbitCamera(slingshot, orbitalCam, gameManager, completed, warnings);

            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();
            LogSummary(completed, warnings);
        }

        private static void PolishResultClearView(
            ResultPanelUI resultPanel,
            TMP_FontAsset fontAsset,
            List<string> completed,
            List<string> warnings)
        {
            if (resultPanel == null)
            {
                warnings.Add("씬에서 ResultPanelUI를 찾지 못해 클리어 결과 창 교정을 건너뛰었습니다.");
                return;
            }

            SerializedObject resSo = new SerializedObject(resultPanel);
            SerializedProperty clearGroupProp = resSo.FindProperty("_clearGroup");
            GameObject clearGroup = clearGroupProp != null ? clearGroupProp.objectReferenceValue as GameObject : null;
            if (clearGroup == null)
            {
                Transform found = resultPanel.transform.Find("SafeAreaContent/ClearView") ?? resultPanel.transform.Find("ClearView");
                clearGroup = found != null ? found.gameObject : null;
            }

            if (clearGroup == null)
            {
                warnings.Add("ResultPanelUI 하위에서 ClearView를 찾지 못했습니다.");
                return;
            }

            RectTransform clearRect = GetOrAddComponent<RectTransform>(clearGroup);
            SetAnchoredRect(
                clearRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 12f),
                new Vector2(920f, 980f));

            Transform clearTf = clearGroup.transform;

            // 1. STAGE X (-48 .. -94)
            TMP_Text stageLabel = FindTMP(clearTf, "ClearStageLabelText");
            if (stageLabel != null)
            {
                SetAnchoredRect(
                    stageLabel.rectTransform,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -48f),
                    new Vector2(740f, 46f));
                ConfigureTMPStyle(stageLabel, fontAsset, 36f, 22f, 38f, FontStyles.Bold, CyanStageColor, TextAlignmentOptions.Center, wrap: false);
            }

            // 2. EVOLVED! (-104 .. -208)
            TMP_Text titleText = FindTMP(clearTf, "ClearTitleText");
            if (titleText != null)
            {
                SetAnchoredRect(
                    titleText.rectTransform,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -104f),
                    new Vector2(840f, 104f));
                ConfigureTMPStyle(titleText, fontAsset, 84f, 48f, 88f, FontStyles.Bold, GoldColor, TextAlignmentOptions.Center, wrap: false);
            }

            // 3. 별 이름 (-222 .. -276)
            TMP_Text starNameText = FindTMP(clearTf, "ClearStarNameText");
            if (starNameText != null)
            {
                SetAnchoredRect(
                    starNameText.rectTransform,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -222f),
                    new Vector2(820f, 54f));
                ConfigureTMPStyle(starNameText, fontAsset, 40f, 24f, 44f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, wrap: false);
            }

            // 4. ★ ★ ★ (-304 .. -388 -> 별 이름 하단 -276과 28px 여백 >= 24px 보장)
            TMP_Text starsText = FindOrCreateTMP(
                clearTf,
                "ClearStarsText",
                "★ ★ ★",
                fontAsset,
                62f,
                38f,
                68f,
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

            // 5. +XXX StarDust 보상 박스 (-414 .. -546 -> 별점 하단 -388과 26px 여백)
            Transform rewardBoxTf = clearTf.Find("ClearRewardBox");
            if (rewardBoxTf is RectTransform rewardBoxRect)
            {
                SetAnchoredRect(
                    rewardBoxRect,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -414f),
                    new Vector2(680f, 132f));
            }

            // 6. NEW 마스터리 보너스 (-570 .. -614 -> 보상 박스 바깥 하단 -546과 24px 여백 >= 16px 보장)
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

            // 7. [NEXT] 버튼 (하단 기준 +68, 높이 142 -> 상단 -770, 보너스 텍스트와 156px 여유)
            Transform nextBtnTf = clearTf.Find("NextButton");
            if (nextBtnTf is RectTransform nextBtnRect)
            {
                SetAnchoredRect(
                    nextBtnRect,
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0f),
                    new Vector2(0f, 68f),
                    new Vector2(660f, 142f));
            }

            SetObjectReference(resSo, "_clearStarsText", starsText);
            SetObjectReference(resSo, "_clearMasteryBonusText", bonusText);
            resSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(resultPanel);

            completed.Add("ResultPanelUI ClearView 7단 비겹침 재배치 완료 (별 이름↔★ ★ ★ 28px · StarDust 박스↔마스터리 보너스 외부 24px)");
        }

        private static void PolishEncyclopediaSlotPrefab(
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

                // 상단 좌측: 번호 텍스트 (No. 001)
                TMP_Text numberText = FindTMP(root.transform, "NumberText");
                if (numberText != null)
                {
                    SetAnchoredRect(
                        numberText.rectTransform,
                        new Vector2(0f, 1f),
                        new Vector2(0.50f, 1f),
                        new Vector2(0.5f, 0.5f),
                        new Vector2(6f, -29f),
                        new Vector2(-16f, 34f));
                    ApplyFontIfValid(numberText, fontAsset);
                }

                // 상단 우측: 노란색 최소 발사 배지 ('최소 X발' 단일 표시, 별점 겹침 제거)
                Transform badgeTf = root.transform.Find("BestRecordBadge");
                if (badgeTf is RectTransform badgeRect)
                {
                    SetAnchoredRect(
                        badgeRect,
                        new Vector2(0.50f, 1f),
                        new Vector2(1f, 1f),
                        new Vector2(0.5f, 0.5f),
                        new Vector2(-4f, -29f),
                        new Vector2(-16f, 34f));

                    TMP_Text badgeText = badgeTf.GetComponentInChildren<TMP_Text>(true);
                    if (badgeText != null)
                    {
                        ApplyFontIfValid(badgeText, fontAsset);
                        badgeText.textWrappingMode = TextWrappingModes.NoWrap;
                        badgeText.overflowMode = TextOverflowModes.Ellipsis;
                        EditorUtility.SetDirty(badgeText);
                    }
                }

                // 중앙 상부: 별 원형 아이콘 (128x128, 중심 Y=+24 -> 상단 배지와 26px 분리)
                Transform iconTf = root.transform.Find("StarIcon");
                if (iconTf is RectTransform iconRect)
                {
                    SetAnchoredRect(
                        iconRect,
                        new Vector2(0.5f, 0.5f),
                        new Vector2(0.5f, 0.5f),
                        new Vector2(0.5f, 0.5f),
                        new Vector2(0f, 24f),
                        new Vector2(128f, 128f));
                }

                // 아이콘과 이름 사이 중앙: 3성 별점 표시 (★ ★ ★, 하단 기준 Y=86, 높이 30)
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
                starsText.overflowMode = TextOverflowModes.Overflow;
                SetAnchoredRect(
                    starsText.rectTransform,
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 86f),
                    new Vector2(-24f, 30f));

                // 하단: 별 이름 텍스트 (하단 기준 Y=36, 높이 52 -> 별점과 9px 여백 분리)
                TMP_Text nameText = FindTMP(root.transform, "NameText");
                if (nameText != null)
                {
                    SetAnchoredRect(
                        nameText.rectTransform,
                        new Vector2(0f, 0f),
                        new Vector2(1f, 0f),
                        new Vector2(0.5f, 0.5f),
                        new Vector2(0f, 36f),
                        new Vector2(-24f, 52f));
                    ApplyFontIfValid(nameText, fontAsset);
                }

                SerializedObject slotSo = new SerializedObject(slotComp);
                SetObjectReference(slotSo, "_starsText", starsText);
                slotSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(slotComp);

                PrefabUtility.SaveAsPrefabAsset(root, EncyclopediaSlotPrefabPath);
                completed.Add("EncyclopediaSlotUI.prefab 교정 완료: 우측 상단 [최소 X발] 배지 단독 유지 + 아이콘↔이름 중앙에 [★ ★ ★] 재배치");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void PolishEncyclopediaDetailPanel(
            EncyclopediaPanelUI encyclopediaPanel,
            TMP_FontAsset fontAsset,
            List<string> completed,
            List<string> warnings)
        {
            if (encyclopediaPanel == null)
            {
                warnings.Add("씬에서 EncyclopediaPanelUI를 찾지 못해 도감 상세 패널 교정을 건너뛰었습니다.");
                return;
            }

            SerializedObject encSo = new SerializedObject(encyclopediaPanel);
            SerializedProperty detailRootProp = encSo.FindProperty("_detailRoot");
            GameObject detailObj = detailRootProp != null ? detailRootProp.objectReferenceValue as GameObject : null;
            if (detailObj == null)
            {
                Transform safeContent = encyclopediaPanel.transform.Find("SafeAreaContent") ?? encyclopediaPanel.transform;
                Transform found = safeContent.Find("DetailPanel") ?? encyclopediaPanel.transform.Find("DetailPanel");
                detailObj = found != null ? found.gameObject : null;
            }

            if (detailObj == null)
            {
                warnings.Add("EncyclopediaPanelUI 하위에서 DetailPanel을 찾지 못했습니다.");
                return;
            }

            Transform detailTf = detailObj.transform;
            const float padX = 24f;
            const float metaLeft = 228f;

            // 좌측 별 프리뷰 이미지 정렬 (180x180, top=-22)
            Transform starImgTf = detailTf.Find("DetailStarImage");
            if (starImgTf is RectTransform starImgRect)
            {
                SetAnchoredRect(
                    starImgRect,
                    new Vector2(0f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(padX, -22f),
                    new Vector2(180f, 180f));
            }

            // 중복 기록줄(★☆☆ · 최소 발사: X회) 비활성화 (기존 SerializeField 참조는 안전 보존)
            TMP_Text detailBestRecord = FindTMP(detailTf, "DetailBestRecordText");
            if (detailBestRecord != null)
            {
                Undo.RecordObject(detailBestRecord.gameObject, "Hide DetailBestRecordText");
                detailBestRecord.gameObject.SetActive(false);
                EditorUtility.SetDirty(detailBestRecord.gameObject);
            }

            // 우측 메타데이터 6행 여유 간격 재배치 (top 14 .. 214px)
            ConfigureDetailRow(FindTMP(detailTf, "DetailStarNameText"), fontAsset, 14f, 42f, metaLeft, padX + 108f, 22f, 36f, FontStyles.Bold, new Color(0.97f, 0.98f, 1f, 1f));
            ConfigureDetailRow(FindTMP(detailTf, "DetailChapterRegionText"), fontAsset, 60f, 28f, metaLeft, padX, 15f, 23f, FontStyles.Bold, new Color(0.76f, 0.84f, 1f, 0.95f));
            ConfigureDetailRow(FindTMP(detailTf, "DetailTierText"), fontAsset, 94f, 28f, metaLeft, padX, 15f, 23f, FontStyles.Bold, new Color(0.56f, 0.86f, 1f, 1f));
            ConfigureDetailRow(FindTMP(detailTf, "DetailCatalogIdText"), fontAsset, 128f, 26f, metaLeft, padX, 14f, 21f, FontStyles.Normal, new Color(0.84f, 0.88f, 0.95f, 1f));
            ConfigureDetailRow(FindTMP(detailTf, "DetailSpectralTypeText"), fontAsset, 158f, 26f, metaLeft, padX, 14f, 21f, FontStyles.Normal, new Color(0.84f, 0.88f, 0.95f, 1f));
            ConfigureDetailRow(FindTMP(detailTf, "DetailDistanceText"), fontAsset, 188f, 26f, metaLeft, padX, 14f, 21f, FontStyles.Normal, new Color(0.84f, 0.88f, 0.95f, 1f));

            // 메타 영역과 설명 본문 사이 은은한 2px 구분선 (top=-224px)
            RectTransform dividerRect = FindOrCreateUIObject(detailTf, "DetailMetaDivider");
            dividerRect.gameObject.layer = detailObj.layer;
            SetTopStretchRect(dividerRect, 2f, 224f, padX, padX);
            Image dividerImg = GetOrAddComponent<Image>(dividerRect.gameObject);
            Undo.RecordObject(dividerImg, "Configure DetailMetaDivider");
            dividerImg.color = DividerColor;
            dividerImg.raycastTarget = false;
            EditorUtility.SetDirty(dividerImg);

            // 설명 본문 영역 (상단 -236px -> 마지막 메타 행 -214px와 22px 여백 >= 20px 확보, 하단 버튼과 14px 분리)
            TMP_Text descText = FindTMP(detailTf, "DetailDescriptionText");
            if (descText != null)
            {
                SetStretchRect(descText.rectTransform, new Vector2(padX, 112f), new Vector2(-padX, -236f));
                ConfigureTMPStyle(
                    descText,
                    fontAsset,
                    22f,
                    15f,
                    23f,
                    FontStyles.Normal,
                    new Color(0.90f, 0.93f, 0.98f, 1f),
                    TextAlignmentOptions.TopLeft,
                    wrap: true);
            }

            completed.Add("도감 DetailPanel 교정 완료: 중복 최소 발사 줄 비활성 + 6행 메타 간격 확장 + 구분선·설명 본문 22px 상단 여백 확보");
        }

        private static void PolishEncyclopediaChapterDropdown(
            EncyclopediaPanelUI encyclopediaPanel,
            TMP_FontAsset fontAsset,
            List<string> completed,
            List<string> warnings)
        {
            if (encyclopediaPanel == null)
            {
                return;
            }

            SerializedObject encSo = new SerializedObject(encyclopediaPanel);
            SerializedProperty templateProp = encSo.FindProperty("_chapterDropdownItemTemplate");
            SerializedProperty contentProp = encSo.FindProperty("_chapterDropdownContent");

            Button itemTemplate = templateProp != null ? templateProp.objectReferenceValue as Button : null;
            RectTransform contentRect = contentProp != null ? contentProp.objectReferenceValue as RectTransform : null;

            if (contentRect == null)
            {
                Transform safeContent = encyclopediaPanel.transform.Find("SafeAreaContent") ?? encyclopediaPanel.transform;
                Transform foundContent = safeContent.Find("ChapterDropdownPanel/Viewport/Content");
                if (foundContent is RectTransform rt)
                {
                    contentRect = rt;
                }
            }

            int updatedItemCount = 0;
            HashSet<Transform> processed = new HashSet<Transform>();

            if (itemTemplate != null && processed.Add(itemTemplate.transform))
            {
                if (ConfigureDropdownItemWidths(itemTemplate.transform, fontAsset))
                {
                    updatedItemCount++;
                }
            }

            if (contentRect != null)
            {
                for (int i = 0; i < contentRect.childCount; i++)
                {
                    Transform child = contentRect.GetChild(i);
                    if (processed.Add(child) && ConfigureDropdownItemWidths(child, fontAsset))
                    {
                        updatedItemCount++;
                    }
                }
            }

            if (updatedItemCount > 0)
            {
                completed.Add($"챕터 드롭다운 항목 {updatedItemCount}개 교정 완료: 우측 진행률 ProgressText 폭 184px + AutoSize + Overflow 적용 ('10/10 ★' 비잘림 보장)");
            }
            else
            {
                warnings.Add("ChapterDropdownItemTemplate을 찾지 못했습니다. 먼저 StarForger > Fix Patch 2 UI Overlap & Margins를 실행한 뒤 다시 시도해 주세요.");
            }
        }

        private static bool ConfigureDropdownItemWidths(Transform itemTf, TMP_FontAsset fontAsset)
        {
            TMP_Text labelText = FindTMP(itemTf, "LabelText");
            TMP_Text progressText = FindTMP(itemTf, "ProgressText");
            if (labelText == null && progressText == null)
            {
                return false;
            }

            if (labelText != null)
            {
                SetStretchRect(labelText.rectTransform, new Vector2(18f, 6f), new Vector2(-208f, -6f));
                ConfigureTMPStyle(labelText, fontAsset, 22f, 16f, 24f, FontStyles.Bold, Color.white, TextAlignmentOptions.Left, wrap: false);
            }

            if (progressText != null)
            {
                Undo.RecordObject(progressText.rectTransform, "Expand Chapter Dropdown ProgressText Width");
                progressText.rectTransform.anchorMin = new Vector2(1f, 0f);
                progressText.rectTransform.anchorMax = new Vector2(1f, 1f);
                progressText.rectTransform.pivot = new Vector2(1f, 0.5f);
                progressText.rectTransform.offsetMin = new Vector2(-200f, 6f);
                progressText.rectTransform.offsetMax = new Vector2(-16f, -6f);
                progressText.rectTransform.localScale = Vector3.one;
                EditorUtility.SetDirty(progressText.rectTransform);

                ConfigureTMPStyle(
                    progressText,
                    fontAsset,
                    20f,
                    14f,
                    22f,
                    FontStyles.Bold,
                    new Color(0.74f, 0.86f, 0.98f, 0.92f),
                    TextAlignmentOptions.Right,
                    wrap: false);
                progressText.overflowMode = TextOverflowModes.Overflow;
                EditorUtility.SetDirty(progressText);
            }

            return true;
        }

        private static void PolishSlingshotAndOrbitCamera(
            SlingshotController slingshot,
            OrbitalCameraController orbitalCam,
            GameManager gameManager,
            List<string> completed,
            List<string> warnings)
        {
            if (slingshot != null)
            {
                SerializedObject slingSo = new SerializedObject(slingshot);
                SetBoolProperty(slingSo, "_restrictDirectStarLaunch", true);
                SetFloatProperty(slingSo, "_minAngleFromStarDirDeg", 32f);
                SetFloatProperty(slingSo, "_maxAngleFromStarDirDeg", 105f);
                SetFloatProperty(slingSo, "_angleClampHysteresisDeg", 3f);
                SetFloatProperty(slingSo, "_fullOrbitRailAlpha", 0.12f);
                slingSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(slingshot);
                completed.Add("SlingshotController 교정 완료: 정면 직사 금지(32°~105°, 히스테리시스 ±3°) 및 타원/원형 궤도 레일 알파(0.12) 적용");
            }
            else
            {
                warnings.Add("씬에서 SlingshotController를 찾지 못했습니다.");
            }

            if (orbitalCam != null)
            {
                SerializedObject camSo = new SerializedObject(orbitalCam);
                if (slingshot != null) SetObjectReference(camSo, "_slingshotController", slingshot);
                if (gameManager != null) SetObjectReference(camSo, "_gameManager", gameManager);
                SetFloatProperty(camSo, "_starScreenOffsetY", 1.6f);
                SetFloatProperty(camSo, "_referenceLaunchDistance", 6.8f);
                SetFloatProperty(camSo, "_ellipticalOffsetCompensation", 0.56f);
                SetFloatProperty(camSo, "_ellipticalZoomCompensation", 0.065f);
                SetFloatProperty(camSo, "_maxEllipticalZoomBoost", 0.16f);
                SetFloatProperty(camSo, "_framingSmoothTime", 0.22f);
                camSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(orbitalCam);
                completed.Add("OrbitalCameraController 교정 완료: 타원 궤도 근일점/원일점 프레이밍 보정 및 원일점 미세 줌아웃(최대 +16%) 적용");
            }
            else
            {
                warnings.Add("씬에서 OrbitalCameraController를 찾지 못했습니다. 필요 시 먼저 StarForger > Apply Patch 3 Setup & Wire Scene을 실행해 주세요.");
            }
        }

        private static void ConfigureDetailRow(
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
            ConfigureTMPStyle(tmp, fontAsset, maxSize - 2f, minSize, maxSize, style, color, TextAlignmentOptions.Left, wrap: false);
        }

        private static TMP_Text FindTMP(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            return child != null ? child.GetComponent<TMP_Text>() : null;
        }

        private static TMP_Text FindOrCreateTMP(
            Transform parent,
            string name,
            string defaultText,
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
            rect.gameObject.layer = parent.gameObject.layer;
            TextMeshProUGUI tmp = GetOrAddComponent<TextMeshProUGUI>(rect.gameObject);
            Undo.RecordObject(tmp, $"Configure TMP {name}");
            if (string.IsNullOrEmpty(tmp.text))
            {
                tmp.text = defaultText;
            }
            ConfigureTMPStyle(tmp, fontAsset, fontSize, minSize, maxSize, style, color, alignment, wrap);
            return tmp;
        }

        private static void ConfigureTMPStyle(
            TMP_Text tmp,
            TMP_FontAsset fontAsset,
            float fontSize,
            float minSize,
            float maxSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions alignment,
            bool wrap)
        {
            Undo.RecordObject(tmp, $"Style TMP {tmp.name}");
            ApplyFontIfValid(tmp, fontAsset);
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
        }

        private static void ApplyFontIfValid(TMP_Text tmp, TMP_FontAsset fontAsset)
        {
            if (tmp != null && fontAsset != null)
            {
                tmp.font = fontAsset;
            }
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
            obj.layer = parent.gameObject.layer;
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            return rect;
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

        private static void SetTopStretchRect(RectTransform rect, float height, float topInset, float leftInset, float rightInset)
        {
            Undo.RecordObject(rect, $"TopStretch {rect.name}");
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(leftInset, -topInset - height);
            rect.offsetMax = new Vector2(-rightInset, -topInset);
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
                Debug.LogWarning($"[Patch3PolishTool] 프로퍼티를 찾지 못했습니다: {so.targetObject.GetType().Name}.{propName}");
            }
        }

        private static void SetFloatProperty(SerializedObject so, string propName, float value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.floatValue = value;
            }
            else
            {
                Debug.LogWarning($"[Patch3PolishTool] float 프로퍼티를 찾지 못했습니다: {so.targetObject.GetType().Name}.{propName}");
            }
        }

        private static void SetBoolProperty(SerializedObject so, string propName, bool value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.boolValue = value;
            }
            else
            {
                Debug.LogWarning($"[Patch3PolishTool] bool 프로퍼티를 찾지 못했습니다: {so.targetObject.GetType().Name}.{propName}");
            }
        }

        private static void LogSummary(List<string> completed, List<string> warnings)
        {
            StringBuilder sb = new StringBuilder(512);
            sb.AppendLine("[Patch3PolishTool] 패치 3.5 UI 겹침 교정 및 타원 궤도·측면 발사각 기본값 적용 완료!");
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
