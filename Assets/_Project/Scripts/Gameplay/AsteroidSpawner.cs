using System;
using System.Collections.Generic;
using StarForger.Core;
using UnityEngine;
using UnityEngine.Pool;

namespace StarForger.Gameplay
{
    /// <summary>
    /// SlingshotController의 발사 이벤트를 구독하여 ObjectPool 기반으로 운석 발사체를 생성·발사하고,
    /// UpgradeManager의 멀티 샷·질량 스펙 연동 및 비행 중인 활성 운석 전량 소멸 이벤트를 관리합니다.
    /// </summary>
    public class AsteroidSpawner : MonoBehaviour
    {
        private const int MultiShotBufferCapacity = 16;

        [Header("참조 설정")]
        [Tooltip("발사 이벤트를 구독할 SlingshotController (비워 두면 Awake에서 자동 탐색)")]
        [SerializeField] private SlingshotController _slingshotController = null;

        [Tooltip("멀티 샷 수, 확산 각도 및 운석 질량을 조회할 UpgradeManager (비워 두면 Awake에서 자동 탐색)")]
        [SerializeField] private UpgradeManager _upgradeManager = null;

        [Tooltip("운석이 생성되어 발사될 기준 위치 Transform (비워 두면 SlingshotController의 LaunchOrigin 사용)")]
        [SerializeField] private Transform _launchOrigin = null;

        [Tooltip("오브젝트 풀로 관리할 운석 발사체(AsteroidProjectile) 프리팹")]
        [SerializeField] private AsteroidProjectile _asteroidPrefab = null;

        [Tooltip("생성된 운석 인스턴스들을 정리할 부모 Transform (선택 사항)")]
        [SerializeField] private Transform _projectileContainer = null;

        [Header("발사체 및 풀링 설정")]
        [Tooltip("UpgradeManager 미사용 시 적용할 기본 운석 질량 점수")]
        [SerializeField, Min(0.1f)] private float _defaultMassScore = 10f;

        [Tooltip("오브젝트 풀 초기 기본 용량")]
        [SerializeField, Min(1)] private int _defaultPoolCapacity = 10;

        [Tooltip("오브젝트 풀에 유지할 최대 비활성 운석 개수")]
        [SerializeField, Min(1)] private int _maxPoolSize = 30;

        [Tooltip("풀에 동일 오브젝트가 중복 반환되는지 검사할지 여부 (개발 중 안전 검증 권장)")]
        [SerializeField] private bool _collectionCheck = true;

        private readonly List<AsteroidProjectile> _activeProjectiles = new List<AsteroidProjectile>(16);
        private readonly AsteroidProjectile[] _multiShotBuffer = new AsteroidProjectile[MultiShotBufferCapacity];

        private ObjectPool<AsteroidProjectile> _pool;
        private int _activeProjectileCount;
        private float _currentMassScore;
        private bool _isClearingAll;
        private bool _isDisposed;

        /// <summary>현재 화면에 날아가고 있는 활성 운석 개수</summary>
        public int ActiveProjectileCount => _activeProjectileCount;

        /// <summary>현재 스포너가 부여하는 운석 1발당 질량 점수</summary>
        public float CurrentMassScore => _upgradeManager != null ? _upgradeManager.CurrentAsteroidMass : _currentMassScore;

        /// <summary>활성 운석이 모두 소멸하여 풀로 반환되었을 때 호출됩니다.</summary>
        public event Action OnAllProjectilesCleared;

        private void Awake()
        {
            _currentMassScore = _defaultMassScore;

            if (_slingshotController == null)
            {
                _slingshotController = GetComponent<SlingshotController>();
                if (_slingshotController == null)
                {
                    _slingshotController = FindFirstObjectByType<SlingshotController>();
                }
            }

            if (_upgradeManager == null)
            {
                _upgradeManager = FindFirstObjectByType<UpgradeManager>();
            }

            if (_slingshotController == null)
            {
                Debug.LogWarning($"[{nameof(AsteroidSpawner)}] SlingshotController를 찾을 수 없어 운석이 자동 발사되지 않습니다.", this);
            }

            if (_launchOrigin == null && _slingshotController != null)
            {
                _launchOrigin = _slingshotController.LaunchOrigin;
            }

            if (_asteroidPrefab == null)
            {
                Debug.LogError($"[{nameof(AsteroidSpawner)}] _asteroidPrefab이 할당되지 않았습니다.", this);
                return;
            }

            _pool = new ObjectPool<AsteroidProjectile>(
                createFunc: CreateProjectile,
                actionOnGet: OnGetFromPool,
                actionOnRelease: OnReleaseToPool,
                actionOnDestroy: OnDestroyPoolObject,
                collectionCheck: _collectionCheck,
                defaultCapacity: _defaultPoolCapacity,
                maxSize: _maxPoolSize);
        }

        private void OnEnable()
        {
            if (_slingshotController != null)
            {
                _slingshotController.OnLaunched += HandleLaunched;
            }
        }

        private void OnDisable()
        {
            if (_slingshotController != null)
            {
                _slingshotController.OnLaunched -= HandleLaunched;
            }
        }

        private void OnDestroy()
        {
            _isDisposed = true;
            _pool?.Dispose();
            _pool = null;
        }

        /// <summary>
        /// 업그레이드 및 스테이지 설정에 따라 이후 발사될 운석의 기본 질량 점수를 변경합니다.
        /// </summary>
        public void SetMassScore(float massScore)
        {
            _currentMassScore = Mathf.Max(0.1f, massScore);
        }

        /// <summary>
        /// 풀에서 운석 1발을 꺼내 지정된 위치와 속도로 발사합니다.
        /// </summary>
        public AsteroidProjectile SpawnProjectile(Vector2 launchPosition, Vector2 launchVelocity, float massScore)
        {
            if (_pool == null)
            {
                return null;
            }

            AsteroidProjectile projectile = _pool.Get();
            projectile.Launch(launchPosition, launchVelocity, massScore);
            return projectile;
        }

        /// <summary>
        /// 멀티 샷 개수(N)만큼 풀에서 먼저 모두 꺼내 ActiveProjectileCount == N을 보장한 뒤,
        /// 중앙 대칭 확산 각도로 동시에 발사합니다.
        /// </summary>
        public void SpawnMultiShot(
            Vector2 launchPosition,
            Vector2 centerVelocity,
            float massScore,
            int projectileCount,
            float spreadAngleStep)
        {
            if (_pool == null || projectileCount <= 0)
            {
                return;
            }

            int safeCount = Mathf.Min(projectileCount, _multiShotBuffer.Length);

            // 1단계: 모든 발사체를 풀에서 먼저 꺼내어 ActiveProjectileCount가 N이 된 상태를 보장
            for (int i = 0; i < safeCount; i++)
            {
                _multiShotBuffer[i] = _pool.Get();
            }

            // 2단계: 중앙 대칭 각도로 회전시킨 속도를 부여해 동시 비행 시작
            float halfSpan = (safeCount - 1) * 0.5f;
            for (int i = 0; i < safeCount; i++)
            {
                float angleOffset = (i - halfSpan) * spreadAngleStep;
                Vector2 velocity = RotateVector2(centerVelocity, angleOffset);

                AsteroidProjectile projectile = _multiShotBuffer[i];
                _multiShotBuffer[i] = null;

                if (projectile != null)
                {
                    projectile.Launch(launchPosition, velocity, massScore);
                }
            }
        }

        /// <summary>
        /// 현재 비행 중인 모든 활성 운석을 즉시 풀로 반환해 정리합니다. (스테이지 재시작 시 호출)
        /// </summary>
        public void ClearActiveProjectiles()
        {
            if (_activeProjectiles.Count == 0)
            {
                return;
            }

            _isClearingAll = true;
            while (_activeProjectiles.Count > 0)
            {
                int lastIndex = _activeProjectiles.Count - 1;
                AsteroidProjectile projectile = _activeProjectiles[lastIndex];
                _activeProjectiles.RemoveAt(lastIndex);

                if (projectile != null)
                {
                    projectile.ReleaseToPool();
                }
            }

            _activeProjectileCount = 0;
            _isClearingAll = false;
        }

        private void HandleLaunched(Vector2 launchVelocity)
        {
            Vector2 spawnPosition = ResolveLaunchPosition();
            int projectileCount = _upgradeManager != null ? _upgradeManager.CurrentProjectileCount : 1;
            float spreadAngleStep = _upgradeManager != null ? _upgradeManager.SpreadAngleStep : 0f;
            float massScore = _upgradeManager != null ? _upgradeManager.CurrentAsteroidMass : _currentMassScore;

            SpawnMultiShot(spawnPosition, launchVelocity, massScore, projectileCount, spreadAngleStep);
        }

        private Vector2 ResolveLaunchPosition()
        {
            if (_launchOrigin != null)
            {
                return _launchOrigin.position;
            }

            if (_slingshotController != null)
            {
                return _slingshotController.LaunchPosition;
            }

            return transform.position;
        }

        private AsteroidProjectile CreateProjectile()
        {
            AsteroidProjectile projectile = Instantiate(_asteroidPrefab, _projectileContainer);
            projectile.SetPool(_pool);
            projectile.gameObject.SetActive(false);
            return projectile;
        }

        private void OnGetFromPool(AsteroidProjectile projectile)
        {
            if (projectile != null && !_activeProjectiles.Contains(projectile))
            {
                _activeProjectiles.Add(projectile);
            }

            _activeProjectileCount = _activeProjectiles.Count;
        }

        private void OnReleaseToPool(AsteroidProjectile projectile)
        {
            if (projectile != null)
            {
                projectile.gameObject.SetActive(false);
                _activeProjectiles.Remove(projectile);
            }

            _activeProjectileCount = _activeProjectiles.Count;
            if (!_isDisposed && !_isClearingAll && _activeProjectileCount == 0)
            {
                OnAllProjectilesCleared?.Invoke();
            }
        }

        private void OnDestroyPoolObject(AsteroidProjectile projectile)
        {
            if (projectile != null)
            {
                Destroy(projectile.gameObject);
            }
        }

        private static Vector2 RotateVector2(Vector2 vector, float angleDegrees)
        {
            if (Mathf.Approximately(angleDegrees, 0f))
            {
                return vector;
            }

            float radians = angleDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(
                vector.x * cos - vector.y * sin,
                vector.x * sin + vector.y * cos);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _defaultMassScore = Mathf.Max(0.1f, _defaultMassScore);
            _defaultPoolCapacity = Mathf.Max(1, _defaultPoolCapacity);
            _maxPoolSize = Mathf.Max(_defaultPoolCapacity, _maxPoolSize);

            if (Application.isPlaying)
            {
                _currentMassScore = _defaultMassScore;
            }
        }
#endif
    }
}
