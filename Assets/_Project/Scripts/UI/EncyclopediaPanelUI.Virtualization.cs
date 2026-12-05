using System.Collections.Generic;
using StarForger.Data;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.UI
{
    public partial class EncyclopediaPanelUI
    {
        private void EnsureSlotPoolCreated()
        {
            if (_isPoolCreated)
            {
                return;
            }

            if (_slotPrefab == null || _slotContainer == null)
            {
                Debug.LogWarning($"[{nameof(EncyclopediaPanelUI)}] _slotPrefab 또는 _slotContainer가 할당되지 않았습니다.", this);
                return;
            }

            // 가상화 스크롤을 위해 기존 LayoutGroup / ContentSizeFitter가 남아 있다면 비활성화
            LayoutGroup legacyLayout = _slotContainer.GetComponent<LayoutGroup>();
            if (legacyLayout != null && legacyLayout.enabled)
            {
                legacyLayout.enabled = false;
            }

            ContentSizeFitter legacyFitter = _slotContainer.GetComponent<ContentSizeFitter>();
            if (legacyFitter != null && legacyFitter.enabled)
            {
                legacyFitter.enabled = false;
            }

            if (_contentRect != null)
            {
                _contentRect.anchorMin = new Vector2(0f, 1f);
                _contentRect.anchorMax = new Vector2(1f, 1f);
                _contentRect.pivot = new Vector2(0.5f, 1f);
            }

            int fixedPoolCount = Mathf.Max(1, _columnCount) * Mathf.Max(4, _poolRowCount);
            if (_poolSlots.Capacity < fixedPoolCount)
            {
                _poolSlots.Capacity = fixedPoolCount;
                _poolSlotRects.Capacity = fixedPoolCount;
                _poolBoundStageIndices.Capacity = fixedPoolCount;
            }

            // 이미 배치된 자식 슬롯이 있다면 우선 재사용하고 부족분만 1회 Instantiate
            for (int i = 0; i < _slotContainer.childCount && _poolSlots.Count < fixedPoolCount; i++)
            {
                Transform child = _slotContainer.GetChild(i);
                if (child.TryGetComponent(out EncyclopediaSlotUI existingSlot))
                {
                    RegisterPoolSlot(existingSlot);
                }
            }

            while (_poolSlots.Count < fixedPoolCount)
            {
                EncyclopediaSlotUI created = Instantiate(_slotPrefab, _slotContainer);
                RegisterPoolSlot(created);
            }

            _isPoolCreated = true;
        }

        private void RegisterPoolSlot(EncyclopediaSlotUI slot)
        {
            RectTransform rect = slot.GetComponent<RectTransform>();
            if (rect != null)
            {
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(_cellWidth, _cellHeight);
                rect.localScale = Vector3.one;
            }

            slot.SetSelected(false);
            slot.gameObject.SetActive(false);

            _poolSlots.Add(slot);
            _poolSlotRects.Add(rect);
            _poolBoundStageIndices.Add(-1);
        }

        private void UpdateVirtualizedContentHeight()
        {
            if (_contentRect == null)
            {
                return;
            }

            int count = _filteredStageIndices.Count;
            int cols = Mathf.Max(1, _columnCount);
            int totalRows = count > 0 ? (count + cols - 1) / cols : 0;

            float requiredHeight = totalRows > 0
                ? _paddingTop + _paddingBottom + (totalRows * _cellHeight) + (Mathf.Max(0, totalRows - 1) * _spacingY)
                : 0f;

            float minHeight = _viewportRect != null ? Mathf.Max(0f, _viewportRect.rect.height) : 0f;
            Vector2 size = _contentRect.sizeDelta;
            size.y = Mathf.Max(requiredHeight, minHeight);
            _contentRect.sizeDelta = size;
        }

        private void HandleScrollValueChanged(Vector2 _)
        {
            if (!_isOpen || !_isPoolCreated || _filteredStageIndices.Count == 0)
            {
                return;
            }

            UpdateVisiblePoolSlots(forceRebind: false);
        }

        private void UpdateVisiblePoolSlots(bool forceRebind)
        {
            if (!_isPoolCreated || _contentRect == null || _poolSlots.Count == 0)
            {
                return;
            }

            int filteredCount = _filteredStageIndices.Count;
            if (filteredCount == 0)
            {
                DeactivateAllPoolSlots();
                return;
            }

            int cols = Mathf.Max(1, _columnCount);
            float rowPitch = _cellHeight + _spacingY;
            float scrollY = Mathf.Max(0f, _contentRect.anchoredPosition.y);

            int totalRows = (filteredCount + cols - 1) / cols;
            int poolRows = Mathf.Max(1, _poolSlots.Count / cols);
            int maxStartRow = Mathf.Max(0, totalRows - poolRows);

            // 상단 1행 버퍼를 포함해 스크롤 중 빈 공간 없이 부드럽게 재사용
            int firstVisibleRow = Mathf.FloorToInt((scrollY - _paddingTop) / Mathf.Max(1f, rowPitch)) - 1;
            firstVisibleRow = Mathf.Clamp(firstVisibleRow, 0, maxStartRow);

            float containerWidth = _viewportRect != null && _viewportRect.rect.width > 1f
                ? _viewportRect.rect.width
                : _contentRect.rect.width;

            if (!forceRebind
                && firstVisibleRow == _lastFirstVisibleRow
                && Mathf.Approximately(containerWidth, _lastContainerWidth))
            {
                return;
            }

            _lastFirstVisibleRow = firstVisibleRow;
            _lastContainerWidth = containerWidth;

            float availableWidth = containerWidth - (2f * _paddingHorizontal) - (Mathf.Max(0, cols - 1) * _spacingX);
            float effectiveCellWidth = (containerWidth > 10f && availableWidth > 0f)
                ? Mathf.Min(_cellWidth, availableWidth / cols)
                : _cellWidth;
            effectiveCellWidth = Mathf.Max(80f, effectiveCellWidth);

            float totalGridWidth = (cols * effectiveCellWidth) + (Mathf.Max(0, cols - 1) * _spacingX);
            float startX = containerWidth > totalGridWidth
                ? (containerWidth - totalGridWidth) * 0.5f
                : _paddingHorizontal;
            float colPitch = effectiveCellWidth + _spacingX;

            int startDataIndex = firstVisibleRow * cols;
            int poolCount = _poolSlots.Count;

            for (int p = 0; p < poolCount; p++)
            {
                EncyclopediaSlotUI slot = _poolSlots[p];
                if (slot == null)
                {
                    continue;
                }

                int dataIndex = startDataIndex + p;
                if (dataIndex >= filteredCount)
                {
                    if (slot.gameObject.activeSelf)
                    {
                        slot.gameObject.SetActive(false);
                    }

                    _poolBoundStageIndices[p] = -1;
                    continue;
                }

                int stageIndex = _filteredStageIndices[dataIndex];
                StarStageData stageData = _stageDatabase.GetStage(stageIndex);
                if (stageData == null)
                {
                    if (slot.gameObject.activeSelf)
                    {
                        slot.gameObject.SetActive(false);
                    }

                    _poolBoundStageIndices[p] = -1;
                    continue;
                }

                int row = dataIndex / cols;
                int col = dataIndex % cols;

                RectTransform slotRect = _poolSlotRects[p];
                if (slotRect != null)
                {
                    slotRect.sizeDelta = new Vector2(effectiveCellWidth, _cellHeight);
                    slotRect.anchoredPosition = new Vector2(
                        startX + (col * colPitch),
                        -(_paddingTop + (row * rowPitch)));
                }

                if (!slot.gameObject.activeSelf)
                {
                    slot.gameObject.SetActive(true);
                }

                StageProgressRecord record = GetRecordForStage(stageData.stageNumber);
                slot.Setup(stageData, record, _slotClickCallback);
                slot.SetSelected(stageIndex == _selectedStageIndex);
                _poolBoundStageIndices[p] = stageIndex;
            }
        }

        private void DeactivateAllPoolSlots()
        {
            for (int i = 0; i < _poolSlots.Count; i++)
            {
                if (_poolSlots[i] != null && _poolSlots[i].gameObject.activeSelf)
                {
                    _poolSlots[i].gameObject.SetActive(false);
                }

                if (i < _poolBoundStageIndices.Count)
                {
                    _poolBoundStageIndices[i] = -1;
                }
            }

            _lastFirstVisibleRow = int.MinValue;
        }

        private void SetEmptyStateVisible(bool isVisible)
        {
            if (_emptyStateText == null)
            {
                return;
            }

            if (isVisible)
            {
                _emptyStateText.SetText(_emptyStateMessage);
            }

            if (_emptyStateText.gameObject.activeSelf != isVisible)
            {
                _emptyStateText.gameObject.SetActive(isVisible);
            }
        }

        private void RefreshVisibleSlotSelectionHighlights()
        {
            for (int i = 0; i < _poolSlots.Count; i++)
            {
                EncyclopediaSlotUI slot = _poolSlots[i];
                if (slot != null && slot.gameObject.activeSelf)
                {
                    slot.SetSelected(_poolBoundStageIndices[i] == _selectedStageIndex);
                }
            }
        }

        private static bool ContainsStageIndex(List<int> list, int targetIndex)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == targetIndex)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
