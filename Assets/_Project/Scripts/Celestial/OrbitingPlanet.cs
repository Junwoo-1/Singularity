using System;
using StarForger.Data;
using StarForger.Gameplay;
using UnityEngine;

namespace StarForger.Celestial
{
    /// <summary>
    /// 중심점 주위를 일정 반지름과 각속도로 공전하며 국지적 중력장 및 운석 차단 장애물 역할을 수행하는 행성 컴포넌트입니다.
    /// 조준 시 TrajectoryPredictor가 미래 공전 위치를 반영할 수 있도록 시간 오프셋 예측을 지원합니다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(GravitySource), typeof(CircleCollider2D))]
    public class OrbitingPlanet : MonoBehaviour
    {
        private const float ScaleSnapEpsilon = 0.0001f;
        private const float MaxPunchStackMultiplier = 1.5f;
        private const int OrbitGizmoSegments = 48;

        private static readonly Color OrbitGizmoColor = new Color(0.55f, 0.85f, 1f, 0.55f);

        [Header("공전 궤도 설정")]
        [Tooltip("공전 기준점 Transform (미지정 시 월드 원점 (0, 0) 기준으로 공전)")]
        [SerializeField] private Transform _orbitCenter = null;

        [Tooltip("기준점으로부터의 공전 반지름 (월드 단위)")]
        [SerializeField, Min(0.1f)] private float _orbitRadius = 2.2f;

        [Tooltip("초당 공전 각속도 (도/초 단위. 양수 = 반시계 방향, 음수 = 시계 방향)")]
        [SerializeField] private float _angularSpeed = 45f;

        [Tooltip("스테이지 시작 및 재시작 시 배치될 초기 공전 각도 (도 단위)")]
        [SerializeField] private float _initialAngle = 0f;

        [Header("차단 피격 반동(Punch Scale) 연출")]
        [Tooltip("운석 차단 순간 일시적으로 팽창하는 추가 스케일 비율")]
        [SerializeField, Min(0f)] private float _punchScaleAmount = 0.15f;

        [Tooltip("팽창된 스케일이 원래 크기로 복귀하는 보간 속도")]
        [SerializeField, Min(0.1f)] private float _scaleLerpSpeed = 12f;

        private Transform _cachedTransform;
        private GravitySource _gravitySource;
        private CircleCollider2D _circleCollider;
        private SpriteRenderer _spriteRenderer;
        private Color _defaultColor = Color.white;
        private Color _planetColor = Color.white;
        private Vector3 _baseLocalScale;
        private float _currentAngle;
        private float _currentScaleMultiplier = 1f;
        private bool _isConfigured;

        /// <summary>연결된 중력원 컴포넌트</summary>
        public GravitySource GravitySource => _gravitySource;

        /// <summary>현재 공전 각도 (도 단위, 0~360)</summary>
        public float CurrentAngle => _currentAngle;

        /// <summary>현재 행성에 적용된 색상</summary>
        public Color PlanetColor => _planetColor;

        /// <summary>운석을 차단해 충돌했을 때 (충돌 월드 좌표, 행성 색상)을 전달합니다.</summary>
        public event Action<Vector2, Color> OnPlanetImpact;

        private void Awake()
        {
            EnsureComponentsCached();

            if (!_isConfigured)
            {
                _baseLocalScale = _cachedTransform.localScale;
                ResetOrbit();
            }
        }

        private void FixedUpdate()
        {
            _currentAngle = Mathf.Repeat(_currentAngle + (_angularSpeed * Time.fixedDeltaTime), 360f);
            ApplyOrbitPosition();
        }

        private void Update()
        {
            if (Mathf.Approximately(_currentScaleMultiplier, 1f))
            {
                return;
            }

            _currentScaleMultiplier = Mathf.Lerp(
                _currentScaleMultiplier,
                1f,
                1f - Mathf.Exp(-_scaleLerpSpeed * Time.deltaTime));

            if (Mathf.Abs(_currentScaleMultiplier - 1f) <= ScaleSnapEpsilon)
            {
                _currentScaleMultiplier = 1f;
            }

            _cachedTransform.localScale = _baseLocalScale * _currentScaleMultiplier;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.TryGetComponent(out AsteroidProjectile projectile) || projectile.IsReleased)
            {
                return;
            }

            Vector2 projectilePosition = other.attachedRigidbody != null
                ? other.attachedRigidbody.position
                : (Vector2)other.transform.position;
            Vector2 hitPosition = _circleCollider != null
                ? _circleCollider.ClosestPoint(projectilePosition)
                : projectilePosition;

            projectile.ReleaseToPool();
            TriggerPunchScale();
            OnPlanetImpact?.Invoke(hitPosition, _planetColor);
        }

        /// <summary>
        /// 스테이지 데이터의 PlanetOrbitConfig를 적용해 행성의 궤도, 중력 및 외형을 초기화합니다.
        /// </summary>
        public void Configure(PlanetOrbitConfig config)
        {
            Configure(config, _orbitCenter);
        }

        /// <summary>
        /// 스테이지 데이터의 PlanetOrbitConfig와 공전 중심점을 적용해 행성의 궤도, 중력 및 외형을 초기화합니다.
        /// </summary>
        public void Configure(PlanetOrbitConfig config, Transform orbitCenter)
        {
            EnsureComponentsCached();

            _isConfigured = true;
            _orbitCenter = orbitCenter;
            _orbitRadius = Mathf.Max(0.1f, config.orbitRadius);
            _angularSpeed = config.angularSpeed;
            _initialAngle = config.initialAngle;

            float scale = Mathf.Max(0.1f, config.planetScale);
            _baseLocalScale = new Vector3(scale, scale, 1f);

            _planetColor = config.planetColor.a > 0f ? config.planetColor : _defaultColor;
            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = _planetColor;
            }

            if (_gravitySource != null)
            {
                float minDistance = Mathf.Max(0.15f, scale * 0.5f);
                _gravitySource.Configure(config.gravityStrength, config.influenceRadius, minDistance);
            }

            ResetOrbit();
        }

        /// <summary>
        /// 현재 각속도를 기준으로 timeOffset(초) 후의 예측 공전 2D 월드 좌표를 반환합니다.
        /// </summary>
        public Vector2 GetPredictedPosition(float timeOffset)
        {
            float predictedAngle = _currentAngle + (_angularSpeed * timeOffset);
            return CalculatePositionAtAngle(predictedAngle);
        }

        /// <summary>
        /// 공전 각도를 초기 각도(_initialAngle)로 되돌리고 피격 반동 스케일을 초기화합니다.
        /// </summary>
        public void ResetOrbit()
        {
            EnsureComponentsCached();

            _currentAngle = Mathf.Repeat(_initialAngle, 360f);
            _currentScaleMultiplier = 1f;
            _cachedTransform.localScale = _baseLocalScale;

            ApplyOrbitPosition();
        }

        private void EnsureComponentsCached()
        {
            if (_cachedTransform == null)
            {
                _cachedTransform = transform;
            }

            if (_gravitySource == null)
            {
                _gravitySource = GetComponent<GravitySource>();
            }

            if (_circleCollider == null)
            {
                _circleCollider = GetComponent<CircleCollider2D>();
            }

            if (_circleCollider != null)
            {
                _circleCollider.isTrigger = true;
            }

            if (_gravitySource != null)
            {
                _gravitySource.BindOrbitingPlanet(this);
            }

            if (_spriteRenderer == null && TryGetComponent(out _spriteRenderer))
            {
                _defaultColor = _spriteRenderer.color;
                _planetColor = _defaultColor;
            }
        }

        private void ApplyOrbitPosition()
        {
            Vector2 orbitPosition = CalculatePositionAtAngle(_currentAngle);
            Vector3 worldPosition = _cachedTransform.position;
            worldPosition.x = orbitPosition.x;
            worldPosition.y = orbitPosition.y;
            _cachedTransform.position = worldPosition;
        }

        private Vector2 CalculatePositionAtAngle(float angleDegrees)
        {
            Vector2 center = _orbitCenter != null ? (Vector2)_orbitCenter.position : Vector2.zero;
            float radians = angleDegrees * Mathf.Deg2Rad;
            return new Vector2(
                center.x + Mathf.Cos(radians) * _orbitRadius,
                center.y + Mathf.Sin(radians) * _orbitRadius);
        }

        private void TriggerPunchScale()
        {
            if (_punchScaleAmount <= 0f)
            {
                return;
            }

            float maxMultiplier = 1f + (_punchScaleAmount * MaxPunchStackMultiplier);
            _currentScaleMultiplier = Mathf.Min(_currentScaleMultiplier + _punchScaleAmount, maxMultiplier);
            _cachedTransform.localScale = _baseLocalScale * _currentScaleMultiplier;
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 center = _orbitCenter != null ? _orbitCenter.position : Vector3.zero;
            float angleStep = 360f / OrbitGizmoSegments;

            Gizmos.color = OrbitGizmoColor;
            Vector3 prevPoint = center + new Vector3(_orbitRadius, 0f, 0f);
            for (int i = 1; i <= OrbitGizmoSegments; i++)
            {
                float rad = (i * angleStep) * Mathf.Deg2Rad;
                Vector3 nextPoint = center + new Vector3(Mathf.Cos(rad) * _orbitRadius, Mathf.Sin(rad) * _orbitRadius, 0f);
                Gizmos.DrawLine(prevPoint, nextPoint);
                prevPoint = nextPoint;
            }

            Vector2 previewPos = Application.isPlaying
                ? (Vector2)transform.position
                : CalculatePositionAtAngle(_initialAngle);
            Gizmos.DrawLine(center, new Vector3(previewPos.x, previewPos.y, center.z));
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _orbitRadius = Mathf.Max(0.1f, _orbitRadius);
            _punchScaleAmount = Mathf.Max(0f, _punchScaleAmount);
            _scaleLerpSpeed = Mathf.Max(0.1f, _scaleLerpSpeed);
        }
#endif
    }
}
