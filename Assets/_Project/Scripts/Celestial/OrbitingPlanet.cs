using System;
using StarForger.Core;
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
        private static readonly Color SwingByGizmoColor = new Color(1f, 0.85f, 0.32f, 0.7f);

        [Header("공전 궤도 설정")]
        [Tooltip("공전 기준점 Transform (미지정 시 월드 원점 (0, 0) 기준으로 공전)")]
        [SerializeField] private Transform _orbitCenter = null;

        [Tooltip("기준점으로부터의 공전 반지름 (월드 단위)")]
        [SerializeField, Min(0.1f)] private float _orbitRadius = 2.15f;

        [Tooltip("초당 공전 각속도 (도/초 단위. 양수 = 반시계 방향, 음수 = 시계 방향)")]
        [SerializeField] private float _angularSpeed = 45f;

        [Tooltip("스테이지 시작 및 재시작 시 배치될 초기 공전 각도 (도 단위)")]
        [SerializeField] private float _initialAngle = 0f;

        [Header("차단 피격 반동(Punch Scale) 연출")]
        [Tooltip("운석 차단 순간 일시적으로 팽창하는 추가 스케일 비율")]
        [SerializeField, Min(0f)] private float _punchScaleAmount = 0.15f;

        [Tooltip("팽창된 스케일이 원래 크기로 복귀하는 보간 속도")]
        [SerializeField, Min(0.1f)] private float _scaleLerpSpeed = 12f;

        [Header("스윙바이(Swing-by) 감지 및 관대한 히트박스 설정")]
        [Tooltip("스윙바이 감지 반경 직접 지정 값 (0 이하이면 행성 시각 반지름 배율 및 중력 영향 반경 기준으로 자동 계산)")]
        [SerializeField, Min(0f)] private float _swingByRadius = 0f;

        [Tooltip("_swingByRadius가 0일 때 행성 시각 반지름에 곱할 자동 스윙바이 반경 배수 (권장 3.2 ~ 3.5)")]
        [SerializeField, Min(1.2f)] private float _swingByRadiusMultiplier = 3.3f;

        [Tooltip("_swingByRadius가 0일 때 중력 영향 반경 대비 스윙바이 반경 상한 비율")]
        [SerializeField, Range(0.2f, 1f)] private float _swingByInfluenceRatio = 0.65f;

        [Tooltip("시각적 행성 스프라이트 반지름 대비 실제 파괴 충돌체(CircleCollider2D) 반경 비율 (0.85 = 85% 관대한 피격 판정)")]
        [SerializeField, Range(0.5f, 1f)] private float _hitboxRadiusRatio = 0.85f;

        [Header("공전 궤도 잔상 트레일 설정")]
        [Tooltip("체크 시 행성이 공전한 궤도 뒤에 은은한 OrbitalTrailEffect 꼬리를 표시합니다.")]
        [SerializeField] private bool _enableOrbitalTrail = true;

        [Tooltip("연결된 범용 OrbitalTrailEffect (비워 두면 자식에서 탐색하거나 런타임 1회 자동 생성)")]
        [SerializeField] private OrbitalTrailEffect _orbitalTrail = null;

        private Transform _cachedTransform;
        private GravitySource _gravitySource;
        private CircleCollider2D _circleCollider;
        private SpriteRenderer _spriteRenderer;
        private Color _defaultColor = Color.white;
        private Color _planetColor = Color.white;
        private Vector3 _baseLocalScale;
        private int _planetId;
        private float _cachedCollisionWorldRadius = 0.25f;
        private float _cachedSwingByWorldRadius = 0.65f;
        private float _currentAngle;
        private float _currentScaleMultiplier = 1f;
        private bool _isConfigured;

        /// <summary>연결된 중력원 컴포넌트</summary>
        public GravitySource GravitySource => _gravitySource;

        /// <summary>중복 스윙바이 판별에 사용하는 캐싱된 고유 행성 ID</summary>
        public int PlanetId => _planetId;

        /// <summary>현재 공전 각도 (도 단위, 0~360)</summary>
        public float CurrentAngle => _currentAngle;

        /// <summary>현재 행성의 기본 스케일 크기</summary>
        public float BaseScale => Mathf.Max(0.1f, Mathf.Max(_baseLocalScale.x, _baseLocalScale.y));

        /// <summary>현재 행성의 물리 충돌 월드 반경</summary>
        public float CollisionWorldRadius => _cachedCollisionWorldRadius;

        /// <summary>현재 행성의 스윙바이 감지 월드 반경 (챕터 패시브 보너스 자동 반영)</summary>
        public float SwingByRadius => _cachedSwingByWorldRadius * GravitySimulator.GlobalSwingByRadiusMultiplier;

        /// <summary>현재 행성에 적용된 색상</summary>
        public Color PlanetColor => _planetColor;

        /// <summary>현재 행성의 2D 월드 좌표</summary>
        public Vector2 Position
        {
            get
            {
                if (_cachedTransform == null)
                {
                    _cachedTransform = transform;
                }

                Vector3 pos = _cachedTransform.position;
                return new Vector2(pos.x, pos.y);
            }
        }

        /// <summary>운석을 차단해 충돌했을 때 (충돌 월드 좌표, 행성 색상)을 전달합니다.</summary>
        public event Action<Vector2, Color> OnPlanetImpact;

        /// <summary>운석이 이 행성의 스윙바이 반경을 스쳐 지나갔을 때 (발동 월드 좌표, 현재 배수)를 전달합니다.</summary>
        public event Action<Vector2, int> OnSwingByPulse;

        /// <summary>행성의 색상·크기·스윙바이 반경 등 시각 설정이 갱신되었을 때 호출됩니다.</summary>
        public event Action<OrbitingPlanet> OnVisualConfigChanged;

        private void Awake()
        {
            EnsureComponentsCached();

            if (!_isConfigured)
            {
                _baseLocalScale = _cachedTransform.localScale;
                RecalculateRadii();
                ResetOrbit();
                SyncOrbitalTrail();
                OnVisualConfigChanged?.Invoke(this);
            }
        }

        private void OnEnable()
        {
            if (_orbitalTrail != null)
            {
                _orbitalTrail.ClearTrail();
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

            RecalculateRadii();
            ResetOrbit();
            SyncOrbitalTrail();
            OnVisualConfigChanged?.Invoke(this);
        }

        /// <summary>
        /// 운석이 이 행성의 스윙바이 반경에 진입했을 때 중력장 시각화 펄스 이벤트를 발행합니다.
        /// </summary>
        internal void NotifySwingByTriggered(Vector2 grazePosition, int multiplier)
        {
            OnSwingByPulse?.Invoke(grazePosition, multiplier);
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

            if (_orbitalTrail != null)
            {
                _orbitalTrail.SetEmitting(false);
            }

            _currentAngle = Mathf.Repeat(_initialAngle, 360f);
            _currentScaleMultiplier = 1f;
            _cachedTransform.localScale = _baseLocalScale;

            ApplyOrbitPosition();

            if (_orbitalTrail != null)
            {
                _orbitalTrail.ClearTrail();
            }
        }

        private void SyncOrbitalTrail()
        {
            if (!_enableOrbitalTrail)
            {
                if (_orbitalTrail != null)
                {
                    _orbitalTrail.SetEmitting(false);
                    _orbitalTrail.ClearTrail();
                }

                return;
            }

            if (_orbitalTrail != null)
            {
                _orbitalTrail.Configure(_planetColor, BaseScale, _angularSpeed);
                _orbitalTrail.ClearTrail();
            }
        }

        private void EnsureComponentsCached()
        {
            if (_planetId == 0)
            {
                _planetId = GetInstanceID();
            }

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

            if (_enableOrbitalTrail && _orbitalTrail == null)
            {
                _orbitalTrail = GetComponentInChildren<OrbitalTrailEffect>(true);
                if (_orbitalTrail == null)
                {
                    GameObject trailObj = new GameObject("OrbitalTrail");
                    trailObj.transform.SetParent(_cachedTransform, false);
                    trailObj.transform.localPosition = new Vector3(0f, 0f, 0.06f);
                    trailObj.transform.localRotation = Quaternion.identity;
                    trailObj.transform.localScale = Vector3.one;
                    _orbitalTrail = trailObj.AddComponent<OrbitalTrailEffect>();
                }
            }
        }

        private void RecalculateRadii()
        {
            float baseScale = Mathf.Max(0.1f, Mathf.Max(_baseLocalScale.x, _baseLocalScale.y));
            float visualLocalRadius = (_spriteRenderer != null && _spriteRenderer.sprite != null)
                ? Mathf.Max(0.1f, _spriteRenderer.sprite.bounds.extents.x)
                : 0.5f;

            // 관대한 피격 판정: 실제 파괴 충돌체를 시각적 행성 반지름의 85% 수준으로 축소
            float colliderLocalRadius = visualLocalRadius * _hitboxRadiusRatio;
            if (_circleCollider != null)
            {
                _circleCollider.radius = colliderLocalRadius;
            }

            float visualWorldRadius = Mathf.Max(0.05f, visualLocalRadius * baseScale);
            _cachedCollisionWorldRadius = Mathf.Max(0.04f, colliderLocalRadius * baseScale);

            if (_swingByRadius > 0f)
            {
                _cachedSwingByWorldRadius = Mathf.Max(_cachedCollisionWorldRadius + 0.12f, _swingByRadius);
                return;
            }

            float byVisualRadius = visualWorldRadius * _swingByRadiusMultiplier;
            float maxByInfluence = _gravitySource != null
                ? _gravitySource.InfluenceRadius * _swingByInfluenceRatio
                : byVisualRadius;

            _cachedSwingByWorldRadius = Mathf.Max(
                _cachedCollisionWorldRadius + 0.18f,
                Mathf.Min(byVisualRadius, maxByInfluence));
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
            Vector3 previewWorld = new Vector3(previewPos.x, previewPos.y, center.z);
            Gizmos.DrawLine(center, previewWorld);

            Gizmos.color = SwingByGizmoColor;
            float gizmoSwingByRadius = Application.isPlaying
                ? _cachedSwingByWorldRadius
                : (_swingByRadius > 0f ? _swingByRadius : 0.5f * Mathf.Max(transform.localScale.x, transform.localScale.y) * _swingByRadiusMultiplier);
            Gizmos.DrawWireSphere(previewWorld, gizmoSwingByRadius);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _orbitRadius = Mathf.Max(0.1f, _orbitRadius);
            _punchScaleAmount = Mathf.Max(0f, _punchScaleAmount);
            _scaleLerpSpeed = Mathf.Max(0.1f, _scaleLerpSpeed);
            _swingByRadius = Mathf.Max(0f, _swingByRadius);
            _swingByRadiusMultiplier = Mathf.Max(1.2f, _swingByRadiusMultiplier);
            _swingByInfluenceRatio = Mathf.Clamp(_swingByInfluenceRatio, 0.2f, 1f);
            _hitboxRadiusRatio = Mathf.Clamp(_hitboxRadiusRatio, 0.5f, 1f);

            if (Application.isPlaying)
            {
                RecalculateRadii();
                OnVisualConfigChanged?.Invoke(this);
            }
        }
#endif
    }
}
