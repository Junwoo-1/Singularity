using StarForger.Celestial;
using StarForger.Core;
using UnityEngine;
using UnityEngine.Pool;

namespace StarForger.Gameplay
{
    /// <summary>
    /// 슬링샷으로 발사되어 다중 천체의 중력장(GravitySimulator)에 따라 비행하고,
    /// 중심 별 충돌 또는 수명/영역 초과 시 오브젝트 풀로 반환되는 운석 발사체입니다.
    /// </summary>
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class AsteroidProjectile : MonoBehaviour
    {
        private const float MinVelocitySqrEpsilon = 1e-6f;

        [Header("수명 및 이탈 판정 설정")]
        [Tooltip("발사 후 최대 생존 시간(초). 초과 시 자동으로 풀에 반환됩니다.")]
        [SerializeField, Min(0.1f)] private float _maxLifetime = 8f;

        [Tooltip("월드 원점(0, 0) 기준 최대 이탈 반경. 이 거리를 벗어나면 자동으로 풀에 반환됩니다.")]
        [SerializeField, Min(1f)] private float _outOfBoundsRadius = 15f;

        [Header("비행 연출 설정")]
        [Tooltip("이동 속도 방향을 향해 부드럽게 회전하는 보간 속도")]
        [SerializeField, Min(0f)] private float _rotationLerpSpeed = 15f;

        [Tooltip("스프라이트 기본 방향에 따른 각도 오프셋 (도 단위, +X 기준 0도 / +Y 스프라이트는 -90도)")]
        [SerializeField] private float _rotationOffsetDegrees = 0f;

        [Header("기본 스펙")]
        [Tooltip("별에 흡수될 때 전달되는 기본 질량 점수 (스폰 시 덮어씌워짐)")]
        [SerializeField, Min(0.1f)] private float _massScore = 10f;

        private Transform _cachedTransform;
        private Rigidbody2D _rb;
        private TrailRenderer _trailRenderer;
        private IObjectPool<AsteroidProjectile> _pool;
        private float _elapsedLifetime;
        private float _outOfBoundsSqrRadius;
        private bool _isReleased = true;
        private bool _isInitialized;

        /// <summary>현재 운석이 지닌 질량 점수</summary>
        public float MassScore => _massScore;

        /// <summary>이미 오브젝트 풀로 반환된 상태인지 여부</summary>
        public bool IsReleased => _isReleased;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void FixedUpdate()
        {
            if (_isReleased)
            {
                return;
            }

            _elapsedLifetime += Time.fixedDeltaTime;
            if (_elapsedLifetime >= _maxLifetime)
            {
                ReleaseToPool();
                return;
            }

            Vector2 currentPosition = _rb.position;
            if (currentPosition.sqrMagnitude > _outOfBoundsSqrRadius)
            {
                ReleaseToPool();
                return;
            }

            // TrajectoryPredictor와 동일한 반암시적 오일러(Semi-Implicit Euler) 적분 유지
            Vector2 acceleration = GravitySimulator.CalculateAcceleration(currentPosition);
            _rb.linearVelocity += acceleration * Time.fixedDeltaTime;
        }

        private void Update()
        {
            if (_isReleased)
            {
                return;
            }

            Vector2 velocity = _rb.linearVelocity;
            if (velocity.sqrMagnitude <= MinVelocitySqrEpsilon)
            {
                return;
            }

            float targetAngle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg + _rotationOffsetDegrees;
            float currentAngle = _cachedTransform.eulerAngles.z;
            float nextAngle = _rotationLerpSpeed > 0f
                ? Mathf.LerpAngle(currentAngle, targetAngle, 1f - Mathf.Exp(-_rotationLerpSpeed * Time.deltaTime))
                : targetAngle;

            _cachedTransform.rotation = Quaternion.Euler(0f, 0f, nextAngle);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_isReleased)
            {
                return;
            }

            if (other.TryGetComponent(out TargetStar star))
            {
                Vector2 hitPosition = other.ClosestPoint(_rb.position);
                star.AbsorbAsteroid(_massScore, hitPosition);
                ReleaseToPool();
            }
        }

        /// <summary>
        /// 발사체가 반환될 소속 오브젝트 풀을 지정합니다.
        /// </summary>
        public void SetPool(IObjectPool<AsteroidProjectile> pool)
        {
            _pool = pool;
        }

        /// <summary>
        /// 풀에서 꺼낸 운석을 지정된 위치, 초기 속도, 질량 점수로 초기화하여 발사합니다.
        /// </summary>
        public void Launch(Vector2 spawnPosition, Vector2 initialVelocity, float massScore)
        {
            EnsureInitialized();

            _massScore = Mathf.Max(0.1f, massScore);
            _elapsedLifetime = 0f;
            _isReleased = false;

            Vector3 worldPosition = _cachedTransform.position;
            worldPosition.x = spawnPosition.x;
            worldPosition.y = spawnPosition.y;
            _cachedTransform.position = worldPosition;

            if (initialVelocity.sqrMagnitude > MinVelocitySqrEpsilon)
            {
                float initialAngle = Mathf.Atan2(initialVelocity.y, initialVelocity.x) * Mathf.Rad2Deg + _rotationOffsetDegrees;
                _cachedTransform.rotation = Quaternion.Euler(0f, 0f, initialAngle);
            }

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            // 활성화 직후 물리 위치 및 속도 동기화
            _rb.position = spawnPosition;
            _rb.linearVelocity = initialVelocity;
            _rb.angularVelocity = 0f;
            _rb.WakeUp();

            if (_trailRenderer != null)
            {
                _trailRenderer.Clear();
                _trailRenderer.emitting = true;
            }
        }

        private void EnsureInitialized()
        {
            if (_isInitialized)
            {
                return;
            }

            _cachedTransform = transform;
            _rb = GetComponent<Rigidbody2D>();
            TryGetComponent(out _trailRenderer);
            ConfigureRigidbody();
            CacheSquaredBounds();
            _isInitialized = true;
        }

        private void ConfigureRigidbody()
        {
            if (_rb == null)
            {
                return;
            }

            _rb.bodyType = RigidbodyType2D.Dynamic;
            _rb.gravityScale = 0f;
            _rb.linearDamping = 0f;
            _rb.angularDamping = 0f;
            _rb.freezeRotation = true;
            _rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        private void CacheSquaredBounds()
        {
            _outOfBoundsSqrRadius = _outOfBoundsRadius * _outOfBoundsRadius;
        }

        /// <summary>
        /// 운석을 즉시 오브젝트 풀로 반환하고 물리 속도를 초기화합니다.
        /// </summary>
        public void ReleaseToPool()
        {
            if (_isReleased)
            {
                return;
            }

            _isReleased = true;

            if (_trailRenderer != null)
            {
                _trailRenderer.emitting = false;
                _trailRenderer.Clear();
            }

            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
                _rb.angularVelocity = 0f;
            }

            if (_pool != null)
            {
                _pool.Release(this);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _maxLifetime = Mathf.Max(0.1f, _maxLifetime);
            _outOfBoundsRadius = Mathf.Max(1f, _outOfBoundsRadius);
            _rotationLerpSpeed = Mathf.Max(0f, _rotationLerpSpeed);
            _massScore = Mathf.Max(0.1f, _massScore);
            CacheSquaredBounds();
        }
#endif
    }
}
