using UnityEngine;

namespace StarForger.Celestial
{
    /// <summary>
    /// TargetStar의 자식 오브젝트에 부착되어 별 진화 진행률(0~100%)을 별 주위 원형 에너지 링으로 표시하고,
    /// 85% 이상 도달 시 은은한 맥동(Pulse)으로 클리어 직전의 긴장감을 연출하는 컴포넌트입니다.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class StarProgressRing : MonoBehaviour
    {
        private const int RingSegments = 64;
        private const float ProgressSnapEpsilon = 0.0005f;

        [Header("시스템 참조 (비워 두면 부모에서 자동 탐색)")]
        [Tooltip("진화 진행률 이벤트(OnMassChanged)를 구독할 부모 TargetStar")]
        [SerializeField] private TargetStar _targetStar = null;

        [Header("링 게이지 형태 및 채움 설정")]
        [Tooltip("중심 별 로컬 좌표 기준 에너지 링 반지름 (별 스프라이트 반지름 0.5보다 약간 크게 권장)")]
        [SerializeField, Min(0.2f)] private float _ringLocalRadius = 0.65f;

        [Tooltip("에너지 링의 기본 선 두께 (월드 단위)")]
        [SerializeField, Min(0.01f)] private float _baseLineWidth = 0.055f;

        [Tooltip("2D 씬에서 별 앞에 렌더링될 로컬 Z 오프셋")]
        [SerializeField] private float _localZOffset = -0.05f;

        [Tooltip("진행률이 목표치까지 부드럽게 차오르는 보간 속도")]
        [SerializeField, Min(1f)] private float _fillLerpSpeed = 10f;

        [Header("색상 및 클리어 임박 맥동(Pulse) 설정")]
        [Tooltip("별 고유 색상에 섞어 발광감을 줄 밝기 보정 비율 (0 ~ 1)")]
        [SerializeField, Range(0f, 1f)] private float _brightenBlend = 0.35f;

        [Tooltip("평상시 에너지 링의 알파 값")]
        [SerializeField, Range(0.1f, 1f)] private float _baseAlpha = 0.88f;

        [Tooltip("맥동(Pulse) 연출이 시작되는 진행률 임계값 (기본 0.85 = 85%)")]
        [SerializeField, Range(0.5f, 1f)] private float _pulseThreshold = 0.85f;

        [Tooltip("85% 이상 도달 시 맥동 속도 (라디안/초)")]
        [SerializeField, Min(0.5f)] private float _pulseSpeed = 7.5f;

        [Tooltip("맥동 시 최대 선 두께 배수")]
        [SerializeField, Min(1f)] private float _pulseWidthMultiplier = 1.42f;

        [Tooltip("맥동 시 최소 알파 값 (최대는 1.0)")]
        [SerializeField, Range(0.2f, 1f)] private float _pulseMinAlpha = 0.62f;

        private readonly Vector3[] _arcPoints = new Vector3[RingSegments + 1];

        private LineRenderer _lineRenderer;
        private Color _ringBaseColor = Color.white;
        private float _targetProgress;
        private float _displayedProgress;
        private bool _isInitialized;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();

            if (_targetStar != null)
            {
                _targetStar.OnMassChanged += HandleMassChanged;
                SyncFromStarImmediate();
            }
        }

        private void OnDisable()
        {
            if (_targetStar != null)
            {
                _targetStar.OnMassChanged -= HandleMassChanged;
            }
        }

        private void Update()
        {
            if (_lineRenderer == null)
            {
                return;
            }

            bool progressChanged = false;
            if (!Mathf.Approximately(_displayedProgress, _targetProgress))
            {
                _displayedProgress = Mathf.Lerp(
                    _displayedProgress,
                    _targetProgress,
                    1f - Mathf.Exp(-_fillLerpSpeed * Time.unscaledDeltaTime));

                if (Mathf.Abs(_displayedProgress - _targetProgress) <= ProgressSnapEpsilon)
                {
                    _displayedProgress = _targetProgress;
                }

                progressChanged = true;
            }

            if (progressChanged)
            {
                UpdateArcGeometry(_displayedProgress);
            }

            if (!_lineRenderer.enabled)
            {
                return;
            }

            if (_displayedProgress >= _pulseThreshold)
            {
                float wave = (Mathf.Sin(Time.unscaledTime * _pulseSpeed) + 1f) * 0.5f;
                float width = Mathf.Lerp(_baseLineWidth, _baseLineWidth * _pulseWidthMultiplier, wave);
                Color pulseColor = Color.Lerp(_ringBaseColor, Color.white, wave * 0.35f);
                pulseColor.a = Mathf.Lerp(_pulseMinAlpha, 1f, wave);

                ApplyRingStyle(pulseColor, width);
            }
            else if (progressChanged)
            {
                Color normalColor = _ringBaseColor;
                normalColor.a = _baseAlpha;
                ApplyRingStyle(normalColor, _baseLineWidth);
            }
        }

        private void EnsureInitialized()
        {
            if (_isInitialized)
            {
                return;
            }

            _lineRenderer = GetComponent<LineRenderer>();

            if (_targetStar == null)
            {
                _targetStar = GetComponentInParent<TargetStar>();
            }

            if (_lineRenderer != null)
            {
                _lineRenderer.useWorldSpace = false;
                _lineRenderer.loop = false;
                _lineRenderer.alignment = LineAlignment.TransformZ;
                _lineRenderer.numCapVertices = 4;
                _lineRenderer.numCornerVertices = 2;
                _lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _lineRenderer.receiveShadows = false;
                _lineRenderer.enabled = false;
            }

            _isInitialized = true;
        }

        private void SyncFromStarImmediate()
        {
            if (_targetStar == null)
            {
                return;
            }

            RefreshRingColor();
            _targetProgress = _targetStar.Progress;
            _displayedProgress = _targetProgress;
            UpdateArcGeometry(_displayedProgress);
        }

        private void HandleMassChanged(float currentMass, float targetMass)
        {
            RefreshRingColor();

            float nextProgress = targetMass > 0f ? Mathf.Clamp01(currentMass / targetMass) : 1f;
            _targetProgress = nextProgress;

            // 스테이지 리셋으로 0%로 돌아갈 때는 즉시 지움
            if (nextProgress <= ProgressSnapEpsilon)
            {
                _displayedProgress = 0f;
                UpdateArcGeometry(0f);
            }
        }

        private void RefreshRingColor()
        {
            Color starColor = _targetStar != null ? _targetStar.StarColor : Color.white;
            _ringBaseColor = Color.Lerp(starColor, Color.white, _brightenBlend);
            _ringBaseColor.a = _baseAlpha;
        }

        private void UpdateArcGeometry(float progress)
        {
            if (_lineRenderer == null)
            {
                return;
            }

            if (progress <= ProgressSnapEpsilon)
            {
                if (_lineRenderer.enabled)
                {
                    _lineRenderer.enabled = false;
                }
                return;
            }

            float clampedProgress = Mathf.Clamp01(progress);
            float totalAngle = clampedProgress * Mathf.PI * 2f;
            int activeSegments = Mathf.Clamp(Mathf.CeilToInt(clampedProgress * RingSegments), 1, RingSegments);
            int pointCount = activeSegments + 1;

            // 12시 방향(PI/2)에서 시계 방향으로 차오르는 에너지 아크 생성 (사전 할당 버퍼 사용, Zero-GC)
            for (int i = 0; i < pointCount; i++)
            {
                float ratio = (float)i / activeSegments;
                float angle = (Mathf.PI * 0.5f) - (ratio * totalAngle);
                _arcPoints[i] = new Vector3(
                    Mathf.Cos(angle) * _ringLocalRadius,
                    Mathf.Sin(angle) * _ringLocalRadius,
                    _localZOffset);
            }

            _lineRenderer.positionCount = pointCount;
            _lineRenderer.SetPositions(_arcPoints);

            Color appliedColor = _ringBaseColor;
            appliedColor.a = _baseAlpha;
            ApplyRingStyle(appliedColor, _baseLineWidth);

            if (!_lineRenderer.enabled)
            {
                _lineRenderer.enabled = true;
            }
        }

        private void ApplyRingStyle(Color color, float width)
        {
            _lineRenderer.startColor = color;
            _lineRenderer.endColor = color;
            _lineRenderer.widthMultiplier = width;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _ringLocalRadius = Mathf.Max(0.2f, _ringLocalRadius);
            _baseLineWidth = Mathf.Max(0.01f, _baseLineWidth);
            _fillLerpSpeed = Mathf.Max(1f, _fillLerpSpeed);
            _pulseThreshold = Mathf.Clamp(_pulseThreshold, 0.5f, 1f);
            _pulseSpeed = Mathf.Max(0.5f, _pulseSpeed);
            _pulseWidthMultiplier = Mathf.Max(1f, _pulseWidthMultiplier);
        }
#endif
    }
}
