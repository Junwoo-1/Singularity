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
    /// 스테이지의 진행 및 승패 상태 열거형입니다.
    /// </summary>
    public enum GameState
    {
        Lobby,
        Playing,
        StageClear,
        StageFail
    }

    /// <summary>
    /// 스테이지 진행 인덱스, 잔여 운석 수, 별 목표 질량 달성 및 전량 소멸 여부를 추적해
    /// 스테이지 승패 상태 머신과 재시작/다음 스테이지 전환을 관리하는 매니저입니다.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("스테이지 기본 설정")]
        [Tooltip("게임 시작 시 최초로 로드할 스테이지 인덱스 (0 = Stage 1)")]
        [SerializeField, Min(0)] private int _initialStageIndex = 0;

        [Tooltip("체크 시 세이브 파일에 기록된 해금 최고 스테이지부터 이어서 시작합니다.")]
        [SerializeField] private bool _resumeUnlockedStageOnStart = false;

        [Tooltip("StageLoader 미사용(단독 테스트) 시 사용할 기본 운석 개수")]
        [SerializeField, Min(1)] private int _startingAmmo = 5;

        [Header("핵심 시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("영구 업그레이드 및 StarDust 재화를 관리할 UpgradeManager")]
        [SerializeField] private UpgradeManager _upgradeManager = null;

        [Tooltip("스테이지 데이터와 동적 행성 스폰을 담당할 StageLoader")]
        [SerializeField] private StageLoader _stageLoader = null;

        [Tooltip("조준 입력 제어 및 발사 이벤트를 구독할 SlingshotController")]
        [SerializeField] private SlingshotController _slingshotController = null;

        [Tooltip("활성 운석 정리 및 전량 소멸 이벤트를 구독할 AsteroidSpawner")]
        [SerializeField] private AsteroidSpawner _asteroidSpawner = null;

        [Tooltip("목표 질량 달성 이벤트를 구독하고 단독 재시작 시 초기화할 TargetStar")]
        [SerializeField] private TargetStar _targetStar = null;

        [Tooltip("StageLoader 미사용 시 재시작할 고정 공전 행성 배열")]
        [SerializeField] private OrbitingPlanet[] _orbitingPlanets = null;

        private const string DefaultInputLockKey = "Global";

        private readonly HashSet<OrbitingPlanet> _subscribedPlanets = new HashSet<OrbitingPlanet>();
        private readonly List<OrbitingPlanet> _subscribedPlanetList = new List<OrbitingPlanet>(16);
        private readonly HashSet<string> _inputLockKeys = new HashSet<string>(StringComparer.Ordinal);

        private GameState _currentState = GameState.Lobby;
        private StarStageData _currentStageData;
        private int _currentStageIndex;
        private int _currentAmmo;
        private int _maxAmmo;
        private int _usedShotCount;
        private bool _hadSwingByHit;
        private int _hazardCrashCount;
        private int _lastEarnedStarDust;
        private int _lastEarnedStars;
        private int _lastMasteryBonusStarDust;
        private bool _lastIsNewBestStars;
        private bool _isGameplayInputLocked;
        private bool _pendingEnterLobbyOnLoad = true;

        /// <summary>현재 스테이지 상태</summary>
        public GameState CurrentState => _currentState;

        /// <summary>현재 플레이 중인 스테이지 인덱스 (0부터 시작)</summary>
        public int CurrentStageIndex => _currentStageIndex;

        /// <summary>현재 로드된 스테이지 데이터 (StageLoader 미사용 시 null)</summary>
        public StarStageData CurrentStageData => _currentStageData;

        /// <summary>현재 스테이지가 데이터베이스의 마지막 유효 스테이지인지 여부</summary>
        public bool IsLastStage => _stageLoader != null
            && _stageLoader.HasDatabase
            && !_stageLoader.HasValidStageAfter(_currentStageIndex);

        /// <summary>현재 남아 있는 발사 가능 운석 수</summary>
        public int CurrentAmmo => _currentAmmo;

        /// <summary>현재 스테이지의 최대 제공 운석 수</summary>
        public int MaxAmmo => _maxAmmo;

        /// <summary>이번 판에 플레이어가 실제로 발사한 운석 횟수</summary>
        public int UsedShotCount => _usedShotCount;

        /// <summary>직전 판 클리어 또는 실패 시 획득한 총 StarDust 재화량 (마스터리 보너스 포함)</summary>
        public int LastEarnedStarDust => _lastEarnedStarDust;

        /// <summary>직전 클리어 시 획득한 별점 (1 ~ 3성)</summary>
        public int LastEarnedStars => _lastEarnedStars;

        /// <summary>직전 클리어 시 최고 별점 갱신으로 추가 지급된 1회성 마스터리 보너스 StarDust</summary>
        public int LastMasteryBonusStarDust => _lastMasteryBonusStarDust;

        /// <summary>직전 클리어에서 최고 별점을 새로 경신했는지 여부</summary>
        public bool LastIsNewBestStars => _lastIsNewBestStars;

        /// <summary>모달 UI 등에 의해 게임플레이 입력이 잠겨 있는지 여부</summary>
        public bool IsGameplayInputLocked => _isGameplayInputLocked;

        /// <summary>스테이지가 로드되거나 초기화되었을 때 (스테이지 데이터, 인덱스)를 전달합니다.</summary>
        public event Action<StarStageData, int> OnStageLoaded;

        /// <summary>잔여 운석 수가 변경될 때 (현재 잔여 수, 최대 수)를 전달합니다.</summary>
        public event Action<int, int> OnAmmoChanged;

        /// <summary>게임 상태가 변경되었을 때 새로운 GameState를 전달합니다.</summary>
        public event Action<GameState> OnGameStateChanged;

        private void Awake()
        {
            Application.targetFrameRate = 60;

            ResolveReferences();

            _currentStageIndex = _initialStageIndex;
            int bonusAmmo = _upgradeManager != null ? _upgradeManager.BonusAmmoCount : 0;
            _maxAmmo = _startingAmmo + bonusAmmo;
            _currentAmmo = _maxAmmo;
            _usedShotCount = 0;
            _lastEarnedStarDust = 0;
            _currentState = GameState.Lobby;
        }

        private void OnEnable()
        {
            if (_slingshotController != null)
            {
                _slingshotController.OnAimStarted += HandleAimStarted;
                _slingshotController.OnLaunched += HandleLaunched;
            }

            if (_targetStar != null)
            {
                _targetStar.OnStarImpact += HandleStarImpactForMastery;
                _targetStar.OnTargetMassReached += HandleTargetMassReached;
            }

            if (_asteroidSpawner != null)
            {
                _asteroidSpawner.SetExternalLaunchControl(true);
                _asteroidSpawner.OnAllProjectilesCleared += HandleAllProjectilesCleared;
            }

            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradeDataChanged += HandleUpgradeDataChanged;
            }

            ArcShieldGimmick.OnShieldBlocked += HandleHazardCrash;
            BlackHoleGimmick.OnBlackHoleSwallowed += HandleHazardCrash;
            SyncPlanetHazardSubscriptions();
        }

        private void OnDisable()
        {
            ArcShieldGimmick.OnShieldBlocked -= HandleHazardCrash;
            BlackHoleGimmick.OnBlackHoleSwallowed -= HandleHazardCrash;
            UnsubscribeAllPlanetHazards();

            if (_slingshotController != null)
            {
                _slingshotController.OnAimStarted -= HandleAimStarted;
                _slingshotController.OnLaunched -= HandleLaunched;
            }

            if (_targetStar != null)
            {
                _targetStar.OnStarImpact -= HandleStarImpactForMastery;
                _targetStar.OnTargetMassReached -= HandleTargetMassReached;
            }

            if (_asteroidSpawner != null)
            {
                _asteroidSpawner.OnAllProjectilesCleared -= HandleAllProjectilesCleared;
                _asteroidSpawner.SetExternalLaunchControl(false);
            }

            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradeDataChanged -= HandleUpgradeDataChanged;
            }

            RestoreTimeScaleSafely();
        }

        private void Start()
        {
            if (_stageLoader != null && _stageLoader.HasDatabase)
            {
                int startIndex = _initialStageIndex;
                if (_resumeUnlockedStageOnStart && _upgradeManager != null)
                {
                    startIndex = Mathf.Max(_initialStageIndex, _upgradeManager.UnlockedStageIndex);
                }

                if (_stageLoader.TryGetValidStageIndex(startIndex, out int safeIndex))
                {
                    StartStage(safeIndex, enterLobby: true);
                    return;
                }
            }

            RefreshSlingshotInputState();
        }

        /// <summary>
        /// StageLoader가 스테이지 구성을 마친 뒤 호출하여 탄약, 입력, 게임 상태를 초기화합니다.
        /// </summary>
        public void InitializeStageGameplay(int stageIndex, StarStageData stageData)
        {
            if (_asteroidSpawner != null)
            {
                _asteroidSpawner.ClearActiveProjectiles();
            }

            _currentStageIndex = stageIndex;
            _currentStageData = stageData;

            int baseAmmo = stageData != null ? Mathf.Max(1, stageData.startingAmmo) : _startingAmmo;
            GameState targetState = _pendingEnterLobbyOnLoad ? GameState.Lobby : GameState.Playing;
            ApplyStageRunSetup(baseAmmo, targetState, emitStageLoaded: true);
        }

        /// <summary>
        /// 지정한 인덱스의 스테이지를 로드해 심리스 로비(또는 즉시 플레이) 상태로 시작합니다.
        /// 스테이지 재구성 전 잔여 발사체 회수, 타임스케일 복구 및 조준 취소를 선행하여 전환 중 오충돌을 차단합니다.
        /// </summary>
        public void StartStage(int index, bool enterLobby = true)
        {
            _pendingEnterLobbyOnLoad = enterLobby;
            RestoreTimeScaleSafely();

            if (_slingshotController != null)
            {
                _slingshotController.CancelAimIfActive();
                _slingshotController.InputEnabled = false;
            }

            if (_asteroidSpawner != null)
            {
                _asteroidSpawner.ClearActiveProjectiles();
            }

            if (_stageLoader != null
                && _stageLoader.HasDatabase
                && _stageLoader.TryGetValidStageIndex(index, out int safeIndex)
                && _stageLoader.LoadStage(safeIndex))
            {
                return;
            }

            ResetFallbackSceneState(enterLobby);
        }

        /// <summary>
        /// 현재 스테이지를 초기 상태로 되돌리고 즉시 재도전(Playing)합니다.
        /// </summary>
        public void RestartStage()
        {
            StartStage(_currentStageIndex, enterLobby: false);
        }

        /// <summary>
        /// [하위 호환 오버로드] 기본 키("Global")로 배경 슬링샷 입력 잠금 상태를 제어합니다.
        /// 다중 팝업 중첩 시에는 요청자별 고유 키를 전달하는 SetGameplayInputLocked(string lockKey, bool isLocked) 사용을 권장합니다.
        /// </summary>
        public void SetGameplayInputLocked(bool isLocked)
        {
            SetGameplayInputLocked(DefaultInputLockKey, isLocked);
        }

        /// <summary>
        /// 요청자 키(lockKey) 기반으로 배경 슬링샷 입력 잠금을 등록/해제합니다.
        /// 두 개 이상의 모달(예: 설정 + 종료 확인, 스플래시 + 팝업)이 겹치더라도 모든 키가 해제될 때까지 안전하게 잠금을 유지합니다.
        /// </summary>
        public void SetGameplayInputLocked(string lockKey, bool isLocked)
        {
            string resolvedKey = string.IsNullOrEmpty(lockKey) ? DefaultInputLockKey : lockKey;

            if (isLocked)
            {
                _inputLockKeys.Add(resolvedKey);
            }
            else
            {
                _inputLockKeys.Remove(resolvedKey);
            }

            _isGameplayInputLocked = _inputLockKeys.Count > 0;
            if (_isGameplayInputLocked)
            {
                RestoreTimeScaleSafely();
                if (_slingshotController != null)
                {
                    _slingshotController.CancelAimIfActive();
                }
            }

            RefreshSlingshotInputState();
        }

        /// <summary>
        /// 등록된 모든 모달 입력 잠금 키를 일괄 해제합니다.
        /// </summary>
        public void ClearAllGameplayInputLocks()
        {
            if (_inputLockKeys.Count == 0 && !_isGameplayInputLocked)
            {
                return;
            }

            _inputLockKeys.Clear();
            _isGameplayInputLocked = false;
            RefreshSlingshotInputState();
        }

        /// <summary>
        /// 다음 유효 스테이지를 로드해 즉시 드래그 가능한 심리스 Lobby 상태로 전환합니다.
        /// 마지막 스테이지인 경우 첫 번째 유효 스테이지로 순환합니다.
        /// </summary>
        public void LoadNextStage()
        {
            if (_stageLoader == null
                || !_stageLoader.HasDatabase
                || !_stageLoader.TryGetNextValidStageIndex(_currentStageIndex, out int nextIndex))
            {
                StartStage(_currentStageIndex, enterLobby: true);
                return;
            }

            StartStage(nextIndex, enterLobby: true);
        }

        private void ResetFallbackSceneState(bool enterLobby)
        {
            if (_asteroidSpawner != null)
            {
                _asteroidSpawner.ClearActiveProjectiles();
            }

            if (_targetStar != null)
            {
                _targetStar.ResetStar(_targetStar.TargetMassScore);
            }

            if (_orbitingPlanets != null)
            {
                for (int i = 0; i < _orbitingPlanets.Length; i++)
                {
                    if (_orbitingPlanets[i] != null)
                    {
                        _orbitingPlanets[i].ResetOrbit();
                    }
                }
            }

            GameState targetState = enterLobby ? GameState.Lobby : GameState.Playing;
            ApplyStageRunSetup(_startingAmmo, targetState, emitStageLoaded: false);
        }

        private void ApplyStageRunSetup(int baseAmmo, GameState targetState, bool emitStageLoaded)
        {
            int bonusAmmo = _upgradeManager != null ? _upgradeManager.BonusAmmoCount : 0;
            _maxAmmo = Mathf.Max(1, baseAmmo) + bonusAmmo;
            _currentAmmo = _maxAmmo;
            _usedShotCount = 0;
            _hadSwingByHit = false;
            _hazardCrashCount = 0;
            _lastEarnedStarDust = 0;
            _lastEarnedStars = 0;
            _lastMasteryBonusStarDust = 0;
            _lastIsNewBestStars = false;
            _currentState = targetState;
            _pendingEnterLobbyOnLoad = true;

            SyncPlanetHazardSubscriptions();
            RestoreTimeScaleSafely();

            if (_slingshotController != null)
            {
                _slingshotController.ResetCooldownImmediate();
            }

            RefreshSlingshotInputState();

            if (emitStageLoaded)
            {
                OnStageLoaded?.Invoke(_currentStageData, _currentStageIndex);
            }

            OnAmmoChanged?.Invoke(_currentAmmo, _maxAmmo);
            OnGameStateChanged?.Invoke(_currentState);
        }

        private static void RestoreTimeScaleSafely()
        {
            if (FeedbackManager.Instance != null)
            {
                FeedbackManager.Instance.ResetFeedbackImmediate();
            }
            else if (!Mathf.Approximately(Time.timeScale, 1f))
            {
                Time.timeScale = 1f;
            }
        }

        private void ResolveReferences()
        {
            if (_upgradeManager == null)
            {
                _upgradeManager = FindFirstObjectByType<UpgradeManager>();
            }

            if (_stageLoader == null)
            {
                _stageLoader = FindFirstObjectByType<StageLoader>();
            }

            if (_slingshotController == null)
            {
                _slingshotController = FindFirstObjectByType<SlingshotController>();
            }

            if (_asteroidSpawner == null)
            {
                _asteroidSpawner = FindFirstObjectByType<AsteroidSpawner>();
            }

            if (_targetStar == null)
            {
                _targetStar = FindFirstObjectByType<TargetStar>();
            }

            if ((_orbitingPlanets == null || _orbitingPlanets.Length == 0) && _stageLoader == null)
            {
                _orbitingPlanets = FindObjectsByType<OrbitingPlanet>(FindObjectsSortMode.None);
            }
        }

        private void HandleAimStarted()
        {
            if (_currentState != GameState.Lobby || _isGameplayInputLocked)
            {
                return;
            }

            // 진행 중인 드래그 조준을 절대 취소하지 않고 즉시 Playing 상태로 전환 (심리스 로비)
            _currentState = GameState.Playing;
            OnGameStateChanged?.Invoke(_currentState);
        }

        private void HandleUpgradeDataChanged()
        {
            // 로비 대기 상태에서 보유량(Ammo) 업그레이드 시 즉시 현재 스테이지 탄약 바에 반영
            if (_currentState != GameState.Lobby || _usedShotCount > 0 || _upgradeManager == null)
            {
                return;
            }

            int baseAmmo = _currentStageData != null ? Mathf.Max(1, _currentStageData.startingAmmo) : _startingAmmo;
            int updatedMaxAmmo = baseAmmo + _upgradeManager.BonusAmmoCount;
            if (updatedMaxAmmo != _maxAmmo)
            {
                _maxAmmo = updatedMaxAmmo;
                _currentAmmo = updatedMaxAmmo;
                OnAmmoChanged?.Invoke(_currentAmmo, _maxAmmo);
                RefreshSlingshotInputState();
            }
        }

        private void HandleLaunched(Vector2 launchVelocity)
        {
            if (_isGameplayInputLocked || _currentAmmo <= 0)
            {
                return;
            }

            if (_currentState == GameState.Lobby)
            {
                _currentState = GameState.Playing;
                OnGameStateChanged?.Invoke(_currentState);
            }

            if (_currentState != GameState.Playing)
            {
                return;
            }

            // 멀티 샷(N연발) 1회 발사 시 잔여 운석은 항상 1만 차감
            _currentAmmo--;
            _usedShotCount++;
            OnAmmoChanged?.Invoke(_currentAmmo, _maxAmmo);

            if (_currentAmmo <= 0)
            {
                RefreshSlingshotInputState();
            }

            int spawnedCount = _asteroidSpawner != null
                ? _asteroidSpawner.FireFromSlingshot(launchVelocity)
                : 0;

            // 스폰 실패 또는 프리팹 누락으로 발사체가 0개인 상태로 탄약이 고갈된 경우 소프트락 방지
            if (_currentState == GameState.Playing
                && _currentAmmo <= 0
                && (_asteroidSpawner == null || (_asteroidSpawner.ActiveProjectileCount == 0 && spawnedCount == 0)))
            {
                HandleAllProjectilesCleared();
            }
        }

        private void HandleTargetMassReached()
        {
            if (_currentState != GameState.Playing)
            {
                return;
            }

            // 상태 전이 및 잔여 발사체 회수를 먼저 확정해 뒤따르는 멀티 샷 운석의 중복 흡수·실패 판정을 원천 차단
            _currentState = GameState.StageClear;
            RefreshSlingshotInputState();

            if (_targetStar != null)
            {
                _targetStar.SetAbsorptionEnabled(false);
            }

            if (_asteroidSpawner != null)
            {
                _asteroidSpawner.ClearActiveProjectiles();
            }

            int totalReward = ComputeClearStarDustReward();
            int earnedStars = EvaluateEarnedStars();
            _lastEarnedStars = earnedStars;
            _lastMasteryBonusStarDust = 0;
            _lastIsNewBestStars = false;

            if (_upgradeManager != null)
            {
                int stageNumber = _currentStageData != null ? _currentStageData.stageNumber : _currentStageIndex + 1;
                _upgradeManager.RecordStageClear(
                    _currentStageIndex,
                    stageNumber,
                    _usedShotCount,
                    totalReward,
                    earnedStars,
                    out int masteryBonus,
                    out bool isNewBest);
                _lastMasteryBonusStarDust = masteryBonus;
                _lastIsNewBestStars = isNewBest;
            }

            _lastEarnedStarDust = totalReward + _lastMasteryBonusStarDust;

            OnGameStateChanged?.Invoke(_currentState);
        }

        private int ComputeClearStarDustReward()
        {
            int stageClearReward = 50 + ((_currentStageIndex + 1) * 25);
            int remainingAmmoBonus = _currentAmmo * 10;
            float dustPassiveMult = _upgradeManager != null ? _upgradeManager.TotalPassiveDustMultiplier : 1f;
            return Mathf.RoundToInt((stageClearReward + remainingAmmoBonus) * dustPassiveMult);
        }

        private int ComputeConsolationStarDustReward(float progress)
        {
            int stageBaseReward = 50 + ((_currentStageIndex + 1) * 25);
            float dustPassiveMult = _upgradeManager != null ? _upgradeManager.TotalPassiveDustMultiplier : 1f;
            return Mathf.Max(10, Mathf.RoundToInt(stageBaseReward * 0.6f * progress * dustPassiveMult));
        }

        private int EvaluateEarnedStars()
        {
            int parShots = _currentStageData != null ? Mathf.Max(1, _currentStageData.parShots) : 3;
            bool hasPlanets = _stageLoader != null
                ? _stageLoader.ActivePlanets.Count > 0
                : (_orbitingPlanets != null && _orbitingPlanets.Length > 0);
            bool hasHazardGimmick = _currentStageData != null
                && (string.Equals(_currentStageData.gimmickTag, "ArcShield", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(_currentStageData.gimmickTag, "BlackHole", StringComparison.OrdinalIgnoreCase));
            bool hasObstacles = hasPlanets || hasHazardGimmick;

            // ★ 1성: 스테이지 클리어
            int stars = 1;
            if (_usedShotCount <= parShots)
            {
                // ★★ 2성: parShots 이하 발사로 클리어
                stars = 2;

                // ★★★ 3성: parShots 이하 AND (스윙바이 x2 이상 명중 OR 장애물 충돌 0회; 장애물 없는 튜토리얼은 충돌 0회 기준)
                bool qualifiedThreeStars = hasObstacles
                    ? (_hadSwingByHit || _hazardCrashCount == 0)
                    : (_hazardCrashCount == 0);
                if (qualifiedThreeStars)
                {
                    stars = 3;
                }
            }

            return stars;
        }

        private void HandleStarImpactForMastery(Vector2 _, Color __, int multiplier)
        {
            if (_currentState == GameState.Playing && multiplier >= 2)
            {
                _hadSwingByHit = true;
            }
        }

        private void HandleHazardCrash(Vector2 _, Color __)
        {
            if (_currentState == GameState.Playing)
            {
                _hazardCrashCount++;
            }
        }

        private void SyncPlanetHazardSubscriptions()
        {
            if (_stageLoader != null)
            {
                IReadOnlyList<OrbitingPlanet> activePlanets = _stageLoader.ActivePlanets;
                for (int i = 0; i < activePlanets.Count; i++)
                {
                    SubscribePlanetHazard(activePlanets[i]);
                }
            }
            else if (_orbitingPlanets != null)
            {
                for (int i = 0; i < _orbitingPlanets.Length; i++)
                {
                    SubscribePlanetHazard(_orbitingPlanets[i]);
                }
            }
        }

        private void SubscribePlanetHazard(OrbitingPlanet planet)
        {
            if (planet == null || !_subscribedPlanets.Add(planet))
            {
                return;
            }

            planet.OnPlanetImpact += HandleHazardCrash;
            _subscribedPlanetList.Add(planet);
        }

        private void UnsubscribeAllPlanetHazards()
        {
            for (int i = 0; i < _subscribedPlanetList.Count; i++)
            {
                OrbitingPlanet planet = _subscribedPlanetList[i];
                if (planet != null)
                {
                    planet.OnPlanetImpact -= HandleHazardCrash;
                }
            }

            _subscribedPlanetList.Clear();
            _subscribedPlanets.Clear();
        }

        private void HandleAllProjectilesCleared()
        {
            if (_currentState != GameState.Playing
                || _currentAmmo > 0
                || (_targetStar != null && _targetStar.HasReachedTarget))
            {
                return;
            }

            _currentState = GameState.StageFail;
            RefreshSlingshotInputState();

            if (_targetStar != null)
            {
                _targetStar.SetAbsorptionEnabled(false);
            }

            float progress = _targetStar != null ? _targetStar.Progress : 0f;
            int consolationReward = ComputeConsolationStarDustReward(progress);
            _lastEarnedStarDust = consolationReward;

            if (_upgradeManager != null)
            {
                _upgradeManager.AddStarDust(consolationReward);
            }

            OnGameStateChanged?.Invoke(_currentState);
        }

        private void RefreshSlingshotInputState()
        {
            if (_slingshotController == null)
            {
                return;
            }

            bool isInteractiveState = _currentState == GameState.Lobby || _currentState == GameState.Playing;
            _slingshotController.InputEnabled =
                !_isGameplayInputLocked
                && isInteractiveState
                && _currentAmmo > 0;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _initialStageIndex = Mathf.Max(0, _initialStageIndex);
            _startingAmmo = Mathf.Max(1, _startingAmmo);
        }
#endif
    }
}
