using UnityEngine;
using UnityEngine.Rendering;

namespace StarForger.Celestial
{
    /// <summary>
    /// 공전하는 행성, 쌍성계 등 임의의 천체에 독립적으로 부착하여
    /// 공전 각속도에 비례해 일정한 호 길이(약 90°~130°)의 은은한 궤도 잔상 꼬리를 그려 주는 범용 트레일 컴포넌트입니다.
    /// 스테이지 전환/위치 리셋 직후 ClearTrail()을 호출해 화면을 가로지르는 직선 잔상을 차단합니다.
    /// </summary>
    [RequireComponent(typeof(TrailRenderer))]
    public class OrbitalTrailEffect : MonoBehaviour
    {
        private static Material s_sharedDefaultMaterial;

        [Header("공전 궤도 트레일 시각 설정")]
        [Tooltip("공전 속도(도/초)와 무관하게 꼬리가 유지할 목표 궤도 호 각도 (도 단위, 권장 90~130)")]
        [SerializeField, Range(30f, 240f)] private float _targetArcDegrees = 110f;

        [Tooltip("트레일 최소 유지 시간 (초, 고속 공전 시 하한)")]
        [SerializeField, Min(0.1f)] private float _minTrailTime = 0.45f;

        [Tooltip("트레일 최대 유지 시간 (초, 저속 공전 시 상한)")]
        [SerializeField, Min(0.2f)] private float _maxTrailTime = 3.2f;

        [Tooltip("천체 스케일 대비 트레일 시작 폭 비율 (0.22 ~ 0.28 권장)")]
        [SerializeField, Range(0.05f, 0.6f)] private float _startWidthRatio = 0.25f;

        [Tooltip("트레일 시작 지점의 은은한 투명도 (끝 지점은 항상 0)")]
        [SerializeField, Range(0.05f, 1f)] private float _startAlpha = 0.28f;

        [Tooltip("트레일 정점이 추가되는 최소 이동 거리 (월드 단위)")]
        [SerializeField, Min(0.01f)] private float _minVertexDistance = 0.06f;

        [Tooltip("부모 천체 SpriteRenderer 대비 Sorting Order 오프셋 (음수면 천체 뒤에 렌더링)")]
        [SerializeField] private int _sortingOrderOffset = -2;

        [Tooltip("트레일에 사용할 선택적 머티리얼 (비워 두면 Sprites/Default 공유 머티리얼 자동 적용)")]
        [SerializeField] private Material _trailMaterial = null;

        private TrailRenderer _trailRenderer;
        private Gradient _trailGradient;
        private GradientColorKey[] _colorKeys;
        private GradientAlphaKey[] _alphaKeys;
        private AnimationCurve _widthCurve;
        private bool _isInitialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSharedMaterial()
        {
            s_sharedDefaultMaterial = null;
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            ClearTrail();
        }

        private void OnDisable()
        {
            if (_trailRenderer != null)
            {
                _trailRenderer.emitting = false;
                _trailRenderer.Clear();
            }
        }

        /// <summary>
        /// 천체 색상, 스케일, 초당 공전 각속도(도/초)에 맞춰 트레일 지속 시간·두께·그라데이션을 설정합니다.
        /// </summary>
        public void Configure(Color bodyColor, float bodyScale, float angularSpeedDeg)
        {
            EnsureInitialized();
            if (_trailRenderer == null)
            {
                return;
            }

            float safeAngularSpeed = Mathf.Max(10f, Mathf.Abs(angularSpeedDeg));
            float trailTime = Mathf.Clamp(_targetArcDegrees / safeAngularSpeed, _minTrailTime, _maxTrailTime);
            float startWidth = Mathf.Max(0.02f, Mathf.Max(0.1f, bodyScale) * _startWidthRatio);

            _trailRenderer.time = trailTime;
            _trailRenderer.widthMultiplier = startWidth;
            _trailRenderer.widthCurve = _widthCurve;
            _trailRenderer.minVertexDistance = _minVertexDistance;

            Color solidColor = new Color(bodyColor.r, bodyColor.g, bodyColor.b, 1f);
            _colorKeys[0].color = solidColor;
            _colorKeys[0].time = 0f;
            _colorKeys[1].color = solidColor;
            _colorKeys[1].time = 1f;

            _alphaKeys[0].alpha = _startAlpha;
            _alphaKeys[0].time = 0f;
            _alphaKeys[1].alpha = 0f;
            _alphaKeys[1].time = 1f;

            _trailGradient.SetKeys(_colorKeys, _alphaKeys);
            _trailRenderer.colorGradient = _trailGradient;

            SyncSortingFromParentSprite();
        }

        /// <summary>
        /// 천체 위치 순간 이동 직전에 트레일 생성을 일시 중단할 때 사용합니다.
        /// </summary>
        public void SetEmitting(bool isEmitting)
        {
            EnsureInitialized();
            if (_trailRenderer != null)
            {
                _trailRenderer.emitting = isEmitting;
            }
        }

        /// <summary>
        /// 기존 트레일 정점을 완전히 지우고 현재 위치부터 깔끔하게 다시 기록을 시작합니다.
        /// 스테이지 전환이나 공전 리셋 직후 반드시 호출해 직선 잔상 버그를 차단합니다.
        /// </summary>
        public void ClearTrail()
        {
            EnsureInitialized();
            if (_trailRenderer == null)
            {
                return;
            }

            _trailRenderer.emitting = false;
            _trailRenderer.Clear();
            _trailRenderer.emitting = isActiveAndEnabled;
        }

        private void EnsureInitialized()
        {
            if (_isInitialized)
            {
                return;
            }

            _trailRenderer = GetComponent<TrailRenderer>();
            _trailGradient = new Gradient();
            _colorKeys = new GradientColorKey[2];
            _alphaKeys = new GradientAlphaKey[2];
            _widthCurve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f, 0f));

            if (_trailRenderer != null)
            {
                _trailRenderer.widthCurve = _widthCurve;
                _trailRenderer.minVertexDistance = _minVertexDistance;
                _trailRenderer.numCapVertices = 2;
                _trailRenderer.numCornerVertices = 2;
                _trailRenderer.alignment = LineAlignment.TransformZ;
                _trailRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _trailRenderer.receiveShadows = false;
                _trailRenderer.autodestruct = false;

                if (_trailMaterial != null)
                {
                    _trailRenderer.sharedMaterial = _trailMaterial;
                }
                else if (_trailRenderer.sharedMaterial == null)
                {
                    _trailRenderer.sharedMaterial = GetOrCreateDefaultMaterial();
                }
            }

            SyncSortingFromParentSprite();
            _isInitialized = true;
        }

        private void SyncSortingFromParentSprite()
        {
            if (_trailRenderer == null)
            {
                return;
            }

            SpriteRenderer bodySprite = GetComponent<SpriteRenderer>();
            if (bodySprite == null)
            {
                bodySprite = GetComponentInParent<SpriteRenderer>();
            }

            if (bodySprite != null)
            {
                _trailRenderer.sortingLayerID = bodySprite.sortingLayerID;
                _trailRenderer.sortingOrder = bodySprite.sortingOrder + _sortingOrderOffset;
            }
            else
            {
                _trailRenderer.sortingOrder = _sortingOrderOffset;
            }
        }

        private static Material GetOrCreateDefaultMaterial()
        {
            if (s_sharedDefaultMaterial != null)
            {
                return s_sharedDefaultMaterial;
            }

            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null)
            {
                s_sharedDefaultMaterial = new Material(spriteShader)
                {
                    name = "StarForger_OrbitalTrail_DefaultMat"
                };
            }

            return s_sharedDefaultMaterial;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _targetArcDegrees = Mathf.Clamp(_targetArcDegrees, 30f, 240f);
            _minTrailTime = Mathf.Max(0.1f, _minTrailTime);
            _maxTrailTime = Mathf.Max(_minTrailTime, _maxTrailTime);
            _startWidthRatio = Mathf.Clamp(_startWidthRatio, 0.05f, 0.6f);
            _startAlpha = Mathf.Clamp(_startAlpha, 0.05f, 1f);
            _minVertexDistance = Mathf.Max(0.01f, _minVertexDistance);
        }
#endif
    }
}
