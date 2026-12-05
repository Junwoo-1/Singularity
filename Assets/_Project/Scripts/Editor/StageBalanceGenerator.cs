#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using StarForger.Data;
using UnityEngine;

namespace StarForger.Editor
{
    /// <summary>
    /// stageNumber 기반 결정론적 시드(stageNumber * 7919)로 100~500+ 스테이지 스케일에서도
    /// 후반부 수치 인플레이션 벽 없이 쾌적한 난이도 곡선(로그/점근선 목표 질량, 3성 기준 parShots,
    /// 비겹침 공전 궤도 ΔR >= 1.24f, 동적 발사대)을 생성하고, customPlanets 파싱·직렬화 및
    /// UpgradeManager 최대 강화 스펙 기준 클리어 가능성 검증을 제공합니다.
    /// </summary>
    public static class StageBalanceGenerator
    {
        /// <summary>공전 행성과 확장된 3.3x 스윙바이 링이 겹치지 않도록 보장하는 최소 인접 궤도 간격 (월드 단위)</summary>
        public const float MinSafeOrbitGap = 1.2f;

        /// <summary>자동 생성 시 사용하는 기본 인접 궤도 간격 하한 (1.2f 대비 여유 마진 확보)</summary>
        private const float AutoMinOrbitGap = 1.24f;

        /// <summary>카메라 가로 폭 10.0(x ∈ [-5, +5]) 및 발사 활주로(거리 6.8)를 침범하지 않는 최대 외곽 공전 반지름</summary>
        private const float MaxSafeOuterOrbitRadius = 4.46f;

        /// <summary>
        /// UpgradeManager 최대 강화 스펙 상수 (Mass Lv.20 = 105, MultiShot Lv.5 = 5발 × 0.38 = 1.90x, Ammo Lv.10 = +9발)
        /// </summary>
        public const float MaxUpgradeBaseMass = 105f;
        public const float MaxUpgradeMultiShotTotalMultiplier = 5f * 0.38f; // 1.90x
        public const int MaxUpgradeBonusAmmo = 9;

        /// <summary>1발당 최대 이론 질량 (105 × 1.90 = 199.5) 및 장애물 회피 시 현실 기대 질량(~72% 명중 = 143.6)</summary>
        public const float MaxTheoreticalMassPerShot = MaxUpgradeBaseMass * MaxUpgradeMultiShotTotalMultiplier;
        public const float RealisticMaxSpecMassPerShot = MaxTheoreticalMassPerShot * 0.72f;

        /// <summary>100~500+ 스테이지에서 일반/보스 목표 질량 절대 상한 (최대 강화 시 단순 체력 벽 방지)</summary>
        private const float NormalTargetMassCap = 1480f;
        private const float BossTargetMassCap = 1650f;

        private const int SeedPrimeMultiplier = 7919;

        private static readonly Color[] PlanetColorPalette =
        {
            new Color(0.45f, 0.82f, 0.98f, 1f), // 시안 블루
            new Color(0.68f, 0.62f, 0.98f, 1f), // 코즈믹 라벤더
            new Color(0.95f, 0.62f, 0.42f, 1f), // 웜 테라코타
            new Color(0.42f, 0.90f, 0.78f, 1f), // 아쿠아 민트
            new Color(0.94f, 0.78f, 0.40f, 1f), // 골드 오커
            new Color(0.86f, 0.56f, 0.92f, 1f)  // 네뷸라 바이올렛
        };

        /// <summary>
        /// CSV 행에서 수동 입력되지 않은 항목(0 또는 공백)을 보완하기 위한 생성 결과 묶음입니다.
        /// </summary>
        public struct GeneratedStageBalance
        {
            public float TargetMassScore;
            public int StartingAmmo;
            public int ParShots;
            public float StarGravityStrength;
            public float StarInfluenceRadius;
            public LaunchOriginMode LaunchOriginMode;
            public float LaunchArcHalfAngle;
            public float LaunchOrbitSpeedDeg;
            public float LaunchOrbitEccentricity;
            public float LaunchOrbitTiltDeg;
            public List<PlanetOrbitConfig> Planets;
        }

        /// <summary>
        /// CSV 수동 오버라이드 값을 우선 적용하고, 비어 있거나 0인 필드는 stageNumber 결정론적 시드로 자동 산출합니다.
        /// </summary>
        public static GeneratedStageBalance ResolveStageBalance(
            int stageNumber,
            StarEvolutionTier tier,
            float starBaseScale,
            bool isBossStage,
            float csvTargetMass,
            int csvStartingAmmo,
            int csvParShots,
            int csvPlanetCount,
            float csvStarGravity,
            float csvStarInfluenceRadius,
            LaunchOriginMode? csvLaunchMode,
            float csvLaunchArcHalfAngle,
            List<PlanetOrbitConfig> parsedCustomPlanets,
            float csvLaunchOrbitSpeedDeg = 0f,
            float csvLaunchOrbitEccentricity = 0f,
            float csvLaunchOrbitTiltDeg = -1f)
        {
            int safeStage = Mathf.Max(1, stageNumber);
            bool effectiveBoss = isBossStage || (safeStage >= 10 && safeStage % 10 == 0);
            System.Random rng = new System.Random(unchecked(safeStage * SeedPrimeMultiplier));

            float targetMass = csvTargetMass > 0f
                ? csvTargetMass
                : CalculateTargetMass(safeStage, tier, effectiveBoss);

            int startingAmmo = csvStartingAmmo > 0
                ? csvStartingAmmo
                : CalculateStartingAmmo(safeStage, tier, effectiveBoss, rng);

            int parShots = csvParShots > 0
                ? Mathf.Clamp(csvParShots, 1, startingAmmo + MaxUpgradeBonusAmmo)
                : CalculateParShots(safeStage, targetMass, startingAmmo, effectiveBoss);

            float starGravity = csvStarGravity > 0f
                ? csvStarGravity
                : CalculateStarGravity(safeStage, tier, effectiveBoss, rng);

            float starInfluence = csvStarInfluenceRadius > 0f
                ? csvStarInfluenceRadius
                : CalculateStarInfluenceRadius(starGravity);

            LaunchOriginMode launchMode = csvLaunchMode.HasValue
                ? csvLaunchMode.Value
                : CalculateLaunchOriginMode(safeStage, effectiveBoss, rng);

            bool isFullOrEllipticalOrbit = launchMode == LaunchOriginMode.FullOrbit
                || launchMode == LaunchOriginMode.EllipticalOrbit;

            float launchArcHalfAngle;
            if (launchMode == LaunchOriginMode.FixedCenter || isFullOrEllipticalOrbit)
            {
                launchArcHalfAngle = 0f;
            }
            else if (csvLaunchArcHalfAngle > 0f)
            {
                launchArcHalfAngle = Mathf.Clamp(csvLaunchArcHalfAngle, 0f, 65f);
            }
            else
            {
                launchArcHalfAngle = CalculateLaunchArcHalfAngle(safeStage, launchMode, rng);
            }

            float launchOrbitSpeedDeg = 0f;
            float launchOrbitEccentricity = 0f;
            float launchOrbitTiltDeg = 0f;

            if (isFullOrEllipticalOrbit)
            {
                if (Mathf.Abs(csvLaunchOrbitSpeedDeg) >= 0.01f)
                {
                    float sign = csvLaunchOrbitSpeedDeg < 0f ? -1f : 1f;
                    launchOrbitSpeedDeg = sign * Mathf.Clamp(Mathf.Abs(csvLaunchOrbitSpeedDeg), 6f, 35f);
                }
                else
                {
                    launchOrbitSpeedDeg = CalculateLaunchOrbitSpeedDeg(safeStage, effectiveBoss, rng);
                }
            }

            if (launchMode == LaunchOriginMode.EllipticalOrbit)
            {
                launchOrbitEccentricity = csvLaunchOrbitEccentricity > 0.001f
                    ? Mathf.Clamp(csvLaunchOrbitEccentricity, 0.15f, 0.55f)
                    : CalculateLaunchOrbitEccentricity(safeStage, effectiveBoss, rng);

                launchOrbitTiltDeg = csvLaunchOrbitTiltDeg >= 0f
                    ? Mathf.Repeat(csvLaunchOrbitTiltDeg, 180f)
                    : CalculateLaunchOrbitTiltDeg(safeStage, rng);
            }

            List<PlanetOrbitConfig> planets = parsedCustomPlanets != null && parsedCustomPlanets.Count > 0
                ? parsedCustomPlanets
                : GenerateNonOverlappingPlanets(safeStage, tier, starBaseScale, effectiveBoss, csvPlanetCount, rng);

            return new GeneratedStageBalance
            {
                TargetMassScore = targetMass,
                StartingAmmo = startingAmmo,
                ParShots = parShots,
                StarGravityStrength = starGravity,
                StarInfluenceRadius = starInfluence,
                LaunchOriginMode = launchMode,
                LaunchArcHalfAngle = launchArcHalfAngle,
                LaunchOrbitSpeedDeg = launchOrbitSpeedDeg,
                LaunchOrbitEccentricity = launchOrbitEccentricity,
                LaunchOrbitTiltDeg = launchOrbitTiltDeg,
                Planets = planets
            };
        }

        /// <summary>
        /// 100~500+ 스테이지 스케일 대응 점근선 S-커브 + 로그 꼬리 목표 질량 공식입니다.
        /// Stage 1(40) → Stage 10(180) → Stage 50(730) → Stage 100(1130) → Stage 500(1350~1650 cap)으로
        /// UpgradeManager 최대 강화 스펙에서 항상 스윙바이 숙련 플레이로 클리어 가능한 범위를 유지합니다.
        /// </summary>
        public static float CalculateTargetMass(int stageNumber, StarEvolutionTier tier, bool isBossStage = false)
        {
            int x = Mathf.Max(0, stageNumber - 1);

            // 1~100+ 구간을 완만하게 포화시키는 S-커브 + 100~500+ 로그 점근선
            float u = x / 62f;
            float sCurve = 820f * (1f - Mathf.Exp(-Mathf.Pow(u, 1.25f)));
            float logTail = 155f * Mathf.Log(1f + (x / 22f));
            float rawMass = 40f + sCurve + logTail;

            float tierMultiplier = GetTierMassMultiplier(tier);
            float bossMultiplier = isBossStage ? 1.12f : 1f;
            float cap = isBossStage ? BossTargetMassCap : NormalTargetMassCap;

            float scaled = Mathf.Clamp(rawMass * tierMultiplier * bossMultiplier, 40f, cap);
            return Mathf.Round(scaled / 10f) * 10f;
        }

        /// <summary>
        /// 패치 3 3성 마스터리 기준 최소 발사 횟수(parShots)를 자연 성장 예상 화력과 스윙바이 활용 기준으로 산출합니다.
        /// </summary>
        public static int CalculateParShots(int stageNumber, float targetMass, int startingAmmo, bool isBossStage)
        {
            int safeStage = Mathf.Max(1, stageNumber);
            float progress = Mathf.Clamp01((safeStage - 1f) / 99f);

            // 해당 스테이지 시점의 예상 평균 강화 수준 (초반 Lv.1~2 -> 100스테이지 Lv.18~20, 멀티샷 Lv.1->5)
            float expectedMassLevel = Mathf.Lerp(1f, 18.5f, Mathf.Pow(progress, 0.88f));
            float expectedBaseMass = 10f + ((expectedMassLevel - 1f) * 5f);
            float expectedMultiEff = Mathf.Lerp(1.0f, 1.48f, Mathf.Pow(progress, 0.72f));
            // 3성 기준은 스윙바이(평균 1.28x 보너스)를 잘 활용한 숙련 샷 가정
            float masteryMassPerShot = expectedBaseMass * expectedMultiEff * 1.28f;

            int rawPar = Mathf.CeilToInt(targetMass / Mathf.Max(12f, masteryMassPerShot));
            int minPar = isBossStage ? 3 : 2;
            int maxPar = Mathf.Max(minPar, Mathf.Min(startingAmmo - 1, isBossStage ? 8 : 6));
            return Mathf.Clamp(rawPar, minPar, maxPar);
        }

        /// <summary>
        /// UpgradeManager 최대 강화 스펙 기준으로 스테이지의 targetMass 및 parShots 클리어 가능성을 검증합니다.
        /// </summary>
        public static bool ValidateStageFeasibility(
            float targetMass,
            int startingAmmo,
            int parShots,
            out string warningMessage)
        {
            warningMessage = string.Empty;
            int maxTotalAmmo = startingAmmo + MaxUpgradeBonusAmmo;
            // 최대 강화 시 스윙바이 없이도 75% 탄약 이내로 클리어 가능한 안전 상한선 체크
            float realisticClearableMass = RealisticMaxSpecMassPerShot * (maxTotalAmmo * 0.85f);

            if (targetMass > realisticClearableMass)
            {
                warningMessage =
                    $"targetMass({targetMass:0})가 최대 강화 기준 현실적 클리어 상한({realisticClearableMass:0})을 초과합니다 (HP 벽 위험).";
                return false;
            }

            if (parShots > maxTotalAmmo)
            {
                warningMessage = $"parShots({parShots})가 최대 보유 탄약({maxTotalAmmo})보다 큽니다.";
                return false;
            }

            float minPossibleShotsAtMaxSpec = targetMass / (MaxTheoreticalMassPerShot * 2.0f); // x2 스윙바이 전탄 가정
            if (parShots < Mathf.FloorToInt(minPossibleShotsAtMaxSpec))
            {
                warningMessage = $"parShots({parShots})가 최대 강화 스윙바이 기준 이론 최소 샷({minPossibleShotsAtMaxSpec:0.0})보다 지나치게 낮습니다.";
                return false;
            }

            return true;
        }

        /// <summary>
        /// 스테이지 구간(1~100+)과 보스 여부에 따라 기본 지급 운석 수(6~12발)를 산출합니다.
        /// </summary>
        public static int CalculateStartingAmmo(int stageNumber, StarEvolutionTier tier, bool isBossStage, System.Random rng)
        {
            if (stageNumber <= 1)
            {
                return 6;
            }

            int baseAmmo;
            if (stageNumber <= 10)
            {
                baseAmmo = 8 + (stageNumber / 4); // 8 ~ 10
            }
            else if (stageNumber <= 40)
            {
                baseAmmo = 9 + (rng.NextDouble() < 0.50 ? 1 : 0); // 9 ~ 10
            }
            else if (stageNumber <= 75)
            {
                baseAmmo = 10 + (rng.NextDouble() < 0.55 ? 1 : 0); // 10 ~ 11
            }
            else
            {
                baseAmmo = 10 + (rng.NextDouble() < 0.70 ? 1 : 0); // 10 ~ 11
            }

            if (isBossStage)
            {
                baseAmmo = Mathf.Min(12, baseAmmo + 1);
            }

            if (tier == StarEvolutionTier.Supergiant)
            {
                baseAmmo = Mathf.Min(12, baseAmmo + 1);
            }

            return Mathf.Clamp(baseAmmo, 6, 12);
        }

        /// <summary>
        /// 줌아웃 공간 스케일(가로 폭 10.0)에 맞춰 천체 유형과 챕터 진행도에 따른 항성 중력(GM)을 산출합니다.
        /// </summary>
        public static float CalculateStarGravity(int stageNumber, StarEvolutionTier tier, bool isBossStage, System.Random rng)
        {
            float tierBase = tier switch
            {
                StarEvolutionTier.Protostar => 50f,
                StarEvolutionTier.RedDwarf => 52f,
                StarEvolutionTier.MainSequence => 66f,
                StarEvolutionTier.Subgiant => 74f,
                StarEvolutionTier.RedGiant => 80f,
                StarEvolutionTier.Supergiant => 84f,
                StarEvolutionTier.WhiteDwarf => 108f,
                StarEvolutionTier.NeutronStar => 122f,
                _ => 66f
            };

            // 1~100+ 구간 완만한 로그 상승 (최대 +26)
            float stageBonus = Mathf.Min(26f, 6.2f * Mathf.Log(1f + (Mathf.Max(0, stageNumber - 1) * 0.65f)));
            float bossBonus = isBossStage ? 6f : 0f;
            float jitter = NextRange(rng, -4f, 4f);
            float value = Mathf.Clamp(tierBase + stageBonus + bossBonus + jitter, 48f, 148f);
            return Mathf.Round(value);
        }

        /// <summary>
        /// 중심 별 중력 세기에 비례하는 영향 반경(10.5 ~ 13.8)을 산출합니다.
        /// </summary>
        public static float CalculateStarInfluenceRadius(float starGravityStrength)
        {
            float radius = 10.5f + ((starGravityStrength - 48f) * 0.033f);
            return Mathf.Round(Mathf.Clamp(radius, 10.5f, 13.8f) * 10f) * 0.1f;
        }

        /// <summary>
        /// 1챕터(1~10)는 입문용 FixedCenter/ShiftOnShot/PendulumOrbit로 구성하고,
        /// 2챕터~10챕터+(11+)는 원형(FullOrbit) 및 타원(EllipticalOrbit) 360° 공전을 주력으로 편성합니다.
        /// </summary>
        public static LaunchOriginMode CalculateLaunchOriginMode(int stageNumber, bool isBossStage, System.Random rng)
        {
            if (stageNumber <= 2)
            {
                return LaunchOriginMode.FixedCenter;
            }

            if (stageNumber <= 6)
            {
                return LaunchOriginMode.ShiftOnShot;
            }

            if (stageNumber <= 10)
            {
                return LaunchOriginMode.PendulumOrbit;
            }

            // 2~3챕터 (11~30): FullOrbit 주력 + 후반/보스 스테이지에 EllipticalOrbit 첫 도입
            if (stageNumber <= 30)
            {
                if (isBossStage || (stageNumber >= 18 && rng.NextDouble() < 0.34))
                {
                    return LaunchOriginMode.EllipticalOrbit;
                }

                return LaunchOriginMode.FullOrbit;
            }

            // 4~10챕터+ (31+): FullOrbit과 EllipticalOrbit을 약 50:50으로 다채롭게 혼합
            double ellipticalChance = isBossStage ? 0.60 : 0.50;
            return rng.NextDouble() < ellipticalChance
                ? LaunchOriginMode.EllipticalOrbit
                : LaunchOriginMode.FullOrbit;
        }

        /// <summary>
        /// FullOrbit / EllipticalOrbit 발사대의 공전 각속도(±12° ~ ±23°/s, 시계/반시계 교차)를 결정론적으로 산출합니다.
        /// </summary>
        public static float CalculateLaunchOrbitSpeedDeg(int stageNumber, bool isBossStage, System.Random rng)
        {
            float progress = Mathf.Clamp01((Mathf.Max(11, stageNumber) - 11f) / 89f);
            float baseSpeed = Mathf.Lerp(13.0f, 21.5f, progress);
            if (isBossStage)
            {
                baseSpeed += 1.5f;
            }

            float jitter = NextRange(rng, -1.5f, 1.5f);
            float magnitude = Mathf.Round(Mathf.Clamp(baseSpeed + jitter, 12f, 23f) * 2f) * 0.5f;
            // 인접 스테이지마다 시계(-)/반시계(+) 방향을 자연스럽게 교차시켜 단조로움 방지
            float sign = ((stageNumber % 2 == 0) ^ (rng.NextDouble() < 0.22)) ? -1f : 1f;
            return sign * magnitude;
        }

        /// <summary>
        /// EllipticalOrbit 발사대의 타원 이심률(0.25 ~ 0.40)을 결정론적으로 산출합니다.
        /// </summary>
        public static float CalculateLaunchOrbitEccentricity(int stageNumber, bool isBossStage, System.Random rng)
        {
            float progress = Mathf.Clamp01((Mathf.Max(11, stageNumber) - 11f) / 89f);
            float baseEcc = Mathf.Lerp(0.26f, 0.37f, progress);
            if (isBossStage)
            {
                baseEcc += 0.02f;
            }

            float jitter = NextRange(rng, -0.02f, 0.02f);
            return RoundTwoDecimals(Mathf.Clamp(baseEcc + jitter, 0.25f, 0.40f));
        }

        /// <summary>
        /// EllipticalOrbit 장축 기울기 각도(0° ~ 165°, 15° 간격)를 결정론적으로 산출합니다.
        /// </summary>
        public static float CalculateLaunchOrbitTiltDeg(int stageNumber, System.Random rng)
        {
            // stageNumber와 rng를 조합해 매 타원 스테이지마다 개성 있는 경사각 배정
            int step = (stageNumber * 5 + rng.Next(0, 12)) % 12;
            return step * 15f;
        }

        private static float CalculateLaunchArcHalfAngle(int stageNumber, LaunchOriginMode mode, System.Random rng)
        {
            float progress = Mathf.Clamp01((stageNumber - 1f) / 99f);
            float baseAngle = mode == LaunchOriginMode.PendulumOrbit
                ? Mathf.Lerp(28f, 46f, progress)
                : Mathf.Lerp(26f, 44f, progress);

            float jitter = NextRange(rng, -3f, 3f);
            return Mathf.Round(Mathf.Clamp(baseAngle + jitter, 24f, 50f));
        }

        /// <summary>
        /// 인접 궤도 간 반지름 차이 >= 1.24f(최소 기준 1.2f 이상)를 수학적으로 보장하는 공전 행성 구성을 생성합니다.
        /// 10개 챕터(1~100+) 진행에 따라 행성 수(1 -> 3), 공전 속도, 교차 회전, 행성 중력이 점진적으로 정교해집니다.
        /// </summary>
        public static List<PlanetOrbitConfig> GenerateNonOverlappingPlanets(
            int stageNumber,
            StarEvolutionTier tier,
            float starBaseScale,
            bool isBossStage,
            int csvPlanetCount,
            System.Random rng)
        {
            int planetCount = csvPlanetCount > 0
                ? Mathf.Clamp(csvPlanetCount, 1, 3)
                : DeterminePlanetCount(stageNumber, isBossStage, rng);

            List<PlanetOrbitConfig> result = new List<PlanetOrbitConfig>(planetCount);

            float safeStarScale = Mathf.Clamp(starBaseScale > 0f ? starBaseScale : 0.75f, 0.35f, 1.15f);
            float minInnerRadius = Mathf.Max(1.66f, (safeStarScale * 0.72f) + 1.02f);

            float[] radii = BuildNonOverlappingRadii(planetCount, minInnerRadius, rng);

            // 1~100+ 구간 완만한 난이도 진행도 (100 이후에도 과속 방지 클램핑)
            float progress = Mathf.Clamp01((stageNumber - 1f) / 99f);
            float baseInnerSpeed = Mathf.Lerp(74f, 152f, progress);
            if (tier == StarEvolutionTier.WhiteDwarf || tier == StarEvolutionTier.NeutronStar)
            {
                baseInnerSpeed += 10f;
            }
            if (isBossStage)
            {
                baseInnerSpeed += 8f;
            }

            int startDirectionSign = rng.NextDouble() < 0.5 ? 1 : -1;
            float baseAngleOffset = NextRange(rng, 0f, 360f);
            int colorStartOffset = rng.Next(0, PlanetColorPalette.Length);

            for (int i = 0; i < planetCount; i++)
            {
                float speedDecay = 1f - (i * 0.16f);
                float speedMagnitude = Mathf.Clamp((baseInnerSpeed * speedDecay) + NextRange(rng, -6f, 6f), 58f, 168f);
                int dirSign = (i % 2 == 0) ? startDirectionSign : -startDirectionSign;
                float angularSpeed = Mathf.Round(speedMagnitude) * dirSign;

                float initialAngle = Mathf.Repeat(baseAngleOffset + (i * (360f / planetCount)) + NextRange(rng, -18f, 18f), 360f);
                initialAngle = Mathf.Round(initialAngle);

                float gravityBase = Mathf.Lerp(14.0f, 25.5f, progress) + (i * 1.4f);
                if (tier == StarEvolutionTier.WhiteDwarf || tier == StarEvolutionTier.NeutronStar)
                {
                    gravityBase += 2.0f;
                }
                float gravityStrength = Mathf.Round(Mathf.Clamp(gravityBase + NextRange(rng, -1.2f, 1.2f), 13.5f, 28.5f) * 10f) * 0.1f;

                float influenceRadius = Mathf.Round(Mathf.Clamp(3.15f + ((gravityStrength - 14f) * 0.055f), 3.1f, 4.1f) * 10f) * 0.1f;
                float planetScale = Mathf.Round(Mathf.Clamp(0.30f + (i * 0.022f) + NextRange(rng, -0.01f, 0.015f), 0.29f, 0.37f) * 100f) * 0.01f;

                result.Add(new PlanetOrbitConfig
                {
                    orbitRadius = radii[i],
                    angularSpeed = angularSpeed,
                    initialAngle = initialAngle,
                    gravityStrength = gravityStrength,
                    influenceRadius = influenceRadius,
                    planetScale = planetScale,
                    planetColor = PlanetColorPalette[(colorStartOffset + i) % PlanetColorPalette.Length]
                });
            }

            return result;
        }

        private static int DeterminePlanetCount(int stageNumber, bool isBossStage, System.Random rng)
        {
            if (stageNumber <= 1)
            {
                return 1;
            }

            if (isBossStage)
            {
                return stageNumber >= 20 ? 3 : 2;
            }

            if (stageNumber <= 10)
            {
                return rng.NextDouble() < 0.30 ? 1 : 2;
            }

            if (stageNumber <= 30)
            {
                return rng.NextDouble() < 0.72 ? 2 : 3;
            }

            if (stageNumber <= 60)
            {
                return rng.NextDouble() < 0.38 ? 2 : 3;
            }

            return rng.NextDouble() < 0.18 ? 2 : 3;
        }

        private static float[] BuildNonOverlappingRadii(int planetCount, float minInnerRadius, System.Random rng)
        {
            float[] radii = new float[planetCount];

            if (planetCount == 1)
            {
                radii[0] = RoundTwoDecimals(Mathf.Clamp(minInnerRadius + NextRange(rng, 0.30f, 0.72f), minInnerRadius, 2.65f));
                return radii;
            }

            if (planetCount == 2)
            {
                float r0 = Mathf.Clamp(minInnerRadius + NextRange(rng, 0.16f, 0.42f), minInnerRadius, 2.25f);
                float maxGap = Mathf.Max(AutoMinOrbitGap, MaxSafeOuterOrbitRadius - r0 - 0.35f);
                float gap = NextRange(rng, AutoMinOrbitGap + 0.06f, Mathf.Min(1.52f, maxGap));
                float r1 = Mathf.Min(MaxSafeOuterOrbitRadius, r0 + Mathf.Max(AutoMinOrbitGap, gap));

                radii[0] = RoundTwoDecimals(r0);
                radii[1] = RoundTwoDecimals(r1);
                return radii;
            }

            // 3개 행성: [minInnerRadius .. MaxSafeOuterOrbitRadius] 범위 내에서 모든 인접 간격 >= 1.24f 엄격 보장
            float maxStartForThree = MaxSafeOuterOrbitRadius - (AutoMinOrbitGap * 2f);
            float safeMinStart = Mathf.Min(minInnerRadius, maxStartForThree);
            float inner = NextRange(rng, safeMinStart, Mathf.Min(safeMinStart + 0.14f, maxStartForThree));
            float slack = Mathf.Max(0f, MaxSafeOuterOrbitRadius - inner - (AutoMinOrbitGap * 2f));
            float gap1 = AutoMinOrbitGap + NextRange(rng, 0f, slack * 0.55f);
            float remainingSlack = Mathf.Max(0f, MaxSafeOuterOrbitRadius - (inner + gap1) - AutoMinOrbitGap);
            float gap2 = AutoMinOrbitGap + NextRange(rng, 0f, remainingSlack);

            radii[0] = RoundTwoDecimals(inner);
            radii[1] = RoundTwoDecimals(inner + gap1);
            radii[2] = RoundTwoDecimals(Mathf.Min(MaxSafeOuterOrbitRadius, inner + gap1 + gap2));
            return radii;
        }

        /// <summary>
        /// "r=2.1,spd=95,g=18.5,sz=0.34;r=3.4,spd=-70,g=21,sz=0.36" 형식의 customPlanets 문자열을 파싱합니다.
        /// 선택 키: inf(영향 반경), ang(초기 각도), col(#RRGGBB 색상).
        /// </summary>
        public static bool TryParseCustomPlanets(
            string rawSpec,
            int stageNumber,
            out List<PlanetOrbitConfig> planets,
            out string errorMessage)
        {
            planets = new List<PlanetOrbitConfig>();
            errorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(rawSpec))
            {
                return true;
            }

            string[] entries = rawSpec.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (entries.Length == 0)
            {
                return true;
            }

            System.Random colorRng = new System.Random(unchecked(Mathf.Max(1, stageNumber) * 3571));
            int colorOffset = colorRng.Next(0, PlanetColorPalette.Length);

            for (int i = 0; i < entries.Length; i++)
            {
                string entry = entries[i].Trim();
                if (string.IsNullOrEmpty(entry))
                {
                    continue;
                }

                float radius = -1f;
                float speed = 0f;
                bool hasSpeed = false;
                float gravity = 18f;
                float scale = 0.34f;
                float influence = -1f;
                float initialAngle = -9999f;
                Color planetColor = PlanetColorPalette[(colorOffset + i) % PlanetColorPalette.Length];

                string[] pairs = entry.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                for (int p = 0; p < pairs.Length; p++)
                {
                    string pair = pairs[p].Trim();
                    int eqIndex = pair.IndexOf('=');
                    if (eqIndex <= 0 || eqIndex >= pair.Length - 1)
                    {
                        errorMessage = $"행성 #{i + 1} 구문 오류('{pair}'): key=value 형식이 필요합니다.";
                        return false;
                    }

                    string key = pair.Substring(0, eqIndex).Trim().ToLowerInvariant();
                    string val = pair.Substring(eqIndex + 1).Trim();

                    if (key == "col" || key == "color")
                    {
                        if (!ColorUtility.TryParseHtmlString(val.StartsWith("#") ? val : "#" + val, out Color parsedColor))
                        {
                            errorMessage = $"행성 #{i + 1} 색상 파싱 실패('{val}'): #RRGGBB 형식을 사용하세요.";
                            return false;
                        }

                        planetColor = parsedColor;
                        continue;
                    }

                    if (!float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float numVal))
                    {
                        errorMessage = $"행성 #{i + 1} 숫자 파싱 실패('{key}={val}').";
                        return false;
                    }

                    switch (key)
                    {
                        case "r":
                        case "radius":
                            radius = numVal;
                            break;
                        case "spd":
                        case "speed":
                            speed = numVal;
                            hasSpeed = true;
                            break;
                        case "g":
                        case "grav":
                        case "gravity":
                            gravity = numVal;
                            break;
                        case "sz":
                        case "scale":
                        case "size":
                            scale = numVal;
                            break;
                        case "inf":
                        case "influence":
                            influence = numVal;
                            break;
                        case "ang":
                        case "angle":
                            initialAngle = numVal;
                            break;
                        default:
                            errorMessage = $"행성 #{i + 1} 알 수 없는 키 '{key}' (지원 키: r, spd, g, sz, inf, ang, col).";
                            return false;
                    }
                }

                if (radius <= 0.1f)
                {
                    errorMessage = $"행성 #{i + 1}의 반지름(r)이 누락되었거나 0.1 이하입니다.";
                    return false;
                }

                if (!hasSpeed)
                {
                    speed = (i % 2 == 0) ? 90f : -75f;
                }

                if (influence <= 0f)
                {
                    influence = Mathf.Round(Mathf.Clamp(2.8f + (gravity * 0.045f), 3.0f, 4.2f) * 10f) * 0.1f;
                }

                if (initialAngle < -3600f)
                {
                    initialAngle = Mathf.Repeat(i * (360f / entries.Length) + 35f, 360f);
                }

                planets.Add(new PlanetOrbitConfig
                {
                    orbitRadius = radius,
                    angularSpeed = speed,
                    initialAngle = initialAngle,
                    gravityStrength = Mathf.Max(0f, gravity),
                    influenceRadius = Mathf.Max(0.1f, influence),
                    planetScale = Mathf.Max(0.1f, scale),
                    planetColor = planetColor
                });
            }

            return true;
        }

        /// <summary>
        /// PlanetOrbitConfig 리스트를 CSV customPlanets 호환 문자열로 직렬화합니다.
        /// </summary>
        public static string FormatCustomPlanets(IReadOnlyList<PlanetOrbitConfig> planets)
        {
            if (planets == null || planets.Count == 0)
            {
                return string.Empty;
            }

            StringBuilder sb = new StringBuilder(planets.Count * 56);
            for (int i = 0; i < planets.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(';');
                }

                PlanetOrbitConfig p = planets[i];
                sb.Append("r=");
                sb.Append(p.orbitRadius.ToString("0.##", CultureInfo.InvariantCulture));
                sb.Append(",spd=");
                sb.Append(p.angularSpeed.ToString("0.##", CultureInfo.InvariantCulture));
                sb.Append(",g=");
                sb.Append(p.gravityStrength.ToString("0.##", CultureInfo.InvariantCulture));
                sb.Append(",sz=");
                sb.Append(p.planetScale.ToString("0.##", CultureInfo.InvariantCulture));
                sb.Append(",inf=");
                sb.Append(p.influenceRadius.ToString("0.##", CultureInfo.InvariantCulture));
                sb.Append(",ang=");
                sb.Append(p.initialAngle.ToString("0.#", CultureInfo.InvariantCulture));
                sb.Append(",col=#");
                sb.Append(ColorUtility.ToHtmlStringRGB(p.planetColor));
            }

            return sb.ToString();
        }

        /// <summary>
        /// 행성 궤도 리스트에서 인접 반지름 차이가 MinSafeOrbitGap(1.2f) 미만인 겹침 쌍이나 화면 경계 이탈을 검사합니다.
        /// </summary>
        public static bool HasOrbitOverlapOrBoundWarning(
            IReadOnlyList<PlanetOrbitConfig> planets,
            out string warningMessage)
        {
            warningMessage = string.Empty;
            if (planets == null || planets.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < planets.Count; i++)
            {
                float rA = planets[i].orbitRadius;
                if (rA < 1.35f)
                {
                    warningMessage = $"행성 #{i + 1} 궤도 반지름(r={rA:0.00})이 중심 별에 너무 가깝습니다 (권장 >= 1.65).";
                    return true;
                }

                if (rA > 4.65f)
                {
                    warningMessage = $"행성 #{i + 1} 궤도 반지름(r={rA:0.00})이 줌아웃 화면 폭(5.0) 경계에 너무 가깝습니다 (권장 <= 4.46).";
                    return true;
                }

                for (int j = i + 1; j < planets.Count; j++)
                {
                    float rB = planets[j].orbitRadius;
                    float gap = Mathf.Abs(rA - rB);
                    if (gap < MinSafeOrbitGap - 0.001f)
                    {
                        warningMessage = $"행성 #{i + 1}(r={rA:0.00})과 행성 #{j + 1}(r={rB:0.00})의 궤도 간격({gap:0.00})이 최소 안전 간격({MinSafeOrbitGap:0.0}) 미만입니다.";
                        return true;
                    }
                }
            }

            return false;
        }

        private static float GetTierMassMultiplier(StarEvolutionTier tier)
        {
            return tier switch
            {
                StarEvolutionTier.Protostar => 0.90f,
                StarEvolutionTier.RedDwarf => 0.92f,
                StarEvolutionTier.MainSequence => 1.00f,
                StarEvolutionTier.Subgiant => 1.03f,
                StarEvolutionTier.RedGiant => 1.05f,
                StarEvolutionTier.Supergiant => 1.09f,
                StarEvolutionTier.WhiteDwarf => 1.04f,
                StarEvolutionTier.NeutronStar => 1.08f,
                _ => 1.0f
            };
        }

        private static float NextRange(System.Random rng, float min, float max)
        {
            if (max <= min)
            {
                return min;
            }

            return min + (float)(rng.NextDouble() * (max - min));
        }

        private static float RoundTwoDecimals(float value)
        {
            return Mathf.Round(value * 100f) * 0.01f;
        }
    }
}
#endif
