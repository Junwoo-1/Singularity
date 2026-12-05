using System;
using System.Collections.Generic;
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
        private const int MaxSwingByMultiplier = 5;
        private const int InitialGrazedPlanetCapacity = 8;

        [Header("수명 및 이탈 판정 설정")]
        [Tooltip("발사 후 최대 생존 시간(초). 초과 시 자동으로 풀에 반환됩니다.")]
        [SerializeField, Min(0.1f)] private float _maxLifetime = 9f;

        [Tooltip("월드 원점(0, 0) 기준 최대 이탈 반경. 이 거리를 벗어나면 자동으로 풀에 반환됩니다.")]
        [SerializeField, Min(1f)] private float _outOfBoundsRadius = 22f;

        [Header("비행 연출 설정")]
        [Tooltip("이동 속도 방향을 향해 부드럽게 회전하는 보간 속도")]
        [SerializeField, Min(0f)] private float _rotationLerpSpeed = 15f;

        [Tooltip("스프라이트 기본 방향에 따른 각도 오프셋 (도 단위, +X 기준 0도 / +Y 스프라이트는 -90도)")]
        [SerializeField] private float _rotationOffsetDegrees = 0f;

        [Header("기본 스펙")]
        [Tooltip("별에 흡수될 때 전달되는 기본 질량 점수 (스폰 시 덮어씌워짐)")]
        [SerializeField, Min(0.1f)] private float _massScore = 10f;

        [Header("스윙바이(Swing-by) 가속 및 고에너지 트레일 설정")]
        [Tooltip("스윙바이 발동 시 현재 이동 속도에 곱해질 가속 배율 (기본 1.08 = 8% 가속)")]
        [SerializeField, Min(1f)] private float _swingBySpeedBoost = 1.08f;

        [Tooltip("스윙바이 2~3배수 발동 시 트레일 시작 색상 (황금빛)")]
        [SerializeField] private Color _swingByGoldHeadColor = new Color(1f, 0.90f, 0.35f, 0.95f);

        [Tooltip("스윙바이 2~3배수 발동 시 트레일 꼬리 끝 색상")]
        [SerializeField] private Color _swingByGoldTailColor = new Color(1f, 0.56f, 0.12f, 0f);

        [Tooltip("스윙바이 4~5배수 발동 시 트레일 시작 색상 (청백색 고에너지)")]
        [SerializeField] private Color _swingByOverdriveHeadColor = new Color(0.88f, 0.98f, 1f, 1f);

        [Tooltip("스윙바이 4~5배수 발동 시 트레일 꼬리 끝 색상")]
        [SerializeField] private Color _swingByOverdriveTailColor = new Color(0.28f, 0.86f, 1f, 0f);

        private readonly List<int> _grazedPlanetIds = new List<int>(InitialGrazedPlanetCapacity);

        private Transform _cachedTransform;
        private Rigidbody2D _rb;
        private TrailRenderer _trailRenderer;
        private Gradient _defaultTrailGradient;
        private Gradient _swingByGoldGradient;
        private Gradient _swingByOverdriveGradient;
        private IObjectPool<AsteroidProjectile> _pool;
        private float _elapsedLifetime;
        private float _outOfBoundsSqrRadius;
        private int _currentMultiplier = 1;
        private bool _isReleased = true;
        private bool _isInitialized;

        /// <summary>운석이 행성 스윙바이 반경에 진입할 때 (발동 월드 좌표, 현재 배수)를 전달합니다.</summary>
        public static event Action<Vector2, int> OnSwingByTriggered;

        /// <summary>현재 운석이 지닌 기본 질량 점수</summary>
        public float MassScore => _massScore;

        /// <summary>현재 비행 중 누적된 스윙바이 점수 배수 (기본 1 ~ 최대 5)</summary>
        public int CurrentMultiplier => _currentMultiplier;

        /// <summary>이미 오브젝트 풀로 반환된 상태인지 여부</summary>
        public bool IsReleased => _isReleased;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticEvents()
        {
            OnSwingByTriggered = null;
        }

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

            // TrajectoryPredictor와 동일한 GravitySimulator 단일 진실 공급원 적분(중력 + 접선 에너지 감쇠) 유지
            _rb.linearVelocity = GravitySimulator.IntegrateVelocity(
                currentPosition,
                _rb.linearVelocity,
                Time.fixedDeltaTime);

            // 공전 행성 근접 스윙바이(Swing-by) 감지 및 가속·배수 누적 (Zero-GC)
            EvaluateSwingByProximity(currentPosition);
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
                star.AbsorbAsteroid(_massScore, hitPosition, _currentMultiplier);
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
            _currentMultiplier = 1;
            _grazedPlanetIds.Clear();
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
                if (_defaultTrailGradient != null)
                {
                    _trailRenderer.colorGradient = _defaultTrailGradient;
                }

                _trailRenderer.Clear();
                _trailRenderer.emitting = true;
            }
        }

        private void EvaluateSwingByProximity(Vector2 currentPosition)
        {
            if (_currentMultiplier >= MaxSwingByMultiplier)
            {
                return;
            }

            IReadOnlyList<GravitySource> sources = GravitySimulator.ActiveSources;
            int sourceCount = sources.Count;

            for (int i = 0; i < sourceCount; i++)
            {
                GravitySource source = sources[i];
                if (source == null || !source.isActiveAndEnabled)
                {
                    continue;
                }

                OrbitingPlanet planet = source.OrbitingPlanet;
                if (planet == null || !planet.isActiveAndEnabled)
                {
                    continue;
                }

                int planetId = planet.PlanetId;
                if (HasGrazedPlanet(planetId))
                {
                    continue;
                }

                Vector2 toPlanet = planet.Position - currentPosition;
                float sqrDistance = toPlanet.sqrMagnitude;
                float swingByRadius = planet.SwingByRadius;
                float collisionRadius = planet.CollisionWorldRadius;

                if (sqrDistance <= collisionRadius * collisionRadius || sqrDistance > swingByRadius * swingByRadius)
                {
                    continue;
                }

                _grazedPlanetIds.Add(planetId);
                _currentMultiplier = Mathf.Min(_currentMultiplier + 1, MaxSwingByMultiplier);

                if (_swingBySpeedBoost > 1f)
                {
                    _rb.linearVelocity *= _swingBySpeedBoost;
                }

                ApplySwingByTrailColor(_currentMultiplier);
                planet.NotifySwingByTriggered(currentPosition, _currentMultiplier);
                OnSwingByTriggered?.Invoke(currentPosition, _currentMultiplier);

                if (_currentMultiplier >= MaxSwingByMultiplier)
                {
                    return;
                }
            }
        }

        private bool HasGrazedPlanet(int planetId)
        {
            for (int i = 0; i < _grazedPlanetIds.Count; i++)
            {
                if (_grazedPlanetIds[i] == planetId)
                {
                    return true;
                }
            }

            return false;
        }

        private void ApplySwingByTrailColor(int multiplier)
        {
            if (_trailRenderer == null)
            {
                return;
            }

            if (multiplier >= 4 && _swingByOverdriveGradient != null)
            {
                _trailRenderer.colorGradient = _swingByOverdriveGradient;
            }
            else if (multiplier >= 2 && _swingByGoldGradient != null)
            {
                _trailRenderer.colorGradient = _swingByGoldGradient;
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
            if (TryGetComponent(out _trailRenderer))
            {
                _defaultTrailGradient = _trailRenderer.colorGradient;
            }

            RebuildSwingByGradients();
            ConfigureRigidbody();
            CacheSquaredBounds();
            _isInitialized = true;
        }

        private void RebuildSwingByGradients()
        {
            _swingByGoldGradient = BuildTwoPointGradient(_swingByGoldHeadColor, _swingByGoldTailColor);
            _swingByOverdriveGradient = BuildTwoPointGradient(_swingByOverdriveHeadColor, _swingByOverdriveTailColor);
        }

        private static Gradient BuildTwoPointGradient(Color headColor, Color tailColor)
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(headColor, 0f),
                    new GradientColorKey(tailColor, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(headColor.a, 0f),
                    new GradientAlphaKey(tailColor.a, 1f)
                });
            return gradient;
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
            _currentMultiplier = 1;
            _grazedPlanetIds.Clear();

            if (_trailRenderer != null)
            {
                _trailRenderer.emitting = false;
                _trailRenderer.Clear();
                if (_defaultTrailGradient != null)
                {
                    _trailRenderer.colorGradient = _defaultTrailGradient;
                }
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
            _swingBySpeedBoost = Mathf.Max(1f, _swingBySpeedBoost);
            CacheSquaredBounds();

            if (Application.isPlaying)
            {
                RebuildSwingByGradients();
            }
        }
#endif
    }
}
