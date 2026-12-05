using System;
using StarForger.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.UI
{
    public partial class EncyclopediaPanelUI
    {
        /// <summary>
        /// 카테고리 탭을 전환하고 Zero-GC 필터 버퍼를 재구성해 목록 상단으로 갱신합니다.
        /// </summary>
        public void SelectCategory(EncyclopediaCategory category)
        {
            CloseChapterDropdown();
            if (_activeCategory == category)
            {
                return;
            }

            _activeCategory = category;
            RefreshFilterVisuals();
            RefreshEncyclopediaInternal(selectInitialSlot: true, resetScrollToTop: true);
        }

        /// <summary>
        /// [발견한 별만 보기] 서브 필터 상태를 토글합니다.
        /// </summary>
        public void ToggleDiscoveredOnly()
        {
            CloseChapterDropdown();
            _discoveredOnly = !_discoveredOnly;
            RefreshFilterVisuals();
            RefreshEncyclopediaInternal(selectInitialSlot: true, resetScrollToTop: true);
        }

        /// <summary>
        /// 챕터 선택 드롭다운 팝업을 열거나 닫습니다. (드롭다운 패널 미연결 시 순환 모드로 폴백)
        /// </summary>
        public void ToggleChapterDropdown()
        {
            if (_chapterDropdownPanel == null)
            {
                CycleChapterFilter();
                return;
            }

            if (IsChapterDropdownOpen)
            {
                CloseChapterDropdown();
            }
            else
            {
                OpenChapterDropdown();
            }
        }

        /// <summary>
        /// 챕터 선택 드롭다운 리스트와 바깥 영역 닫기용 투명 Blocker를 활성화하고 각 챕터의 수집률을 갱신합니다.
        /// </summary>
        public void OpenChapterDropdown()
        {
            EnsureInitialized();
            if (_chapterDropdownPanel == null)
            {
                return;
            }

            RefreshChapterDropdownItems();

            if (_dropdownDismissBlocker != null)
            {
                if (!_dropdownDismissBlocker.gameObject.activeSelf)
                {
                    _dropdownDismissBlocker.gameObject.SetActive(true);
                }

                // Blocker가 드롭다운 바로 뒤에 위치하도록 형제 순서 보장
                Transform blockerParent = _dropdownDismissBlocker.transform.parent;
                if (blockerParent != null && blockerParent == _chapterDropdownPanel.transform.parent)
                {
                    _dropdownDismissBlocker.transform.SetAsLastSibling();
                    _chapterDropdownPanel.transform.SetAsLastSibling();
                }
            }

            if (!_chapterDropdownPanel.activeSelf)
            {
                _chapterDropdownPanel.SetActive(true);
            }

            _isChapterDropdownOpen = true;

            if (_chapterDropdownScrollRect != null)
            {
                _chapterDropdownScrollRect.velocity = Vector2.zero;
                _chapterDropdownScrollRect.verticalNormalizedPosition = 1f;
            }

            RefreshFilterVisuals();
        }

        /// <summary>
        /// 펼쳐진 챕터 선택 드롭다운 리스트와 투명 Blocker를 닫습니다.
        /// </summary>
        public void CloseChapterDropdown()
        {
            bool wasOpen = _isChapterDropdownOpen;
            _isChapterDropdownOpen = false;

            if (_chapterDropdownPanel != null && _chapterDropdownPanel.activeSelf)
            {
                _chapterDropdownPanel.SetActive(false);
            }

            if (_dropdownDismissBlocker != null && _dropdownDismissBlocker.gameObject.activeSelf)
            {
                _dropdownDismissBlocker.gameObject.SetActive(false);
            }

            if (wasOpen)
            {
                RefreshFilterVisuals();
            }
        }

        /// <summary>
        /// [전체 챕터 ▼] 필터를 다음 챕터로 순환 전환합니다 (-1 = 전체 → Ch.01 → ... → 마지막 챕터 → 전체).
        /// </summary>
        public void CycleChapterFilter()
        {
            EnsureInitialized();
            int chapterCount = _stageDatabase != null ? _stageDatabase.TotalChapters : 0;
            if (chapterCount <= 0)
            {
                _selectedChapterFilterIndex = -1;
            }
            else
            {
                _selectedChapterFilterIndex++;
                if (_selectedChapterFilterIndex >= chapterCount)
                {
                    _selectedChapterFilterIndex = -1;
                }
            }

            RefreshFilterVisuals();
            RefreshEncyclopediaInternal(selectInitialSlot: true, resetScrollToTop: true);
        }

        /// <summary>
        /// 지정한 챕터 인덱스(-1 = 전체 챕터)로 도감 챕터 필터를 설정합니다.
        /// </summary>
        public void SelectChapterFilter(int chapterIndex)
        {
            EnsureInitialized();
            int chapterCount = _stageDatabase != null ? _stageDatabase.TotalChapters : 0;
            int clamped = (chapterIndex >= 0 && chapterIndex < chapterCount) ? chapterIndex : -1;
            if (_selectedChapterFilterIndex == clamped)
            {
                return;
            }

            _selectedChapterFilterIndex = clamped;
            RefreshFilterVisuals();
            RefreshEncyclopediaInternal(selectInitialSlot: true, resetScrollToTop: true);
        }

        private void BindCategoryTabButtons()
        {
            if (_categoryTabButtons == null)
            {
                return;
            }

            if (_categoryTabButtons.Length > 0 && _categoryTabButtons[0] != null) _categoryTabButtons[0].onClick.AddListener(HandleTabAllClicked);
            if (_categoryTabButtons.Length > 1 && _categoryTabButtons[1] != null) _categoryTabButtons[1].onClick.AddListener(HandleTabDwarfClicked);
            if (_categoryTabButtons.Length > 2 && _categoryTabButtons[2] != null) _categoryTabButtons[2].onClick.AddListener(HandleTabMainSequenceClicked);
            if (_categoryTabButtons.Length > 3 && _categoryTabButtons[3] != null) _categoryTabButtons[3].onClick.AddListener(HandleTabGiantClicked);
            if (_categoryTabButtons.Length > 4 && _categoryTabButtons[4] != null) _categoryTabButtons[4].onClick.AddListener(HandleTabSupergiantClicked);
            if (_categoryTabButtons.Length > 5 && _categoryTabButtons[5] != null) _categoryTabButtons[5].onClick.AddListener(HandleTabExoticClicked);
        }

        private void UnbindCategoryTabButtons()
        {
            if (_categoryTabButtons == null)
            {
                return;
            }

            if (_categoryTabButtons.Length > 0 && _categoryTabButtons[0] != null) _categoryTabButtons[0].onClick.RemoveListener(HandleTabAllClicked);
            if (_categoryTabButtons.Length > 1 && _categoryTabButtons[1] != null) _categoryTabButtons[1].onClick.RemoveListener(HandleTabDwarfClicked);
            if (_categoryTabButtons.Length > 2 && _categoryTabButtons[2] != null) _categoryTabButtons[2].onClick.RemoveListener(HandleTabMainSequenceClicked);
            if (_categoryTabButtons.Length > 3 && _categoryTabButtons[3] != null) _categoryTabButtons[3].onClick.RemoveListener(HandleTabGiantClicked);
            if (_categoryTabButtons.Length > 4 && _categoryTabButtons[4] != null) _categoryTabButtons[4].onClick.RemoveListener(HandleTabSupergiantClicked);
            if (_categoryTabButtons.Length > 5 && _categoryTabButtons[5] != null) _categoryTabButtons[5].onClick.RemoveListener(HandleTabExoticClicked);
        }

        private void HandleTabAllClicked() => SelectCategory(EncyclopediaCategory.All);
        private void HandleTabDwarfClicked() => SelectCategory(EncyclopediaCategory.Dwarf);
        private void HandleTabMainSequenceClicked() => SelectCategory(EncyclopediaCategory.MainSequence);
        private void HandleTabGiantClicked() => SelectCategory(EncyclopediaCategory.Giant);
        private void HandleTabSupergiantClicked() => SelectCategory(EncyclopediaCategory.Supergiant);
        private void HandleTabExoticClicked() => SelectCategory(EncyclopediaCategory.Exotic);
        private void HandleDiscoveredOnlyToggled() => ToggleDiscoveredOnly();
        private void HandleChapterFilterClicked() => ToggleChapterDropdown();

        private void HandleDropdownItemSelected(int chapterIndex)
        {
            CloseChapterDropdown();
            SelectChapterFilter(chapterIndex);
        }

        private void RefreshChapterDropdownItems()
        {
            if (_chapterDropdownContent == null || _chapterDropdownItemTemplate == null)
            {
                return;
            }

            if (_chapterDropdownItemTemplate.gameObject.activeSelf)
            {
                _chapterDropdownItemTemplate.gameObject.SetActive(false);
            }

            int chapterCount = _stageDatabase != null ? _stageDatabase.TotalChapters : 0;
            int requiredCount = 1 + chapterCount; // 0 = 전체 챕터, 1..N = 개별 챕터

            // 부족한 아이템만 1회 Instantiate 후 캐싱 재사용 (오픈 반복 시 할당 0)
            while (_dropdownItems.Count < requiredCount)
            {
                int slotIndex = _dropdownItems.Count;
                int mappedChapterIndex = slotIndex - 1; // 0 -> -1(전체), 1 -> 0(Ch.01), ...

                Button createdBtn = Instantiate(_chapterDropdownItemTemplate, _chapterDropdownContent);
                createdBtn.name = mappedChapterIndex < 0 ? "ChapterOption_All" : $"ChapterOption_{mappedChapterIndex + 1:D2}";
                createdBtn.gameObject.SetActive(true);

                Image bgImage = createdBtn.GetComponent<Image>();
                TMP_Text labelText = FindChildTextByName(createdBtn.transform, "LabelText");
                TMP_Text progressText = FindChildTextByName(createdBtn.transform, "ProgressText");

                int capturedChapterIndex = mappedChapterIndex;
                UnityEngine.Events.UnityAction clickAction = () => HandleDropdownItemSelected(capturedChapterIndex);
                createdBtn.onClick.AddListener(clickAction);

                _dropdownItems.Add(new DropdownItemCache
                {
                    Button = createdBtn,
                    Background = bgImage,
                    LabelText = labelText,
                    ProgressText = progressText,
                    ClickAction = clickAction
                });
            }

            // 1. 최상단 [전체 챕터] 항목 갱신
            int totalValidStages = _stageDatabase != null ? _stageDatabase.ValidStageCount : 0;
            int totalUnlockedStages = _upgradeManager != null
                ? (_stageDatabase != null ? _upgradeManager.GetUnlockedCount(_stageDatabase) : _upgradeManager.GetUnlockedCount())
                : 0;

            UpdateDropdownOptionVisual(
                _dropdownItems[0],
                isActive: true,
                isSelected: _selectedChapterFilterIndex < 0,
                chapterData: null,
                cleared: totalUnlockedStages,
                total: totalValidStages);

            // 2. StageDatabase.chapters 항목 갱신 (수집률 포함)
            for (int c = 0; c < chapterCount; c++)
            {
                StarChapterData chapter = _stageDatabase.GetChapter(c);
                int cleared = 0;
                int total = 0;
                if (chapter != null && _upgradeManager != null)
                {
                    _upgradeManager.GetChapterClearProgress(chapter.chapterId, _stageDatabase, out cleared, out total);
                }

                UpdateDropdownOptionVisual(
                    _dropdownItems[1 + c],
                    isActive: chapter != null,
                    isSelected: _selectedChapterFilterIndex == c,
                    chapterData: chapter,
                    cleared: cleared,
                    total: total);
            }

            // 3. 잉여 캐시 항목 비활성화
            for (int i = requiredCount; i < _dropdownItems.Count; i++)
            {
                if (_dropdownItems[i].Button != null && _dropdownItems[i].Button.gameObject.activeSelf)
                {
                    _dropdownItems[i].Button.gameObject.SetActive(false);
                }
            }

            // 4. 항목 수에 맞춰 드롭다운 패널 높이 계산 (최대 _chapterDropdownMaxHeight 이하)
            if (_chapterDropdownPanelRect != null)
            {
                const float itemHeight = 68f;
                const float itemSpacing = 6f;
                const float verticalPadding = 16f;
                float requiredHeight = verticalPadding + (requiredCount * itemHeight) + (Mathf.Max(0, requiredCount - 1) * itemSpacing);
                float targetHeight = Mathf.Clamp(requiredHeight, 120f, _chapterDropdownMaxHeight);
                Vector2 size = _chapterDropdownPanelRect.sizeDelta;
                size.y = targetHeight;
                _chapterDropdownPanelRect.sizeDelta = size;
            }
        }

        private void UpdateDropdownOptionVisual(
            DropdownItemCache item,
            bool isActive,
            bool isSelected,
            StarChapterData chapterData,
            int cleared,
            int total)
        {
            if (item.Button == null)
            {
                return;
            }

            if (item.Button.gameObject.activeSelf != isActive)
            {
                item.Button.gameObject.SetActive(isActive);
            }

            if (!isActive)
            {
                return;
            }

            if (item.Background != null)
            {
                item.Background.color = isSelected ? _dropdownItemSelectedColor : _dropdownItemNormalColor;
            }

            if (item.LabelText != null)
            {
                if (chapterData == null)
                {
                    item.LabelText.SetText("전체 챕터");
                }
                else
                {
                    _textBuilder.Clear();
                    _textBuilder.Append("Ch.");
                    if (chapterData.chapterNumber < 10)
                    {
                        _textBuilder.Append('0');
                    }
                    _textBuilder.Append(chapterData.chapterNumber);
                    _textBuilder.Append(' ');
                    _textBuilder.Append(chapterData.chapterName);
                    item.LabelText.SetText(_textBuilder);
                }
            }

            if (item.ProgressText != null)
            {
                bool isCompleted = total > 0 && cleared >= total;
                _textBuilder.Clear();
                _textBuilder.Append(cleared);
                _textBuilder.Append('/');
                _textBuilder.Append(total);
                if (chapterData != null && isCompleted)
                {
                    _textBuilder.Append(" ★");
                }
                item.ProgressText.SetText(_textBuilder);
                item.ProgressText.color = isCompleted
                    ? _dropdownProgressCompleteColor
                    : _dropdownProgressNormalColor;
            }
        }

        private static TMP_Text FindChildTextByName(Transform parent, string childName)
        {
            if (parent == null)
            {
                return null;
            }

            Transform found = parent.Find(childName);
            return found != null ? found.GetComponent<TMP_Text>() : null;
        }

        private StarChapterData GetActiveChapterFilter()
        {
            if (_stageDatabase == null || _selectedChapterFilterIndex < 0)
            {
                return null;
            }

            if (_selectedChapterFilterIndex >= _stageDatabase.TotalChapters)
            {
                _selectedChapterFilterIndex = -1;
                return null;
            }

            return _stageDatabase.GetChapter(_selectedChapterFilterIndex);
        }

        private static bool MatchesChapterFilter(StarStageData stageData, StarChapterData activeChapter)
        {
            if (activeChapter == null)
            {
                return true;
            }

            if (!string.IsNullOrEmpty(stageData.chapterId) && !string.IsNullOrEmpty(activeChapter.chapterId))
            {
                return string.Equals(stageData.chapterId, activeChapter.chapterId, StringComparison.OrdinalIgnoreCase);
            }

            return activeChapter.ContainsStageNumber(stageData.stageNumber);
        }

        private static bool MatchesCategory(StarStageData stageData, EncyclopediaCategory category)
        {
            if (category == EncyclopediaCategory.All)
            {
                return true;
            }

            if (stageData == null || stageData.archetype == null)
            {
                return false;
            }

            StarEvolutionTier tier = stageData.archetype.tier;
            switch (category)
            {
                case EncyclopediaCategory.Dwarf:
                    return tier == StarEvolutionTier.Protostar || tier == StarEvolutionTier.RedDwarf;

                case EncyclopediaCategory.MainSequence:
                    return tier == StarEvolutionTier.MainSequence;

                case EncyclopediaCategory.Giant:
                    return tier == StarEvolutionTier.Subgiant || tier == StarEvolutionTier.RedGiant;

                case EncyclopediaCategory.Supergiant:
                    return tier == StarEvolutionTier.Supergiant;

                case EncyclopediaCategory.Exotic:
                    return tier == StarEvolutionTier.WhiteDwarf || tier == StarEvolutionTier.NeutronStar;

                default:
                    return true;
            }
        }

        private void RefreshFilterVisuals()
        {
            int activeTabIndex = (int)_activeCategory;
            if (_categoryTabBackgrounds != null)
            {
                for (int i = 0; i < _categoryTabBackgrounds.Length; i++)
                {
                    if (_categoryTabBackgrounds[i] != null)
                    {
                        _categoryTabBackgrounds[i].color = i == activeTabIndex ? _tabSelectedColor : _tabUnselectedColor;
                    }
                }
            }

            if (_discoveredOnlyBackground != null)
            {
                _discoveredOnlyBackground.color = _discoveredOnly ? _filterOnColor : _filterOffColor;
            }

            if (_discoveredOnlyLabelText != null)
            {
                _discoveredOnlyLabelText.SetText(_discoveredOnly ? _discoveredOnlyOnLabel : _discoveredOnlyOffLabel);
            }

            StarChapterData activeChapter = GetActiveChapterFilter();
            if (_chapterFilterBackground != null)
            {
                if (activeChapter == null)
                {
                    _chapterFilterBackground.color = _filterOffColor;
                }
                else
                {
                    Color chColor = activeChapter.themeColor;
                    Color tinted = chColor.a > 0.01f
                        ? new Color(chColor.r * 0.58f, chColor.g * 0.58f, chColor.b * 0.58f, 1f)
                        : _chapterFilterActiveColor;
                    _chapterFilterBackground.color = tinted;
                }
            }

            if (_chapterFilterLabelText != null)
            {
                string arrow = _isChapterDropdownOpen ? " ▲" : " ▼";
                if (activeChapter == null)
                {
                    if (_isChapterDropdownOpen)
                    {
                        _chapterFilterLabelText.SetText("전체 챕터 ▲");
                    }
                    else
                    {
                        _chapterFilterLabelText.SetText(_allChaptersLabel);
                    }
                }
                else
                {
                    _textBuilder.Clear();
                    _textBuilder.Append("Ch.");
                    if (activeChapter.chapterNumber < 10)
                    {
                        _textBuilder.Append('0');
                    }
                    _textBuilder.Append(activeChapter.chapterNumber);
                    _textBuilder.Append(' ');
                    _textBuilder.Append(activeChapter.chapterName);
                    _textBuilder.Append(arrow);
                    _chapterFilterLabelText.SetText(_textBuilder);
                }
            }
        }
    }
}
