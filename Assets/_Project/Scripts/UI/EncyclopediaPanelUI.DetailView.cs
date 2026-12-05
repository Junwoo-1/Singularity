using System;
using System.Text;
using StarForger.Data;
using TMPro;
using UnityEngine;

namespace StarForger.UI
{
    public partial class EncyclopediaPanelUI
    {
        private void SelectStageByIndex(int stageIndex, bool updatePoolHighlights = true)
        {
            if (_stageDatabase == null || stageIndex < 0 || stageIndex >= _stageDatabase.TotalStages)
            {
                HideDetailView();
                return;
            }

            StarStageData stageData = _stageDatabase.GetStage(stageIndex);
            if (stageData == null)
            {
                HideDetailView();
                return;
            }

            StageProgressRecord record = GetRecordForStage(stageData.stageNumber);
            _selectedStageIndex = stageIndex;
            _selectedStageData = stageData;
            _selectedStageRecord = record;

            if (updatePoolHighlights)
            {
                RefreshVisibleSlotSelectionHighlights();
            }

            UpdateDetailView(stageData, record);
        }

        private void HandleSlotClicked(StarStageData stageData, StageProgressRecord record)
        {
            if (stageData == null)
            {
                return;
            }

            _selectedStageIndex = FindStageIndex(stageData);
            _selectedStageData = stageData;
            _selectedStageRecord = _selectedStageIndex >= 0
                ? GetRecordForStage(stageData.stageNumber)
                : record;

            RefreshVisibleSlotSelectionHighlights();
            UpdateDetailView(_selectedStageData, _selectedStageRecord);
        }

        private void UpdateDetailView(StarStageData stageData, StageProgressRecord record)
        {
            if (_detailRoot != null && !_detailRoot.activeSelf)
            {
                _detailRoot.SetActive(true);
            }

            if (_detailStarImage != null)
            {
                Sprite targetSprite = stageData.archetype != null && stageData.archetype.starSprite != null
                    ? stageData.archetype.starSprite
                    : _defaultDetailSprite;
                _detailStarImage.sprite = targetSprite;

                if (record.isCleared)
                {
                    Color unlockedColor = stageData.archetype != null && stageData.archetype.starTintColor.a > 0f
                        ? stageData.archetype.starTintColor
                        : Color.white;
                    _detailStarImage.color = unlockedColor;
                }
                else
                {
                    _detailStarImage.color = _lockedSilhouetteColor;
                }
            }

            if (record.isCleared)
            {
                ShowUnlockedDetail(stageData);
            }
            else
            {
                ShowLockedDetail(stageData);
            }
        }

        private void ShowUnlockedDetail(StarStageData stageData)
        {
            if (_detailStarNameText != null)
            {
                if (stageData.isBossStage && _detailBossBadge == null)
                {
                    _textBuilder.Clear();
                    _textBuilder.Append("[BOSS] ");
                    _textBuilder.Append(string.IsNullOrEmpty(stageData.starName) ? _lockedMetadataText : stageData.starName);
                    _detailStarNameText.SetText(_textBuilder);
                }
                else
                {
                    _detailStarNameText.SetText(string.IsNullOrEmpty(stageData.starName) ? _lockedMetadataText : stageData.starName);
                }
            }

            UpdateDetailBossAndRegion(stageData);

            SetPrefixedText(
                _detailCatalogIdText,
                _catalogIdPrefix,
                string.IsNullOrEmpty(stageData.catalogId) ? _lockedMetadataText : stageData.catalogId);

            SetPrefixedText(
                _detailSpectralTypeText,
                _spectralTypePrefix,
                string.IsNullOrEmpty(stageData.spectralType) ? _lockedMetadataText : stageData.spectralType);

            if (_detailDistanceText != null)
            {
                _textBuilder.Clear();
                _textBuilder.Append(_distancePrefix);
                AppendDistanceKorean(_textBuilder, stageData.distanceLightYears);
                _textBuilder.Append(_distanceSuffix);
                _detailDistanceText.SetText(_textBuilder);
            }

            string tierName = stageData.archetype != null && !string.IsNullOrEmpty(stageData.archetype.tierDisplayName)
                ? stageData.archetype.tierDisplayName
                : _lockedMetadataText;

            if (_detailChapterRegionText == null && (!string.IsNullOrEmpty(stageData.regionName) || !string.IsNullOrEmpty(stageData.constellationName)))
            {
                _textBuilder.Clear();
                _textBuilder.Append(_tierPrefix);
                _textBuilder.Append(tierName);
                _textBuilder.Append(" · ");
                AppendRegionAndConstellation(_textBuilder, stageData);
                if (_detailTierText != null)
                {
                    _detailTierText.SetText(_textBuilder);
                }
            }
            else
            {
                SetPrefixedText(_detailTierText, _tierPrefix, tierName);
            }

            // 목록 카드에 이미 별점·최소 발사 수가 표시되므로 상세 패널에서는 중복 줄을 숨겨 여백을 확장
            if (_detailBestRecordText != null && _detailBestRecordText.gameObject.activeSelf)
            {
                _detailBestRecordText.gameObject.SetActive(false);
            }

            if (_detailDescriptionText != null)
            {
                _detailDescriptionText.SetText(string.IsNullOrEmpty(stageData.encyclopediaDescription)
                    ? _lockedMetadataText
                    : stageData.encyclopediaDescription);
            }

            SetChallengeButtonVisible(true);
        }

        private void ShowLockedDetail(StarStageData stageData)
        {
            if (_detailStarNameText != null)
            {
                if (stageData != null && stageData.isBossStage && _detailBossBadge == null)
                {
                    _textBuilder.Clear();
                    _textBuilder.Append("[BOSS] ");
                    _textBuilder.Append(_lockedStarName);
                    _detailStarNameText.SetText(_textBuilder);
                }
                else
                {
                    _detailStarNameText.SetText(_lockedStarName);
                }
            }

            UpdateDetailBossAndRegion(stageData);

            SetPrefixedText(_detailCatalogIdText, _catalogIdPrefix, _lockedMetadataText);
            SetPrefixedText(_detailSpectralTypeText, _spectralTypePrefix, _lockedMetadataText);
            SetPrefixedText(_detailDistanceText, _distancePrefix, _lockedMetadataText);
            SetPrefixedText(_detailTierText, _tierPrefix, _lockedMetadataText);
            if (_detailBestRecordText != null && _detailBestRecordText.gameObject.activeSelf)
            {
                _detailBestRecordText.gameObject.SetActive(false);
            }

            if (_detailDescriptionText != null)
            {
                _detailDescriptionText.SetText(_lockedDescriptionMessage);
            }

            SetChallengeButtonVisible(false);
        }

        private void UpdateDetailBossAndRegion(StarStageData stageData)
        {
            bool isBoss = stageData != null && stageData.isBossStage;
            if (_detailBossBadge != null && _detailBossBadge.activeSelf != isBoss)
            {
                _detailBossBadge.SetActive(isBoss);
            }

            if (_detailChapterRegionText != null)
            {
                _textBuilder.Clear();
                if (stageData != null)
                {
                    AppendRegionAndConstellation(_textBuilder, stageData);
                }

                if (_textBuilder.Length == 0)
                {
                    _textBuilder.Append(_lockedMetadataText);
                }

                _detailChapterRegionText.SetText(_textBuilder);
            }
        }

        private void AppendRegionAndConstellation(StringBuilder builder, StarStageData stageData)
        {
            string region = stageData.regionName;
            string constellation = stageData.constellationName;

            if (string.IsNullOrEmpty(region) && _stageDatabase != null)
            {
                StarChapterData chapter = _stageDatabase.GetChapterForStage(stageData.stageNumber);
                if (chapter != null)
                {
                    region = chapter.regionName;
                    if (string.IsNullOrEmpty(constellation))
                    {
                        constellation = chapter.chapterName;
                    }
                }
            }

            if (!string.IsNullOrEmpty(region))
            {
                builder.Append(region);
                if (!string.IsNullOrEmpty(constellation))
                {
                    builder.Append(" · ");
                    builder.Append(constellation);
                }
            }
            else if (!string.IsNullOrEmpty(constellation))
            {
                builder.Append(constellation);
            }
        }

        private static void AppendDistanceKorean(StringBuilder builder, float lightYears)
        {
            if (lightYears >= 100000000f)
            {
                AppendFloatMaxTwoDecimals(builder, lightYears / 100000000f);
                builder.Append('억');
            }
            else if (lightYears >= 10000f)
            {
                AppendFloatMaxTwoDecimals(builder, lightYears / 10000f);
                builder.Append('만');
            }
            else
            {
                AppendFloatMaxTwoDecimals(builder, lightYears);
            }
        }

        private void HideDetailView()
        {
            _selectedStageIndex = -1;
            _selectedStageData = null;
            _selectedStageRecord = default;
            RefreshVisibleSlotSelectionHighlights();

            if (_detailRoot != null && _detailRoot.activeSelf)
            {
                _detailRoot.SetActive(false);
            }

            SetChallengeButtonVisible(false);
        }

        private static void AppendFloatMaxTwoDecimals(StringBuilder builder, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                builder.Append('0');
                return;
            }

            if (value < 0f)
            {
                builder.Append('-');
                value = -value;
            }

            long scaled = (long)Math.Round(value * 100.0, MidpointRounding.AwayFromZero);
            long wholePart = scaled / 100;
            int fractionalPart = (int)(scaled % 100);

            builder.Append(wholePart);
            if (fractionalPart > 0)
            {
                builder.Append('.');
                if (fractionalPart % 10 == 0)
                {
                    builder.Append(fractionalPart / 10);
                }
                else
                {
                    if (fractionalPart < 10)
                    {
                        builder.Append('0');
                    }

                    builder.Append(fractionalPart);
                }
            }
        }

        private void SetPrefixedText(TMP_Text targetText, string prefix, string value)
        {
            if (targetText == null)
            {
                return;
            }

            _textBuilder.Clear();
            if (!string.IsNullOrEmpty(prefix))
            {
                _textBuilder.Append(prefix);
            }

            _textBuilder.Append(value);
            targetText.SetText(_textBuilder);
        }

        private void SetChallengeButtonVisible(bool isVisible)
        {
            if (_challengeButton == null)
            {
                return;
            }

            _challengeButton.interactable = isVisible;
            if (_challengeButton.gameObject.activeSelf != isVisible)
            {
                _challengeButton.gameObject.SetActive(isVisible);
            }
        }
    }
}
