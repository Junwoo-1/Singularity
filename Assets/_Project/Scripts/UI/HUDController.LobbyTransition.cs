using StarForger.Core;
using UnityEngine;

namespace StarForger.UI
{
    public partial class HUDController
    {
        private void UpdateLobbyAndHudTransitions()
        {
            if (_isLobbyTransitioning && _lobbyOverlayGroup != null)
            {
                _lobbyTransitionElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(_lobbyTransitionElapsed / _lobbyFadeDuration);
                float inv = 1f - t;
                float easeOut = 1f - (inv * inv);

                float alpha = Mathf.Lerp(_lobbyStartAlpha, _lobbyTargetAlpha, easeOut);
                _lobbyOverlayGroup.alpha = alpha;

                if (_lobbySlideTarget != null)
                {
                    float slideOffset = _lobbyTargetAlpha <= 0f
                        ? Mathf.Lerp(0f, _lobbySlideOffsetY, easeOut)
                        : Mathf.Lerp(_lobbySlideOffsetY, 0f, easeOut);
                    _lobbySlideTarget.anchoredPosition = new Vector2(
                        _lobbySlideBasePosition.x,
                        _lobbySlideBasePosition.y + slideOffset);
                }

                if (t >= 1f)
                {
                    _isLobbyTransitioning = false;
                    _lobbyOverlayGroup.alpha = _lobbyTargetAlpha;

                    if (_lobbyTargetAlpha <= 0f)
                    {
                        _lobbyOverlayGroup.interactable = false;
                        _lobbyOverlayGroup.blocksRaycasts = false;
                        if (_lobbyOverlayGroup.gameObject.activeSelf)
                        {
                            _lobbyOverlayGroup.gameObject.SetActive(false);
                        }
                    }
                    else
                    {
                        _lobbyOverlayGroup.interactable = true;
                        _lobbyOverlayGroup.blocksRaycasts = true;
                        if (_lobbySlideTarget != null)
                        {
                            _lobbySlideTarget.anchoredPosition = _lobbySlideBasePosition;
                        }
                    }
                }
            }

            UpdateCanvasGroupFade(
                _stageInfoGroup,
                ref _isStageInfoFading,
                ref _stageInfoFadeElapsed,
                _stageInfoStartAlpha,
                _stageInfoTargetAlpha);

            UpdateCanvasGroupFade(
                _ammoBarCanvasGroup,
                ref _isAmmoBarFading,
                ref _ammoBarFadeElapsed,
                _ammoBarStartAlpha,
                _ammoBarTargetAlpha);

            if (_lastVisualState == GameState.Lobby
                && _dragGuideTransform != null
                && _dragGuideTransform.gameObject.activeInHierarchy)
            {
                if (!_isLobbyTransitioning && NeedsDragGuideReposition())
                {
                    RepositionDragGuideAboveLaunchOrigin(force: false);
                }

                float bobOffset = Mathf.Sin(Time.unscaledTime * _dragGuideBobSpeed) * _dragGuideBobAmplitude;
                _dragGuideTransform.anchoredPosition = new Vector2(
                    _dragGuideBasePosition.x,
                    _dragGuideBasePosition.y + bobOffset);
            }
        }

        private void UpdateCanvasGroupFade(
            CanvasGroup group,
            ref bool isFading,
            ref float elapsed,
            float startAlpha,
            float targetAlpha)
        {
            if (!isFading || group == null)
            {
                return;
            }

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / _lobbyFadeDuration);
            float inv = 1f - t;
            float easeOut = 1f - (inv * inv);

            group.alpha = Mathf.Lerp(startAlpha, targetAlpha, easeOut);
            if (t >= 1f)
            {
                isFading = false;
                group.alpha = targetAlpha;
            }
        }

        private void HandleSafeAreaApplied()
        {
            if (_lastVisualState == GameState.Lobby && !_isLobbyTransitioning)
            {
                RepositionDragGuideAboveLaunchOrigin(force: true);
            }
        }

        private bool NeedsDragGuideReposition()
        {
            if (!_hasPositionedDragGuide)
            {
                return true;
            }

            if (Screen.width != _lastDragGuideScreenWidth
                || Screen.height != _lastDragGuideScreenHeight
                || Screen.safeArea != _lastDragGuideSafeArea)
            {
                return true;
            }

            if (_mainCamera != null && !Mathf.Approximately(_mainCamera.orthographicSize, _lastDragGuideOrthoSize))
            {
                return true;
            }

            if (_dragGuideParentRect != null && !Mathf.Approximately(_dragGuideParentRect.rect.height, _lastDragGuideParentHeight))
            {
                return true;
            }

            if (_launchOriginTransform != null)
            {
                Vector3 currentPos = _launchOriginTransform.position;
                if ((currentPos - _lastDragGuideOriginWorldPos).sqrMagnitude > 0.0001f)
                {
                    return true;
                }
            }

            return false;
        }

        private void RepositionDragGuideAboveLaunchOrigin(bool force)
        {
            if (_dragGuideTransform == null || _launchOriginTransform == null)
            {
                return;
            }

            if (!force && !NeedsDragGuideReposition())
            {
                return;
            }

            if (_dragGuideParentRect == null)
            {
                _dragGuideParentRect = _dragGuideTransform.parent as RectTransform;
                if (_dragGuideParentRect == null)
                {
                    return;
                }
            }

            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
                if (_mainCamera == null)
                {
                    return;
                }
            }

            Rect parentRect = _dragGuideParentRect.rect;
            if (parentRect.height <= 1f)
            {
                return;
            }

            Vector3 originWorldPos = _launchOriginTransform.position;
            Vector3 screenPos = _mainCamera.WorldToScreenPoint(originWorldPos);
            if (screenPos.z < 0f)
            {
                return;
            }

            Camera uiCamera = (_rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? _rootCanvas.worldCamera
                : null;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _dragGuideParentRect,
                    new Vector2(screenPos.x, screenPos.y),
                    uiCamera,
                    out Vector2 originLocalPoint))
            {
                return;
            }

            float dragHeight = _dragGuideTransform.rect.height > 1f
                ? _dragGuideTransform.rect.height
                : _dragGuideTransform.sizeDelta.y;
            float dragHalfHeight = dragHeight * 0.5f;

            // LaunchOrigin 흰 점 중심 기준 위쪽(+70~+90px) 여유 공간에 가이드 중심을 배치
            float targetCenterLocalY = originLocalPoint.y + _dragGuideOffsetAboveLaunchOrigin;

            // 하단 천체 도감 버튼(LobbyEncyclopediaButton) 상단과 최소 36px 이상 간격 보장
            if (_lobbyEncyclopediaRect != null && _lobbyEncyclopediaRect.gameObject.activeInHierarchy)
            {
                float encTopLocalY;
                if (_lobbyEncyclopediaRect.parent == _dragGuideParentRect)
                {
                    float encHeight = _lobbyEncyclopediaRect.rect.height > 1f
                        ? _lobbyEncyclopediaRect.rect.height
                        : _lobbyEncyclopediaRect.sizeDelta.y;
                    float encAnchorLocalY = parentRect.yMin + (_lobbyEncyclopediaRect.anchorMin.y * parentRect.height);
                    encTopLocalY = encAnchorLocalY
                        + _lobbyEncyclopediaRect.anchoredPosition.y
                        + ((1f - _lobbyEncyclopediaRect.pivot.y) * encHeight);
                }
                else
                {
                    Vector3 encWorldTop = _lobbyEncyclopediaRect.TransformPoint(new Vector3(0f, _lobbyEncyclopediaRect.rect.yMax, 0f));
                    encTopLocalY = _dragGuideParentRect.InverseTransformPoint(encWorldTop).y;
                }

                float minCenterLocalY = encTopLocalY + _dragGuideMinGapAboveEncyclopedia + dragHalfHeight + _dragGuideBobAmplitude;
                if (targetCenterLocalY < minCenterLocalY)
                {
                    targetCenterLocalY = minCenterLocalY;
                }
            }

            float maxCenterLocalY = parentRect.yMax - 360f;
            if (targetCenterLocalY > maxCenterLocalY && maxCenterLocalY > parentRect.yMin + dragHalfHeight)
            {
                targetCenterLocalY = maxCenterLocalY;
            }

            float anchorLocalY = parentRect.yMin + (_dragGuideTransform.anchorMin.y * parentRect.height);
            float pivotOffsetFromCenter = (_dragGuideTransform.pivot.y - 0.5f) * dragHeight;
            float anchoredY = (targetCenterLocalY + pivotOffsetFromCenter) - anchorLocalY;

            _dragGuideBasePosition = new Vector2(0f, anchoredY);
            _dragGuideTransform.anchoredPosition = _dragGuideBasePosition;

            _lastDragGuideScreenWidth = Screen.width;
            _lastDragGuideScreenHeight = Screen.height;
            _lastDragGuideSafeArea = Screen.safeArea;
            _lastDragGuideOrthoSize = _mainCamera.orthographicSize;
            _lastDragGuideParentHeight = parentRect.height;
            _lastDragGuideOriginWorldPos = originWorldPos;
            _hasPositionedDragGuide = true;
        }

        private void CacheLobbyPositions()
        {
            if (_hasCachedLobbyPositions)
            {
                return;
            }

            if (_lobbySlideTarget != null)
            {
                _lobbySlideBasePosition = _lobbySlideTarget.anchoredPosition;
            }

            if (_dragGuideTransform != null)
            {
                _dragGuideBasePosition = _dragGuideTransform.anchoredPosition;
            }

            _hasCachedLobbyPositions = true;
        }

        private void UpdateLobbyOverlayForState(GameState state)
        {
            UpdateInGameHudGroupsForState(state);

            if (_lobbyOverlayGroup == null)
            {
                return;
            }

            CacheLobbyPositions();

            if (state == GameState.Lobby)
            {
                bool lobbyUpgradeWasActive = _lobbyUpgradePanel != null && _lobbyUpgradePanel.isActiveAndEnabled;

                if (!_lobbyOverlayGroup.gameObject.activeSelf)
                {
                    _lobbyOverlayGroup.gameObject.SetActive(true);
                }

                _isLobbyTransitioning = false;
                _lobbyOverlayGroup.alpha = 1f;
                _lobbyOverlayGroup.interactable = true;
                _lobbyOverlayGroup.blocksRaycasts = true;

                if (_lobbySlideTarget != null)
                {
                    _lobbySlideTarget.anchoredPosition = _lobbySlideBasePosition;
                }

                if (_dragGuideTransform != null)
                {
                    _dragGuideTransform.anchoredPosition = _dragGuideBasePosition;
                    RepositionDragGuideAboveLaunchOrigin(force: true);
                }

                if (lobbyUpgradeWasActive && _lobbyUpgradePanel != null)
                {
                    _lobbyUpgradePanel.RefreshUI();
                }
            }
            else if (state == GameState.Playing)
            {
                // 드래그 시작 즉시 레이캐스트를 차단하고 0.2초 동안 부드럽게 페이드/슬라이드 아웃
                _lobbyOverlayGroup.interactable = false;
                _lobbyOverlayGroup.blocksRaycasts = false;

                if (_lobbyOverlayGroup.gameObject.activeSelf && _lobbyOverlayGroup.alpha > 0.01f)
                {
                    _lobbyStartAlpha = _lobbyOverlayGroup.alpha;
                    _lobbyTargetAlpha = 0f;
                    _lobbyTransitionElapsed = 0f;
                    _isLobbyTransitioning = true;
                }
                else
                {
                    _isLobbyTransitioning = false;
                    _lobbyOverlayGroup.alpha = 0f;
                    if (_lobbyOverlayGroup.gameObject.activeSelf)
                    {
                        _lobbyOverlayGroup.gameObject.SetActive(false);
                    }
                }
            }
            else
            {
                _isLobbyTransitioning = false;
                _lobbyOverlayGroup.alpha = 0f;
                _lobbyOverlayGroup.interactable = false;
                _lobbyOverlayGroup.blocksRaycasts = false;
                if (_lobbyOverlayGroup.gameObject.activeSelf)
                {
                    _lobbyOverlayGroup.gameObject.SetActive(false);
                }
            }
        }

        private void UpdateInGameHudGroupsForState(GameState state)
        {
            if (state == GameState.Lobby)
            {
                // 로비에서는 상단 스테이지 진행 바/별 이름 및 하단 운석 바를 숨겨 타이틀·업그레이드 패널과 완전 분리
                SetCanvasGroupImmediate(_stageInfoGroup, 0f, ref _isStageInfoFading);
                SetCanvasGroupImmediate(_ammoBarCanvasGroup, 0f, ref _isAmmoBarFading);
            }
            else if (state == GameState.Playing)
            {
                // 인게임 전환 시 상단 스테이지 진행 바와 하단 운석 바를 부드럽게 페이드 인
                BeginCanvasGroupFade(_stageInfoGroup, 1f, ref _isStageInfoFading, ref _stageInfoFadeElapsed, ref _stageInfoStartAlpha, ref _stageInfoTargetAlpha);
                BeginCanvasGroupFade(_ammoBarCanvasGroup, 1f, ref _isAmmoBarFading, ref _ammoBarFadeElapsed, ref _ammoBarStartAlpha, ref _ammoBarTargetAlpha);
            }
            else
            {
                SetCanvasGroupImmediate(_stageInfoGroup, 1f, ref _isStageInfoFading);
                SetCanvasGroupImmediate(_ammoBarCanvasGroup, 0f, ref _isAmmoBarFading);
            }
        }

        private static void SetCanvasGroupImmediate(CanvasGroup group, float alpha, ref bool isFading)
        {
            isFading = false;
            if (group == null)
            {
                return;
            }

            group.alpha = alpha;
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        private static void BeginCanvasGroupFade(
            CanvasGroup group,
            float targetAlpha,
            ref bool isFading,
            ref float elapsed,
            ref float startAlpha,
            ref float cachedTargetAlpha)
        {
            if (group == null)
            {
                isFading = false;
                return;
            }

            group.interactable = false;
            group.blocksRaycasts = false;

            if (Mathf.Approximately(group.alpha, targetAlpha))
            {
                isFading = false;
                group.alpha = targetAlpha;
                return;
            }

            startAlpha = group.alpha;
            cachedTargetAlpha = targetAlpha;
            elapsed = 0f;
            isFading = true;
        }
    }
}
