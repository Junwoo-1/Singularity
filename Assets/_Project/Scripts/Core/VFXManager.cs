using System.Collections.Generic;
using StarForger.Celestial;
using StarForger.Celestial.Gimmicks;
using StarForger.Data;
using StarForger.Gameplay;
using UnityEngine;
using UnityEngine.Pool;

namespace StarForger.Core
{
    /// <summary>
    /// TargetStar, OrbitingPlanet, GameManager의 충돌·진화 이벤트를 구독해
    /// 별 흡수, 행성 파편, 별 진화(초신성) 3종 파티클을 ObjectPool 기반으로 스폰하는 VFX 매니저입니다.
    /// </summary>
    public class VFXManager : MonoBehaviour
    {
        private sealed class VfxPoolChannel
        {
            private readonly PooledVFX _prefab;
            private readonly Transform _container;
            private readonly List<PooledVFX> _activeList = new List<PooledVFX>(16);
            private ObjectPool<PooledVFX> _pool;
            private bool _isClearing;
            private bool _isDisposed;

            public VfxPoolChannel(
                PooledVFX prefab,
                Transform container,
                int defaultCapacity,
                int maxSize,
                bool collectionCheck)
            {
                _prefab = prefab;
                _container = container;

                if (_prefab == null)
                {
                    return;
                }

                _pool = new ObjectPool<PooledVFX>(
                    createFunc: CreateInstance,
                    actionOnGet: OnGetInstance,
                    actionOnRelease: OnReleaseInstance,
                    actionOnDestroy: OnDestroyInstance,
                    collectionCheck: collectionCheck,
                    defaultCapacity: defaultCapacity,
                    maxSize: maxSize);
            }

            public void Spawn(Vector2 position, Color tintColor, float scaleMultiplier)
            {
                if (_pool == null || _isDisposed)
                {
                    return;
                }

                PooledVFX vfx = _pool.Get();
                if (vfx != null)
                {
                    vfx.Play(position, tintColor, scaleMultiplier);
                }
            }

            public void ClearActive()
            {
                if (_activeList.Count == 0)
                {
                    return;
                }

                _isClearing = true;
                try
                {
                    while (_activeList.Count > 0)
                    {
                        int lastIndex = _activeList.Count - 1;
                        PooledVFX vfx = _activeList[lastIndex];
                        _activeList.RemoveAt(lastIndex);

                        if (vfx != null)
                        {
                            if (_isDisposed)
                            {
                                vfx.SetPool(null);
                            }

                            vfx.ReleaseToPool();
                        }
                    }
                }
                finally
                {
                    _isClearing = false;
                }
            }

            public void Dispose()
            {
                _isDisposed = true;
                ClearActive();
                _pool?.Dispose();
                _pool = null;
            }

            private PooledVFX CreateInstance()
            {
                PooledVFX instance = Object.Instantiate(_prefab, _container);
                instance.SetPool(_pool);
                instance.gameObject.SetActive(false);
                return instance;
            }

            private void OnGetInstance(PooledVFX instance)
            {
                if (instance != null && !_activeList.Contains(instance))
                {
                    _activeList.Add(instance);
                }
            }

            private void OnReleaseInstance(PooledVFX instance)
            {
                if (instance != null)
                {
                    instance.gameObject.SetActive(false);
                    if (!_isClearing)
                    {
                        _activeList.Remove(instance);
                    }
                }
            }

            private void OnDestroyInstance(PooledVFX instance)
            {
                if (instance != null)
                {
                    instance.SetPool(null);
                    Object.Destroy(instance.gameObject);
                }
            }
        }

        [Header("시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("스테이지 클리어 및 스테이지 전환 이벤트를 구독할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Tooltip("동적으로 생성되는 공전 행성 목록을 조회할 StageLoader")]
        [SerializeField] private StageLoader _stageLoader = null;

        [Tooltip("별 흡수 이벤트 및 진화 위치를 조회할 중심 별 TargetStar")]
        [SerializeField] private TargetStar _targetStar = null;

        [Tooltip("스폰된 파티클 오브젝트들을 정리할 부모 Transform (비워 두면 현재 오브젝트 사용)")]
        [SerializeField] private Transform _vfxContainer = null;

        [Header("VFX 프리팹 3종 (미할당 항목은 에러 없이 생략됨)")]
        [Tooltip("운석이 중심 별에 흡수될 때 충돌 지점에서 별 색상으로 터지는 파티클 프리팹")]
        [SerializeField] private PooledVFX _starAbsorbVfxPrefab = null;

        [Tooltip("운석이 공전 행성에 막혀 파괴될 때 충돌 지점에서 행성 색상으로 흩어지는 파편 프리팹")]
        [SerializeField] private PooledVFX _planetHitVfxPrefab = null;

        [Tooltip("스테이지 클리어(별 진화 성공) 시 중심 별 위치에서 퍼져나가는 초신성/충격파 프리팹")]
        [SerializeField] private PooledVFX _starEvolutionVfxPrefab = null;

        [Header("이펙트 스케일 및 풀링 설정")]
        [Tooltip("별 흡수 파티클 재생 크기 배율")]
        [SerializeField, Min(0.1f)] private float _starAbsorbScale = 1f;

        [Tooltip("스윙바이 콤보 배수(+1당) 별 흡수 파티클 크기 추가 증가 비율")]
        [SerializeField, Min(0f)] private float _comboVfxScaleStep = 0.25f;

        [Tooltip("스윙바이 발동 시 행성 근접 지점에 터질 보조 스파크 크기 배율")]
        [SerializeField, Min(0.1f)] private float _swingBySparkScale = 0.65f;

        [Tooltip("스윙바이 발동 시 보조 스파크에 적용할 황금빛 색상")]
        [SerializeField] private Color _swingBySparkColor = new Color(1f, 0.88f, 0.35f, 1f);

        [Tooltip("행성 충돌 파티클 재생 크기 배율")]
        [SerializeField, Min(0.1f)] private float _planetHitScale = 1f;

        [Tooltip("별 진화 초신성 파티클 재생 크기 배율")]
        [SerializeField, Min(0.1f)] private float _starEvolutionScale = 1.6f;

        [Tooltip("각 이펙트 풀의 초기 기본 용량")]
        [SerializeField, Min(1)] private int _defaultPoolCapacity = 8;

        [Tooltip("각 이펙트 풀에 유지할 최대 비활성 인스턴스 개수")]
        [SerializeField, Min(1)] private int _maxPoolSize = 24;

        [Tooltip("풀 중복 반환 여부를 검사할지 여부")]
        [SerializeField] private bool _collectionCheck = true;

        private readonly HashSet<OrbitingPlanet> _subscribedPlanets = new HashSet<OrbitingPlanet>();
        private readonly List<OrbitingPlanet> _subscribedPlanetList = new List<OrbitingPlanet>(16);

        private VfxPoolChannel _starAbsorbPool;
        private VfxPoolChannel _planetHitPool;
        private VfxPoolChannel _starEvolutionPool;

        private void Awake()
        {
            ResolveReferences();

            _starAbsorbPool = new VfxPoolChannel(
                _starAbsorbVfxPrefab,
                _vfxContainer,
                _defaultPoolCapacity,
                _maxPoolSize,
                _collectionCheck);

            _planetHitPool = new VfxPoolChannel(
                _planetHitVfxPrefab,
                _vfxContainer,
                _defaultPoolCapacity,
                _maxPoolSize,
                _collectionCheck);

            _starEvolutionPool = new VfxPoolChannel(
                _starEvolutionVfxPrefab,
                _vfxContainer,
                Mathf.Max(2, _defaultPoolCapacity / 2),
                Mathf.Max(4, _maxPoolSize / 2),
                _collectionCheck);
        }

        private void OnEnable()
        {
            ResolveReferences();

            if (_targetStar != null)
            {
                _targetStar.OnStarImpact += HandleStarImpact;
            }

            if (_gameManager != null)
            {
                _gameManager.OnStageLoaded += HandleStageLoaded;
                _gameManager.OnGameStateChanged += HandleGameStateChanged;
            }

            AsteroidProjectile.OnSwingByTriggered += HandleSwingByTriggered;
            ArcShieldGimmick.OnShieldBlocked += HandleHazardVfxImpact;
            BlackHoleGimmick.OnBlackHoleSwallowed += HandleHazardVfxImpact;
            WormholeGimmick.OnWormholeTeleported += HandleWormholeTeleported;
            SyncPlanetSubscriptions();
        }

        private void OnDisable()
        {
            AsteroidProjectile.OnSwingByTriggered -= HandleSwingByTriggered;
            ArcShieldGimmick.OnShieldBlocked -= HandleHazardVfxImpact;
            BlackHoleGimmick.OnBlackHoleSwallowed -= HandleHazardVfxImpact;
            WormholeGimmick.OnWormholeTeleported -= HandleWormholeTeleported;

            if (_targetStar != null)
            {
                _targetStar.OnStarImpact -= HandleStarImpact;
            }

            if (_gameManager != null)
            {
                _gameManager.OnStageLoaded -= HandleStageLoaded;
                _gameManager.OnGameStateChanged -= HandleGameStateChanged;
            }

            UnsubscribeAllPlanets();
            ClearAllActiveVFX();
        }

        private void Start()
        {
            SyncPlanetSubscriptions();
        }

        private void OnDestroy()
        {
            UnsubscribeAllPlanets();
            _starAbsorbPool?.Dispose();
            _planetHitPool?.Dispose();
            _starEvolutionPool?.Dispose();
        }

        /// <summary>
        /// 지정된 위치, 색상 및 스윙바이 배수로 별 흡수 파티클을 재생합니다.
        /// </summary>
        public void PlayStarAbsorbVFX(Vector2 position, Color starColor, int multiplier = 1)
        {
            int bonusStacks = Mathf.Clamp(multiplier - 1, 0, 4);
            float scaled = _starAbsorbScale * (1f + (bonusStacks * _comboVfxScaleStep));
            _starAbsorbPool?.Spawn(position, starColor, scaled);
        }

        /// <summary>
        /// 지정된 위치와 색상으로 행성 충돌 파편 파티클을 재생합니다.
        /// </summary>
        public void PlayPlanetHitVFX(Vector2 position, Color planetColor)
        {
            _planetHitPool?.Spawn(position, planetColor, _planetHitScale);
        }

        /// <summary>
        /// 지정된 위치와 색상으로 별 진화 초신성 파티클을 재생합니다.
        /// </summary>
        public void PlayStarEvolutionVFX(Vector2 position, Color starColor)
        {
            _starEvolutionPool?.Spawn(position, starColor, _starEvolutionScale);
        }

        /// <summary>
        /// 현재 재생 중인 모든 파티클을 즉시 풀로 회수합니다.
        /// </summary>
        public void ClearAllActiveVFX()
        {
            _starAbsorbPool?.ClearActive();
            _planetHitPool?.ClearActive();
            _starEvolutionPool?.ClearActive();
        }

        private void ResolveReferences()
        {
            if (_gameManager == null)
            {
                _gameManager = FindFirstObjectByType<GameManager>();
            }

            if (_stageLoader == null)
            {
                _stageLoader = FindFirstObjectByType<StageLoader>();
            }

            if (_targetStar == null)
            {
                _targetStar = FindFirstObjectByType<TargetStar>();
            }

            if (_vfxContainer == null)
            {
                _vfxContainer = transform;
            }
        }

        private void HandleStageLoaded(StarStageData _, int __)
        {
            ClearAllActiveVFX();
            UnsubscribeAllPlanets();
            SyncPlanetSubscriptions();
        }

        private void HandleStarImpact(Vector2 hitPosition, Color starColor, int multiplier)
        {
            PlayStarAbsorbVFX(hitPosition, starColor, multiplier);
        }

        private void HandleSwingByTriggered(Vector2 grazePosition, int multiplier)
        {
            float sparkScale = _swingBySparkScale * (1f + Mathf.Clamp(multiplier - 2, 0, 3) * 0.12f);
            _starAbsorbPool?.Spawn(grazePosition, _swingBySparkColor, sparkScale);
        }

        private void HandlePlanetImpact(Vector2 hitPosition, Color planetColor)
        {
            PlayPlanetHitVFX(hitPosition, planetColor);
        }

        private void HandleHazardVfxImpact(Vector2 hitPosition, Color accentColor)
        {
            PlayPlanetHitVFX(hitPosition, accentColor);
        }

        private void HandleWormholeTeleported(Vector2 enterPos, Vector2 exitPos, Color enterColor, Color exitColor)
        {
            _starAbsorbPool?.Spawn(enterPos, enterColor, _swingBySparkScale * 1.1f);
            _starAbsorbPool?.Spawn(exitPos, exitColor, _swingBySparkScale * 1.25f);
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state != GameState.StageClear)
            {
                return;
            }

            Vector2 center = _targetStar != null ? _targetStar.Position : Vector2.zero;
            Color color = _targetStar != null ? _targetStar.StarColor : Color.white;
            PlayStarEvolutionVFX(center, color);
        }

        private void SyncPlanetSubscriptions()
        {
            if (_stageLoader != null)
            {
                IReadOnlyList<OrbitingPlanet> activePlanets = _stageLoader.ActivePlanets;
                for (int i = 0; i < activePlanets.Count; i++)
                {
                    SubscribePlanet(activePlanets[i]);
                }
            }
            else
            {
                OrbitingPlanet[] scenePlanets = FindObjectsByType<OrbitingPlanet>(FindObjectsSortMode.None);
                for (int i = 0; i < scenePlanets.Length; i++)
                {
                    SubscribePlanet(scenePlanets[i]);
                }
            }
        }

        private void SubscribePlanet(OrbitingPlanet planet)
        {
            if (planet == null || !_subscribedPlanets.Add(planet))
            {
                return;
            }

            planet.OnPlanetImpact += HandlePlanetImpact;
            _subscribedPlanetList.Add(planet);
        }

        private void UnsubscribeAllPlanets()
        {
            for (int i = 0; i < _subscribedPlanetList.Count; i++)
            {
                OrbitingPlanet planet = _subscribedPlanetList[i];
                if (planet != null)
                {
                    planet.OnPlanetImpact -= HandlePlanetImpact;
                }
            }

            _subscribedPlanetList.Clear();
            _subscribedPlanets.Clear();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _starAbsorbScale = Mathf.Max(0.1f, _starAbsorbScale);
            _comboVfxScaleStep = Mathf.Max(0f, _comboVfxScaleStep);
            _swingBySparkScale = Mathf.Max(0.1f, _swingBySparkScale);
            _planetHitScale = Mathf.Max(0.1f, _planetHitScale);
            _starEvolutionScale = Mathf.Max(0.1f, _starEvolutionScale);
            _defaultPoolCapacity = Mathf.Max(1, _defaultPoolCapacity);
            _maxPoolSize = Mathf.Max(_defaultPoolCapacity, _maxPoolSize);
        }
#endif
    }
}
