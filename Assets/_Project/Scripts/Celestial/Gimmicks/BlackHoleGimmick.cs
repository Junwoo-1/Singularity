using System;
using System.Collections.Generic;
using StarForger.Core;
using StarForger.Data;
using UnityEngine;

namespace StarForger.Celestial.Gimmicks
{
    /// <summary>
    /// 일반 행성보다 훨씬 강한 국지 중력, 짙은 검은 코어(사건의 지평선), 회전하는 강착 원반(Accretion Disk),
    /// 그리고 하이리스크-하이리턴(+2 배수, 1.15x 가속) 스윙바이 감지 링을 제공하는 블랙홀 기믹입니다.
    /// </summary>
    [DefaultExecutionOrder(-45)]
    [RequireComponent(typeof(GravitySource))]
    public class BlackHoleGimmick : MonoBehaviour
    {
        private const int RingSegments = 48;
        private const int AccretionArcSegments = 28;

        [Header("블랙홀 물리 및 스윙바이 보상 설정")]
        [Tooltip("사건의 지평선(즉시 소멸 코어) 월드 반경")]
        [SerializeField, Min(0.15f)] private float _eventHorizonRadius = 0.36f;

        [Tooltip("강착 원반 시각 링 반경 (사건의 지평선 바깥)")]
        [SerializeField, Min(0.25f)] private float _accretionDiskRadius = 0.56f;

        [Tooltip("블랙홀 스윙바이 감지 링 기본 반경 (하이리스크-하이리턴 통과 구간)")]
        [SerializeField, Min(0.6f)] private float _swingByRadius = 1.38f;

        [Tooltip("블랙홀 기본 중력 세기 (일반 행성 14~28 대비 강력한 54~68)")]
        [SerializeField, Min(10f)] private float _gravityStrength = 56f;

        [Tooltip("블랙홀 중력 영향 반경")]
        [SerializeField, Min(1f)] private float _influenceRadius = 4.6f;

        [Tooltip("사건의 지평선 바깥 스윙바이 통과 시 즉시 부여할 배수 보너스 (기본 +2)")]
        [SerializeField, Range(1, 4)] private int _swingByMultiplierBonus = 2;

        [Tooltip("블랙홀 스윙바이 통과 시 부여할 강한 가속 배율 (기본 1.15x)")]
        [SerializeField, Min(1f)] private float _swingBySpeedBoost = 1.15f;

        [Header("시각 연출 설정")]
        [Tooltip("강착 원반 회전 속도 (도/초)")]
        [SerializeField] private float _accretionSpinSpeed = 145f;

        [Tooltip("사건의 지평선 내부 코어 색상")]
        [SerializeField] private Color _coreColor = new Color(0.02f, 0.01f, 0.05f, 1f);

        [Tooltip("강착 원반 주요 발광 색상 (오렌지-바이올렛)")]
        [SerializeField] private Color _accretionColor = new Color(1.00f, 0.54f, 0.16f, 0.95f);

        [Tooltip("외곽 스윙바이 링 색상")]
        [SerializeField] private Color _swingByRingColor = new Color(0.76f, 0.42f, 1.00f, 0.28f);

        [Tooltip("스윙바이 발동 시 펄스 강조 색상")]
        [SerializeField] private Color _swingByPulseColor = new Color(1.00f, 0.86f, 0.30f, 0.95f);

        private readonly Vector3[] _unitRingPoints = new Vector3[RingSegments];
        private readonly Vector3[] _ringWorkBuffer = new Vector3[RingSegments];
        private readonly Vector3[] _accretionArcBuffer = new Vector3[AccretionArcSegments + 1];

        private Transform _cachedTransform;
        private Transform _coreTransform;
        private GravitySource _gravitySource;
        private SpriteRenderer _coreRenderer;
        private LineRenderer _photonRingLine;
        private LineRenderer _accretionArcLine;
        private LineRenderer _swingByRingLine;

        private int _gimmickId;
        private float _accretionAngle;
        private float _pulseRemaining;
        private float _swallowPulseRemaining;
        private bool _isVisualInitialized;

        /// <summary>운석이 블랙홀 사건의 지평선에 빨려 들어가 소멸했을 때 (소멸 좌표, 강착 원반 색상)을 전달합니다.</summary>
        public static event Action<Vector2, Color> OnBlackHoleSwallowed;

        /// <summary>중복 스윙바이 판별에 사용하는 캐싱된 고유 기믹 ID</summary>
        public int GimmickId => _gimmickId;

        /// <summary>사건의 지평선 충돌 월드 반경</summary>
        public float EventHorizonRadius => _eventHorizonRadius;

        /// <summary>챕터 패시브 보너스가 반영된 현재 블랙홀 스윙바이 감지 월드 반경</summary>
        public float SwingByRadius => _swingByRadius * GravitySimulator.GlobalSwingByRadiusMultiplier;

        /// <summary>블랙홀 스윙바이 통과 시 추가되는 배수 (+2)</summary>
        public int SwingByMultiplierBonus => _swingByMultiplierBonus;

        /// <summary>블랙홀 스윙바이 통과 시 속도 가속 배율 (1.15x)</summary>
        public float SwingBySpeedBoost => _swingBySpeedBoost;

        /// <summary>현재 블랙홀 중심의 2D 월드 좌표</summary>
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticEvents()
        {
            OnBlackHoleSwallowed = null;
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            GravitySimulator.RegisterBlackHole(this);
            SetVisualsEnabled(true);
        }

        private void OnDisable()
        {
            GravitySimulator.UnregisterBlackHole(this);
            SetVisualsEnabled(false);
        }

        private void OnDestroy()
        {
            GravitySimulator.UnregisterBlackHole(this);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _accretionAngle = Mathf.Repeat(_accretionAngle + (_accretionSpinSpeed * dt), 360f);

            if (_pulseRemaining > 0f)
            {
                _pulseRemaining = Mathf.Max(0f, _pulseRemaining - dt);
            }

            if (_swallowPulseRemaining > 0f)
            {
                _swallowPulseRemaining = Mathf.Max(0f, _swallowPulseRemaining - dt);
            }

            UpdateVisualRings();
        }

        /// <summary>
        /// 스테이지의 행성 궤도를 피해 안전한 좌/우 비행 복도 외곽에 블랙홀을 배치하고 중력을 초기화합니다.
        /// </summary>
        public void Configure(
            Vector2 barycenter,
            StarStageData stageData,
            IReadOnlyList<OrbitingPlanet> activePlanets)
        {
            EnsureInitialized();

            int stageNum = stageData != null ? Mathf.Max(1, stageData.stageNumber) : 1;
            bool isBoss = stageData != null && stageData.isBossStage;

            // 활성 행성의 최외곽 반지름 바깥에 배치하여 행성과 사건의 지평선이 겹치지 않도록 보장
            float maxPlanetRadius = 2.6f;
            if (activePlanets != null)
            {
                for (int i = 0; i < activePlanets.Count; i++)
                {
                    OrbitingPlanet planet = activePlanets[i];
                    if (planet != null && planet.isActiveAndEnabled)
                    {
                        float dist = Vector2.Distance(barycenter, planet.Position);
                        if (dist > maxPlanetRadius)
                        {
                            maxPlanetRadius = dist;
                        }
                    }
                }
            }

            float safeRadius = Mathf.Clamp(maxPlanetRadius + 0.62f, 3.60f, 4.92f);
            // 일반 모드에서는 하단 좌/우 비행 복도(232° 또는 308°, x ∈ [-3.2, +3.2])에 자연 배치
            float placementAngleDeg = (stageNum % 2 == 0) ? 232f : 308f;
            float rad = placementAngleDeg * Mathf.Deg2Rad;
            Vector2 worldPos = new Vector2(
                barycenter.x + (Mathf.Cos(rad) * safeRadius),
                barycenter.y + (Mathf.Sin(rad) * safeRadius));

            _cachedTransform.position = new Vector3(worldPos.x, worldPos.y, -0.02f);

            float gravity = Mathf.Clamp((isBoss ? 64f : 56f) + ((stageNum % 5) * 2.5f), 50f, 70f);
            _gravityStrength = gravity;
            _influenceRadius = 4.65f;
            if (_gravitySource != null)
            {
                _gravitySource.Configure(_gravityStrength, _influenceRadius, minDistance: 0.40f);
            }

            _pulseRemaining = 0f;
            _swallowPulseRemaining = 0f;

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            SetVisualsEnabled(true);
            UpdateVisualRings();
        }

        /// <summary>
        /// 블랙홀 기믹을 비활성화하고 중력원에서 자동 해제합니다.
        /// </summary>
        public void Deactivate()
        {
            _pulseRemaining = 0f;
            _swallowPulseRemaining = 0f;
            SetVisualsEnabled(false);
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// 운석이 블랙홀 사건의 지평선에 삼켜졌을 때 연출과 이벤트를 발행합니다.
        /// </summary>
        public void NotifyAsteroidSwallowed(Vector2 hitPosition)
        {
            _swallowPulseRemaining = 0.25f;
            OnBlackHoleSwallowed?.Invoke(hitPosition, _accretionColor);
        }

        /// <summary>
        /// 운석이 블랙홀 스윙바이 링을 스쳐 하이리스크 보너스를 획득했을 때 펄스 연출을 재생합니다.
        /// </summary>
        public void NotifySwingByTriggered()
        {
            _pulseRemaining = 0.38f;
        }

        private void EnsureInitialized()
        {
            if (_gimmickId == 0)
            {
                _gimmickId = GetInstanceID();
            }

            if (_cachedTransform == null)
            {
                _cachedTransform = transform;
            }

            if (_gravitySource == null)
            {
                _gravitySource = GetComponent<GravitySource>();
            }

            if (_isVisualInitialized)
            {
                return;
            }

            float step = (Mathf.PI * 2f) / RingSegments;
            for (int i = 0; i < RingSegments; i++)
            {
                float rad = i * step;
                _unitRingPoints[i] = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
            }

            Transform coreChild = _cachedTransform.Find("EventHorizonCore");
            if (coreChild == null)
            {
                GameObject coreObj = new GameObject("EventHorizonCore");
                coreChild = coreObj.transform;
                coreChild.SetParent(_cachedTransform, false);
                coreChild.localPosition = new Vector3(0f, 0f, -0.02f);
                coreChild.localRotation = Quaternion.identity;
            }

            _coreRenderer = coreChild.GetComponent<SpriteRenderer>();
            if (_coreRenderer == null)
            {
                _coreRenderer = coreChild.gameObject.AddComponent<SpriteRenderer>();
            }
            _coreRenderer.sprite = GimmickVisualUtility.GetSharedDiscSprite();
            _coreRenderer.color = _coreColor;
            _coreRenderer.sortingOrder = 5;
            _coreTransform = coreChild;
            coreChild.localScale = Vector3.one * (_eventHorizonRadius * 2f);

            _photonRingLine = GimmickVisualUtility.CreateLineRenderer("BlackHole_PhotonRing", _cachedTransform, sortingOrder: 4, loop: true);
            _accretionArcLine = GimmickVisualUtility.CreateLineRenderer("BlackHole_AccretionArc", _cachedTransform, sortingOrder: 6, loop: false);
            _swingByRingLine = GimmickVisualUtility.CreateLineRenderer("BlackHole_SwingByRing", _cachedTransform, sortingOrder: 2, loop: true);

            if (_photonRingLine != null) _photonRingLine.positionCount = RingSegments;
            if (_accretionArcLine != null) _accretionArcLine.positionCount = AccretionArcSegments + 1;
            if (_swingByRingLine != null) _swingByRingLine.positionCount = RingSegments;

            _isVisualInitialized = true;
        }

        private void SetVisualsEnabled(bool isEnabled)
        {
            if (_coreRenderer != null)
            {
                _coreRenderer.enabled = isEnabled;
            }

            if (_photonRingLine != null)
            {
                _photonRingLine.enabled = isEnabled;
            }

            if (_accretionArcLine != null)
            {
                _accretionArcLine.enabled = isEnabled;
            }

            if (_swingByRingLine != null)
            {
                _swingByRingLine.enabled = isEnabled;
            }
        }

        private void UpdateVisualRings()
        {
            if (!_isVisualInitialized)
            {
                return;
            }

            Vector2 center = Position;
            float swallowT = _swallowPulseRemaining > 0f ? Mathf.Clamp01(_swallowPulseRemaining / 0.25f) : 0f;
            float pulseT = _pulseRemaining > 0f ? Mathf.Clamp01(_pulseRemaining / 0.38f) : 0f;

            if (_coreTransform != null)
            {
                float coreDiameter = (_eventHorizonRadius * 2f) * (1f + (swallowT * 0.22f));
                _coreTransform.localScale = new Vector3(coreDiameter, coreDiameter, 1f);
            }

            // 1. 광자 고리 (사건의 지평선 외곽에 빛나는 링)
            if (_photonRingLine != null)
            {
                float photonR = _eventHorizonRadius + 0.055f + (swallowT * 0.04f);
                FillRingBuffer(center, photonR, -0.01f);
                Color photonColor = Color.Lerp(_accretionColor, Color.white, swallowT * 0.65f);
                if (_photonRingLine.positionCount != RingSegments) _photonRingLine.positionCount = RingSegments;
                _photonRingLine.SetPositions(_ringWorkBuffer);
                _photonRingLine.widthMultiplier = 0.055f + (swallowT * 0.03f);
                _photonRingLine.startColor = photonColor;
                _photonRingLine.endColor = photonColor;
            }

            // 2. 회전하는 강착 원반 아크 (약 250° 호가 고속 회전)
            if (_accretionArcLine != null)
            {
                float arcSpan = 250f;
                float angleStep = arcSpan / AccretionArcSegments;
                for (int i = 0; i <= AccretionArcSegments; i++)
                {
                    float rad = (_accretionAngle + (angleStep * i)) * Mathf.Deg2Rad;
                    float spiralRadius = _accretionDiskRadius + (Mathf.Sin(rad * 2f) * 0.035f);
                    _accretionArcBuffer[i] = new Vector3(
                        center.x + (Mathf.Cos(rad) * spiralRadius),
                        center.y + (Mathf.Sin(rad) * spiralRadius),
                        -0.03f);
                }

                Color headCol = new Color(1.00f, 0.82f, 0.38f, 0.92f);
                Color tailCol = new Color(0.68f, 0.26f, 0.96f, 0.08f);
                if (_accretionArcLine.positionCount != AccretionArcSegments + 1) _accretionArcLine.positionCount = AccretionArcSegments + 1;
                _accretionArcLine.SetPositions(_accretionArcBuffer);
                _accretionArcLine.widthMultiplier = 0.068f;
                _accretionArcLine.startColor = headCol;
                _accretionArcLine.endColor = tailCol;
            }

            // 3. 확장 스윙바이 감지 링 (그레이즈 시 황금빛 2.2x 펄스)
            if (_swingByRingLine != null)
            {
                float activeSwingByR = SwingByRadius;
                FillRingBuffer(center, activeSwingByR, 0.02f);
                Color ringColor = Color.Lerp(_swingByRingColor, _swingByPulseColor, pulseT);
                if (_swingByRingLine.positionCount != RingSegments) _swingByRingLine.positionCount = RingSegments;
                _swingByRingLine.SetPositions(_ringWorkBuffer);
                _swingByRingLine.widthMultiplier = Mathf.Lerp(0.028f, 0.068f, pulseT);
                _swingByRingLine.startColor = ringColor;
                _swingByRingLine.endColor = ringColor;
            }
        }

        private void FillRingBuffer(Vector2 center, float radius, float z)
        {
            for (int i = 0; i < RingSegments; i++)
            {
                Vector3 unit = _unitRingPoints[i];
                _ringWorkBuffer[i] = new Vector3(
                    center.x + (unit.x * radius),
                    center.y + (unit.y * radius),
                    z);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _eventHorizonRadius = Mathf.Max(0.15f, _eventHorizonRadius);
            _accretionDiskRadius = Mathf.Max(_eventHorizonRadius + 0.08f, _accretionDiskRadius);
            _swingByRadius = Mathf.Max(_accretionDiskRadius + 0.2f, _swingByRadius);
            _gravityStrength = Mathf.Max(10f, _gravityStrength);
            _influenceRadius = Mathf.Max(1f, _influenceRadius);
            _swingByMultiplierBonus = Mathf.Clamp(_swingByMultiplierBonus, 1, 4);
            _swingBySpeedBoost = Mathf.Max(1f, _swingBySpeedBoost);
        }
#endif
    }
}
