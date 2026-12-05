using UnityEngine;

namespace StarForger.UI
{
    /// <summary>
    /// 모바일 기기의 Screen.safeArea(상단 상태 표시줄·노치·펀치홀, 하단 내비게이션 바·제스처 영역)에 맞춰
    /// 대상 RectTransform의 앵커를 자동 보정하는 Zero-GC 컴포넌트입니다.
    /// 해상도, 안전 영역, 화면 방향이 실제로 변경된 프레임에만 갱신을 수행합니다.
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

        private RectTransform _rectTransform;
        private Rect _lastSafeArea;
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private ScreenOrientation _lastOrientation = ScreenOrientation.AutoRotation;
        private bool _hasAppliedOnce;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            ApplySafeArea(force: true);
        }

        private void OnEnable()
        {
            if (_rectTransform == null)
            {
                _rectTransform = GetComponent<RectTransform>();
            }

            ApplySafeArea(force: true);
        }

        private void Update()
        {
            int screenWidth = Screen.width;
            int screenHeight = Screen.height;
            Rect safeArea = Screen.safeArea;
            ScreenOrientation orientation = Screen.orientation;

            if (!_hasAppliedOnce
                || screenWidth != _lastScreenWidth
                || screenHeight != _lastScreenHeight
                || orientation != _lastOrientation
                || safeArea != _lastSafeArea)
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

        private void ApplySafeArea(bool force)
        {
            if (_rectTransform == null)
            {
                _rectTransform = GetComponent<RectTransform>();
                if (_rectTransform == null)
                {
                    return;
                }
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
            if (!force
                && _hasAppliedOnce
                && screenWidth == _lastScreenWidth
                && screenHeight == _lastScreenHeight
                && orientation == _lastOrientation
                && safeArea == _lastSafeArea)
            {
                return;
            }

            _lastScreenWidth = screenWidth;
            _lastScreenHeight = screenHeight;
            _lastOrientation = orientation;
            _lastSafeArea = safeArea;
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

            _rectTransform.anchorMin = new Vector2(minX, minY);
            _rectTransform.anchorMax = new Vector2(maxX, maxY);
            _rectTransform.offsetMin = new Vector2(0f, _extraBottomPadding);
            _rectTransform.offsetMax = new Vector2(0f, -_extraTopPadding);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _extraTopPadding = Mathf.Max(0f, _extraTopPadding);
            _extraBottomPadding = Mathf.Max(0f, _extraBottomPadding);

            if (Application.isPlaying && _rectTransform != null)
            {
                ApplySafeArea(force: true);
            }
        }
#endif
    }
}
