using UnityEngine;
using UnityEngine.Pool;

namespace StarForger.Gameplay
{
    /// <summary>
    /// ObjectPool 기반으로 재사용되는 파티클 이펙트 컴포넌트입니다.
    /// 재생 종료 시(OnParticleSystemStopped) 자동으로 소속 풀에 반환되며 이중 반환 방어 장치를 포함합니다.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class PooledVFX : MonoBehaviour
    {
        [Header("이펙트 재생 설정")]
        [Tooltip("2D 월드에서 파티클이 배치될 기본 Z 좌표")]
        [SerializeField] private float _zPosition = 0f;

        [Tooltip("체크 시 히트스톱(Time.timeScale 감소) 중에도 파티클이 정상 속도로 재생됩니다.")]
        [SerializeField] private bool _useUnscaledTime = true;

        [Tooltip("콜백 누락 등 예외 상황에서 자동 풀 반환을 보장하는 최대 안전 수명(실시간 초)")]
        [SerializeField, Min(0.2f)] private float _maxFallbackLifetime = 5f;

        private Transform _cachedTransform;
        private ParticleSystem _rootParticleSystem;
        private ParticleSystem[] _childParticleSystems;
        private float[] _initialStartAlphas;
        private Vector3 _initialLocalScale;
        private IObjectPool<PooledVFX> _pool;
        private float _elapsedRealtime;
        private bool _isReleased = true;
        private bool _isInitialized;

        /// <summary>이미 오브젝트 풀로 반환된 상태인지 여부</summary>
        public bool IsReleased => _isReleased;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Update()
        {
            if (_isReleased)
            {
                return;
            }

            _elapsedRealtime += Time.unscaledDeltaTime;
            if (_elapsedRealtime >= _maxFallbackLifetime)
            {
                ReleaseToPool();
            }
        }

        private void OnParticleSystemStopped()
        {
            ReleaseToPool();
        }

        /// <summary>
        /// 이펙트가 반환될 소속 오브젝트 풀을 지정합니다.
        /// </summary>
        public void SetPool(IObjectPool<PooledVFX> pool)
        {
            _pool = pool;
        }

        /// <summary>
        /// 지정한 월드 좌표, 천체 색상, 크기 배율을 즉시 적용하여 파티클을 재생합니다.
        /// </summary>
        public void Play(Vector2 position, Color tintColor, float scaleMultiplier = 1f)
        {
            EnsureInitialized();

            _isReleased = false;
            _elapsedRealtime = 0f;

            _cachedTransform.position = new Vector3(position.x, position.y, _zPosition);
            _cachedTransform.localScale = _initialLocalScale * Mathf.Max(0.01f, scaleMultiplier);

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            float inputAlpha = tintColor.a > 0f ? tintColor.a : 1f;
            for (int i = 0; i < _childParticleSystems.Length; i++)
            {
                ParticleSystem ps = _childParticleSystems[i];
                if (ps == null)
                {
                    continue;
                }

                ParticleSystem.MainModule main = ps.main;
                main.useUnscaledTime = _useUnscaledTime;

                Color appliedColor = tintColor;
                appliedColor.a = _initialStartAlphas[i] * inputAlpha;
                main.startColor = appliedColor;
            }

            _rootParticleSystem.Clear(true);
            _rootParticleSystem.Play(true);
        }

        /// <summary>
        /// 파티클 재생을 즉시 중단하고 오브젝트 풀로 반환합니다.
        /// </summary>
        public void ReleaseToPool()
        {
            if (_isReleased)
            {
                return;
            }

            _isReleased = true;

            if (_rootParticleSystem != null)
            {
                _rootParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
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

        private void EnsureInitialized()
        {
            if (_isInitialized)
            {
                return;
            }

            _cachedTransform = transform;
            _initialLocalScale = _cachedTransform.localScale;
            _rootParticleSystem = GetComponent<ParticleSystem>();
            _childParticleSystems = GetComponentsInChildren<ParticleSystem>(true);
            _initialStartAlphas = new float[_childParticleSystems.Length];

            for (int i = 0; i < _childParticleSystems.Length; i++)
            {
                ParticleSystem ps = _childParticleSystems[i];
                if (ps == null)
                {
                    _initialStartAlphas[i] = 1f;
                    continue;
                }

                ParticleSystem.MainModule main = ps.main;
                main.loop = false;
                main.playOnAwake = false;
                main.useUnscaledTime = _useUnscaledTime;

                Color initialColor = main.startColor.color;
                _initialStartAlphas[i] = initialColor.a > 0f ? initialColor.a : 1f;
            }

            if (_rootParticleSystem != null)
            {
                ParticleSystem.MainModule rootMain = _rootParticleSystem.main;
                rootMain.stopAction = ParticleSystemStopAction.Callback;
            }

            _isInitialized = true;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _maxFallbackLifetime = Mathf.Max(0.2f, _maxFallbackLifetime);
        }
#endif
    }
}
