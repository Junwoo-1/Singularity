using System;
using System.Collections.Generic;
using StarForger.Core;
using StarForger.Data;
using UnityEngine;

namespace StarForger.Celestial.Gimmicks
{
    /// <summary>
    /// 청색 포털(PortalA)과 주황색 포털(PortalB) 한 쌍을 배치하여,
    /// 한쪽 포털 진입 시 속력(Magnitude)을 유지한 채 반대쪽 포털 출구 방향 각도로 양방향 텔레포트하는 웜홀 기믹입니다.
    /// AsteroidProjectile과 GravitySimulator(TrajectoryPredictor)가 동일한 TryTeleportSegment 및 0.25초 재진입 쿨타임을 공유합니다.
    /// </summary>
    [DefaultExecutionOrder(-45)]
    public class WormholeGimmick : MonoBehaviour
    {
        /// <summary>무한 텔레포트 루프를 차단하는 운석별 재진입 쿨타임(초)</summary>
        public const float TeleportCooldownSeconds = 0.25f;

        /// <summary>궤적 예측 시뮬레이션 1회당 허용되는 최대 웜홀 텔레포트 횟수</summary>
        public const int MaxPredictedTeleports = 2;

        private const int PortalRingSegments = 32;
        private const float SegmentEpsilon = 1e-8f;

        [Header("웜홀 포털 물리 설정")]
        [Tooltip("포털 진입 감지 반경 (월드 단위)")]
        [SerializeField, Min(0.2f)] private float _portalRadius = 0.46f;

        [Tooltip("출구 포털 외곽에서 운석이 재배치될 추가 여유 거리")]
        [SerializeField, Min(0.05f)] private float _exitClearanceOffset = 0.12f;

        [Header("포털 시각 연출 설정")]
        [Tooltip("청색 포털(PortalA) 색상")]
        [SerializeField] private Color _portalAColor = new Color(0.16f, 0.85f, 1.00f, 0.96f);

        [Tooltip("주황색 포털(PortalB) 색상")]
        [SerializeField] private Color _portalBColor = new Color(1.00f, 0.54f, 0.14f, 0.96f);

        [Tooltip("포털 링 회전 속도 (도/초)")]
        [SerializeField] private float _ringSpinSpeed = 120f;

        private readonly Vector3[] _unitRingPoints = new Vector3[PortalRingSegments];
        private readonly Vector3[] _ringWorkBuffer = new Vector3[PortalRingSegments];
        private readonly Vector3[] _chevronBuffer = new Vector3[3];

        private Vector2 _portalAPosition;
        private Vector2 _portalBPosition;
        private Vector2 _portalAExitDir = Vector2.right;
        private Vector2 _portalBExitDir = Vector2.left;

        private SpriteRenderer _portalACore;
        private SpriteRenderer _portalBCore;
        private LineRenderer _portalARing;
        private LineRenderer _portalBRing;
        private LineRenderer _portalAArrow;
        private LineRenderer _portalBArrow;

        private float _spinAngle;
        private float _portalAPulseRemaining;
        private float _portalBPulseRemaining;
        private bool _isVisualInitialized;

        /// <summary>운석이 웜홀을 통과해 텔레포트한 순간 (입구 좌표, 출구 좌표, 입구 색상, 출구 색상)을 전달합니다.</summary>
        public static event Action<Vector2, Vector2, Color, Color> OnWormholeTeleported;

        /// <summary>청색 포털(PortalA) 월드 좌표</summary>
        public Vector2 PortalAPosition => _portalAPosition;

        /// <summary>주황색 포털(PortalB) 월드 좌표</summary>
        public Vector2 PortalBPosition => _portalBPosition;

        /// <summary>포털 진입 감지 반경</summary>
        public float PortalRadius => _portalRadius;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticEvents()
        {
            OnWormholeTeleported = null;
        }

        private void Awake()
        {
            EnsureVisualsInitialized();
        }

        private void OnEnable()
        {
            EnsureVisualsInitialized();
            GravitySimulator.RegisterWormhole(this);
            SetVisualsEnabled(true);
        }

        private void OnDisable()
        {
            GravitySimulator.UnregisterWormhole(this);
            SetVisualsEnabled(false);
        }

        private void OnDestroy()
        {
            GravitySimulator.UnregisterWormhole(this);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _spinAngle = Mathf.Repeat(_spinAngle + (_ringSpinSpeed * dt), 360f);

            if (_portalAPulseRemaining > 0f)
            {
                _portalAPulseRemaining = Mathf.Max(0f, _portalAPulseRemaining - dt);
            }

            if (_portalBPulseRemaining > 0f)
            {
                _portalBPulseRemaining = Mathf.Max(0f, _portalBPulseRemaining - dt);
            }

            UpdatePortalVisuals();
        }

        /// <summary>
        /// 스테이지 양측에 청색/주황색 포털 쌍을 행성 궤도·화면 경계와 겹치지 않게 배치하고 출구 방향을 설정합니다.
        /// </summary>
        public void Configure(
            Vector2 barycenter,
            StarStageData stageData,
            IReadOnlyList<OrbitingPlanet> activePlanets)
        {
            EnsureVisualsInitialized();

            int stageNum = stageData != null ? Mathf.Max(1, stageData.stageNumber) : 1;
            float sideSign = (stageNum % 2 == 0) ? 1f : -1f;

            // 화면 가로 폭 [-5, +5] 안에 여유 있게 들어오며, 대각선 반대편에서 항성 뒤편 공략 각도를 형성
            float lateralX = 3.55f * sideSign;
            _portalAPosition = new Vector2(barycenter.x - lateralX, barycenter.y - 2.65f);
            _portalBPosition = new Vector2(barycenter.x + lateralX, barycenter.y + 2.45f);

            // 출구 방향은 반대쪽 포털에서 항성(barycenter)을 살짝 감아 도는 유려한 커브 각도로 지정
            Vector2 dirFromBToStar = (barycenter - _portalBPosition).normalized;
            Vector2 dirFromAToStar = (barycenter - _portalAPosition).normalized;
            _portalBExitDir = GravitySimulator.RotateVector2(dirFromBToStar, -12f * sideSign).normalized;
            _portalAExitDir = GravitySimulator.RotateVector2(dirFromAToStar, 12f * sideSign).normalized;

            _portalAPulseRemaining = 0f;
            _portalBPulseRemaining = 0f;

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            SetVisualsEnabled(true);
            UpdatePortalVisuals();
        }

        /// <summary>
        /// 웜홀 포털 기믹을 비활성화합니다.
        /// </summary>
        public void Deactivate()
        {
            _portalAPulseRemaining = 0f;
            _portalBPulseRemaining = 0f;
            SetVisualsEnabled(false);
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// [단일 진실 공급원] 선분(segA → segB)이 PortalA 또는 PortalB에 진입했는지 판정하고,
        /// 진입 시 속력(Magnitude)을 유지한 반대쪽 포털 출구 좌표 및 출구 속도를 산출합니다.
        /// </summary>
        public bool TryTeleportSegment(
            Vector2 segA,
            Vector2 segB,
            Vector2 incomingVelocity,
            out float hitT,
            out Vector2 enterPoint,
            out Vector2 exitPoint,
            out Vector2 exitVelocity,
            out bool enteredPortalA)
        {
            hitT = 2f;
            enterPoint = segB;
            exitPoint = segB;
            exitVelocity = incomingVelocity;
            enteredPortalA = true;

            if (!isActiveAndEnabled)
            {
                return false;
            }

            bool hitA = TryIntersectCircle(segA, segB, _portalAPosition, _portalRadius, out float tA, out Vector2 ptA);
            bool hitB = TryIntersectCircle(segA, segB, _portalBPosition, _portalRadius, out float tB, out Vector2 ptB);

            if (!hitA && !hitB)
            {
                return false;
            }

            if (hitA && (!hitB || tA <= tB))
            {
                enteredPortalA = true;
                hitT = tA;
                enterPoint = ptA;
                Vector2 outDir = _portalBExitDir;
                exitPoint = _portalBPosition + (outDir * (_portalRadius + _exitClearanceOffset));
                float speed = Mathf.Max(2.2f, incomingVelocity.magnitude);
                exitVelocity = outDir * speed;
                return true;
            }

            enteredPortalA = false;
            hitT = tB;
            enterPoint = ptB;
            Vector2 outDirA = _portalAExitDir;
            exitPoint = _portalAPosition + (outDirA * (_portalRadius + _exitClearanceOffset));
            float speedA = Mathf.Max(2.2f, incomingVelocity.magnitude);
            exitVelocity = outDirA * speedA;
            return true;
        }

        /// <summary>
        /// 실제 운석이 웜홀을 통과했을 때 포털 펄스 연출과 텔레포트 이벤트를 발행합니다.
        /// </summary>
        public void NotifyTeleported(Vector2 enterPoint, Vector2 exitPoint, bool enteredPortalA)
        {
            _portalAPulseRemaining = 0.28f;
            _portalBPulseRemaining = 0.28f;

            Color enterColor = enteredPortalA ? _portalAColor : _portalBColor;
            Color exitColor = enteredPortalA ? _portalBColor : _portalAColor;
            OnWormholeTeleported?.Invoke(enterPoint, exitPoint, enterColor, exitColor);
        }

        private static bool TryIntersectCircle(
            Vector2 a,
            Vector2 b,
            Vector2 center,
            float radius,
            out float hitT,
            out Vector2 hitPoint)
        {
            Vector2 d = b - a;
            Vector2 f = a - center;
            float rSqr = radius * radius;

            if (f.sqrMagnitude <= rSqr)
            {
                hitT = 0f;
                hitPoint = a;
                return true;
            }

            float aCoeff = Vector2.Dot(d, d);
            if (aCoeff <= SegmentEpsilon)
            {
                hitT = 0f;
                hitPoint = b;
                return false;
            }

            float bCoeff = 2f * Vector2.Dot(f, d);
            float cCoeff = Vector2.Dot(f, f) - rSqr;
            float disc = (bCoeff * bCoeff) - (4f * aCoeff * cCoeff);
            if (disc < 0f)
            {
                hitT = 0f;
                hitPoint = b;
                return false;
            }

            float t = (-bCoeff - Mathf.Sqrt(disc)) / (2f * aCoeff);
            if (t >= 0f && t <= 1f)
            {
                hitT = t;
                hitPoint = a + (d * t);
                return true;
            }

            hitT = 0f;
            hitPoint = b;
            return false;
        }

        private void EnsureVisualsInitialized()
        {
            if (_isVisualInitialized)
            {
                return;
            }

            float step = (Mathf.PI * 2f) / PortalRingSegments;
            for (int i = 0; i < PortalRingSegments; i++)
            {
                float rad = i * step;
                _unitRingPoints[i] = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
            }

            _portalACore = CreateCoreSprite("PortalA_Core", new Color(0.04f, 0.14f, 0.24f, 0.92f));
            _portalBCore = CreateCoreSprite("PortalB_Core", new Color(0.22f, 0.10f, 0.04f, 0.92f));
            _portalARing = GimmickVisualUtility.CreateLineRenderer("PortalA_Ring", transform, sortingOrder: 5, loop: true);
            _portalBRing = GimmickVisualUtility.CreateLineRenderer("PortalB_Ring", transform, sortingOrder: 5, loop: true);
            _portalAArrow = GimmickVisualUtility.CreateLineRenderer("PortalA_ExitChevron", transform, sortingOrder: 6, loop: false);
            _portalBArrow = GimmickVisualUtility.CreateLineRenderer("PortalB_ExitChevron", transform, sortingOrder: 6, loop: false);

            _isVisualInitialized = true;
        }

        private SpriteRenderer CreateCoreSprite(string objName, Color coreColor)
        {
            Transform existing = transform.Find(objName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(objName);
            go.transform.SetParent(transform, false);
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null)
            {
                sr = go.AddComponent<SpriteRenderer>();
            }

            sr.sprite = GimmickVisualUtility.GetSharedDiscSprite();
            sr.color = coreColor;
            sr.sortingOrder = 4;
            return sr;
        }

        private void SetVisualsEnabled(bool isEnabled)
        {
            if (_portalACore != null) _portalACore.enabled = isEnabled;
            if (_portalBCore != null) _portalBCore.enabled = isEnabled;
            if (_portalARing != null) _portalARing.enabled = isEnabled;
            if (_portalBRing != null) _portalBRing.enabled = isEnabled;
            if (_portalAArrow != null) _portalAArrow.enabled = isEnabled;
            if (_portalBArrow != null) _portalBArrow.enabled = isEnabled;
        }

        private void UpdatePortalVisuals()
        {
            if (!_isVisualInitialized)
            {
                return;
            }

            float pulseA = _portalAPulseRemaining > 0f ? Mathf.Clamp01(_portalAPulseRemaining / 0.28f) : 0f;
            float pulseB = _portalBPulseRemaining > 0f ? Mathf.Clamp01(_portalBPulseRemaining / 0.28f) : 0f;

            RenderSinglePortal(_portalACore, _portalARing, _portalAArrow, _portalAPosition, _portalAExitDir, _portalAColor, pulseA, _spinAngle);
            RenderSinglePortal(_portalBCore, _portalBRing, _portalBArrow, _portalBPosition, _portalBExitDir, _portalBColor, pulseB, -_spinAngle);
        }

        private void RenderSinglePortal(
            SpriteRenderer core,
            LineRenderer ring,
            LineRenderer chevron,
            Vector2 center,
            Vector2 exitDir,
            Color portalColor,
            float pulseT,
            float spinDeg)
        {
            float diameter = (_portalRadius * 1.75f) * (1f + (pulseT * 0.22f));
            if (core != null)
            {
                core.transform.position = new Vector3(center.x, center.y, -0.02f);
                core.transform.localScale = new Vector3(diameter, diameter, 1f);
            }

            if (ring != null)
            {
                float spinRad = spinDeg * Mathf.Deg2Rad;
                float cosSpin = Mathf.Cos(spinRad);
                float sinSpin = Mathf.Sin(spinRad);
                float r = _portalRadius * (1f + (pulseT * 0.14f));

                for (int i = 0; i < PortalRingSegments; i++)
                {
                    Vector3 unit = _unitRingPoints[i];
                    float rx = (unit.x * cosSpin) - (unit.y * sinSpin);
                    float ry = (unit.x * sinSpin) + (unit.y * cosSpin);
                    float wobble = 1f + (0.045f * Mathf.Sin((i * 0.6f) + (Time.unscaledTime * 5f)));
                    _ringWorkBuffer[i] = new Vector3(
                        center.x + (rx * r * wobble),
                        center.y + (ry * r * wobble),
                        -0.03f);
                }

                Color c = Color.Lerp(portalColor, Color.white, pulseT * 0.65f);
                ring.positionCount = PortalRingSegments;
                ring.SetPositions(_ringWorkBuffer);
                ring.widthMultiplier = Mathf.Lerp(0.055f, 0.095f, pulseT);
                ring.startColor = c;
                ring.endColor = c;
            }

            if (chevron != null)
            {
                // 포털 외곽 출구 방향을 직관적으로 안내하는 3점 화살촉(Chevron)
                Vector2 perp = new Vector2(-exitDir.y, exitDir.x);
                Vector2 tip = center + (exitDir * (_portalRadius + 0.30f));
                Vector2 wingLeft = tip - (exitDir * 0.16f) + (perp * 0.14f);
                Vector2 wingRight = tip - (exitDir * 0.16f) - (perp * 0.14f);

                _chevronBuffer[0] = new Vector3(wingLeft.x, wingLeft.y, -0.04f);
                _chevronBuffer[1] = new Vector3(tip.x, tip.y, -0.04f);
                _chevronBuffer[2] = new Vector3(wingRight.x, wingRight.y, -0.04f);

                Color arrowColor = portalColor;
                arrowColor.a = Mathf.Lerp(0.65f, 1f, pulseT);
                chevron.positionCount = 3;
                chevron.SetPositions(_chevronBuffer);
                chevron.widthMultiplier = 0.042f;
                chevron.startColor = arrowColor;
                chevron.endColor = arrowColor;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _portalRadius = Mathf.Max(0.2f, _portalRadius);
            _exitClearanceOffset = Mathf.Max(0.05f, _exitClearanceOffset);
        }
#endif
    }
}
