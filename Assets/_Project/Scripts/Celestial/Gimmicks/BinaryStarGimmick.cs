using StarForger.Core;
using StarForger.Data;
using UnityEngine;

namespace StarForger.Celestial.Gimmicks
{
    /// <summary>
    /// 주성(TargetStar)과 동반성(CompanionStar)이 공통 무게중심(Barycenter)을 기준으로 서로 마주 보며 공전하는 쌍성계 기믹입니다.
    /// 두 별 모두 GravitySimulator 중력원 및 OrbitalTrailEffect 이중 꼬리를 갖추며,
    /// 동반성에 운석이 명중해도 TargetStar.AbsorbAsteroid(1.2배 보너스)로 진화 질량이 합산됩니다.
    /// </summary>
    [DefaultExecutionOrder(-45)]
    public class BinaryStarGimmick : MonoBehaviour
    {
        private sealed class OrbitSidePredictor : IOrbitPositionPredictor
        {
            private readonly BinaryStarGimmick _owner;
            private readonly bool _isPrimary;

            public OrbitSidePredictor(BinaryStarGimmick owner, bool isPrimary)
            {
                _owner = owner;
                _isPrimary = isPrimary;
            }

            public Vector2 GetPredictedPosition(float timeOffset)
            {
                return _isPrimary
                    ? _owner.GetPrimaryPredictedPosition(timeOffset)
                    : _owner.GetCompanionPredictedPosition(timeOffset);
            }
        }

        [Header("쌍성계 공전 및 밸런스 설정")]
        [Tooltip("주성(TargetStar)이 무게중심으로부터 공전하는 반지름 (최내곽 행성 궤도 안쪽 유지)")]
        [SerializeField, Min(0.25f)] private float _primaryOrbitRadius = 0.56f;

        [Tooltip("동반성(CompanionStar)이 무게중심 반대편에서 공전하는 반지름")]
        [SerializeField, Min(0.3f)] private float _companionOrbitRadius = 0.74f;

        [Tooltip("쌍성 공전 각속도 (도/초)")]
        [SerializeField] private float _angularSpeed = 56f;

        [Tooltip("동반성 명중 시 주성으로 합산되는 질량 보너스 배율 (기본 1.2배)")]
        [SerializeField, Min(1f)] private float _companionMassBonusMultiplier = 1.2f;

        [Tooltip("전체 스테이지 항성 중력 중 주성에 배분할 비율")]
        [SerializeField, Range(0.3f, 0.9f)] private float _primaryGravityRatio = 0.68f;

        [Tooltip("전체 스테이지 항성 중력 중 동반성에 배분할 비율")]
        [SerializeField, Range(0.2f, 0.8f)] private float _companionGravityRatio = 0.46f;

        [Header("동반성 시각 및 히트 연출")]
        [Tooltip("동반성 기본 크기 배율 (주성 스케일 대비 비율)")]
        [SerializeField, Range(0.4f, 0.95f)] private float _companionScaleRatio = 0.74f;

        [Tooltip("동반성 피격 시 Hit Flash 지속 시간 (초)")]
        [SerializeField, Min(0.02f)] private float _hitFlashDuration = 0.08f;

        [Tooltip("동반성 피격 시 탄성 팽창 크기")]
        [SerializeField, Min(0f)] private float _punchScaleAmount = 0.14f;

        [Tooltip("동반성 오브젝트 (비워 두면 런타임에 1회 자동 생성)")]
        [SerializeField] private Transform _companionTransform = null;

        private OrbitSidePredictor _primaryPredictor;
        private OrbitSidePredictor _companionPredictor;

        private TargetStar _primaryStar;
        private Transform _primaryTransform;
        private OrbitalTrailEffect _primaryTrail;

        private SpriteRenderer _companionRenderer;
        private GravitySource _companionGravitySource;
        private CircleCollider2D _companionCollider;
        private OrbitalTrailEffect _companionTrail;

        private Vector2 _barycenter = new Vector2(0f, 1.6f);
        private float _primaryZ;
        private float _currentAngle;
        private float _companionBaseScale = 0.52f;
        private float _companionCurrentScale = 0.52f;
        private Color _companionBaseColor = new Color(0.55f, 0.86f, 1f, 1f);
        private float _companionFlashRemaining;
        private bool _isCompanionBuilt;
        private bool _isConfigured;

        /// <summary>쌍성계 공통 무게중심 2D 좌표</summary>
        public Vector2 Barycenter => _barycenter;

        /// <summary>현재 동반성의 2D 월드 좌표</summary>
        public Vector2 CompanionPosition
        {
            get
            {
                if (_companionTransform == null)
                {
                    return _barycenter;
                }

                Vector3 pos = _companionTransform.position;
                return new Vector2(pos.x, pos.y);
            }
        }

        /// <summary>동반성의 물리 충돌 월드 반경</summary>
        public float CompanionCollisionWorldRadius
        {
            get
            {
                float localRadius = _companionCollider != null ? _companionCollider.radius : 0.5f;
                return Mathf.Max(0.08f, localRadius * Mathf.Max(0.15f, _companionCurrentScale));
            }
        }

        /// <summary>동반성 중력원 참조</summary>
        public GravitySource CompanionGravitySource => _companionGravitySource;

        private void Awake()
        {
            _primaryPredictor = new OrbitSidePredictor(this, isPrimary: true);
            _companionPredictor = new OrbitSidePredictor(this, isPrimary: false);
            EnsureCompanionCreated();
        }

        private void OnEnable()
        {
            EnsurePredictorsCreated();
            EnsureCompanionCreated();
            GravitySimulator.RegisterBinaryStar(this);
        }

        private void OnDisable()
        {
            GravitySimulator.UnregisterBinaryStar(this);
            ReleasePrimaryStarOverrides();
            if (_companionTransform != null && _companionTransform.gameObject.activeSelf)
            {
                _companionTransform.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            GravitySimulator.UnregisterBinaryStar(this);
            ReleasePrimaryStarOverrides();
        }

        private void FixedUpdate()
        {
            if (!_isConfigured)
            {
                return;
            }

            _currentAngle = Mathf.Repeat(_currentAngle + (_angularSpeed * Time.fixedDeltaTime), 360f);
            ApplyStarPositions();
        }

        private void Update()
        {
            if (!_isConfigured || _companionTransform == null)
            {
                return;
            }

            if (_companionFlashRemaining > 0f)
            {
                _companionFlashRemaining -= Time.unscaledDeltaTime;
                if (_companionFlashRemaining <= 0f && _companionRenderer != null)
                {
                    _companionFlashRemaining = 0f;
                    _companionRenderer.color = _companionBaseColor;
                }
            }

            if (!Mathf.Approximately(_companionCurrentScale, _companionBaseScale))
            {
                _companionCurrentScale = Mathf.Lerp(
                    _companionCurrentScale,
                    _companionBaseScale,
                    1f - Mathf.Exp(-12f * Time.deltaTime));
                if (Mathf.Abs(_companionCurrentScale - _companionBaseScale) < 0.0005f)
                {
                    _companionCurrentScale = _companionBaseScale;
                }

                _companionTransform.localScale = Vector3.one * _companionCurrentScale;
            }
        }

        /// <summary>
        /// 주성(TargetStar)과 동반성을 공통 무게중심 기준으로 쌍성 공전하도록 초기화하고 이중 궤도 꼬리를 활성화합니다.
        /// </summary>
        public void Configure(TargetStar primaryStar, Vector2 barycenter, StarStageData stageData)
        {
            EnsurePredictorsCreated();
            EnsureCompanionCreated();

            _primaryStar = primaryStar;
            _primaryTransform = primaryStar != null ? primaryStar.transform : null;
            _barycenter = barycenter;
            _primaryZ = _primaryTransform != null ? _primaryTransform.position.z : 0f;

            int stageNum = stageData != null ? Mathf.Max(1, stageData.stageNumber) : 1;
            float starScale = stageData != null && stageData.archetype != null
                ? stageData.archetype.defaultBaseScale
                : 0.72f;
            Sprite starSprite = stageData != null && stageData.archetype != null
                ? stageData.archetype.starSprite
                : null;
            Color primaryColor = primaryStar != null ? primaryStar.StarColor : Color.white;

            // 최내곽 행성(r >= 1.66)과 절대 겹치지 않도록 주성/동반성 공전 반지름 보정
            _primaryOrbitRadius = Mathf.Clamp(0.48f + (starScale * 0.14f), 0.48f, 0.64f);
            _companionOrbitRadius = Mathf.Clamp(0.64f + (starScale * 0.16f), 0.64f, 0.82f);

            float speedMag = 50f + ((stageNum * 9) % 22);
            _angularSpeed = (stageNum % 2 == 0) ? speedMag : -speedMag;
            _currentAngle = Mathf.Repeat(stageNum * 53f, 360f);

            // 동반성 외형: 주성과 보색 대비를 주어 쌍성 식별성 극대화
            _companionBaseColor = ResolveContrastingCompanionColor(primaryColor);
            _companionBaseScale = Mathf.Clamp(starScale * _companionScaleRatio, 0.34f, 0.64f);
            _companionCurrentScale = _companionBaseScale;
            _companionFlashRemaining = 0f;

            if (_companionRenderer != null)
            {
                _companionRenderer.sprite = starSprite != null ? starSprite : GimmickVisualUtility.GetSharedDiscSprite();
                _companionRenderer.color = _companionBaseColor;
            }

            if (_companionTransform != null)
            {
                _companionTransform.localScale = Vector3.one * _companionBaseScale;
            }

            // 이중 중력 분배 및 미래 위치 예측기 연결 (TrajectoryPredictor와 오차 0 동기화)
            float totalStageGravity = stageData != null ? stageData.starGravityStrength : 70f;
            float stageInfluence = stageData != null ? stageData.starInfluenceRadius : 11f;

            if (_primaryStar != null && _primaryStar.GravitySource != null)
            {
                float primaryMinDist = Mathf.Max(0.2f, starScale * 0.45f);
                _primaryStar.GravitySource.Configure(
                    totalStageGravity * _primaryGravityRatio,
                    stageInfluence,
                    primaryMinDist);
                _primaryStar.GravitySource.SetPositionPredictor(_primaryPredictor);
            }

            if (_companionGravitySource != null)
            {
                float companionMinDist = Mathf.Max(0.18f, _companionBaseScale * 0.45f);
                _companionGravitySource.Configure(
                    totalStageGravity * _companionGravityRatio,
                    stageInfluence * 0.92f,
                    companionMinDist);
                _companionGravitySource.SetPositionPredictor(_companionPredictor);
            }

            // 주성에도 OrbitalTrailEffect를 1회 부착·구성해 쌍성 이중 꼬리 연출
            EnsurePrimaryTrailReady();
            _isConfigured = true;

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (_companionTransform != null && !_companionTransform.gameObject.activeSelf)
            {
                _companionTransform.gameObject.SetActive(true);
            }

            // 위치 배치 직전 트레일 중지 → 배치 → ClearTrail로 직선 잔상 완벽 차단
            if (_primaryTrail != null)
            {
                _primaryTrail.SetEmitting(false);
            }
            if (_companionTrail != null)
            {
                _companionTrail.SetEmitting(false);
            }

            ApplyStarPositions();

            if (_primaryTrail != null)
            {
                _primaryTrail.gameObject.SetActive(true);
                _primaryTrail.Configure(primaryColor, starScale, _angularSpeed);
                _primaryTrail.ClearTrail();
            }

            if (_companionTrail != null)
            {
                _companionTrail.gameObject.SetActive(true);
                _companionTrail.Configure(_companionBaseColor, _companionBaseScale, _angularSpeed);
                _companionTrail.ClearTrail();
            }
        }

        /// <summary>
        /// 쌍성계 기믹을 해제하고 주성을 원래 무게중심 좌표로 복구하며 이중 트레일을 숨깁니다.
        /// </summary>
        public void Deactivate()
        {
            _isConfigured = false;
            ReleasePrimaryStarOverrides();

            if (_companionTrail != null)
            {
                _companionTrail.SetEmitting(false);
                _companionTrail.ClearTrail();
            }

            if (_companionTransform != null && _companionTransform.gameObject.activeSelf)
            {
                _companionTransform.gameObject.SetActive(false);
            }

            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        /// <summary>timeOffset(초) 후 주성의 예측 2D 월드 좌표를 반환합니다.</summary>
        public Vector2 GetPrimaryPredictedPosition(float timeOffset)
        {
            float rad = (_currentAngle + (_angularSpeed * timeOffset)) * Mathf.Deg2Rad;
            return new Vector2(
                _barycenter.x + (Mathf.Cos(rad) * _primaryOrbitRadius),
                _barycenter.y + (Mathf.Sin(rad) * _primaryOrbitRadius));
        }

        /// <summary>timeOffset(초) 후 동반성의 예측 2D 월드 좌표를 반환합니다.</summary>
        public Vector2 GetCompanionPredictedPosition(float timeOffset)
        {
            float rad = (_currentAngle + 180f + (_angularSpeed * timeOffset)) * Mathf.Deg2Rad;
            return new Vector2(
                _barycenter.x + (Mathf.Cos(rad) * _companionOrbitRadius),
                _barycenter.y + (Mathf.Sin(rad) * _companionOrbitRadius));
        }

        /// <summary>
        /// 운석이 동반성에 명중했을 때 주성(TargetStar)으로 1.2배 보너스 질량을 합산하고 동반성 히트 연출을 실행합니다.
        /// </summary>
        public bool AbsorbCompanionHit(float baseMassScore, Vector2 hitPosition, int swingByMultiplier)
        {
            if (!_isConfigured || !isActiveAndEnabled || _primaryStar == null)
            {
                return false;
            }

            _companionFlashRemaining = _hitFlashDuration;
            if (_companionRenderer != null)
            {
                _companionRenderer.color = Color.white;
            }

            if (_punchScaleAmount > 0f && _companionTransform != null)
            {
                _companionCurrentScale = Mathf.Min(_companionCurrentScale + _punchScaleAmount, _companionBaseScale * 1.38f);
                _companionTransform.localScale = Vector3.one * _companionCurrentScale;
            }

            _primaryStar.AbsorbAsteroid(baseMassScore * _companionMassBonusMultiplier, hitPosition, swingByMultiplier);
            return true;
        }

        private void ApplyStarPositions()
        {
            Vector2 primaryPos = GetPrimaryPredictedPosition(0f);
            Vector2 companionPos = GetCompanionPredictedPosition(0f);

            if (_primaryTransform != null)
            {
                _primaryTransform.position = new Vector3(primaryPos.x, primaryPos.y, _primaryZ);
            }

            if (_companionTransform != null)
            {
                _companionTransform.position = new Vector3(companionPos.x, companionPos.y, _primaryZ);
            }
        }

        private void ReleasePrimaryStarOverrides()
        {
            if (_primaryStar != null && _primaryStar.GravitySource != null)
            {
                _primaryStar.GravitySource.SetPositionPredictor(null);
            }

            if (_primaryTrail != null)
            {
                _primaryTrail.SetEmitting(false);
                _primaryTrail.ClearTrail();
                if (_primaryTrail.gameObject.activeSelf)
                {
                    _primaryTrail.gameObject.SetActive(false);
                }
            }

            if (_primaryTransform != null)
            {
                _primaryTransform.position = new Vector3(_barycenter.x, _barycenter.y, _primaryZ);
            }
        }

        private void EnsurePredictorsCreated()
        {
            if (_primaryPredictor == null)
            {
                _primaryPredictor = new OrbitSidePredictor(this, isPrimary: true);
            }

            if (_companionPredictor == null)
            {
                _companionPredictor = new OrbitSidePredictor(this, isPrimary: false);
            }
        }

        private void EnsurePrimaryTrailReady()
        {
            if (_primaryTransform == null)
            {
                return;
            }

            if (_primaryTrail == null)
            {
                Transform existing = _primaryTransform.Find("BinaryPrimaryTrail");
                if (existing != null)
                {
                    _primaryTrail = existing.GetComponent<OrbitalTrailEffect>();
                }
            }

            if (_primaryTrail == null)
            {
                GameObject trailObj = new GameObject("BinaryPrimaryTrail");
                trailObj.transform.SetParent(_primaryTransform, false);
                trailObj.transform.localPosition = new Vector3(0f, 0f, 0.06f);
                trailObj.transform.localRotation = Quaternion.identity;
                trailObj.transform.localScale = Vector3.one;
                _primaryTrail = trailObj.AddComponent<OrbitalTrailEffect>();
            }
        }

        private void EnsureCompanionCreated()
        {
            if (_isCompanionBuilt && _companionTransform != null)
            {
                return;
            }

            if (_companionTransform == null)
            {
                Transform existing = transform.Find("CompanionStar");
                if (existing != null)
                {
                    _companionTransform = existing;
                }
                else
                {
                    GameObject companionObj = new GameObject("CompanionStar");
                    _companionTransform = companionObj.transform;
                    _companionTransform.SetParent(transform, false);
                    _companionTransform.localPosition = Vector3.zero;
                    _companionTransform.localRotation = Quaternion.identity;
                    _companionTransform.localScale = Vector3.one * _companionBaseScale;
                }
            }

            GameObject go = _companionTransform.gameObject;
            _companionRenderer = go.GetComponent<SpriteRenderer>();
            if (_companionRenderer == null)
            {
                _companionRenderer = go.AddComponent<SpriteRenderer>();
                _companionRenderer.sprite = GimmickVisualUtility.GetSharedDiscSprite();
                _companionRenderer.sortingOrder = 2;
            }

            _companionCollider = go.GetComponent<CircleCollider2D>();
            if (_companionCollider == null)
            {
                _companionCollider = go.AddComponent<CircleCollider2D>();
                _companionCollider.radius = 0.5f;
            }
            _companionCollider.isTrigger = true;

            _companionGravitySource = go.GetComponent<GravitySource>();
            if (_companionGravitySource == null)
            {
                _companionGravitySource = go.AddComponent<GravitySource>();
            }

            Transform trailChild = _companionTransform.Find("BinaryCompanionTrail");
            if (trailChild != null)
            {
                _companionTrail = trailChild.GetComponent<OrbitalTrailEffect>();
            }

            if (_companionTrail == null)
            {
                GameObject trailObj = new GameObject("BinaryCompanionTrail");
                trailObj.transform.SetParent(_companionTransform, false);
                trailObj.transform.localPosition = new Vector3(0f, 0f, 0.06f);
                trailObj.transform.localRotation = Quaternion.identity;
                trailObj.transform.localScale = Vector3.one;
                _companionTrail = trailObj.AddComponent<OrbitalTrailEffect>();
            }

            go.SetActive(false);
            _isCompanionBuilt = true;
        }

        private static Color ResolveContrastingCompanionColor(Color primaryColor)
        {
            // 주성이 청색/백색 계열이면 따뜻한 황금-주황 동반성, 주성이 적색/황색 계열이면 차가운 청백 동반성 배치
            bool isWarmPrimary = primaryColor.r >= primaryColor.b;
            return isWarmPrimary
                ? new Color(0.52f, 0.86f, 1.00f, 1f)
                : new Color(1.00f, 0.72f, 0.34f, 1f);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _primaryOrbitRadius = Mathf.Max(0.25f, _primaryOrbitRadius);
            _companionOrbitRadius = Mathf.Max(0.3f, _companionOrbitRadius);
            _companionMassBonusMultiplier = Mathf.Max(1f, _companionMassBonusMultiplier);
            _hitFlashDuration = Mathf.Max(0.02f, _hitFlashDuration);
            _punchScaleAmount = Mathf.Max(0f, _punchScaleAmount);
        }
#endif
    }
}
