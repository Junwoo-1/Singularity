using System.Collections.Generic;
using StarForger.Celestial;
using StarForger.Celestial.Gimmicks;
using UnityEngine;

namespace StarForger.Core
{
    /// <summary>
    /// GravitySimulator 궤적 예측 시뮬레이션 결과(절단 지점 수, 충돌 여부, 스윙바이 예고 여부, 웜홀 세그먼트 분할, 누적 길이)를 담는 무할당 구조체입니다.
    /// </summary>
    public struct TrajectorySimulationResult
    {
        public int PointCount;
        public bool HitStar;
        public bool HitPlanet;
        public bool TriggeredSwingBy;
        public float TotalLength;
        public int SegmentCount;
        public int SegmentBreak0;
        public int SegmentBreak1;
        public int WormholeTeleportCount;

        /// <summary>별 또는 행성/장애물에 충돌하여 예측선이 조기 절단되었는지 여부</summary>
        public bool HitCelestial => HitStar || HitPlanet;
    }

    /// <summary>
    /// 씬에 활성화된 모든 GravitySource와 중심 별(TargetStar)을 관리하며,
    /// 중력 가속도와 궤도 에너지 손실(접선 감쇠) 통합 적분 및 궤적 예측 시뮬레이션을 단일 진실 공급원으로 제공하는 정적 시뮬레이터입니다.
    /// </summary>
    public static class GravitySimulator
    {
        private const float MinSqrDistanceEpsilon = 1e-8f;
        private const float SafeMinDistanceFloor = 0.01f;

        /// <summary>기본 접선 궤도 에너지 감쇠율 (초당 감쇠 계수)</summary>
        public const float DefaultTangentialDecayRate = 0.68f;

        /// <summary>항성 근접 시 코로나 항력에 의한 최대 감쇠 배율</summary>
        public const float MaxCoronaDragMultiplier = 1.8f;

        /// <summary>코로나 항력이 서서히 강해지기 시작하는 항성 반지름 배수</summary>
        private const float CoronaOuterRadiusMultiplier = 3.4f;

        /// <summary>고속 스윙바이/강타 커브 샷의 에너지 보존이 시작되는 속도 기준 (u/s)</summary>
        private const float HighSpeedPreserveStart = 7.5f;

        /// <summary>최대 고속 보존 구간 폭 (u/s)</summary>
        private const float HighSpeedPreserveSpan = 6.5f;

        /// <summary>고속 커브 샷에서 유지되는 최소 감쇠 비율 (항성 뒤편 선회 허용)</summary>
        private const float HighSpeedMinDecayFactor = 0.36f;

        private static readonly List<GravitySource> s_sources = new List<GravitySource>(16);
        private static readonly List<ArcShieldGimmick> s_arcShields = new List<ArcShieldGimmick>(4);
        private static readonly List<BlackHoleGimmick> s_blackHoles = new List<BlackHoleGimmick>(4);
        private static readonly List<WormholeGimmick> s_wormholes = new List<WormholeGimmick>(4);
        private static TargetStar s_primaryStar;
        private static BinaryStarGimmick s_binaryStar;
        private static float s_globalSwingByRadiusMultiplier = 1f;
        private static float s_globalSwingByScoreBonus = 0f;

        /// <summary>현재 등록된 활성 중력원 목록 (읽기 전용).</summary>
        public static IReadOnlyList<GravitySource> ActiveSources => s_sources;

        /// <summary>현재 등록된 활성 아크 실드 기믹 목록 (읽기 전용).</summary>
        public static IReadOnlyList<ArcShieldGimmick> ActiveArcShields => s_arcShields;

        /// <summary>현재 등록된 활성 블랙홀 기믹 목록 (읽기 전용).</summary>
        public static IReadOnlyList<BlackHoleGimmick> ActiveBlackHoles => s_blackHoles;

        /// <summary>현재 등록된 활성 웜홀 기믹 목록 (읽기 전용).</summary>
        public static IReadOnlyList<WormholeGimmick> ActiveWormholes => s_wormholes;

        /// <summary>현재 씬에 등록된 중심 항성 참조.</summary>
        public static TargetStar PrimaryStar => s_primaryStar;

        /// <summary>현재 활성화된 쌍성계 기믹 참조 (없으면 null).</summary>
        public static BinaryStarGimmick ActiveBinaryStar => s_binaryStar;

        /// <summary>챕터 완성 영구 패시브에 의해 행성·블랙홀 스윙바이 감지 반경에 곱해지는 전역 배율 (기본 1.0).</summary>
        public static float GlobalSwingByRadiusMultiplier
        {
            get => s_globalSwingByRadiusMultiplier;
            set => s_globalSwingByRadiusMultiplier = Mathf.Clamp(value, 1f, 2f);
        }

        /// <summary>챕터 완성 영구 패시브에 의해 스윙바이(x2 이상) 명중 시 추가되는 보너스 비율 (예: 0.13 = +13%).</summary>
        public static float GlobalSwingByScoreBonus
        {
            get => s_globalSwingByScoreBonus;
            set => s_globalSwingByScoreBonus = Mathf.Clamp(value, 0f, 3f);
        }

        /// <summary>
        /// Domain Reload 비활성화 환경에서도 Play 시작 시 정적 레지스트리를 초기화합니다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            s_sources.Clear();
            s_arcShields.Clear();
            s_blackHoles.Clear();
            s_wormholes.Clear();
            s_primaryStar = null;
            s_binaryStar = null;
            s_globalSwingByRadiusMultiplier = 1f;
            s_globalSwingByScoreBonus = 0f;
        }

        public static void RegisterArcShield(ArcShieldGimmick shield)
        {
            if (shield != null && !s_arcShields.Contains(shield)) s_arcShields.Add(shield);
        }

        public static void UnregisterArcShield(ArcShieldGimmick shield)
        {
            if (shield != null) s_arcShields.Remove(shield);
        }

        public static void RegisterBinaryStar(BinaryStarGimmick binaryStar)
        {
            if (binaryStar != null) s_binaryStar = binaryStar;
        }

        public static void UnregisterBinaryStar(BinaryStarGimmick binaryStar)
        {
            if (s_binaryStar == binaryStar) s_binaryStar = null;
        }

        public static void RegisterBlackHole(BlackHoleGimmick blackHole)
        {
            if (blackHole != null && !s_blackHoles.Contains(blackHole)) s_blackHoles.Add(blackHole);
        }

        public static void UnregisterBlackHole(BlackHoleGimmick blackHole)
        {
            if (blackHole != null) s_blackHoles.Remove(blackHole);
        }

        public static void RegisterWormhole(WormholeGimmick wormhole)
        {
            if (wormhole != null && !s_wormholes.Contains(wormhole)) s_wormholes.Add(wormhole);
        }

        public static void UnregisterWormhole(WormholeGimmick wormhole)
        {
            if (wormhole != null) s_wormholes.Remove(wormhole);
        }

        /// <summary>
        /// 중심 항성(TargetStar)을 등록해 접선 에너지 감쇠 및 예측선 충돌 절단의 기준으로 사용합니다.
        /// </summary>
        public static void RegisterPrimaryStar(TargetStar star)
        {
            if (star != null)
            {
                s_primaryStar = star;
            }
        }

        /// <summary>
        /// 중심 항성 등록을 해제합니다.
        /// </summary>
        public static void UnregisterPrimaryStar(TargetStar star)
        {
            if (s_primaryStar == star)
            {
                s_primaryStar = null;
            }
        }

        /// <summary>
        /// 활성 중심 항성의 현재 월드 위치와 충돌 반경을 조회합니다.
        /// </summary>
        public static bool TryGetPrimaryStar(out Vector2 starPosition, out float starRadius)
        {
            return TryGetPrimaryStarAtTime(0f, out starPosition, out starRadius);
        }

        /// <summary>
        /// 지정한 시간 오프셋(초) 시점의 활성 중심 항성 월드 위치와 충돌 반경을 조회합니다.
        /// 쌍성계(BinaryStar) 활성 시 주성의 미래 공전 좌표를 정확히 반환합니다.
        /// </summary>
        public static bool TryGetPrimaryStarAtTime(float timeOffset, out Vector2 starPosition, out float starRadius)
        {
            if (s_primaryStar != null && s_primaryStar.isActiveAndEnabled)
            {
                GravitySource starGravity = s_primaryStar.GravitySource;
                starPosition = (timeOffset > 0f && starGravity != null)
                    ? starGravity.GetPositionAtTime(timeOffset)
                    : s_primaryStar.Position;
                starRadius = s_primaryStar.CollisionWorldRadius;
                return true;
            }

            starPosition = Vector2.zero;
            starRadius = 0f;
            return false;
        }

        /// <summary>
        /// 활성 중력원을 시뮬레이터에 등록합니다.
        /// </summary>
        public static void Register(GravitySource source)
        {
            if (source != null && !s_sources.Contains(source))
            {
                s_sources.Add(source);
            }
        }

        /// <summary>
        /// 중력원을 시뮬레이터에서 등록 해제합니다.
        /// </summary>
        public static void Unregister(GravitySource source)
        {
            if (source != null)
            {
                s_sources.Remove(source);
            }
        }

        /// <summary>
        /// 지정한 월드 위치에 작용하는 모든 활성 중력원의 총 중력 가속도를 계산해 반환합니다.
        /// </summary>
        public static Vector2 CalculateAcceleration(Vector2 position)
        {
            return CalculateAcceleration(position, 0f);
        }

        /// <summary>
        /// 지정한 시간 오프셋(초) 시점의 천체 위치를 기준으로 특정 월드 위치에 작용하는 총 중력 가속도를 계산합니다.
        /// </summary>
        public static Vector2 CalculateAcceleration(Vector2 position, float timeOffset)
        {
            int count = s_sources.Count;
            if (count == 0)
            {
                return Vector2.zero;
            }

            Vector2 totalAcceleration = Vector2.zero;

            for (int i = count - 1; i >= 0; i--)
            {
                GravitySource source = s_sources[i];
                if (source == null)
                {
                    // 파괴된 중력원 잔여 참조를 지연 정리하여 레지스트리 오염 방지
                    s_sources.RemoveAt(i);
                    continue;
                }

                if (!source.isActiveAndEnabled)
                {
                    continue;
                }

                float strength = source.GravityStrength;
                if (strength <= 0f)
                {
                    continue;
                }

                Vector2 sourcePosition = timeOffset > 0f
                    ? source.GetPositionAtTime(timeOffset)
                    : source.Position;

                Vector2 toSource = sourcePosition - position;
                float sqrDistance = toSource.sqrMagnitude;
                float influenceRadius = source.InfluenceRadius;

                if (sqrDistance <= MinSqrDistanceEpsilon || sqrDistance > influenceRadius * influenceRadius)
                {
                    continue;
                }

                float distance = Mathf.Sqrt(sqrDistance);
                float clampedDistance = Mathf.Max(distance, Mathf.Max(source.MinDistance, SafeMinDistanceFloor));
                float accelMagnitude = strength / (clampedDistance * clampedDistance);

                // (toSource / distance) * accelMagnitude 와 동일하며 추가 제곱근 연산을 생략
                totalAcceleration += toSource * (accelMagnitude / distance);
            }

            return totalAcceleration;
        }

        /// <summary>
        /// [단일 진실 공급원] 등록된 중심 항성 기준으로 중력 가속도와 궤도 접선 에너지 감쇠를 적용한 다음 속도를 반환합니다.
        /// AsteroidProjectile.FixedUpdate와 TrajectoryPredictor가 완전히 동일한 수식을 공유합니다.
        /// </summary>
        public static Vector2 IntegrateVelocity(
            Vector2 position,
            Vector2 currentVelocity,
            float dt,
            float timeOffset = 0f,
            float tangentialDecayRate = DefaultTangentialDecayRate)
        {
            if (TryGetPrimaryStarAtTime(timeOffset, out Vector2 starPosition, out float starRadius))
            {
                return IntegrateVelocity(
                    position,
                    currentVelocity,
                    dt,
                    starPosition,
                    starRadius,
                    timeOffset,
                    tangentialDecayRate);
            }

            Vector2 acceleration = CalculateAcceleration(position, timeOffset);
            return currentVelocity + (acceleration * dt);
        }

        /// <summary>
        /// [단일 진실 공급원] 중력 가속도 적분 후 중심 항성 기준 접선 성분(v⊥)에만 코로나 비례 에너지 감쇠를 적용합니다.
        /// 항성 방향 낙하 성분(v∥)은 온전히 보존되며, 고속 스윙바이 샷은 감쇠가 완화되어 항성 뒤편 선회가 가능합니다.
        /// </summary>
        public static Vector2 IntegrateVelocity(
            Vector2 position,
            Vector2 currentVelocity,
            float dt,
            Vector2 starPosition,
            float starRadius,
            float timeOffset = 0f,
            float tangentialDecayRate = DefaultTangentialDecayRate)
        {
            Vector2 acceleration = CalculateAcceleration(position, timeOffset);
            Vector2 velocity = currentVelocity + (acceleration * dt);

            if (dt <= 0f || tangentialDecayRate <= 0f || starRadius <= 0f)
            {
                return velocity;
            }

            Vector2 toStar = starPosition - position;
            float sqrDist = toStar.sqrMagnitude;
            if (sqrDist <= MinSqrDistanceEpsilon)
            {
                return velocity;
            }

            float dist = Mathf.Sqrt(sqrDist);
            Vector2 toStarDir = toStar / dist;

            // 속도를 항성 방향 낙하 성분(v∥)과 공전 접선 성분(v⊥)으로 분해
            float radialSpeed = Vector2.Dot(velocity, toStarDir);
            Vector2 radialVelocity = toStarDir * radialSpeed;
            Vector2 tangentialVelocity = velocity - radialVelocity;

            if (tangentialVelocity.sqrMagnitude <= MinSqrDistanceEpsilon)
            {
                return velocity;
            }

            // 항성 표면에 가까울수록 코로나 항력으로 최대 1.8배 감쇠 강화
            float coronaOuterRadius = Mathf.Max(starRadius * CoronaOuterRadiusMultiplier, starRadius + 1.6f);
            float proximityT = 1f - Mathf.Clamp01((dist - starRadius) / Mathf.Max(0.1f, coronaOuterRadius - starRadius));
            float coronaDragMultiplier = 1f + ((MaxCoronaDragMultiplier - 1f) * proximityT * proximityT);

            // 고속 커브/스윙바이 샷은 감쇠를 완화해 항성 뒤편을 돌아 타격할 수 있도록 밸런싱
            float speed = velocity.magnitude;
            float highSpeedT = Mathf.Clamp01((speed - HighSpeedPreserveStart) / HighSpeedPreserveSpan);
            float speedDecayFactor = Mathf.Lerp(1f, HighSpeedMinDecayFactor, highSpeedT);

            float effectiveDecayRate = tangentialDecayRate * coronaDragMultiplier * speedDecayFactor;
            float tangentialDamping = Mathf.Exp(-effectiveDecayRate * dt);

            return radialVelocity + (tangentialVelocity * tangentialDamping);
        }

        /// <summary>
        /// 2D 속도 벡터를 지정한 각도(도 단위)만큼 회전시킵니다.
        /// TrajectoryPredictor와 AsteroidSpawner가 동일한 확산 각도 공식을 공유합니다.
        /// </summary>
        public static Vector2 RotateVector2(Vector2 vector, float angleDegrees)
        {
            if (Mathf.Approximately(angleDegrees, 0f))
            {
                return vector;
            }

            float radians = angleDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(
                vector.x * cos - vector.y * sin,
                vector.x * sin + vector.y * cos);
        }

        /// <summary>
        /// 초기 위치와 속도를 기준으로 반암시적 오일러 + 접선 에너지 감쇠 적분을 수행해 버퍼에 궤적 좌표를 채웁니다. (GC 할당 없음)
        /// </summary>
        public static int SimulateTrajectory(
            Vector2 startPosition,
            Vector2 initialVelocity,
            Vector3[] outputPoints,
            float zPosition = 0f)
        {
            if (outputPoints == null)
            {
                return 0;
            }

            return SimulateTrajectory(startPosition, initialVelocity, outputPoints, outputPoints.Length, zPosition);
        }

        /// <summary>
        /// 초기 위치와 속도를 기준으로 지정한 포인트 개수만큼 버퍼에 예상 궤적 좌표를 채웁니다. (GC 할당 없음)
        /// </summary>
        public static int SimulateTrajectory(
            Vector2 startPosition,
            Vector2 initialVelocity,
            Vector3[] outputPoints,
            int pointCount,
            float zPosition = 0f)
        {
            TrajectorySimulationResult result = SimulateTrajectoryClipped(
                startPosition,
                initialVelocity,
                outputPoints,
                pointCount,
                maxArcLength: 0f,
                zPosition: zPosition,
                tangentialDecayRate: DefaultTangentialDecayRate);
            return result.PointCount;
        }

        /// <summary>
        /// AsteroidProjectile과 동일한 IntegrateVelocity 및 4대 기믹 수학 공식으로 궤적을 시뮬레이션하면서
        /// 1) 주성·쌍성 동반성·공전 행성·아크 실드·블랙홀 사건의 지평선 충돌 시 즉시 절단,
        /// 2) 웜홀 포털 통과 시 세그먼트 분리(예측당 최대 2회 제한, 0.25초 재진입 쿨타임),
        /// 3) 최대 호 길이(maxArcLength) 도달 시 절단 및 행성·블랙홀 스윙바이 황금 예고를 무할당(Zero-GC)으로 판정합니다.
        /// </summary>
        public static TrajectorySimulationResult SimulateTrajectoryClipped(
            Vector2 startPosition,
            Vector2 initialVelocity,
            Vector3[] outputPoints,
            int maxPointCount,
            float maxArcLength,
            float zPosition = 0f,
            float tangentialDecayRate = DefaultTangentialDecayRate)
        {
            TrajectorySimulationResult result = default;

            if (outputPoints == null || outputPoints.Length == 0 || maxPointCount <= 0)
            {
                return result;
            }

            int capacity = Mathf.Min(maxPointCount, outputPoints.Length);
            float dt = Time.fixedDeltaTime;

            Vector2 position = startPosition;
            Vector2 velocity = initialVelocity;

            outputPoints[0] = new Vector3(position.x, position.y, zPosition);
            int writtenCount = 1;
            int segmentCount = 1;
            int segmentBreak0 = 0;
            int segmentBreak1 = 0;
            int wormholeTeleports = 0;
            float wormholeCooldown = 0f;
            float cumulativeLength = 0f;
            bool grazedAnySwingBy = false;

            int maxSimulationSteps = capacity - 1;
            for (int step = 1; step <= maxSimulationSteps && writtenCount < capacity; step++)
            {
                if (wormholeCooldown > 0f)
                {
                    wormholeCooldown = Mathf.Max(0f, wormholeCooldown - dt);
                }

                float timeOffset = step * dt;
                bool hasStar = TryGetPrimaryStarAtTime(timeOffset, out Vector2 starPosition, out float starRadius);

                velocity = hasStar
                    ? IntegrateVelocity(position, velocity, dt, starPosition, starRadius, timeOffset, tangentialDecayRate)
                    : IntegrateVelocity(position, velocity, dt, timeOffset, tangentialDecayRate);

                Vector2 nextPosition = position + (velocity * dt);
                Vector2 segment = nextPosition - position;
                float segmentLength = segment.magnitude;

                // 1. 천체·기믹 충돌 검사 (가장 가까운 첫 이벤트 탐색)
                // hitKind: 0 = 없음, 1 = 항성/동반성, 2 = 행성/실드/블랙홀 위험체, 3 = 웜홀 텔레포트
                int hitKind = 0;
                float bestHitT = 2f;
                Vector2 bestHitPoint = nextPosition;
                Vector2 wormholeExitPoint = nextPosition;
                Vector2 wormholeExitVelocity = velocity;

                // 1a. 중심 항성 (쌍성계 시 미래 주성 위치 반영)
                if (hasStar && TryIntersectSegmentCircle(position, nextPosition, starPosition, starRadius, out float starT, out Vector2 starHit))
                {
                    hitKind = 1;
                    bestHitT = starT;
                    bestHitPoint = starHit;
                }

                // 1b. 쌍성계 동반성 (BinaryStar)
                if (s_binaryStar != null && s_binaryStar.isActiveAndEnabled)
                {
                    Vector2 companionPos = s_binaryStar.GetCompanionPredictedPosition(timeOffset);
                    float companionRadius = s_binaryStar.CompanionCollisionWorldRadius;
                    if (TryIntersectSegmentCircle(position, nextPosition, companionPos, companionRadius, out float compT, out Vector2 compHit)
                        && compT < bestHitT)
                    {
                        hitKind = 1;
                        bestHitT = compT;
                        bestHitPoint = compHit;
                    }
                }

                // 1c. 공전 행성 (OrbitingPlanet)
                int sourceCount = s_sources.Count;
                for (int i = 0; i < sourceCount; i++)
                {
                    GravitySource source = s_sources[i];
                    if (source == null || !source.isActiveAndEnabled)
                    {
                        continue;
                    }

                    OrbitingPlanet planet = source.OrbitingPlanet;
                    if (planet == null || !planet.isActiveAndEnabled)
                    {
                        continue;
                    }

                    Vector2 planetPos = planet.GetPredictedPosition(timeOffset);
                    float planetCollisionRadius = planet.CollisionWorldRadius;

                    if (TryIntersectSegmentCircle(position, nextPosition, planetPos, planetCollisionRadius, out float planetT, out Vector2 planetHit)
                        && planetT < bestHitT)
                    {
                        hitKind = 2;
                        bestHitT = planetT;
                        bestHitPoint = planetHit;
                    }
                }

                // 1d. 아크 실드 (ArcShield) — 미래 각도 기준 수학적 호 교차
                int shieldCount = s_arcShields.Count;
                for (int i = 0; i < shieldCount; i++)
                {
                    ArcShieldGimmick shield = s_arcShields[i];
                    if (shield == null || !shield.isActiveAndEnabled)
                    {
                        continue;
                    }

                    if (shield.TryIntersectSegment(position, nextPosition, timeOffset, out float shieldT, out Vector2 shieldHit)
                        && shieldT < bestHitT)
                    {
                        hitKind = 2;
                        bestHitT = shieldT;
                        bestHitPoint = shieldHit;
                    }
                }

                // 1e. 블랙홀 사건의 지평선 (BlackHole)
                int blackHoleCount = s_blackHoles.Count;
                for (int i = 0; i < blackHoleCount; i++)
                {
                    BlackHoleGimmick blackHole = s_blackHoles[i];
                    if (blackHole == null || !blackHole.isActiveAndEnabled)
                    {
                        continue;
                    }

                    if (TryIntersectSegmentCircle(position, nextPosition, blackHole.Position, blackHole.EventHorizonRadius, out float bhT, out Vector2 bhHit)
                        && bhT < bestHitT)
                    {
                        hitKind = 2;
                        bestHitT = bhT;
                        bestHitPoint = bhHit;
                    }
                }

                // 1f. 웜홀 포털 (Wormhole) — 쿨타임 0 및 최대 2회 텔레포트 제한 준수
                if (wormholeCooldown <= 0f && wormholeTeleports < WormholeGimmick.MaxPredictedTeleports)
                {
                    int wormholeCount = s_wormholes.Count;
                    for (int i = 0; i < wormholeCount; i++)
                    {
                        WormholeGimmick wormhole = s_wormholes[i];
                        if (wormhole == null || !wormhole.isActiveAndEnabled)
                        {
                            continue;
                        }

                        if (wormhole.TryTeleportSegment(
                                position,
                                nextPosition,
                                velocity,
                                out float whT,
                                out Vector2 whEnter,
                                out Vector2 whExit,
                                out Vector2 whExitVel,
                                out _)
                            && whT < bestHitT)
                        {
                            hitKind = 3;
                            bestHitT = whT;
                            bestHitPoint = whEnter;
                            wormholeExitPoint = whExit;
                            wormholeExitVelocity = whExitVel;
                        }
                    }
                }

                // 충돌/진입 지점까지 제한된 유효 선분 끝점 결정
                Vector2 effectiveEnd = hitKind != 0 ? bestHitPoint : nextPosition;
                float effectiveSegLen = hitKind != 0
                    ? Vector2.Distance(position, effectiveEnd)
                    : segmentLength;

                // 2. 최대 호 길이(maxArcLength) 초과 여부 검사
                bool clippedByLength = false;
                if (maxArcLength > 0f && effectiveSegLen > 1e-6f && cumulativeLength + effectiveSegLen >= maxArcLength)
                {
                    float remaining = Mathf.Max(0f, maxArcLength - cumulativeLength);
                    float ratio = Mathf.Clamp01(remaining / effectiveSegLen);
                    effectiveEnd = Vector2.Lerp(position, effectiveEnd, ratio);
                    effectiveSegLen = remaining;
                    hitKind = 0;
                    clippedByLength = true;
                }

                // 3. 위험체 충돌이 없는 유효 구간에서 행성·블랙홀 스윙바이 감지 반경 통과 여부 검사 (단일 진실 공급원 호출)
                if (hitKind != 2 && !grazedAnySwingBy)
                {
                    for (int i = 0; i < sourceCount; i++)
                    {
                        GravitySource source = s_sources[i];
                        if (source == null || !source.isActiveAndEnabled)
                        {
                            continue;
                        }

                        OrbitingPlanet planet = source.OrbitingPlanet;
                        if (planet == null || !planet.isActiveAndEnabled)
                        {
                            continue;
                        }

                        Vector2 planetPos = planet.GetPredictedPosition(timeOffset);
                        if (TryEvaluateSwingByZone(position, effectiveEnd, planetPos, planet.CollisionWorldRadius, planet.SwingByRadius))
                        {
                            grazedAnySwingBy = true;
                            break;
                        }
                    }

                    if (!grazedAnySwingBy)
                    {
                        for (int i = 0; i < blackHoleCount; i++)
                        {
                            BlackHoleGimmick blackHole = s_blackHoles[i];
                            if (blackHole == null || !blackHole.isActiveAndEnabled)
                            {
                                continue;
                            }

                            if (TryEvaluateSwingByZone(position, effectiveEnd, blackHole.Position, blackHole.EventHorizonRadius, blackHole.SwingByRadius))
                            {
                                grazedAnySwingBy = true;
                                break;
                            }
                        }
                    }
                }

                outputPoints[writtenCount++] = new Vector3(effectiveEnd.x, effectiveEnd.y, zPosition);
                cumulativeLength += effectiveSegLen;
                position = effectiveEnd;

                if (hitKind == 1)
                {
                    result.HitStar = true;
                    break;
                }

                if (hitKind == 2)
                {
                    result.HitPlanet = true;
                    break;
                }

                if (hitKind == 3)
                {
                    // 포털 진입으로 현재 세그먼트를 종료하고, 버퍼 여유가 있으면 반대쪽 포털에서 새 세그먼트 시작
                    if (writtenCount >= capacity)
                    {
                        break;
                    }

                    if (segmentCount == 1)
                    {
                        segmentBreak0 = writtenCount;
                    }
                    else if (segmentCount == 2)
                    {
                        segmentBreak1 = writtenCount;
                    }

                    segmentCount++;
                    wormholeTeleports++;
                    wormholeCooldown = WormholeGimmick.TeleportCooldownSeconds;

                    position = wormholeExitPoint;
                    velocity = wormholeExitVelocity;
                    outputPoints[writtenCount++] = new Vector3(position.x, position.y, zPosition);
                    continue;
                }

                if (clippedByLength)
                {
                    break;
                }
            }

            result.PointCount = writtenCount;
            result.TotalLength = cumulativeLength;
            result.SegmentCount = segmentCount;
            result.SegmentBreak0 = segmentBreak0;
            result.SegmentBreak1 = segmentBreak1;
            result.WormholeTeleportCount = wormholeTeleports;
            // 위험체 충돌로 파괴되는 경로가 아닐 때만 스윙바이 황금 예고 활성화
            result.TriggeredSwingBy = grazedAnySwingBy && !result.HitPlanet;
            return result;
        }

        /// <summary>
        /// 선분과 원의 첫 교차점을 계산하는 공용 무할당 헬퍼 (런타임 물리·예측선 공용).
        /// </summary>
        public static bool TryIntersectSegmentCircle(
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

            // 시작점이 이미 원 내부에 있는 경우
            if (f.sqrMagnitude <= rSqr)
            {
                hitT = 0f;
                hitPoint = a;
                return true;
            }

            float aCoeff = Vector2.Dot(d, d);
            if (aCoeff <= MinSqrDistanceEpsilon)
            {
                hitT = 0f;
                hitPoint = b;
                return false;
            }

            float bCoeff = 2f * Vector2.Dot(f, d);
            float cCoeff = Vector2.Dot(f, f) - rSqr;
            float discriminant = (bCoeff * bCoeff) - (4f * aCoeff * cCoeff);

            if (discriminant < 0f)
            {
                hitT = 0f;
                hitPoint = b;
                return false;
            }

            float sqrtDisc = Mathf.Sqrt(discriminant);
            float t = (-bCoeff - sqrtDisc) / (2f * aCoeff);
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

        /// <summary>
        /// [단일 진실 공급원] 비행 선분(segA → segB)이 천체의 파괴 충돌 반경은 침범하지 않으면서
        /// 스윙바이 감지 반경 안쪽을 스쳐 지나갔는지 무할당으로 판정합니다.
        /// AsteroidProjectile.FixedUpdate와 SimulateTrajectoryClipped가 동일한 수식을 공유해 고속 터널링과 예측 오차를 차단합니다.
        /// </summary>
        public static bool TryEvaluateSwingByZone(
            Vector2 segA,
            Vector2 segB,
            Vector2 bodyPosition,
            float innerHazardRadius,
            float swingByRadius)
        {
            if (swingByRadius <= innerHazardRadius)
            {
                return false;
            }

            float sqrDist = PointToSegmentSqrDistance(bodyPosition, segA, segB);
            return sqrDist > (innerHazardRadius * innerHazardRadius)
                && sqrDist <= (swingByRadius * swingByRadius);
        }

        private static float PointToSegmentSqrDistance(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float abSqr = ab.sqrMagnitude;
            if (abSqr <= MinSqrDistanceEpsilon)
            {
                return (point - a).sqrMagnitude;
            }

            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / abSqr);
            Vector2 closest = a + (ab * t);
            return (point - closest).sqrMagnitude;
        }
    }
}
