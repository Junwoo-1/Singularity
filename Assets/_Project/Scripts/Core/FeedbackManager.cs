using System.Collections;
using System.Collections.Generic;
using StarForger.Celestial;
using StarForger.Data;
using StarForger.Gameplay;
using UnityEngine;

namespace StarForger.Core
{
    /// <summary>
    /// SlingshotController, TargetStar, OrbitingPlanet, GameManager의 이벤트를 구독해
    /// 카메라 쉐이크(Camera Shake)와 히트스톱(Hitstop) 타격감을 전담 제어하는 매니저입니다.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class FeedbackManager : MonoBehaviour
    {
        [Header("시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("흔들림 오프셋을 적용할 메인 카메라 (orthographicSize는 변경하지 않음)")]
        [SerializeField] private Camera _mainCamera = null;

        [Tooltip("스테이지 클리어 및 스테이지 전환 이벤트를 구독할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Tooltip("동적으로 생성되는 공전 행성 목록을 조회할 StageLoader")]
        [SerializeField] private StageLoader _stageLoader = null;

        [Tooltip("발사 반동 이벤트를 구독할 SlingshotController")]
        [SerializeField] private SlingshotController _slingshotController = null;

        [Tooltip("별 흡수 충돌 이벤트를 구독할 중심 별 TargetStar")]
        [SerializeField] private TargetStar _targetStar = null;

        [Header("카메라 쉐이크 (Camera Shake) 설정")]
        [Tooltip("카메라 쉐이크 연출 활성화 여부")]
        [SerializeField] private bool _enableCameraShake = true;

        [Tooltip("운석 발사 순간의 약한 반동 진동 세기 (월드 단위)")]
        [SerializeField, Min(0f)] private float _launchShakeIntensity = 0.045f;

        [Tooltip("운석 발사 반동 지속 시간(초)")]
        [SerializeField, Min(0f)] private float _launchShakeDuration = 0.08f;

        [Tooltip("공전 행성 충돌 시 중간 진동 세기 (월드 단위)")]
        [SerializeField, Min(0f)] private float _planetHitShakeIntensity = 0.09f;

        [Tooltip("공전 행성 충돌 진동 지속 시간(초)")]
        [SerializeField, Min(0f)] private float _planetHitShakeDuration = 0.14f;

        [Tooltip("중심 별 흡수 시 묵직한 진동 세기 (월드 단위)")]
        [SerializeField, Min(0f)] private float _starAbsorbShakeIntensity = 0.14f;

        [Tooltip("중심 별 흡수 진동 지속 시간(초)")]
        [SerializeField, Min(0f)] private float _starAbsorbShakeDuration = 0.18f;

        [Tooltip("스윙바이 발동 순간의 짧은 가속 반동 진동 세기 (월드 단위)")]
        [SerializeField, Min(0f)] private float _swingByShakeIntensity = 0.055f;

        [Tooltip("스윙바이 발동 반동 진동 지속 시간(초)")]
        [SerializeField, Min(0f)] private float _swingByShakeDuration = 0.09f;

        [Tooltip("스윙바이 콤보 배수(+1당) 별 흡수 카메라 쉐이크 세기 추가 증폭 비율")]
        [SerializeField, Min(0f)] private float _comboShakeBonusPerStack = 0.22f;

        [Tooltip("스테이지 클리어(별 진화 성공) 시 강한 진동 세기 (월드 단위)")]
        [SerializeField, Min(0f)] private float _stageClearShakeIntensity = 0.28f;

        [Tooltip("스테이지 클리어 강한 진동 지속 시간(초)")]
        [SerializeField, Min(0f)] private float _stageClearShakeDuration = 0.38f;

        [Header("히트스톱 (Hitstop) 설정")]
        [Tooltip("히트스톱(순간 시간 감속) 연출 활성화 여부")]
        [SerializeField] private bool _enableHitstop = true;

        [Tooltip("별 흡수 순간 적용할 Time.timeScale 값")]
        [SerializeField, Range(0.01f, 1f)] private float _absorbHitstopTimeScale = 0.05f;

        [Tooltip("별 흡수 히트스톱 유지 시간(실제 시간 초)")]
        [SerializeField, Min(0f)] private float _absorbHitstopDuration = 0.025f;

        [Tooltip("스윙바이 콤보 배수(+1당) 별 흡수 히트스톱 추가 연장 시간(실제 시간 초)")]
        [SerializeField, Min(0f)] private float _comboHitstopBonusPerStack = 0.01f;

        [Tooltip("별 진화 성공(StageClear) 순간 적용할 Time.timeScale 값")]
        [SerializeField, Range(0.01f, 1f)] private float _stageClearHitstopTimeScale = 0.05f;

        [Tooltip("별 진화 성공 히트스톱 유지 시간(실제 시간 초)")]
        [SerializeField, Min(0f)] private float _stageClearHitstopDuration = 0.06f;

        private readonly HashSet<OrbitingPlanet> _subscribedPlanets = new HashSet<OrbitingPlanet>();
        private readonly List<OrbitingPlanet> _subscribedPlanetList = new List<OrbitingPlanet>(16);
        private readonly WaitForSecondsRealtime _cachedHitstopWait = new WaitForSecondsRealtime(0.025f);

        private Transform _cameraTransform;
        private Vector3 _basePosition;
        private bool _hasBasePosition;

        private float _shakePeakIntensity;
        private float _shakeTotalDuration;
        private float _shakeRemainingTime;
        private bool _isCameraShaking;

        private Coroutine _hitstopCoroutine;
        private float _hitstopEndRealtime;
        private float _activeHitstopScale = 1f;

        private void Awake()
        {
            ResolveReferences();
            CacheCameraBasePosition();
        }

        private void OnEnable()
        {
            ResolveReferences();
            CacheCameraBasePosition();

            if (_slingshotController != null)
            {
                _slingshotController.OnLaunched += HandleLaunched;
            }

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
            SyncPlanetSubscriptions();
        }

        private void OnDisable()
        {
            AsteroidProjectile.OnSwingByTriggered -= HandleSwingByTriggered;

            if (_slingshotController != null)
            {
                _slingshotController.OnLaunched -= HandleLaunched;
            }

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
            ResetFeedbackImmediate();
        }

        private void Start()
        {
            SyncPlanetSubscriptions();
        }

        private void OnDestroy()
        {
            UnsubscribeAllPlanets();
            ResetFeedbackImmediate();
        }

        private void OnApplicationQuit()
        {
            Time.timeScale = 1f;
        }

        private void LateUpdate()
        {
            if (!_isCameraShaking || _cameraTransform == null)
            {
                return;
            }

            _shakeRemainingTime -= Time.unscaledDeltaTime;
            if (_shakeRemainingTime <= 0f || _shakeTotalDuration <= 0f)
            {
                StopShakeImmediate();
                return;
            }

            float normalizedRemaining = Mathf.Clamp01(_shakeRemainingTime / _shakeTotalDuration);
            float currentAmplitude = _shakePeakIntensity * normalizedRemaining * normalizedRemaining;
            Vector2 randomOffset = Random.insideUnitCircle * currentAmplitude;

            _cameraTransform.localPosition = new Vector3(
                _basePosition.x + randomOffset.x,
                _basePosition.y + randomOffset.y,
                _basePosition.z);
        }

        /// <summary>
        /// 기준 위치(_basePosition)를 중심으로 카메라 로컬 오프셋 진동을 발생시킵니다.
        /// 이미 더 강한 진동이 재생 중이면 약한 진동으로 덮어쓰지 않습니다.
        /// </summary>
        public void ShakeCamera(float intensity, float duration)
        {
            if (!_enableCameraShake || intensity <= 0f || duration <= 0f)
            {
                return;
            }

            if (_cameraTransform == null)
            {
                ResolveReferences();
                CacheCameraBasePosition();
                if (_cameraTransform == null)
                {
                    return;
                }
            }

            if (!_isCameraShaking)
            {
                _basePosition = _cameraTransform.localPosition;
                _hasBasePosition = true;
                _shakePeakIntensity = intensity;
                _shakeTotalDuration = duration;
                _shakeRemainingTime = duration;
                _isCameraShaking = true;
                return;
            }

            float currentNormalized = _shakeTotalDuration > 0f
                ? Mathf.Clamp01(_shakeRemainingTime / _shakeTotalDuration)
                : 0f;
            float currentStrength = _shakePeakIntensity * currentNormalized;

            if (intensity >= currentStrength)
            {
                _shakePeakIntensity = Mathf.Max(_shakePeakIntensity * currentNormalized, intensity);
                _shakeRemainingTime = Mathf.Max(_shakeRemainingTime, duration);
                _shakeTotalDuration = _shakeRemainingTime;
            }
        }

        /// <summary>
        /// 지정한 실제 시간(초) 동안 Time.timeScale을 감속시켰다가 1.0으로 안전하게 복구합니다.
        /// </summary>
        public void TriggerHitstop(float targetTimeScale, float durationRealtime)
        {
            if (!_enableHitstop || durationRealtime <= 0f || !isActiveAndEnabled)
            {
                return;
            }

            float clampedScale = Mathf.Clamp(targetTimeScale, 0.01f, 1f);
            float targetEndTime = Time.realtimeSinceStartup + durationRealtime;

            if (_hitstopCoroutine == null)
            {
                _activeHitstopScale = clampedScale;
                _hitstopEndRealtime = targetEndTime;
                Time.timeScale = _activeHitstopScale;
                _hitstopCoroutine = StartCoroutine(HitstopRoutine());
            }
            else
            {
                _activeHitstopScale = Mathf.Min(_activeHitstopScale, clampedScale);
                _hitstopEndRealtime = Mathf.Max(_hitstopEndRealtime, targetEndTime);
                Time.timeScale = _activeHitstopScale;
            }
        }

        /// <summary>
        /// 진행 중인 카메라 쉐이크와 히트스톱을 즉시 중단하고 원상태(원위치 및 Time.timeScale = 1)로 복구합니다.
        /// </summary>
        public void ResetFeedbackImmediate()
        {
            StopShakeImmediate();
            RestoreTimeScaleImmediate();
        }

        private IEnumerator HitstopRoutine()
        {
            while (Time.realtimeSinceStartup < _hitstopEndRealtime)
            {
                float remaining = _hitstopEndRealtime - Time.realtimeSinceStartup;
                _cachedHitstopWait.waitTime = Mathf.Max(0.005f, remaining);
                _cachedHitstopWait.Reset();
                yield return _cachedHitstopWait;
            }

            _hitstopCoroutine = null;
            _hitstopEndRealtime = 0f;
            _activeHitstopScale = 1f;
            Time.timeScale = 1f;
        }

        private void StopShakeImmediate()
        {
            _isCameraShaking = false;
            _shakePeakIntensity = 0f;
            _shakeTotalDuration = 0f;
            _shakeRemainingTime = 0f;

            if (_cameraTransform != null && _hasBasePosition)
            {
                _cameraTransform.localPosition = _basePosition;
            }
        }

        private void RestoreTimeScaleImmediate()
        {
            if (_hitstopCoroutine != null)
            {
                StopCoroutine(_hitstopCoroutine);
                _hitstopCoroutine = null;
            }

            _hitstopEndRealtime = 0f;
            _activeHitstopScale = 1f;
            Time.timeScale = 1f;
        }

        private void ResolveReferences()
        {
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
            }

            if (_mainCamera != null && _cameraTransform == null)
            {
                _cameraTransform = _mainCamera.transform;
            }

            if (_gameManager == null)
            {
                _gameManager = FindFirstObjectByType<GameManager>();
            }

            if (_stageLoader == null)
            {
                _stageLoader = FindFirstObjectByType<StageLoader>();
            }

            if (_slingshotController == null)
            {
                _slingshotController = FindFirstObjectByType<SlingshotController>();
            }

            if (_targetStar == null)
            {
                _targetStar = FindFirstObjectByType<TargetStar>();
            }
        }

        private void CacheCameraBasePosition()
        {
            if (!_hasBasePosition && _cameraTransform != null)
            {
                _basePosition = _cameraTransform.localPosition;
                _hasBasePosition = true;
            }
        }

        private void HandleLaunched(Vector2 _)
        {
            if (_gameManager != null && (_gameManager.CurrentState != GameState.Playing || _gameManager.IsGameplayInputLocked))
            {
                return;
            }

            ShakeCamera(_launchShakeIntensity, _launchShakeDuration);
        }

        private void HandlePlanetImpact(Vector2 _, Color __)
        {
            ShakeCamera(_planetHitShakeIntensity, _planetHitShakeDuration);
        }

        private void HandleStarImpact(Vector2 _, Color __, int multiplier)
        {
            int bonusStacks = Mathf.Clamp(multiplier - 1, 0, 4);
            float shakeScale = 1f + (bonusStacks * _comboShakeBonusPerStack);
            float hitstopDuration = _absorbHitstopDuration + (bonusStacks * _comboHitstopBonusPerStack);

            ShakeCamera(_starAbsorbShakeIntensity * shakeScale, _starAbsorbShakeDuration * (1f + bonusStacks * 0.08f));
            TriggerHitstop(_absorbHitstopTimeScale, hitstopDuration);
        }

        private void HandleSwingByTriggered(Vector2 _, int multiplier)
        {
            float intensityScale = 1f + Mathf.Clamp(multiplier - 2, 0, 3) * 0.15f;
            ShakeCamera(_swingByShakeIntensity * intensityScale, _swingByShakeDuration);
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state == GameState.StageClear)
            {
                ShakeCamera(_stageClearShakeIntensity, _stageClearShakeDuration);
                TriggerHitstop(_stageClearHitstopTimeScale, _stageClearHitstopDuration);
            }
            else if (state == GameState.Playing)
            {
                RestoreTimeScaleImmediate();
            }
        }

        private void HandleStageLoaded(StarStageData _, int __)
        {
            ResetFeedbackImmediate();
            SyncPlanetSubscriptions();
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
            _launchShakeIntensity = Mathf.Max(0f, _launchShakeIntensity);
            _launchShakeDuration = Mathf.Max(0f, _launchShakeDuration);
            _planetHitShakeIntensity = Mathf.Max(0f, _planetHitShakeIntensity);
            _planetHitShakeDuration = Mathf.Max(0f, _planetHitShakeDuration);
            _starAbsorbShakeIntensity = Mathf.Max(0f, _starAbsorbShakeIntensity);
            _starAbsorbShakeDuration = Mathf.Max(0f, _starAbsorbShakeDuration);
            _swingByShakeIntensity = Mathf.Max(0f, _swingByShakeIntensity);
            _swingByShakeDuration = Mathf.Max(0f, _swingByShakeDuration);
            _comboShakeBonusPerStack = Mathf.Max(0f, _comboShakeBonusPerStack);
            _stageClearShakeIntensity = Mathf.Max(0f, _stageClearShakeIntensity);
            _stageClearShakeDuration = Mathf.Max(0f, _stageClearShakeDuration);
            _absorbHitstopDuration = Mathf.Max(0f, _absorbHitstopDuration);
            _comboHitstopBonusPerStack = Mathf.Max(0f, _comboHitstopBonusPerStack);
            _stageClearHitstopDuration = Mathf.Max(0f, _stageClearHitstopDuration);
        }
#endif
    }
}
