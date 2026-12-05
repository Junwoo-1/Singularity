using StarForger.Core;
using UnityEngine;

namespace StarForger.Celestial
{
    /// <summary>
    /// 공전 행성, 쌍성계 등 이동하는 중력원이 미래 시간 오프셋(timeOffset) 시점의 2D 월드 좌표를 제공하는 인터페이스입니다.
    /// </summary>
    public interface IOrbitPositionPredictor
    {
        Vector2 GetPredictedPosition(float timeOffset);
    }

    /// <summary>
    /// 중심 별 및 공전 행성에 부착하여 주변 발사체에 만유인력(역제곱 법칙)을 가하는 중력원 컴포넌트입니다.
    /// 활성화/비활성화 시 GravitySimulator에 자동으로 등록 및 해제됩니다.
    /// </summary>
    public class GravitySource : MonoBehaviour
    {
        private static readonly Color InfluenceGizmoColor = new Color(0.3f, 0.85f, 1f, 0.75f);
        private static readonly Color MinDistanceGizmoColor = new Color(1f, 0.4f, 0.2f, 0.9f);

        [Header("중력 물리 설정")]
        [Tooltip("중력 세기 (G * 천체 질량에 해당하는 값)")]
        [SerializeField, Min(0f)] private float _gravityStrength = 60f;

        [Tooltip("중력이 적용되는 최대 영향 반경 (월드 단위)")]
        [SerializeField, Min(0.1f)] private float _influenceRadius = 10.5f;

        [Tooltip("천체 중심 부근 무한 가속을 방지하기 위한 최소 거리 클램핑 값")]
        [SerializeField, Min(0.05f)] private float _minDistance = 0.4f;

        private Transform _cachedTransform;
        private OrbitingPlanet _orbitingPlanet;
        private IOrbitPositionPredictor _customPositionPredictor;
        private bool _hasOrbitingPlanet;

        /// <summary>중력 세기 (G * M)</summary>
        public float GravityStrength => _gravityStrength;

        /// <summary>중력 영향 반경</summary>
        public float InfluenceRadius => _influenceRadius;

        /// <summary>무한 가속 방지용 최소 거리</summary>
        public float MinDistance => _minDistance;

        /// <summary>동일 오브젝트에 부착된 OrbitingPlanet 참조 (별인 경우 null)</summary>
        public OrbitingPlanet OrbitingPlanet => _orbitingPlanet;

        /// <summary>현재 천체의 2D 월드 좌표</summary>
        public Vector2 Position
        {
            get
            {
                if (_cachedTransform == null)
                {
                    _cachedTransform = transform;
                }

                Vector3 pos = _cachedTransform.position;
                return new Vector2(pos.x, pos.y);
            }
        }

        private void Awake()
        {
            _cachedTransform = transform;
            EnsureOrbitingPlanetBound();
        }

        private void OnEnable()
        {
            if (_cachedTransform == null)
            {
                _cachedTransform = transform;
            }

            EnsureOrbitingPlanetBound();
            GravitySimulator.Register(this);
        }

        private void OnDisable()
        {
            GravitySimulator.Unregister(this);
        }

        private void OnDestroy()
        {
            GravitySimulator.Unregister(this);
        }

        private void EnsureOrbitingPlanetBound()
        {
            if (!_hasOrbitingPlanet)
            {
                _hasOrbitingPlanet = TryGetComponent(out _orbitingPlanet);
            }
        }

        /// <summary>
        /// OrbitingPlanet 컴포넌트를 직접 연결해 궤적 예측 시 미래 공전 위치를 조회할 수 있도록 합니다.
        /// </summary>
        internal void BindOrbitingPlanet(OrbitingPlanet planet)
        {
            _orbitingPlanet = planet;
            _hasOrbitingPlanet = planet != null;
        }

        /// <summary>
        /// 쌍성계 등 커스텀 공전 천체의 미래 위치 예측기를 바인딩하거나 해제(null)합니다.
        /// </summary>
        public void SetPositionPredictor(IOrbitPositionPredictor predictor)
        {
            _customPositionPredictor = predictor;
        }

        /// <summary>
        /// 중력원의 중력 세기와 영향 반경을 런타임에 설정합니다.
        /// </summary>
        public void Configure(float gravityStrength, float influenceRadius)
        {
            _gravityStrength = Mathf.Max(0f, gravityStrength);
            _influenceRadius = Mathf.Max(_minDistance, influenceRadius);
        }

        /// <summary>
        /// 중력원의 중력 세기, 영향 반경 및 최소 거리 클램핑 값을 런타임에 설정합니다.
        /// </summary>
        public void Configure(float gravityStrength, float influenceRadius, float minDistance)
        {
            _minDistance = Mathf.Max(0.05f, minDistance);
            _gravityStrength = Mathf.Max(0f, gravityStrength);
            _influenceRadius = Mathf.Max(_minDistance, influenceRadius);
        }

        /// <summary>
        /// 현재 또는 지정된 시간 오프셋(초) 후의 2D 월드 좌표를 반환합니다.
        /// </summary>
        public Vector2 GetPositionAtTime(float timeOffset)
        {
            if (timeOffset > 0f)
            {
                if (_customPositionPredictor != null)
                {
                    return _customPositionPredictor.GetPredictedPosition(timeOffset);
                }

                if (_hasOrbitingPlanet && _orbitingPlanet != null && _orbitingPlanet.isActiveAndEnabled)
                {
                    return _orbitingPlanet.GetPredictedPosition(timeOffset);
                }
            }

            return Position;
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 center = transform.position;

            Gizmos.color = InfluenceGizmoColor;
            Gizmos.DrawWireSphere(center, _influenceRadius);

            Gizmos.color = MinDistanceGizmoColor;
            Gizmos.DrawWireSphere(center, _minDistance);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _gravityStrength = Mathf.Max(0f, _gravityStrength);
            _minDistance = Mathf.Max(0.05f, _minDistance);
            _influenceRadius = Mathf.Max(_minDistance, _influenceRadius);
        }
#endif
    }
}
