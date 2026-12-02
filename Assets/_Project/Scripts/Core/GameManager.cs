using System;
using StarForger.Celestial;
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
    /// 잔여 운석 수, 별 목표 질량 달성, 전량 소멸 여부를 추적해 스테이지 승패 상태 머신과 재시작을 관리하는 매니저입니다.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("스테이지 기본 설정")]
        [Tooltip("스테이지 시작 시 제공되는 기본 운석 개수")]
        [SerializeField, Min(1)] private int _startingAmmo = 5;

        [Header("핵심 시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("조준 입력 제어 및 발사 이벤트를 구독할 SlingshotController")]
        [SerializeField] private SlingshotController _slingshotController = null;

        [Tooltip("활성 운석 정리 및 전량 소멸 이벤트를 구독할 AsteroidSpawner")]
        [SerializeField] private AsteroidSpawner _asteroidSpawner = null;

        [Tooltip("목표 질량 달성 이벤트를 구독하고 재시작 시 초기화할 TargetStar")]
        [SerializeField] private TargetStar _targetStar = null;

        [Tooltip("재시작 시 초기 각도로 되돌릴 공전 행성 배열 (비워 두면 씬의 모든 OrbitingPlanet 자동 수집)")]
        [SerializeField] private OrbitingPlanet[] _orbitingPlanets = null;

        private GameState _currentState = GameState.Playing;
        private int _currentAmmo;
        private int _maxAmmo;

        /// <summary>현재 스테이지 상태</summary>
        public GameState CurrentState => _currentState;

        /// <summary>현재 남아 있는 발사 가능 운석 수</summary>
        public int CurrentAmmo => _currentAmmo;

        /// <summary>현재 스테이지의 최대 제공 운석 수</summary>
        public int MaxAmmo => _maxAmmo;

        /// <summary>잔여 운석 수가 변경될 때 (현재 잔여 수, 최대 수)를 전달합니다.</summary>
        public event Action<int, int> OnAmmoChanged;

        /// <summary>게임 상태가 변경되었을 때 새로운 GameState를 전달합니다.</summary>
        public event Action<GameState> OnGameStateChanged;

        private void Awake()
        {
            Application.targetFrameRate = 60;

            ResolveReferences();

            _maxAmmo = _startingAmmo;
            _currentAmmo = _maxAmmo;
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
            if (_slingshotController != null)
            {
                _slingshotController.InputEnabled = (_currentState == GameState.Playing);
            }
        }

        /// <summary>
        /// 현재 스테이지를 초기 상태로 되돌리고 다시 플레이를 시작합니다.
        /// </summary>
        public void RestartStage()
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

            _maxAmmo = _startingAmmo;
            _currentAmmo = _maxAmmo;
            _currentState = GameState.Playing;

            if (_slingshotController != null)
            {
                _slingshotController.InputEnabled = true;
            }

            OnAmmoChanged?.Invoke(_currentAmmo, _maxAmmo);
            OnGameStateChanged?.Invoke(_currentState);
        }

        private void ResolveReferences()
        {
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

            if (_orbitingPlanets == null || _orbitingPlanets.Length == 0)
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
            OnAmmoChanged?.Invoke(_currentAmmo, _maxAmmo);

            if (_currentAmmo <= 0 && _slingshotController != null)
            {
                _slingshotController.InputEnabled = false;
            }
        }

        private void HandleTargetMassReached()
        {
            if (_currentState != GameState.Playing)
            {
                return;
            }

            TransitionToState(GameState.StageClear);
        }

        private void HandleAllProjectilesCleared()
        {
            if (_currentState != GameState.Playing || _currentAmmo > 0)
            {
                return;
            }

            TransitionToState(GameState.StageFail);
        }

        private void TransitionToState(GameState newState)
        {
            _currentState = newState;

            if (_slingshotController != null)
            {
                _slingshotController.InputEnabled = (newState == GameState.Playing);
            }

            OnGameStateChanged?.Invoke(_currentState);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _startingAmmo = Mathf.Max(1, _startingAmmo);
        }
#endif
    }
}
