using System;
using StarForger.Core;
using StarForger.Data;
using UnityEngine;

namespace StarForger.Celestial.Gimmicks
{
    /// <summary>
    /// 중심 별 주위를 공전하는 부채꼴 방어막 호(100° ~ 130°)를 생성하는 아크 실드 기믹입니다.
    /// 수학적 각도/반경 교차 판정을 AsteroidProjectile과 TrajectoryPredictor가 동일하게 공유하여 오차 0을 보장합니다.
    /// </summary>
    [DefaultExecutionOrder(-45)]
    public class ArcShieldGimmick : MonoBehaviour
    {
        private const int ArcSegmentCount = 36;
        private const float SegmentEpsilon = 1e-8f;

        [Header("아크 실드 형태 및 공전 설정")]
        [Tooltip("기본 방어막 공전 반지름 (Configure 시 중심 별 크기에 맞춰 자동 보정됨)")]
        [SerializeField, Min(0.6f)] private float _shieldRadius = 1.18f;

        [Tooltip("방어막 부채꼴 호의 중심각 (도 단위, 권장 100° ~ 130°)")]
        [SerializeField, Range(60f, 200f)] private float _arcSpanDegrees = 116f;

        [Tooltip("방어막 공전 각속도 (도/초)")]
        [SerializeField] private float _angularSpeed = 52f;

        [Tooltip("선분-호 충돌 판정용 반지름 두께 여유 (월드 단위)")]
        [SerializeField, Min(0.02f)] private float _shieldThicknessHalf = 0.085f;

        [Header("시각 연출 설정")]
        [Tooltip("방어막 기본 선 두께")]
        [SerializeField, Min(0.02f)] private float _lineWidth = 0.09f;

        [Tooltip("방어막 기본 네온 시안 색상")]
        [SerializeField] private Color _shieldColor = new Color(0.24f, 0.88f, 1.00f, 0.94f);

        [Tooltip("운석 차단 시 순간 번쩍임 색상")]
        [SerializeField] private Color _hitFlashColor = Color.white;

        [Tooltip("차단 번쩍임 지속 시간 (초)")]
        [SerializeField, Min(0.02f)] private float _hitFlashDuration = 0.14f;

        [Tooltip("렌더링 Z 좌표")]
        [SerializeField] private float _lineZ = -0.06f;

        private readonly Vector3[] _arcPoints = new Vector3[ArcSegmentCount + 1];

        private LineRenderer _shieldLine;
        private LineRenderer _glowLine;
        private Vector2 _orbitCenter = new Vector2(0f, 1.6f);
        private float _currentAngle;
        private float _flashRemaining;
        private bool _isVisualInitialized;

        /// <summary>운석이 아크 실드에 막혀 파괴되었을 때 (충돌 월드 좌표, 실드 색상)을 전달합니다.</summary>
        public static event Action<Vector2, Color> OnShieldBlocked;

        /// <summary>현재 방어막 공전 중심 2D 좌표</summary>
        public Vector2 OrbitCenter => _orbitCenter;

        /// <summary>현재 방어막 공전 반지름</summary>
        public float ShieldRadius => _shieldRadius;

        /// <summary>현재 방어막 중심각(도)</summary>
        public float CurrentAngle => _currentAngle;

        /// <summary>방어막 호 각도 폭(도)</summary>
        public float ArcSpanDegrees => _arcSpanDegrees;

        /// <summary>방어막 기본 색상</summary>
        public Color ShieldColor => _shieldColor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticEvents()
        {
            OnShieldBlocked = null;
        }

        private void Awake()
        {
            EnsureVisualsInitialized();
        }

        private void OnEnable()
        {
            EnsureVisualsInitialized();
            GravitySimulator.RegisterArcShield(this);
        }

        private void OnDisable()
        {
            GravitySimulator.UnregisterArcShield(this);
            SetLinesEnabled(false);
        }

        private void OnDestroy()
        {
            GravitySimulator.UnregisterArcShield(this);
        }

        private void FixedUpdate()
        {
            _currentAngle = Mathf.Repeat(_currentAngle + (_angularSpeed * Time.fixedDeltaTime), 360f);
        }

        private void Update()
        {
            if (_flashRemaining > 0f)
            {
                _flashRemaining = Mathf.Max(0f, _flashRemaining - Time.unscaledDeltaTime);
            }

            UpdateArcVisual();
        }

        /// <summary>
        /// 스테이지 번호와 중심 별 반경에 맞춰 아크 실드를 결정론적으로 초기화하고 활성화합니다.
        /// </summary>
        public void Configure(Vector2 orbitCenter, float starCollisionRadius, StarStageData stageData)
        {
            EnsureVisualsInitialized();

            int stageNum = stageData != null ? Mathf.Max(1, stageData.stageNumber) : 1;
            bool isBoss = stageData != null && stageData.isBossStage;

            _orbitCenter = orbitCenter;
            // 중심 별 외곽보다 여유 있게 떨어지고 최내곽 행성 궤도(>= 1.66) 안쪽에 안전하게 위치
            _shieldRadius = Mathf.Clamp(starCollisionRadius + 0.56f, 1.04f, 1.38f);

            // 스테이지 번호 기반 결정론적 호 폭(100° ~ 130°) 및 각속도(46° ~ 72°/s)
            float spanStep = (stageNum * 13) % 31; // 0..30
            _arcSpanDegrees = Mathf.Clamp((isBoss ? 114f : 100f) + (spanStep * (isBoss ? 0.52f : 0.95f)), 100f, 130f);

            float speedMag = 46f + ((stageNum * 7) % 24) + (isBoss ? 6f : 0f);
            float dirSign = (stageNum % 2 == 0) ? 1f : -1f;
            _angularSpeed = speedMag * dirSign;

            _currentAngle = Mathf.Repeat((stageNum * 47f) + 250f, 360f);
            _flashRemaining = 0f;

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            SetLinesEnabled(true);
            UpdateArcVisual();
        }

        /// <summary>
        /// 아크 실드 기믹을 깨끗하게 비활성화합니다.
        /// </summary>
        public void Deactivate()
        {
            _flashRemaining = 0f;
            SetLinesEnabled(false);
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// futureTime(초) 후 방어막 호의 중심 각도(도 단위, 0~360)를 반환합니다.
        /// </summary>
        public float GetPredictedAngle(float futureTime)
        {
            return Mathf.Repeat(_currentAngle + (_angularSpeed * futureTime), 360f);
        }

        /// <summary>
        /// [단일 진실 공급원] 선분(segA → segB)이 futureTime 시점의 아크 실드 호와 교차하는지 수학적으로 판정합니다.
        /// AsteroidProjectile과 TrajectoryPredictor가 완전히 동일한 수식을 공유합니다.
        /// </summary>
        public bool TryIntersectSegment(
            Vector2 segA,
            Vector2 segB,
            float futureTime,
            out float hitT,
            out Vector2 hitPoint)
        {
            hitT = 2f;
            hitPoint = segB;

            if (!isActiveAndEnabled)
            {
                return false;
            }

            float predictedCenterAngle = GetPredictedAngle(futureTime);
            float halfSpan = _arcSpanDegrees * 0.5f;
            float outerR = _shieldRadius + _shieldThicknessHalf;
            float innerR = Mathf.Max(0.1f, _shieldRadius - _shieldThicknessHalf);

            // 1. 시작점이 이미 방어막 띠 내부에 진입한 경우 즉시 판정
            Vector2 aOffset = segA - _orbitCenter;
            float aDist = aOffset.magnitude;
            if (aDist >= innerR && aDist <= outerR && IsWithinArc(aOffset, predictedCenterAngle, halfSpan))
            {
                hitT = 0f;
                hitPoint = segA;
                return true;
            }

            // 2. 선분과 중심 반지름(_shieldRadius) 원의 두 교점(입사·출사) 검사
            bool foundHit = false;
            CheckCircleRoots(segA, segB, _shieldRadius, predictedCenterAngle, halfSpan, ref foundHit, ref hitT, ref hitPoint);

            // 3. 스치듯 지나는 접선 충돌 보강: 외곽/내곽 두께 경계 교점도 추가 검사
            if (!foundHit)
            {
                CheckCircleRoots(segA, segB, outerR, predictedCenterAngle, halfSpan, ref foundHit, ref hitT, ref hitPoint);
                CheckCircleRoots(segA, segB, innerR, predictedCenterAngle, halfSpan, ref foundHit, ref hitT, ref hitPoint);
            }

            return foundHit;
        }

        /// <summary>
        /// 운석이 방어막에 차단되었을 때 시각적 번쩍임과 차단 이벤트를 발행합니다.
        /// </summary>
        public void NotifyBlocked(Vector2 hitPosition)
        {
            _flashRemaining = _hitFlashDuration;
            OnShieldBlocked?.Invoke(hitPosition, _shieldColor);
        }

        private void CheckCircleRoots(
            Vector2 segA,
            Vector2 segB,
            float radius,
            float centerAngleDeg,
            float halfSpanDeg,
            ref bool foundHit,
            ref float bestT,
            ref Vector2 bestPoint)
        {
            Vector2 d = segB - segA;
            float aCoeff = Vector2.Dot(d, d);
            if (aCoeff <= SegmentEpsilon)
            {
                return;
            }

            Vector2 f = segA - _orbitCenter;
            float bCoeff = 2f * Vector2.Dot(f, d);
            float cCoeff = Vector2.Dot(f, f) - (radius * radius);
            float disc = (bCoeff * bCoeff) - (4f * aCoeff * cCoeff);
            if (disc < 0f)
            {
                return;
            }

            float sqrtDisc = Mathf.Sqrt(disc);
            float inv2A = 0.5f / aCoeff;

            float t1 = (-bCoeff - sqrtDisc) * inv2A;
            if (t1 >= 0f && t1 <= 1f && t1 < bestT)
            {
                Vector2 p1 = segA + (d * t1);
                if (IsWithinArc(p1 - _orbitCenter, centerAngleDeg, halfSpanDeg))
                {
                    foundHit = true;
                    bestT = t1;
                    bestPoint = p1;
                }
            }

            float t2 = (-bCoeff + sqrtDisc) * inv2A;
            if (t2 >= 0f && t2 <= 1f && t2 < bestT)
            {
                Vector2 p2 = segA + (d * t2);
                if (IsWithinArc(p2 - _orbitCenter, centerAngleDeg, halfSpanDeg))
                {
                    foundHit = true;
                    bestT = t2;
                    bestPoint = p2;
                }
            }
        }

        private static bool IsWithinArc(Vector2 offsetFromCenter, float centerAngleDeg, float halfSpanDeg)
        {
            if (offsetFromCenter.sqrMagnitude <= SegmentEpsilon)
            {
                return false;
            }

            float pointAngleDeg = Mathf.Atan2(offsetFromCenter.y, offsetFromCenter.x) * Mathf.Rad2Deg;
            float delta = Mathf.Abs(Mathf.DeltaAngle(pointAngleDeg, centerAngleDeg));
            return delta <= halfSpanDeg;
        }

        private void EnsureVisualsInitialized()
        {
            if (_isVisualInitialized)
            {
                return;
            }

            _glowLine = GimmickVisualUtility.CreateLineRenderer("ArcShield_Glow", transform, sortingOrder: 3, loop: false);
            _shieldLine = GimmickVisualUtility.CreateLineRenderer("ArcShield_Core", transform, sortingOrder: 4, loop: false);
            if (_shieldLine != null) _shieldLine.positionCount = ArcSegmentCount + 1;
            if (_glowLine != null) _glowLine.positionCount = ArcSegmentCount + 1;
            _isVisualInitialized = true;
        }

        private void SetLinesEnabled(bool isEnabled)
        {
            if (_shieldLine != null)
            {
                _shieldLine.enabled = isEnabled;
            }

            if (_glowLine != null)
            {
                _glowLine.enabled = isEnabled;
            }
        }

        private void UpdateArcVisual()
        {
            if (_shieldLine == null)
            {
                return;
            }

            float halfSpan = _arcSpanDegrees * 0.5f;
            float startAngle = _currentAngle - halfSpan;
            float step = _arcSpanDegrees / ArcSegmentCount;

            for (int i = 0; i <= ArcSegmentCount; i++)
            {
                float rad = (startAngle + (step * i)) * Mathf.Deg2Rad;
                _arcPoints[i] = new Vector3(
                    _orbitCenter.x + (Mathf.Cos(rad) * _shieldRadius),
                    _orbitCenter.y + (Mathf.Sin(rad) * _shieldRadius),
                    _lineZ);
            }

            float flashT = _hitFlashDuration > 0f ? Mathf.Clamp01(_flashRemaining / _hitFlashDuration) : 0f;
            float pulse = 0.5f + (0.5f * Mathf.Sin(Time.unscaledTime * 5.2f));
            Color coreColor = Color.Lerp(_shieldColor, _hitFlashColor, flashT);
            float coreWidth = _lineWidth * Mathf.Lerp(1f, 1.45f, flashT);

            if (_shieldLine.positionCount != ArcSegmentCount + 1) _shieldLine.positionCount = ArcSegmentCount + 1;
            _shieldLine.SetPositions(_arcPoints);
            _shieldLine.widthMultiplier = coreWidth;
            _shieldLine.startColor = coreColor;
            _shieldLine.endColor = coreColor;
            if (!_shieldLine.enabled)
            {
                _shieldLine.enabled = true;
            }

            if (_glowLine != null)
            {
                Color glowColor = coreColor;
                glowColor.a = Mathf.Lerp(0.22f, 0.38f, pulse) + (0.35f * flashT);
                if (_glowLine.positionCount != ArcSegmentCount + 1) _glowLine.positionCount = ArcSegmentCount + 1;
                _glowLine.SetPositions(_arcPoints);
                _glowLine.widthMultiplier = coreWidth * 2.4f;
                _glowLine.startColor = glowColor;
                _glowLine.endColor = glowColor;
                if (!_glowLine.enabled)
                {
                    _glowLine.enabled = true;
                }
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _shieldRadius = Mathf.Max(0.6f, _shieldRadius);
            _arcSpanDegrees = Mathf.Clamp(_arcSpanDegrees, 60f, 200f);
            _shieldThicknessHalf = Mathf.Max(0.02f, _shieldThicknessHalf);
            _lineWidth = Mathf.Max(0.02f, _lineWidth);
            _hitFlashDuration = Mathf.Max(0.02f, _hitFlashDuration);
        }
#endif
    }
}
