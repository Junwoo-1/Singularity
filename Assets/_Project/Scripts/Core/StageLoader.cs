using System.Collections.Generic;
using StarForger.Celestial;
using StarForger.Data;
using StarForger.Gameplay;
using UnityEngine;

namespace StarForger.Core
{
    /// <summary>
    /// StageDatabase와 OrbitingPlanet 프리팹을 기반으로 스테이지별 별/중력/행성 배치를 동적으로 구성하는 로더입니다.
    /// 생성된 공전 행성 인스턴스들을 비활성화 풀링으로 재사용하여 GC 할당을 최소화합니다.
    /// </summary>
    public class StageLoader : MonoBehaviour
    {
        [Header("데이터 및 프리팹 참조")]
        [Tooltip("전체 스테이지 목록을 보유한 StageDatabase 에셋")]
        [SerializeField] private StageDatabase _stageDatabase = null;

        [Tooltip("스테이지마다 동적으로 배치할 공전 행성(OrbitingPlanet) 프리팹")]
        [SerializeField] private OrbitingPlanet _planetPrefab = null;

        [Tooltip("스폰된 공전 행성들을 정리할 부모 Transform (비워 두면 현재 오브젝트 하위에 배치)")]
        [SerializeField] private Transform _planetContainer = null;

        [Header("씬 핵심 오브젝트 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("스테이지 데이터를 적용할 중심 별 TargetStar")]
        [SerializeField] private TargetStar _targetStar = null;

        [Tooltip("스테이지 로드 후 탄약 및 플레이 상태를 초기화할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Tooltip("스테이지별 동적 발사대 모드를 적용할 SlingshotController (비워 두면 자동 탐색)")]
        [SerializeField] private SlingshotController _slingshotController = null;

        private readonly List<OrbitingPlanet> _planetPool = new List<OrbitingPlanet>(8);
        private readonly List<OrbitingPlanet> _activePlanets = new List<OrbitingPlanet>(8);

        /// <summary>연결된 StageDatabase 에셋</summary>
        public StageDatabase Database => _stageDatabase;

        /// <summary>등록된 전체 스테이지 수</summary>
        public int TotalStages => _stageDatabase != null ? _stageDatabase.TotalStages : 0;

        /// <summary>유효한 StageDatabase가 연결되어 있는지 여부 (null 제외 1개 이상)</summary>
        public bool HasDatabase => _stageDatabase != null && _stageDatabase.ValidStageCount > 0;

        /// <summary>현재 스테이지에 활성화되어 공전 중인 행성 목록 (읽기 전용)</summary>
        public IReadOnlyList<OrbitingPlanet> ActivePlanets => _activePlanets;

        /// <summary>요청한 인덱스에 가장 가까운 유효 스테이지 인덱스를 반환합니다.</summary>
        public bool TryGetValidStageIndex(int requestedIndex, out int validIndex)
        {
            validIndex = -1;
            return _stageDatabase != null && _stageDatabase.TryGetValidStageIndex(requestedIndex, out validIndex);
        }

        /// <summary>현재 인덱스 이후의 다음 유효 스테이지 인덱스를 반환합니다. (끝이면 처음으로 순환)</summary>
        public bool TryGetNextValidStageIndex(int currentIndex, out int nextValidIndex)
        {
            nextValidIndex = -1;
            return _stageDatabase != null && _stageDatabase.TryGetNextValidStageIndex(currentIndex, out nextValidIndex);
        }

        /// <summary>현재 인덱스 뒤에 유효한 스테이지가 남아 있는지 여부를 반환합니다.</summary>
        public bool HasValidStageAfter(int currentIndex)
        {
            return _stageDatabase != null && _stageDatabase.HasValidStageAfter(currentIndex);
        }

        private void Awake()
        {
            ResolveReferences();
        }

        /// <summary>
        /// 지정한 인덱스의 스테이지 데이터를 읽어 씬(중심 별, 공전 행성, 게임 매니저)을 동적으로 구성합니다.
        /// </summary>
        public bool LoadStage(int stageIndex)
        {
            ResolveReferences();

            if (_stageDatabase == null)
            {
                Debug.LogError($"[{nameof(StageLoader)}] _stageDatabase가 할당되지 않았습니다.", this);
                return false;
            }

            if (!_stageDatabase.TryGetValidStageIndex(stageIndex, out int resolvedIndex))
            {
                Debug.LogError($"[{nameof(StageLoader)}] 로드할 수 있는 유효한 스테이지가 없습니다. 요청 인덱스: {stageIndex}", this);
                return false;
            }

            StarStageData stageData = _stageDatabase.GetStage(resolvedIndex);
            if (stageData == null)
            {
                Debug.LogError($"[{nameof(StageLoader)}] 유효하지 않은 스테이지 인덱스입니다: {resolvedIndex}", this);
                return false;
            }

            // 이전 스테이지의 공전 행성들을 먼저 비활성화하여 GravitySimulator에서 자동 해제
            DeactivateAllPlanets();

            // 중심 별 및 중력원 설정 적용
            ApplyStarConfiguration(stageData);

            // 스테이지 설정에 맞게 공전 행성 풀에서 활성화 및 초기화
            SpawnConfiguredPlanets(stageData);

            // 스테이지 설정에 맞게 동적 발사대(FixedCenter / ShiftOnShot / PendulumOrbit) 구성
            if (_slingshotController != null)
            {
                _slingshotController.ConfigureLaunchOrigin(
                    stageData.launchOriginMode,
                    stageData.launchArcHalfAngle,
                    _targetStar != null ? _targetStar.transform : null);
            }

            // GameManager 탄약 및 상태 초기화
            if (_gameManager != null)
            {
                _gameManager.InitializeStageGameplay(resolvedIndex, stageData);
            }

            return true;
        }

        private void ResolveReferences()
        {
            if (_targetStar == null)
            {
                _targetStar = FindFirstObjectByType<TargetStar>();
            }

            if (_gameManager == null)
            {
                _gameManager = FindFirstObjectByType<GameManager>();
            }

            if (_slingshotController == null)
            {
                _slingshotController = FindFirstObjectByType<SlingshotController>();
            }

            if (_planetContainer == null)
            {
                _planetContainer = transform;
            }
        }

        private void DeactivateAllPlanets()
        {
            for (int i = 0; i < _planetPool.Count; i++)
            {
                OrbitingPlanet planet = _planetPool[i];
                if (planet != null && planet.gameObject.activeSelf)
                {
                    planet.gameObject.SetActive(false);
                }
            }

            _activePlanets.Clear();
        }

        private void ApplyStarConfiguration(StarStageData stageData)
        {
            if (_targetStar == null)
            {
                Debug.LogError($"[{nameof(StageLoader)}] TargetStar 참조를 찾을 수 없습니다.", this);
                return;
            }

            StarArchetypeData archetype = stageData.archetype;
            float baseScale = archetype != null ? archetype.defaultBaseScale : 1f;
            Sprite starSprite = archetype != null ? archetype.starSprite : null;
            Color starColor = archetype != null ? archetype.starTintColor : Color.white;

            _targetStar.Configure(stageData.targetMassScore, baseScale, starSprite, starColor);

            if (_targetStar.GravitySource != null)
            {
                float minDistance = Mathf.Max(0.2f, baseScale * 0.45f);
                _targetStar.GravitySource.Configure(
                    stageData.starGravityStrength,
                    stageData.starInfluenceRadius,
                    minDistance);
            }
        }

        private void SpawnConfiguredPlanets(StarStageData stageData)
        {
            List<PlanetOrbitConfig> configs = stageData.planets;
            if (configs == null || configs.Count == 0)
            {
                return;
            }

            if (_planetPrefab == null)
            {
                Debug.LogError($"[{nameof(StageLoader)}] _planetPrefab이 할당되지 않아 공전 행성을 생성할 수 없습니다.", this);
                return;
            }

            Transform orbitCenter = _targetStar != null ? _targetStar.transform : null;

            for (int i = 0; i < configs.Count; i++)
            {
                OrbitingPlanet planet = GetOrCreatePlanet(i);
                planet.Configure(configs[i], orbitCenter);

                // 비활성화 상태였던 행성을 활성화하면 GravitySource.OnEnable이 GravitySimulator에 자동 등록
                if (!planet.gameObject.activeSelf)
                {
                    planet.gameObject.SetActive(true);
                }

                _activePlanets.Add(planet);
            }
        }

        private OrbitingPlanet GetOrCreatePlanet(int poolIndex)
        {
            if (poolIndex < _planetPool.Count)
            {
                OrbitingPlanet existing = _planetPool[poolIndex];
                if (existing != null)
                {
                    return existing;
                }

                OrbitingPlanet recreated = CreatePlanetInstance();
                _planetPool[poolIndex] = recreated;
                return recreated;
            }

            OrbitingPlanet created = CreatePlanetInstance();
            _planetPool.Add(created);
            return created;
        }

        private OrbitingPlanet CreatePlanetInstance()
        {
            OrbitingPlanet instance = Instantiate(_planetPrefab, _planetContainer);
            instance.gameObject.SetActive(false);
            return instance;
        }
    }
}
