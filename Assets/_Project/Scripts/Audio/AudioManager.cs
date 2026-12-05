using System;
using System.Collections.Generic;
using StarForger.Celestial;
using StarForger.Celestial.Gimmicks;
using StarForger.Core;
using StarForger.Data;
using StarForger.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace StarForger.Audio
{
    /// <summary>
    /// BGM 단일 채널과 다중 채널 SFX AudioSource 풀을 운용하며,
    /// 게임플레이·UI 이벤트를 구독해 사운드를 재생하고 음소거(PlayerPrefs 저장)를 관리하는 오디오 매니저입니다.
    /// AudioClip이 비어 있어도 에러나 경고 없이 안전하게 동작합니다.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        private const string MutePrefKey = "StarForger_AudioMuted";

        [Header("시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("승패 및 스테이지 전환 이벤트를 구독할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Tooltip("동적으로 생성되는 공전 행성 목록을 조회할 StageLoader")]
        [SerializeField] private StageLoader _stageLoader = null;

        [Tooltip("발사 이벤트를 구독할 SlingshotController")]
        [SerializeField] private SlingshotController _slingshotController = null;

        [Tooltip("별 흡수 이벤트 및 진화 진행률을 조회할 중심 별 TargetStar")]
        [SerializeField] private TargetStar _targetStar = null;

        [Tooltip("상단 HUD 사운드 음소거 토글 버튼 (선택 사항, 연결 시 자동 클릭 바인딩)")]
        [SerializeField] private Button _muteToggleButton = null;

        [Header("오디오 채널 설정")]
        [Tooltip("배경음 전용 AudioSource (비워 두면 자식 오브젝트로 자동 생성)")]
        [SerializeField] private AudioSource _bgmSource = null;

        [Tooltip("동시 다발적 멀티샷 타격음을 뭉개짐 없이 재생할 SFX 채널 풀 개수 (4~8 권장)")]
        [SerializeField, Range(4, 12)] private int _sfxChannelCount = 6;

        [Tooltip("배경음 기본 볼륨 (0 ~ 1)")]
        [SerializeField, Range(0f, 1f)] private float _bgmVolume = 0.5f;

        [Tooltip("효과음 기본 볼륨 (0 ~ 1)")]
        [SerializeField, Range(0f, 1f)] private float _sfxVolume = 0.85f;

        [Header("사운드 클립 (비어 있어도 에러 없이 동작)")]
        [Tooltip("우주 앰비언트 배경음 클립")]
        [SerializeField] private AudioClip _bgmClip = null;

        [Tooltip("새총 발사 효과음 클립")]
        [SerializeField] private AudioClip _launchClip = null;

        [Tooltip("중심 별 운석 흡수 효과음 클립")]
        [SerializeField] private AudioClip _starAbsorbClip = null;

        [Tooltip("공전 행성 충돌 효과음 클립")]
        [SerializeField] private AudioClip _planetHitClip = null;

        [Tooltip("스윙바이 발동 효과음 클립 (선택 사항, 미할당 시 무음)")]
        [SerializeField] private AudioClip _swingByClip = null;

        [Tooltip("별 진화 성공(StageClear) 팡파레 효과음 클립")]
        [SerializeField] private AudioClip _stageClearClip = null;

        [Tooltip("별 진화 실패(StageFail) 효과음 클립")]
        [SerializeField] private AudioClip _stageFailClip = null;

        [Tooltip("UI 버튼 클릭 효과음 클립")]
        [SerializeField] private AudioClip _buttonClickClip = null;

        [Header("피치(Pitch) 연출 설정")]
        [Tooltip("연속 타격 시 기계적인 느낌을 줄이기 위한 최소 랜덤 피치 배율")]
        [SerializeField, Range(0.5f, 1.5f)] private float _minRandomPitch = 0.94f;

        [Tooltip("연속 타격 시 기계적인 느낌을 줄이기 위한 최대 랜덤 피치 배율")]
        [SerializeField, Range(0.5f, 1.5f)] private float _maxRandomPitch = 1.06f;

        [Tooltip("체크 시 별 진화 진행률(0~100%)에 비례해 흡수 효과음 피치가 점진적으로 상승합니다.")]
        [SerializeField] private bool _scaleAbsorbPitchByProgress = true;

        [Tooltip("별 진화 진행률 100% 도달 시 추가되는 최대 피치 상승 폭")]
        [SerializeField, Range(0f, 1f)] private float _maxAbsorbPitchBoost = 0.25f;

        [Tooltip("스윙바이 콤보 배수(+1당) 별 흡수 효과음에 더해지는 피치 상승 폭")]
        [SerializeField, Range(0f, 0.5f)] private float _comboPitchBoostPerStack = 0.12f;

        [Tooltip("체크 시 씬 내 UI Button들에 클릭 효과음을 자동으로 연결합니다.")]
        [SerializeField] private bool _autoBindSceneButtons = true;

        private readonly HashSet<OrbitingPlanet> _subscribedPlanets = new HashSet<OrbitingPlanet>();
        private readonly List<OrbitingPlanet> _subscribedPlanetList = new List<OrbitingPlanet>(16);
        private readonly HashSet<Button> _subscribedButtons = new HashSet<Button>();
        private readonly List<Button> _subscribedButtonList = new List<Button>(32);

        private AudioSource[] _sfxSources;
        private int _nextSfxChannelIndex;
        private bool _isMuted;
        private bool _channelsInitialized;
        private bool _hasStarted;

        /// <summary>현재 활성화된 AudioManager 인스턴스</summary>
        public static AudioManager Instance { get; private set; }

        /// <summary>현재 오디오가 음소거 상태인지 여부</summary>
        public bool IsMuted => _isMuted;

        /// <summary>음소거 상태가 변경될 때 새로운 음소거 여부를 전달합니다.</summary>
        public event Action<bool> OnMuteChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticInstance()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            ResolveReferences();
            InitializeAudioChannels();
            LoadMuteStateFromPrefs();
        }

        private void OnEnable()
        {
            if (Instance != null && Instance != this)
            {
                return;
            }

            ResolveReferences();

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

            if (_muteToggleButton != null)
            {
                _muteToggleButton.onClick.AddListener(ToggleMute);
            }

            AsteroidProjectile.OnSwingByTriggered += HandleSwingByTriggered;
            ArcShieldGimmick.OnShieldBlocked += HandlePlanetImpact;
            BlackHoleGimmick.OnBlackHoleSwallowed += HandlePlanetImpact;
            WormholeGimmick.OnWormholeTeleported += HandleWormholeTeleported;
            SyncPlanetSubscriptions();

            if (_hasStarted && _autoBindSceneButtons)
            {
                BindAllSceneButtons();
            }
        }

        private void OnDisable()
        {
            AsteroidProjectile.OnSwingByTriggered -= HandleSwingByTriggered;
            ArcShieldGimmick.OnShieldBlocked -= HandlePlanetImpact;
            BlackHoleGimmick.OnBlackHoleSwallowed -= HandlePlanetImpact;
            WormholeGimmick.OnWormholeTeleported -= HandleWormholeTeleported;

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

            if (_muteToggleButton != null)
            {
                _muteToggleButton.onClick.RemoveListener(ToggleMute);
            }

            UnsubscribeAllPlanets();
            UnsubscribeAllButtons();
        }

        private void Start()
        {
            _hasStarted = true;
            SyncPlanetSubscriptions();

            if (_autoBindSceneButtons)
            {
                BindAllSceneButtons();
            }

            PlayBGM(_bgmClip);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            UnsubscribeAllPlanets();
            UnsubscribeAllButtons();
        }

        /// <summary>
        /// 음소거 상태를 반전시키고 PlayerPrefs에 즉시 저장합니다. (HUD 버튼 onClick 직접 연결 가능)
        /// </summary>
        public void ToggleMute()
        {
            SetMuted(!_isMuted);
        }

        /// <summary>
        /// 음소거 상태를 설정하고 모든 BGM·SFX 채널 및 PlayerPrefs에 즉시 반영합니다.
        /// </summary>
        public void SetMuted(bool isMuted)
        {
            if (_isMuted == isMuted)
            {
                return;
            }

            _isMuted = isMuted;
            ApplyMuteToChannels();

            PlayerPrefs.SetInt(MutePrefKey, _isMuted ? 1 : 0);
            PlayerPrefs.Save();

            if (!_isMuted && _bgmSource != null && _bgmSource.clip != null && !_bgmSource.isPlaying)
            {
                _bgmSource.Play();
            }

            OnMuteChanged?.Invoke(_isMuted);
        }

        /// <summary>
        /// 지정한 배경음악을 루프 재생합니다. 클립이 null이면 안전하게 무시합니다.
        /// </summary>
        public void PlayBGM(AudioClip clip)
        {
            if (clip == null || _bgmSource == null)
            {
                return;
            }

            if (_bgmSource.clip == clip && _bgmSource.isPlaying)
            {
                return;
            }

            _bgmSource.clip = clip;
            _bgmSource.volume = _bgmVolume;
            _bgmSource.mute = _isMuted;

            if (!_isMuted)
            {
                _bgmSource.Play();
            }
        }

        /// <summary>
        /// 다중 채널 풀에서 가용한 AudioSource를 선택해 효과음을 재생합니다. 클립이 null이면 무시합니다.
        /// </summary>
        public void PlaySFX(AudioClip clip, float volumeScale = 1f, float basePitch = 1f, bool applyRandomPitch = true)
        {
            if (!isActiveAndEnabled || clip == null || _isMuted || _sfxSources == null || _sfxSources.Length == 0)
            {
                return;
            }

            AudioSource source = AcquireNextSfxSource();
            if (source == null)
            {
                return;
            }

            float pitchJitter = applyRandomPitch
                ? UnityEngine.Random.Range(_minRandomPitch, _maxRandomPitch)
                : 1f;

            source.pitch = Mathf.Clamp(basePitch * pitchJitter, 0.25f, 3f);
            source.volume = Mathf.Clamp01(_sfxVolume * volumeScale);
            source.mute = _isMuted;
            source.clip = clip;
            source.Play();
        }

        /// <summary>
        /// UI 버튼 클릭 효과음을 재생합니다.
        /// </summary>
        public void PlayButtonClick()
        {
            PlaySFX(_buttonClickClip, volumeScale: 0.9f, basePitch: 1f, applyRandomPitch: true);
        }

        private void InitializeAudioChannels()
        {
            if (_channelsInitialized)
            {
                return;
            }

            if (_bgmSource == null)
            {
                GameObject bgmObject = new GameObject("BGM_AudioSource");
                bgmObject.transform.SetParent(transform, false);
                _bgmSource = bgmObject.AddComponent<AudioSource>();
            }

            _bgmSource.playOnAwake = false;
            _bgmSource.loop = true;
            _bgmSource.spatialBlend = 0f;
            _bgmSource.volume = _bgmVolume;

            int channelCount = Mathf.Clamp(_sfxChannelCount, 4, 12);
            _sfxSources = new AudioSource[channelCount];

            for (int i = 0; i < channelCount; i++)
            {
                GameObject sfxObject = new GameObject($"SFX_Channel_{i}");
                sfxObject.transform.SetParent(transform, false);

                AudioSource sfxSource = sfxObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.loop = false;
                sfxSource.spatialBlend = 0f;
                sfxSource.volume = _sfxVolume;
                _sfxSources[i] = sfxSource;
            }

            _channelsInitialized = true;
        }

        private AudioSource AcquireNextSfxSource()
        {
            int count = _sfxSources.Length;

            // 재생 중이지 않은 유휴 채널을 우선 탐색하여 멀티샷 타격음 끊김 방지
            for (int offset = 0; offset < count; offset++)
            {
                int index = (_nextSfxChannelIndex + offset) % count;
                AudioSource candidate = _sfxSources[index];
                if (candidate != null && !candidate.isPlaying)
                {
                    _nextSfxChannelIndex = (index + 1) % count;
                    return candidate;
                }
            }

            // 모든 채널이 사용 중이면 가장 오래된 순환 채널을 재사용
            AudioSource fallback = _sfxSources[_nextSfxChannelIndex];
            _nextSfxChannelIndex = (_nextSfxChannelIndex + 1) % count;
            return fallback;
        }

        private void LoadMuteStateFromPrefs()
        {
            _isMuted = PlayerPrefs.GetInt(MutePrefKey, 0) == 1;
            ApplyMuteToChannels();
        }

        private void ApplyMuteToChannels()
        {
            if (_bgmSource != null)
            {
                _bgmSource.mute = _isMuted;
                _bgmSource.volume = _bgmVolume;
            }

            if (_sfxSources == null)
            {
                return;
            }

            for (int i = 0; i < _sfxSources.Length; i++)
            {
                if (_sfxSources[i] != null)
                {
                    _sfxSources[i].mute = _isMuted;
                }
            }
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

            if (_slingshotController == null)
            {
                _slingshotController = FindFirstObjectByType<SlingshotController>();
            }

            if (_targetStar == null)
            {
                _targetStar = FindFirstObjectByType<TargetStar>();
            }
        }

        private void HandleLaunched(Vector2 _)
        {
            if (_gameManager != null
                && ((_gameManager.CurrentState != GameState.Playing && _gameManager.CurrentState != GameState.Lobby)
                    || _gameManager.IsGameplayInputLocked))
            {
                return;
            }

            PlaySFX(_launchClip);
        }

        private void HandleStarImpact(Vector2 _, Color __, int multiplier)
        {
            float basePitch = 1f;
            if (_scaleAbsorbPitchByProgress && _targetStar != null)
            {
                basePitch += _targetStar.Progress * _maxAbsorbPitchBoost;
            }

            int bonusStacks = Mathf.Clamp(multiplier - 1, 0, 4);
            basePitch += bonusStacks * _comboPitchBoostPerStack;
            float volumeScale = 1f + (bonusStacks * 0.06f);

            PlaySFX(_starAbsorbClip, volumeScale: volumeScale, basePitch: basePitch, applyRandomPitch: true);
        }

        private void HandleSwingByTriggered(Vector2 _, int multiplier)
        {
            float pitch = 1f + (Mathf.Clamp(multiplier - 2, 0, 3) * 0.1f);
            PlaySFX(_swingByClip, volumeScale: 0.9f, basePitch: pitch, applyRandomPitch: true);
        }

        private void HandlePlanetImpact(Vector2 _, Color __)
        {
            PlaySFX(_planetHitClip);
        }

        private void HandleWormholeTeleported(Vector2 _, Vector2 __, Color ___, Color ____)
        {
            AudioClip warpClip = _swingByClip != null ? _swingByClip : _launchClip;
            PlaySFX(warpClip, volumeScale: 0.95f, basePitch: 1.24f, applyRandomPitch: true);
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (state == GameState.StageClear)
            {
                PlaySFX(_stageClearClip, volumeScale: 1f, basePitch: 1f, applyRandomPitch: false);
            }
            else if (state == GameState.StageFail)
            {
                PlaySFX(_stageFailClip, volumeScale: 1f, basePitch: 1f, applyRandomPitch: false);
            }
        }

        private void HandleStageLoaded(StarStageData _, int __)
        {
            UnsubscribeAllPlanets();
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

        private void BindAllSceneButtons()
        {
            Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button btn = buttons[i];
                if (btn == null || !btn.gameObject.scene.IsValid() || !_subscribedButtons.Add(btn))
                {
                    continue;
                }

                btn.onClick.AddListener(PlayButtonClick);
                _subscribedButtonList.Add(btn);
            }
        }

        private void UnsubscribeAllButtons()
        {
            for (int i = 0; i < _subscribedButtonList.Count; i++)
            {
                Button btn = _subscribedButtonList[i];
                if (btn != null)
                {
                    btn.onClick.RemoveListener(PlayButtonClick);
                }
            }

            _subscribedButtonList.Clear();
            _subscribedButtons.Clear();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_maxRandomPitch < _minRandomPitch)
            {
                _maxRandomPitch = _minRandomPitch;
            }

            if (Application.isPlaying)
            {
                ApplyMuteToChannels();
            }
        }
#endif
    }
}
