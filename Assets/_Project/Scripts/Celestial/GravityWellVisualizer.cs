using UnityEngine;

namespace StarForger.Celestial
{
    /// <summary>
    /// OrbitingPlanet에 부착되어 행성의 스윙바이(중력장) 반경을 원형 링으로 시각화하고,
    /// 운석이 스윙바이 반경에 진입하는 순간 밝게 펄스되는 피드백을 제공하는 컴포넌트입니다.
    /// 원형 정점은 Awake에서 1회 생성하며 Update에서는 위치 재계산 없이 펄스 감쇠만 수행합니다.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class GravityWellVisualizer : MonoBehaviour
    {
        private const int RingSegmentCount = 48;

        [Header("중력장 링 기본 시각 설정")]
        [Tooltip("평상시 행성 색상에 적용할 반투명 알파 값 (기본 0.25)")]
        [SerializeField, Range(0.02f, 1f)] private float _baseAlpha = 0.25f;

        [Tooltip("평상시 중력장 링의 선 두께 (월드 단위)")]
        [SerializeField, Min(0.005f)] private float _baseLineWidth = 0.035f;

        [Tooltip("2D 씬에서 행성 뒤에 그려지도록 사용할 Z 오프셋")]
        [SerializeField] private float _ringLocalZOffset = 0.05f;

        [Header("스윙바이 발동 펄스 연출")]
        [Tooltip("스윙바이 발동 순간 링이 밝게 빛나는 최대 알파 값")]
        [SerializeField, Range(0.1f, 1f)] private float _pulseAlpha = 0.92f;

        [Tooltip("스윙바이 발동 순간 기본 색상에 섞일 황금/백색 하이라이트 색상")]
        [SerializeField] private Color _pulseHighlightColor = new Color(1f, 0.93f, 0.55f, 1f);

        [Tooltip("스윙바이 발동 순간 링 두께가 확장되는 배수")]
        [SerializeField, Min(1f)] private float _pulseWidthMultiplier = 2.4f;

        [Tooltip("펄스가 원래 반투명 상태로 복귀하는 데 걸리는 시간(실시간 초)")]
        [SerializeField, Min(0.05f)] private float _pulseDuration = 0.28f;

        private readonly Vector3[] _unitCirclePoints = new Vector3[RingSegmentCount];
        private readonly Vector3[] _scaledRingPoints = new Vector3[RingSegmentCount];

        private LineRenderer _lineRenderer;
        private OrbitingPlanet _orbitingPlanet;
        private Color _baseRingColor = new Color(0.55f, 0.85f, 1f, 0.25f);
        private float _pulseRemainingTime;
        private bool _isRingInitialized;

        private void Awake()
        {
            EnsureInitialized();
            RefreshRingVisuals();
        }

        private void OnEnable()
        {
            EnsureInitialized();

            if (_orbitingPlanet != null)
            {
                _orbitingPlanet.OnVisualConfigChanged += HandlePlanetConfigChanged;
                _orbitingPlanet.OnSwingByPulse += HandleSwingByPulse;
            }

            _pulseRemainingTime = 0f;
            RefreshRingVisuals();
        }

        private void OnDisable()
        {
            if (_orbitingPlanet != null)
            {
                _orbitingPlanet.OnVisualConfigChanged -= HandlePlanetConfigChanged;
                _orbitingPlanet.OnSwingByPulse -= HandleSwingByPulse;
            }

            _pulseRemainingTime = 0f;
        }

        private void Update()
        {
            if (_pulseRemainingTime <= 0f || _lineRenderer == null)
            {
                return;
            }

            _pulseRemainingTime -= Time.unscaledDeltaTime;
            if (_pulseRemainingTime <= 0f)
            {
                _pulseRemainingTime = 0f;
                ApplyRingStyle(_baseRingColor, _baseLineWidth);
                return;
            }

            float normalized = Mathf.Clamp01(_pulseRemainingTime / _pulseDuration);
            float eased = normalized * normalized;

            Color blendedColor = Color.Lerp(_baseRingColor, _pulseHighlightColor, eased * 0.7f);
            blendedColor.a = Mathf.Lerp(_baseAlpha, _pulseAlpha, eased);
            float width = Mathf.Lerp(_baseLineWidth, _baseLineWidth * _pulseWidthMultiplier, eased);

            ApplyRingStyle(blendedColor, width);
        }

        /// <summary>
        /// 스윙바이 발동 시 링이 순간적으로 밝아지고 넓어졌다가 복귀하는 펄스 연출을 재생합니다.
        /// </summary>
        public void TriggerPulse()
        {
            if (_lineRenderer == null)
            {
                return;
            }

            _pulseRemainingTime = _pulseDuration;

            Color flashColor = Color.Lerp(_baseRingColor, _pulseHighlightColor, 0.7f);
            flashColor.a = _pulseAlpha;
            ApplyRingStyle(flashColor, _baseLineWidth * _pulseWidthMultiplier);
        }

        /// <summary>
        /// 연결된 OrbitingPlanet의 현재 스윙바이 반경과 행성 색상에 맞춰 로컬 링 정점 및 색상을 동기화합니다.
        /// </summary>
        public void RefreshRingVisuals()
        {
            EnsureInitialized();
            if (_lineRenderer == null)
            {
                return;
            }

            float localRadius = 1.3f;
            Color sourceColor = new Color(0.55f, 0.85f, 1f, 1f);

            if (_orbitingPlanet != null)
            {
                float baseScale = _orbitingPlanet.BaseScale;
                localRadius = _orbitingPlanet.SwingByRadius / Mathf.Max(0.1f, baseScale);
                sourceColor = _orbitingPlanet.PlanetColor;
            }

            for (int i = 0; i < RingSegmentCount; i++)
            {
                Vector3 unit = _unitCirclePoints[i];
                _scaledRingPoints[i] = new Vector3(
                    unit.x * localRadius,
                    unit.y * localRadius,
                    _ringLocalZOffset);
            }

            _lineRenderer.positionCount = RingSegmentCount;
            _lineRenderer.SetPositions(_scaledRingPoints);

            _baseRingColor = new Color(sourceColor.r, sourceColor.g, sourceColor.b, _baseAlpha);

            if (_pulseRemainingTime <= 0f)
            {
                ApplyRingStyle(_baseRingColor, _baseLineWidth);
            }
        }

        private void EnsureInitialized()
        {
            if (_isRingInitialized)
            {
                return;
            }

            _lineRenderer = GetComponent<LineRenderer>();
            _orbitingPlanet = GetComponent<OrbitingPlanet>();
            if (_orbitingPlanet == null)
            {
                _orbitingPlanet = GetComponentInParent<OrbitingPlanet>();
            }

            float angleStep = (Mathf.PI * 2f) / RingSegmentCount;
            for (int i = 0; i < RingSegmentCount; i++)
            {
                float angle = i * angleStep;
                _unitCirclePoints[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            }

            if (_lineRenderer != null)
            {
                _lineRenderer.useWorldSpace = false;
                _lineRenderer.loop = true;
                _lineRenderer.positionCount = RingSegmentCount;
                _lineRenderer.alignment = LineAlignment.TransformZ;
                _lineRenderer.numCornerVertices = 2;
                _lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _lineRenderer.receiveShadows = false;
            }

            _isRingInitialized = true;
        }

        private void ApplyRingStyle(Color color, float width)
        {
            _lineRenderer.startColor = color;
            _lineRenderer.endColor = color;
            _lineRenderer.widthMultiplier = width;
        }

        private void HandlePlanetConfigChanged(OrbitingPlanet _)
        {
            RefreshRingVisuals();
        }

        private void HandleSwingByPulse(Vector2 _, int __)
        {
            TriggerPulse();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _baseAlpha = Mathf.Clamp(_baseAlpha, 0.02f, 1f);
            _baseLineWidth = Mathf.Max(0.005f, _baseLineWidth);
            _pulseAlpha = Mathf.Clamp(_pulseAlpha, 0.1f, 1f);
            _pulseWidthMultiplier = Mathf.Max(1f, _pulseWidthMultiplier);
            _pulseDuration = Mathf.Max(0.05f, _pulseDuration);

            if (Application.isPlaying && _isRingInitialized)
            {
                RefreshRingVisuals();
            }
        }
#endif
    }
}
