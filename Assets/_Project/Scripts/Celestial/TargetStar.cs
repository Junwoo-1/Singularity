using System;
using StarForger.Core;
using UnityEngine;

namespace StarForger.Celestial
{
    /// <summary>
    /// 운석을 흡수하여 질량(점수)을 누적하고, 목표 달성률에 따라 크기가 성장하며
    /// 흡수 순간 탄성 스케일 타격감(Hit Juice)을 연출하는 중심 별 컴포넌트입니다.
    /// </summary>
    [RequireComponent(typeof(GravitySource), typeof(CircleCollider2D))]
    public class TargetStar : MonoBehaviour
    {
        private const float ScaleSnapEpsilon = 0.0001f;
        private const float MaxPunchStackMultiplier = 1.5f;

        [Header("목표 및 성장 스케일 설정")]
        [Tooltip("스테이지 목표 질량 점수")]
        [SerializeField, Min(0.1f)] private float _targetMassScore = 100f;

        [Tooltip("질량 0일 때의 중심 별 기본 스케일")]
        [SerializeField, Min(0.1f)] private float _baseScale = 0.76f;

        [Tooltip("목표 질량 100% 달성 시 기본 스케일 대비 최대 성장 배수")]
        [SerializeField, Min(1f)] private float _maxScaleMultiplier = 1.35f;

        [Header("흡수 타격감(Hit Juice) 연출")]
        [Tooltip("운석 흡수 순간 일시적으로 팽창하는 추가 스케일 크기")]
        [SerializeField, Min(0f)] private float _punchScaleAmount = 0.12f;

        [Tooltip("팽창된 스케일이 목표 스케일로 부드럽게 복귀하는 보간 속도")]
        [SerializeField, Min(0.1f)] private float _scaleLerpSpeed = 12f;

        [Tooltip("운석 흡수 순간 별이 밝게 번쩍이는 Hit Flash 지속 시간(초, 실시간 기준)")]
        [SerializeField, Min(0f)] private float _hitFlashDuration = 0.08f;

        [Tooltip("운석 흡수 순간 일시적으로 적용될 Hit Flash 색상")]
        [SerializeField] private Color _hitFlashColor = Color.white;

        private Transform _cachedTransform;
        private GravitySource _gravitySource;
        private CircleCollider2D _circleCollider;
        private SpriteRenderer _spriteRenderer;
        private Sprite _defaultSprite;
        private Color _defaultColor = Color.white;
        private Color _baseStarColor = Color.white;
        private float _currentMassScore;
        private float _targetScale;
        private float _currentScale;
        private float _flashRemainingTime;
        private bool _hasReachedTarget;
        private bool _isAbsorptionEnabled = true;
        private bool _isInitialized;

        /// <summary>현재 누적 질량 점수</summary>
        public float CurrentMassScore => _currentMassScore;

        /// <summary>스테이지 목표 질량 점수</summary>
        public float TargetMassScore => _targetMassScore;

        /// <summary>목표 달성 진행률 (0 ~ 1)</summary>
        public float Progress => _targetMassScore > 0f
            ? Mathf.Clamp01(_currentMassScore / _targetMassScore)
            : 1f;

        /// <summary>목표 질량에 도달했는지 여부</summary>
        public bool HasReachedTarget => _hasReachedTarget;

        /// <summary>연결된 중력원 컴포넌트</summary>
        public GravitySource GravitySource => _gravitySource;

        /// <summary>중심 별의 현재 2D 월드 좌표</summary>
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

        /// <summary>현재 스케일이 반영된 중심 별의 물리 충돌 월드 반경</summary>
        public float CollisionWorldRadius
        {
            get
            {
                float colliderLocalRadius = _circleCollider != null ? _circleCollider.radius : 0.5f;
                float scale = _currentScale > 0f
                    ? _currentScale
                    : (_cachedTransform != null ? Mathf.Max(_cachedTransform.localScale.x, _cachedTransform.localScale.y) : _baseScale);
                return Mathf.Max(0.05f, colliderLocalRadius * Mathf.Max(0.1f, scale));
            }
        }

        /// <summary>Hit Flash가 적용되지 않은 중심 별의 고유 색상</summary>
        public Color StarColor => _baseStarColor;

        /// <summary>운석 흡수 순간 (충돌 월드 좌표, 중심 별 고유 색상, 스윙바이 배수)를 전달합니다.</summary>
        public event Action<Vector2, Color, int> OnStarImpact;

        /// <summary>운석 흡수 순간 (충돌 월드 좌표, 배수가 반영된 최종 획득 점수, 스윙바이 배수)를 전달합니다.</summary>
        public event Action<Vector2, float, int> OnStarScoreAbsorbed;

        /// <summary>질량 점수가 변경될 때 (현재 점수, 목표 점수)를 전달합니다.</summary>
        public event Action<float, float> OnMassChanged;

        /// <summary>목표 질량 점수에 최초 도달했을 때 1회 호출됩니다.</summary>
        public event Action OnTargetMassReached;

        private void Awake()
        {
            EnsureComponentsCached();

            if (!_isInitialized)
            {
                InitializeStarState(_targetMassScore);
            }
        }

        private void OnEnable()
        {
            EnsureComponentsCached();
            GravitySimulator.RegisterPrimaryStar(this);
        }

        private void OnDisable()
        {
            GravitySimulator.UnregisterPrimaryStar(this);
            RestoreBaseColorImmediate();
        }

        private void OnDestroy()
        {
            GravitySimulator.UnregisterPrimaryStar(this);
        }

        private void Update()
        {
            if (_flashRemainingTime > 0f)
            {
                _flashRemainingTime -= Time.unscaledDeltaTime;
                if (_flashRemainingTime <= 0f)
                {
                    RestoreBaseColorImmediate();
                }
            }

            if (Mathf.Approximately(_currentScale, _targetScale))
            {
                return;
            }

            _currentScale = Mathf.Lerp(
                _currentScale,
                _targetScale,
                1f - Mathf.Exp(-_scaleLerpSpeed * Time.deltaTime));

            if (Mathf.Abs(_currentScale - _targetScale) <= ScaleSnapEpsilon)
            {
                _currentScale = _targetScale;
            }

            ApplyScale(_currentScale);
        }

        /// <summary>
        /// 운석 흡수 허용 여부를 제어합니다. (스테이지 종료 직후 잔여 발사체의 중복 흡수 차단용)
        /// </summary>
        public void SetAbsorptionEnabled(bool isEnabled)
        {
            _isAbsorptionEnabled = isEnabled;
        }

        /// <summary>
        /// 운석을 흡수하여 배수가 반영된 질량(baseMassScore * multiplier)을 누적하고 성장 및 탄성 팽창 연출을 적용합니다.
        /// </summary>
        public void AbsorbAsteroid(float baseMassScore, int multiplier = 1)
        {
            AbsorbAsteroid(baseMassScore, Position, multiplier);
        }

        /// <summary>
        /// 지정된 충돌 좌표에서 운석을 흡수하여 배수가 반영된 질량(baseMassScore * multiplier)을 누적하고,
        /// 탄성 팽창·Hit Flash 연출 및 OnStarImpact / OnStarScoreAbsorbed / OnMassChanged / OnTargetMassReached 이벤트를 발행합니다.
        /// 목표 질량에 이미 도달했거나 흡수가 잠겨 있으면 중복 누적 없이 무시합니다.
        /// </summary>
        public void AbsorbAsteroid(float baseMassScore, Vector2 hitPosition, int multiplier = 1)
        {
            if (baseMassScore <= 0f || _hasReachedTarget || !_isAbsorptionEnabled)
            {
                return;
            }

            int safeMultiplier = Mathf.Max(1, multiplier);
            float passiveSwingByMult = safeMultiplier >= 2 ? (1f + GravitySimulator.GlobalSwingByScoreBonus) : 1f;
            float finalMassScore = baseMassScore * safeMultiplier * passiveSwingByMult;

            _currentMassScore = Mathf.Min(_currentMassScore + finalMassScore, _targetMassScore);
            bool reachedTargetNow = _currentMassScore >= _targetMassScore;
            if (reachedTargetNow)
            {
                _hasReachedTarget = true;
            }

            _targetScale = CalculateTargetScale();

            if (_punchScaleAmount > 0f)
            {
                float comboPunchScale = _punchScaleAmount * (1f + Mathf.Min(safeMultiplier - 1, 4) * 0.15f);
                float maxAllowedPunchScale = _targetScale + (comboPunchScale * MaxPunchStackMultiplier);
                _currentScale = Mathf.Min(Mathf.Max(_currentScale, _targetScale) + comboPunchScale, maxAllowedPunchScale);
                ApplyScale(_currentScale);
            }

            TriggerHitFlash();

            OnStarImpact?.Invoke(hitPosition, _baseStarColor, safeMultiplier);
            OnStarScoreAbsorbed?.Invoke(hitPosition, finalMassScore, safeMultiplier);
            OnMassChanged?.Invoke(_currentMassScore, _targetMassScore);

            if (reachedTargetNow)
            {
                OnTargetMassReached?.Invoke();
            }
        }

        /// <summary>
        /// 스테이지 데이터 및 아키타입 프리셋에 맞춰 목표 질량, 기본 스케일, 스프라이트, 색상을 설정하고 초기화합니다.
        /// </summary>
        public void Configure(float targetMassScore, float baseScale, Sprite starSprite, Color tintColor)
        {
            EnsureComponentsCached();

            _baseScale = Mathf.Max(0.1f, baseScale);
            _baseStarColor = tintColor.a > 0f ? tintColor : _defaultColor;
            _flashRemainingTime = 0f;

            if (_spriteRenderer != null)
            {
                _spriteRenderer.sprite = starSprite != null ? starSprite : _defaultSprite;
                _spriteRenderer.color = _baseStarColor;
            }

            ResetStar(targetMassScore);
        }

        /// <summary>
        /// 새로운 목표 질량으로 중심 별 상태를 초기화합니다. (스테이지 시작/재시작 시 호출)
        /// </summary>
        public void ResetStar(float newTargetMass)
        {
            InitializeStarState(newTargetMass);
            OnMassChanged?.Invoke(_currentMassScore, _targetMassScore);
        }

        private void EnsureComponentsCached()
        {
            if (_cachedTransform == null)
            {
                _cachedTransform = transform;
            }

            if (_gravitySource == null)
            {
                _gravitySource = GetComponent<GravitySource>();
            }

            if (_circleCollider == null)
            {
                _circleCollider = GetComponent<CircleCollider2D>();
            }

            if (_circleCollider != null)
            {
                _circleCollider.isTrigger = true;
            }

            if (_spriteRenderer == null && TryGetComponent(out _spriteRenderer))
            {
                _defaultSprite = _spriteRenderer.sprite;
                _defaultColor = _spriteRenderer.color;
                _baseStarColor = _defaultColor;
            }
        }

        private void InitializeStarState(float targetMass)
        {
            EnsureComponentsCached();

            _isInitialized = true;
            _isAbsorptionEnabled = true;
            _targetMassScore = Mathf.Max(0.1f, targetMass);
            _currentMassScore = 0f;
            _hasReachedTarget = false;
            _targetScale = _baseScale;
            _currentScale = _baseScale;

            RestoreBaseColorImmediate();
            ApplyScale(_currentScale);
        }

        private void TriggerHitFlash()
        {
            if (_spriteRenderer == null || _hitFlashDuration <= 0f)
            {
                return;
            }

            _flashRemainingTime = _hitFlashDuration;
            _spriteRenderer.color = _hitFlashColor;
        }

        private void RestoreBaseColorImmediate()
        {
            _flashRemainingTime = 0f;
            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = _baseStarColor;
            }
        }

        private float CalculateTargetScale()
        {
            return _baseScale * Mathf.Lerp(1f, _maxScaleMultiplier, Progress);
        }

        private void ApplyScale(float scale)
        {
            _cachedTransform.localScale = Vector3.one * scale;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _targetMassScore = Mathf.Max(0.1f, _targetMassScore);
            _baseScale = Mathf.Max(0.1f, _baseScale);
            _maxScaleMultiplier = Mathf.Max(1f, _maxScaleMultiplier);
            _punchScaleAmount = Mathf.Max(0f, _punchScaleAmount);
            _scaleLerpSpeed = Mathf.Max(0.1f, _scaleLerpSpeed);
            _hitFlashDuration = Mathf.Max(0f, _hitFlashDuration);

            if (Application.isPlaying)
            {
                _targetScale = CalculateTargetScale();
            }
        }
#endif
    }
}
