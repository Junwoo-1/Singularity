using System;
using System.Collections.Generic;
using StarForger.Celestial;
using StarForger.Celestial.Gimmicks;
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

        [Tooltip("FullOrbit 모드 시 360° 공전 카메라를 제어할 OrbitalCameraController (선택 사항, 비워 두면 자동 탐색)")]
        [SerializeField] private OrbitalCameraController _orbitalCameraController = null;

        [Header("패치 3 — 4대 특수 천체 기믹 참조 (비워 두면 런타임에 1회 자동 생성)")]
        [Tooltip("gimmickTag == 'ArcShield' 스테이지에서 활성화될 아크 실드 기믹")]
        [SerializeField] private ArcShieldGimmick _arcShieldGimmick = null;

        [Tooltip("gimmickTag == 'BinaryStar' 스테이지에서 활성화될 쌍성계 기믹")]
        [SerializeField] private BinaryStarGimmick _binaryStarGimmick = null;

        [Tooltip("gimmickTag == 'BlackHole' 스테이지에서 활성화될 블랙홀 기믹")]
        [SerializeField] private BlackHoleGimmick _blackHoleGimmick = null;

        [Tooltip("gimmickTag == 'Wormhole' 스테이지에서 활성화될 웜홀 포털 기믹")]
        [SerializeField] private WormholeGimmick _wormholeGimmick = null;

        private readonly List<OrbitingPlanet> _planetPool = new List<OrbitingPlanet>(8);
        private readonly List<OrbitingPlanet> _activePlanets = new List<OrbitingPlanet>(8);

        private Transform _barycenterAnchor;
        private Vector3 _starHomePosition = new Vector3(0f, 1.6f, 0f);
        private bool _hasCachedStarHomePosition;
        private string _activeGimmickTag = "None";

        /// <summary>연결된 StageDatabase 에셋</summary>
        public StageDatabase Database => _stageDatabase;

        /// <summary>등록된 전체 스테이지 수</summary>
        public int TotalStages => _stageDatabase != null ? _stageDatabase.TotalStages : 0;

        /// <summary>유효한 StageDatabase가 연결되어 있는지 여부 (null 제외 1개 이상)</summary>
        public bool HasDatabase => _stageDatabase != null && _stageDatabase.ValidStageCount > 0;

        /// <summary>현재 스테이지에 활성화되어 공전 중인 행성 목록 (읽기 전용)</summary>
        public IReadOnlyList<OrbitingPlanet> ActivePlanets => _activePlanets;

        /// <summary>현재 스테이지에 활성화된 기믹 태그 (None / ArcShield / BinaryStar / BlackHole / Wormhole)</summary>
        public string ActiveGimmickTag => _activeGimmickTag;

        /// <summary>현재 스테이지 중심 별(또는 쌍성계) 고정 무게중심 2D 좌표</summary>
        public Vector2 StageBarycenter => new Vector2(_starHomePosition.x, _starHomePosition.y);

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

        private void OnDestroy()
        {
            DeactivateAllGimmicks();
            _activePlanets.Clear();
            _planetPool.Clear();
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

            // 1. 이전 스테이지 기믹 및 공전 행성 완전 비활성화 (트레일·중력원·주성 위치 원복)
            DeactivateAllGimmicks();
            DeactivateAllPlanets();

            // 2. 중심 별을 고정 무게중심 좌표에 배치하고 아키타입/중력 설정 적용
            RestoreTargetStarToHome();
            ApplyStarConfiguration(stageData);

            // 3. 스테이지 설정에 맞게 공전 행성 풀에서 활성화 및 초기화 (무게중심 기준 공전)
            SpawnConfiguredPlanets(stageData);

            // 4. gimmickTag 기반 4대 특수 천체 기믹 활성화
            ApplyStageGimmick(stageData);

            // 5~6. 동적 발사대 및 궤도 회전 카메라 구성
            ConfigureLaunchOriginAndCamera(stageData, StageBarycenter);

            // 7. GameManager 탄약 및 상태 초기화
            if (_gameManager != null)
            {
                _gameManager.InitializeStageGameplay(resolvedIndex, stageData);
            }

            return true;
        }

        private void ConfigureLaunchOriginAndCamera(StarStageData stageData, Vector2 barycenter)
        {
            if (_slingshotController != null)
            {
                float signedSpeed = stageData.launchOrbitSpeedDeg;
                int orbitDirSign;
                float speedMagnitude;
                if (Mathf.Abs(signedSpeed) > 0.1f)
                {
                    orbitDirSign = signedSpeed >= 0f ? 1 : -1;
                    speedMagnitude = Mathf.Abs(signedSpeed);
                }
                else
                {
                    orbitDirSign = (stageData.stageNumber % 2 == 0) ? 1 : -1;
                    speedMagnitude = 14f + ((stageData.stageNumber % 4) * 2f); // 14° ~ 20°/초 폴백
                }

                float eccentricity = stageData.launchOriginMode == LaunchOriginMode.EllipticalOrbit
                    ? (stageData.launchOrbitEccentricity > 0.01f ? stageData.launchOrbitEccentricity : 0.32f)
                    : 0f;
                float tiltDeg = stageData.launchOriginMode == LaunchOriginMode.EllipticalOrbit
                    ? stageData.launchOrbitTiltDeg
                    : 0f;

                _slingshotController.ConfigureLaunchOrigin(
                    stageData.launchOriginMode,
                    stageData.launchArcHalfAngle,
                    _barycenterAnchor != null ? _barycenterAnchor : (_targetStar != null ? _targetStar.transform : null),
                    useFixedCenterPos: true,
                    fixedCenterPos: barycenter,
                    orbitDirectionSign: orbitDirSign,
                    customFullOrbitSpeedDeg: speedMagnitude,
                    orbitEccentricity: eccentricity,
                    orbitTiltDeg: tiltDeg);
            }

            if (_orbitalCameraController != null)
            {
                float initialAngle = _slingshotController != null ? _slingshotController.CurrentLaunchAngle : 0f;
                _orbitalCameraController.SnapToCurrentModeImmediate(barycenter, stageData.launchOriginMode, initialAngle);
            }
        }

        private void ResolveReferences()
        {
            if (_targetStar == null)
            {
                _targetStar = FindFirstObjectByType<TargetStar>();
            }

            if (!_hasCachedStarHomePosition && _targetStar != null)
            {
                _starHomePosition = _targetStar.transform.position;
                _hasCachedStarHomePosition = true;
            }

            if (_barycenterAnchor == null)
            {
                Transform existingAnchor = transform.Find("StageBarycenterAnchor");
                if (existingAnchor != null)
                {
                    _barycenterAnchor = existingAnchor;
                }
                else
                {
                    GameObject anchorObj = new GameObject("StageBarycenterAnchor");
                    _barycenterAnchor = anchorObj.transform;
                    _barycenterAnchor.SetParent(transform, false);
                }

                _barycenterAnchor.position = _starHomePosition;
            }

            if (_gameManager == null)
            {
                _gameManager = FindFirstObjectByType<GameManager>();
            }

            if (_slingshotController == null)
            {
                _slingshotController = FindFirstObjectByType<SlingshotController>();
            }

            if (_orbitalCameraController == null)
            {
                _orbitalCameraController = FindFirstObjectByType<OrbitalCameraController>(FindObjectsInactive.Include);
            }

            if (_planetContainer == null)
            {
                _planetContainer = transform;
            }

            if (_arcShieldGimmick == null)
            {
                _arcShieldGimmick = GetComponentInChildren<ArcShieldGimmick>(true);
            }

            if (_binaryStarGimmick == null)
            {
                _binaryStarGimmick = GetComponentInChildren<BinaryStarGimmick>(true);
            }

            if (_blackHoleGimmick == null)
            {
                _blackHoleGimmick = GetComponentInChildren<BlackHoleGimmick>(true);
            }

            if (_wormholeGimmick == null)
            {
                _wormholeGimmick = GetComponentInChildren<WormholeGimmick>(true);
            }
        }

        private void RestoreTargetStarToHome()
        {
            if (_targetStar != null && _hasCachedStarHomePosition)
            {
                _targetStar.transform.position = _starHomePosition;
            }

            if (_barycenterAnchor != null && _hasCachedStarHomePosition)
            {
                _barycenterAnchor.position = _starHomePosition;
            }
        }

        private void DeactivateAllGimmicks()
        {
            _activeGimmickTag = "None";

            if (_arcShieldGimmick != null)
            {
                _arcShieldGimmick.Deactivate();
            }

            if (_binaryStarGimmick != null)
            {
                _binaryStarGimmick.Deactivate();
            }

            if (_blackHoleGimmick != null)
            {
                _blackHoleGimmick.Deactivate();
            }

            if (_wormholeGimmick != null)
            {
                _wormholeGimmick.Deactivate();
            }
        }

        private void ApplyStageGimmick(StarStageData stageData)
        {
            string tag = stageData != null && !string.IsNullOrWhiteSpace(stageData.gimmickTag)
                ? stageData.gimmickTag.Trim()
                : "None";
            _activeGimmickTag = tag;

            if (string.Equals(tag, "None", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Vector2 barycenter = StageBarycenter;

            if (string.Equals(tag, "ArcShield", StringComparison.OrdinalIgnoreCase))
            {
                ArcShieldGimmick shield = GetOrCreateGimmick(ref _arcShieldGimmick, "Gimmick_ArcShield");
                float starRadius = _targetStar != null ? _targetStar.CollisionWorldRadius : 0.42f;
                shield.Configure(barycenter, starRadius, stageData);
                return;
            }

            if (string.Equals(tag, "BinaryStar", StringComparison.OrdinalIgnoreCase))
            {
                BinaryStarGimmick binary = GetOrCreateGimmick(ref _binaryStarGimmick, "Gimmick_BinaryStar");
                binary.Configure(_targetStar, barycenter, stageData);
                return;
            }

            if (string.Equals(tag, "BlackHole", StringComparison.OrdinalIgnoreCase))
            {
                BlackHoleGimmick blackHole = GetOrCreateGimmick(ref _blackHoleGimmick, "Gimmick_BlackHole");
                blackHole.Configure(barycenter, stageData, _activePlanets);
                return;
            }

            if (string.Equals(tag, "Wormhole", StringComparison.OrdinalIgnoreCase))
            {
                WormholeGimmick wormhole = GetOrCreateGimmick(ref _wormholeGimmick, "Gimmick_Wormhole");
                wormhole.Configure(barycenter, stageData, _activePlanets);
            }
        }

        private T GetOrCreateGimmick<T>(ref T fieldRef, string objectName) where T : Component
        {
            if (fieldRef != null)
            {
                return fieldRef;
            }

            Transform existing = transform.Find(objectName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(objectName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            fieldRef = go.GetComponent<T>();
            if (fieldRef == null)
            {
                fieldRef = go.AddComponent<T>();
            }

            return fieldRef;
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

            Transform orbitCenter = _barycenterAnchor != null
                ? _barycenterAnchor
                : (_targetStar != null ? _targetStar.transform : null);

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
