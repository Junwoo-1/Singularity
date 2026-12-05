using System;
using UnityEngine;

namespace StarForger.UI
{
    /// <summary>
    /// 모바일 기기의 Screen.safeArea(상단 상태 표시줄·노치·펀치홀, 하단 내비게이션 바·제스처 영역)에 맞춰
    /// 대상 RectTransform의 앵커를 자동 보정하는 Zero-GC 컴포넌트입니다.
    /// 반투명 안드로이드 시스템 바로 인해 safeArea.yMin이 0으로 보고되는 기기에서도 최소 하단 안전 패딩을 보장합니다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        [Header("Safe Area 적용 방향")]
        [Tooltip("상단 상태 표시줄 및 노치/펀치홀 안전 영역을 반영할지 여부")]
        [SerializeField] private bool _conformTop = true;

        [Tooltip("하단 내비게이션 바 및 홈 인디케이터 안전 영역을 반영할지 여부")]
        [SerializeField] private bool _conformBottom = true;

        [Tooltip("좌측 엣지/컷아웃 안전 영역을 반영할지 여부")]
        [SerializeField] private bool _conformLeft = true;

        [Tooltip("우측 엣지/컷아웃 안전 영역을 반영할지 여부")]
        [SerializeField] private bool _conformRight = true;

        [Header("추가 여유 패딩 (Canvas 기준 픽셀)")]
        [Tooltip("Safe Area 상단 경계 안쪽으로 추가 확보할 여백 (Canvas 기준 픽셀)")]
        [SerializeField, Min(0f)] private float _extraTopPadding = 0f;

        [Tooltip("Safe Area 하단 경계 안쪽으로 추가 확보할 여백 (Canvas 기준 픽셀)")]
        [SerializeField, Min(0f)] private float _extraBottomPadding = 0f;

        [Tooltip("일부 안드로이드 기기(3버튼 내비게이션 바 반투명 겹침 등)에서 Screen.safeArea.yMin이 0 또는 과소 보고될 때 보장할 최소 하단 안전 패딩 (Canvas 기준 픽셀)")]
        [SerializeField, Min(0f)] private float _minBottomPaddingPx = 48f;

        private RectTransform _rectTransform;
        private Canvas _rootCanvas;
        private Rect _lastSafeArea;
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private float _lastCanvasScaleFactor = -1f;
        private ScreenOrientation _lastOrientation = ScreenOrientation.AutoRotation;
        private bool _hasAppliedOnce;

        /// <summary>SafeArea 보정이 실제로 갱신되었을 때 발행됩니다.</summary>
        public event Action OnSafeAreaApplied;

        private void Awake()
        {
            CacheComponents();
            ApplySafeArea(force: true);
        }

        private void OnEnable()
        {
            CacheComponents();
            ApplySafeArea(force: true);
        }

        private void Update()
        {
            int screenWidth = Screen.width;
            int screenHeight = Screen.height;
            Rect safeArea = Screen.safeArea;
            ScreenOrientation orientation = Screen.orientation;
            float scaleFactor = GetCanvasScaleFactor();

            if (!_hasAppliedOnce
                || screenWidth != _lastScreenWidth
                || screenHeight != _lastScreenHeight
                || orientation != _lastOrientation
                || safeArea != _lastSafeArea
                || !Mathf.Approximately(scaleFactor, _lastCanvasScaleFactor))
            {
                ApplySafeArea(force: false);
            }
        }

        /// <summary>
        /// 현재 기기의 Screen.safeArea를 즉시 다시 계산해 RectTransform 앵커에 반영합니다.
        /// </summary>
        public void RefreshSafeArea()
        {
            ApplySafeArea(force: true);
        }

        private void CacheComponents()
        {
            if (_rectTransform == null)
            {
                _rectTransform = GetComponent<RectTransform>();
            }

            if (_rootCanvas == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>();
                _rootCanvas = canvas != null ? canvas.rootCanvas : null;
            }
        }

        private float GetCanvasScaleFactor()
        {
            if (_rootCanvas != null && _rootCanvas.scaleFactor > 0.01f)
            {
                return _rootCanvas.scaleFactor;
            }

            return 1f;
        }

        private void ApplySafeArea(bool force)
        {
            CacheComponents();
            if (_rectTransform == null)
            {
                return;
            }

            int screenWidth = Screen.width;
            int screenHeight = Screen.height;
            if (screenWidth <= 0 || screenHeight <= 0)
            {
                return;
            }

            Rect safeArea = Screen.safeArea;
            if (safeArea.width <= 0f || safeArea.height <= 0f)
            {
                safeArea = new Rect(0f, 0f, screenWidth, screenHeight);
            }

            ScreenOrientation orientation = Screen.orientation;
            float scaleFactor = GetCanvasScaleFactor();

            if (!force
                && _hasAppliedOnce
                && screenWidth == _lastScreenWidth
                && screenHeight == _lastScreenHeight
                && orientation == _lastOrientation
                && safeArea == _lastSafeArea
                && Mathf.Approximately(scaleFactor, _lastCanvasScaleFactor))
            {
                return;
            }

            _lastScreenWidth = screenWidth;
            _lastScreenHeight = screenHeight;
            _lastOrientation = orientation;
            _lastSafeArea = safeArea;
            _lastCanvasScaleFactor = scaleFactor;
            _hasAppliedOnce = true;

            float invWidth = 1f / screenWidth;
            float invHeight = 1f / screenHeight;

            float minX = _conformLeft ? Mathf.Clamp01(safeArea.xMin * invWidth) : 0f;
            float minY = _conformBottom ? Mathf.Clamp01(safeArea.yMin * invHeight) : 0f;
            float maxX = _conformRight ? Mathf.Clamp01(safeArea.xMax * invWidth) : 1f;
            float maxY = _conformTop ? Mathf.Clamp01(safeArea.yMax * invHeight) : 1f;

            // 비정상 기기 리포트 방어 (min >= max 역전 방지)
            if (maxX <= minX)
            {
                minX = 0f;
                maxX = 1f;
            }

            if (maxY <= minY)
            {
                minY = 0f;
                maxY = 1f;
            }

            // 반투명 안드로이드 3버튼 내비게이션 바 등으로 safeArea.yMin이 0 또는 최소 기준 미만인 경우 보정
            float fallbackBottomPadding = 0f;
            if (_conformBottom && _minBottomPaddingPx > 0f)
            {
                float reportedBottomCanvasPx = safeArea.yMin / scaleFactor;
                if (reportedBottomCanvasPx < _minBottomPaddingPx)
                {
                    fallbackBottomPadding = _minBottomPaddingPx - reportedBottomCanvasPx;
                }
            }

            _rectTransform.anchorMin = new Vector2(minX, minY);
            _rectTransform.anchorMax = new Vector2(maxX, maxY);
            _rectTransform.offsetMin = new Vector2(0f, _extraBottomPadding + fallbackBottomPadding);
            _rectTransform.offsetMax = new Vector2(0f, -_extraTopPadding);

            OnSafeAreaApplied?.Invoke();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _extraTopPadding = Mathf.Max(0f, _extraTopPadding);
            _extraBottomPadding = Mathf.Max(0f, _extraBottomPadding);
            _minBottomPaddingPx = Mathf.Max(0f, _minBottomPaddingPx);

            if (Application.isPlaying && _rectTransform != null)
            {
                ApplySafeArea(force: true);
            }
        }
#endif
    }
}
