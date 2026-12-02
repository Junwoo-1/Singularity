using System;
using StarForger.Celestial;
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

        private GameState _currentState = GameState.Playing;
        private StarStageData _currentStageData;
        private int _currentStageIndex;
        private int _currentAmmo;
        private int _maxAmmo;
        private int _usedShotCount;
        private int _lastEarnedStarDust;
        private bool _isGameplayInputLocked;

        /// <summary>현재 스테이지 상태</summary>
        public GameState CurrentState => _currentState;

        /// <summary>현재 플레이 중인 스테이지 인덱스 (0부터 시작)</summary>
        public int CurrentStageIndex => _currentStageIndex;

        /// <summary>현재 로드된 스테이지 데이터 (StageLoader 미사용 시 null)</summary>
        public StarStageData CurrentStageData => _currentStageData;

        /// <summary>현재 스테이지가 데이터베이스의 마지막 스테이지인지 여부</summary>
        public bool IsLastStage => _stageLoader != null
            && _stageLoader.TotalStages > 0
            && _currentStageIndex >= _stageLoader.TotalStages - 1;

        /// <summary>현재 남아 있는 발사 가능 운석 수</summary>
        public int CurrentAmmo => _currentAmmo;

        /// <summary>현재 스테이지의 최대 제공 운석 수</summary>
        public int MaxAmmo => _maxAmmo;

        /// <summary>이번 판에 플레이어가 실제로 발사한 운석 횟수</summary>
        public int UsedShotCount => _usedShotCount;

        /// <summary>직전 판 클리어 또는 실패 시 획득한 StarDust 재화량</summary>
        public int LastEarnedStarDust => _lastEarnedStarDust;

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
            _currentState = GameState.Playing;
        }

        private void OnEnable()
        {
            if (_slingshotController != null)
            {
                _slingshotController.OnLaunched += HandleLaunched;
            }

            if (_targetStar != null)
            {
                _targetStar.OnTargetMassReached += HandleTargetMassReached;
            }

            if (_asteroidSpawner != null)
            {
                _asteroidSpawner.OnAllProjectilesCleared += HandleAllProjectilesCleared;
            }
        }

        private void OnDisable()
        {
            if (_slingshotController != null)
            {
                _slingshotController.OnLaunched -= HandleLaunched;
            }

            if (_targetStar != null)
            {
                _targetStar.OnTargetMassReached -= HandleTargetMassReached;
            }

            if (_asteroidSpawner != null)
            {
                _asteroidSpawner.OnAllProjectilesCleared -= HandleAllProjectilesCleared;
            }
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

                int safeIndex = Mathf.Clamp(startIndex, 0, _stageLoader.TotalStages - 1);
                StartStage(safeIndex);
                return;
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
            int bonusAmmo = _upgradeManager != null ? _upgradeManager.BonusAmmoCount : 0;
            _maxAmmo = baseAmmo + bonusAmmo;
            _currentAmmo = _maxAmmo;
            _usedShotCount = 0;
            _lastEarnedStarDust = 0;
            _currentState = GameState.Playing;

            RefreshSlingshotInputState();

            OnStageLoaded?.Invoke(_currentStageData, _currentStageIndex);
            OnAmmoChanged?.Invoke(_currentAmmo, _maxAmmo);
            OnGameStateChanged?.Invoke(_currentState);
        }

        /// <summary>
        /// 지정한 인덱스의 스테이지를 로드해 플레이를 시작합니다.
        /// </summary>
        public void StartStage(int index)
        {
            if (_stageLoader != null && _stageLoader.HasDatabase)
            {
                int safeIndex = Mathf.Clamp(index, 0, _stageLoader.TotalStages - 1);
                if (_stageLoader.LoadStage(safeIndex))
                {
                    return;
                }
            }

            ResetFallbackSceneState();
        }

        /// <summary>
        /// 현재 스테이지를 초기 상태로 되돌리고 다시 플레이를 시작합니다.
        /// </summary>
        public void RestartStage()
        {
            StartStage(_currentStageIndex);
        }

        /// <summary>
        /// 도감 등 모달 UI가 열리거나 닫힐 때 배경 슬링샷 입력 잠금 상태를 제어합니다.
        /// 잠금 해제는 게임 상태가 Playing일 때만 실제 입력을 허용합니다.
        /// </summary>
        public void SetGameplayInputLocked(bool isLocked)
        {
            _isGameplayInputLocked = isLocked;
            RefreshSlingshotInputState();
        }

        /// <summary>
        /// 다음 스테이지를 로드합니다. 마지막 스테이지인 경우 첫 번째 스테이지(인덱스 0)로 순환합니다.
        /// </summary>
        public void LoadNextStage()
        {
            if (_stageLoader == null || !_stageLoader.HasDatabase)
            {
                RestartStage();
                return;
            }

            int nextIndex = (_currentStageIndex + 1) % _stageLoader.TotalStages;
            StartStage(nextIndex);
        }

        private void ResetFallbackSceneState()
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

            int bonusAmmo = _upgradeManager != null ? _upgradeManager.BonusAmmoCount : 0;
            _maxAmmo = _startingAmmo + bonusAmmo;
            _currentAmmo = _maxAmmo;
            _usedShotCount = 0;
            _lastEarnedStarDust = 0;
            _currentState = GameState.Playing;

            RefreshSlingshotInputState();

            OnAmmoChanged?.Invoke(_currentAmmo, _maxAmmo);
            OnGameStateChanged?.Invoke(_currentState);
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

        private void HandleLaunched(Vector2 _)
        {
            if (_currentState != GameState.Playing || _currentAmmo <= 0)
            {
                return;
            }

            _currentAmmo--;
            _usedShotCount++;
            OnAmmoChanged?.Invoke(_currentAmmo, _maxAmmo);

            if (_currentAmmo <= 0)
            {
                RefreshSlingshotInputState();
            }
        }

        private void HandleTargetMassReached()
        {
            if (_currentState != GameState.Playing)
            {
                return;
            }

            int stageClearReward = 50 + ((_currentStageIndex + 1) * 25);
            int remainingAmmoBonus = _currentAmmo * 10;
            int totalReward = stageClearReward + remainingAmmoBonus;
            _lastEarnedStarDust = totalReward;

            if (_upgradeManager != null)
            {
                int stageNumber = _currentStageData != null ? _currentStageData.stageNumber : _currentStageIndex + 1;

                _upgradeManager.RecordStageClear(_currentStageIndex, stageNumber, _usedShotCount);
                _upgradeManager.AddStarDust(totalReward);
            }

            TransitionToState(GameState.StageClear);
        }

        private void HandleAllProjectilesCleared()
        {
            if (_currentState != GameState.Playing || _currentAmmo > 0)
            {
                return;
            }

            float progress = _targetStar != null ? _targetStar.Progress : 0f;
            int stageBaseReward = 50 + ((_currentStageIndex + 1) * 25);
            int consolationReward = Mathf.Max(10, Mathf.RoundToInt(stageBaseReward * 0.6f * progress));
            _lastEarnedStarDust = consolationReward;

            if (_upgradeManager != null)
            {
                _upgradeManager.AddStarDust(consolationReward);
            }

            TransitionToState(GameState.StageFail);
        }

        private void TransitionToState(GameState newState)
        {
            _currentState = newState;
            RefreshSlingshotInputState();
            OnGameStateChanged?.Invoke(_currentState);
        }

        private void RefreshSlingshotInputState()
        {
            if (_slingshotController == null)
            {
                return;
            }

            _slingshotController.InputEnabled =
                !_isGameplayInputLocked
                && _currentState == GameState.Playing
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
