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
    /// stageNumber 기반 결정론적 시드(stageNumber * 7919)로 스테이지 밸런스(목표 질량·운석 수·항성 중력·동적 발사대)와
    /// 비겹침(Non-Overlapping, 인접 궤도 간격 >= 1.2f) 공전 행성 배치를 자동 생성하며,
    /// 보스/커스텀 스테이지용 customPlanets 문자열 파싱·직렬화 및 궤도 겹침 검증을 제공합니다.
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
        /// UpgradeManager 최대 강화 스펙(질량 Lv.20 = 105, 멀티샷 Lv.5 = 5발×0.38 = 1.90x, 보유량 Lv.10 = +9발)을 고려한
        /// 목표 질량 절대 상한선 (후반 스테이지가 단순 체력 벽이 되어 클리어 불가해지는 현상 방지)
        /// </summary>
        private const float MaxTargetMassCap = 1650f;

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
            public float StarGravityStrength;
            public float StarInfluenceRadius;
            public LaunchOriginMode LaunchOriginMode;
            public float LaunchArcHalfAngle;
            public List<PlanetOrbitConfig> Planets;
        }

        /// <summary>
        /// CSV 수동 오버라이드 값을 우선 적용하고, 비어 있거나 0인 필드는 stageNumber 결정론적 시드로 자동 산출합니다.
        /// </summary>
        public static GeneratedStageBalance ResolveStageBalance(
            int stageNumber,
            StarEvolutionTier tier,
            float starBaseScale,
            float csvTargetMass,
            int csvStartingAmmo,
            float csvStarGravity,
            float csvStarInfluenceRadius,
            LaunchOriginMode? csvLaunchMode,
            float csvLaunchArcHalfAngle,
            List<PlanetOrbitConfig> parsedCustomPlanets)
        {
            int safeStage = Mathf.Max(1, stageNumber);
            System.Random rng = new System.Random(unchecked(safeStage * SeedPrimeMultiplier));

            float targetMass = csvTargetMass > 0f
                ? csvTargetMass
                : CalculateTargetMass(safeStage, tier);

            int startingAmmo = csvStartingAmmo > 0
                ? csvStartingAmmo
                : CalculateStartingAmmo(safeStage, tier, rng);

            float starGravity = csvStarGravity > 0f
                ? csvStarGravity
                : CalculateStarGravity(safeStage, tier, rng);

            float starInfluence = csvStarInfluenceRadius > 0f
                ? csvStarInfluenceRadius
                : CalculateStarInfluenceRadius(starGravity);

            LaunchOriginMode launchMode = csvLaunchMode.HasValue
                ? csvLaunchMode.Value
                : CalculateLaunchOriginMode(safeStage, rng);

            float launchArcHalfAngle;
            if (launchMode == LaunchOriginMode.FixedCenter)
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

            List<PlanetOrbitConfig> planets = parsedCustomPlanets != null && parsedCustomPlanets.Count > 0
                ? parsedCustomPlanets
                : GenerateNonOverlappingPlanets(safeStage, tier, starBaseScale, rng);

            return new GeneratedStageBalance
            {
                TargetMassScore = targetMass,
                StartingAmmo = startingAmmo,
                StarGravityStrength = starGravity,
                StarInfluenceRadius = starInfluence,
                LaunchOriginMode = launchMode,
                LaunchArcHalfAngle = launchArcHalfAngle,
                Planets = planets
            };
        }

        /// <summary>
        /// UpgradeManager의 최대 강화 스펙을 기준으로 S-커브 + 완만한 로그 꼬리를 결합한 목표 질량 점수를 계산합니다.
        /// 스테이지 100~300+에서도 클리어 불가능한 체력 벽이 생기지 않도록 상한(1650)을 관리합니다.
        /// </summary>
        public static float CalculateTargetMass(int stageNumber, StarEvolutionTier tier)
        {
            int x = Mathf.Max(0, stageNumber - 1);

            // 완만한 S-커브(1~60 구간 성장) + 로그 포화 꼬리(60~500+ 완만 상승)
            float u = x / 42f;
            float sCurve = 1080f * (1f - Mathf.Exp(-Mathf.Pow(u, 1.35f)));
            float logTail = 110f * Mathf.Log(1f + (x / 20f));
            float rawMass = 40f + sCurve + logTail;

            float tierMultiplier = GetTierMassMultiplier(tier);
            float bossMultiplier = (stageNumber >= 10 && stageNumber % 10 == 0) ? 1.12f : 1f;

            float scaled = Mathf.Clamp(rawMass * tierMultiplier * bossMultiplier, 40f, MaxTargetMassCap);
            return Mathf.Round(scaled / 10f) * 10f;
        }

        /// <summary>
        /// 스테이지 구간과 천체 유형에 따라 기본 지급 운석 수(6~12발)를 산출합니다.
        /// </summary>
        public static int CalculateStartingAmmo(int stageNumber, StarEvolutionTier tier, System.Random rng)
        {
            if (stageNumber <= 1)
            {
                return 6;
            }

            int baseAmmo;
            if (stageNumber <= 5)
            {
                baseAmmo = 8 + (stageNumber / 2); // 9 ~ 10
            }
            else if (stageNumber <= 18)
            {
                baseAmmo = 9 + (rng.NextDouble() < 0.45 ? 1 : 0); // 9 ~ 10
            }
            else if (stageNumber <= 35)
            {
                baseAmmo = 10 + (rng.NextDouble() < 0.50 ? 1 : 0); // 10 ~ 11
            }
            else
            {
                baseAmmo = 10 + (rng.NextDouble() < 0.65 ? 1 : 0); // 10 ~ 11
            }

            if (stageNumber >= 10 && stageNumber % 10 == 0)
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
        /// 줌아웃 공간 스케일(가로 폭 10.0)에 맞춰 천체 유형과 스테이지 진행도에 따른 항성 중력(GM)을 산출합니다.
        /// </summary>
        public static float CalculateStarGravity(int stageNumber, StarEvolutionTier tier, System.Random rng)
        {
            float tierBase = tier switch
            {
                StarEvolutionTier.Protostar => 50f,
                StarEvolutionTier.RedDwarf => 52f,
                StarEvolutionTier.MainSequence => 66f,
                StarEvolutionTier.Subgiant => 74f,
                StarEvolutionTier.RedGiant => 80f,
                StarEvolutionTier.Supergiant => 82f,
                StarEvolutionTier.WhiteDwarf => 108f,
                StarEvolutionTier.NeutronStar => 122f,
                _ => 66f
            };

            float stageBonus = Mathf.Min(26f, Mathf.Max(0, stageNumber - 1) * 0.42f);
            float jitter = NextRange(rng, -4f, 4f);
            float value = Mathf.Clamp(tierBase + stageBonus + jitter, 48f, 145f);
            return Mathf.Round(value);
        }

        /// <summary>
        /// 중심 별 중력 세기에 비례하는 영향 반경(10.5 ~ 13.5)을 산출합니다.
        /// </summary>
        public static float CalculateStarInfluenceRadius(float starGravityStrength)
        {
            float radius = 10.5f + ((starGravityStrength - 48f) * 0.032f);
            return Mathf.Round(Mathf.Clamp(radius, 10.5f, 13.5f) * 10f) * 0.1f;
        }

        /// <summary>
        /// 스테이지가 올라갈수록 ShiftOnShot 및 PendulumOrbit 발사대 비율을 높여 조작 리듬 난이도를 상승시킵니다.
        /// </summary>
        public static LaunchOriginMode CalculateLaunchOriginMode(int stageNumber, System.Random rng)
        {
            if (stageNumber <= 1)
            {
                return LaunchOriginMode.FixedCenter;
            }

            if (stageNumber <= 4)
            {
                return LaunchOriginMode.ShiftOnShot;
            }

            // Stage 5(0.25) -> Stage 50+(0.58)로 PendulumOrbit 비율 점진 상승
            float progress = Mathf.Clamp01((stageNumber - 5f) / 45f);
            float pendulumChance = Mathf.Lerp(0.25f, 0.58f, progress);
            return rng.NextDouble() < pendulumChance
                ? LaunchOriginMode.PendulumOrbit
                : LaunchOriginMode.ShiftOnShot;
        }

        private static float CalculateLaunchArcHalfAngle(int stageNumber, LaunchOriginMode mode, System.Random rng)
        {
            float progress = Mathf.Clamp01((stageNumber - 1f) / 49f);
            float baseAngle = mode == LaunchOriginMode.PendulumOrbit
                ? Mathf.Lerp(30f, 44f, progress)
                : Mathf.Lerp(26f, 42f, progress);

            float jitter = NextRange(rng, -3f, 3f);
            return Mathf.Round(Mathf.Clamp(baseAngle + jitter, 24f, 48f));
        }

        /// <summary>
        /// 인접 궤도 간 반지름 차이 >= 1.24f(최소 기준 1.2f 이상)를 수학적으로 보장하는 공전 행성 구성을 생성합니다.
        /// 스테이지가 올라갈수록 행성 수(1 -> 3), 공전 속도, 교차 회전 및 행성 중력이 강화됩니다.
        /// </summary>
        public static List<PlanetOrbitConfig> GenerateNonOverlappingPlanets(
            int stageNumber,
            StarEvolutionTier tier,
            float starBaseScale,
            System.Random rng)
        {
            int planetCount = DeterminePlanetCount(stageNumber, rng);
            List<PlanetOrbitConfig> result = new List<PlanetOrbitConfig>(planetCount);

            float safeStarScale = Mathf.Clamp(starBaseScale > 0f ? starBaseScale : 0.75f, 0.35f, 1.15f);
            // 진화 성장(1.35x) 후 항성 표면 + 내측 행성 스윙바이 링 간 충돌 방지 최소 반지름
            float minInnerRadius = Mathf.Max(1.66f, (safeStarScale * 0.72f) + 1.02f);

            float[] radii = BuildNonOverlappingRadii(planetCount, minInnerRadius, rng);

            float progress = Mathf.Clamp01((stageNumber - 1f) / 49f);
            float baseInnerSpeed = Mathf.Lerp(78f, 146f, progress);
            if (tier == StarEvolutionTier.WhiteDwarf || tier == StarEvolutionTier.NeutronStar)
            {
                baseInnerSpeed += 12f;
            }

            int startDirectionSign = rng.NextDouble() < 0.5 ? 1 : -1;
            float baseAngleOffset = NextRange(rng, 0f, 360f);
            int colorStartOffset = rng.Next(0, PlanetColorPalette.Length);

            for (int i = 0; i < planetCount; i++)
            {
                // 내측 행성은 빠르고 외측 행성은 완만하며, 인접 궤도는 시계/반시계 교차 회전
                float speedDecay = 1f - (i * 0.17f);
                float speedMagnitude = Mathf.Clamp((baseInnerSpeed * speedDecay) + NextRange(rng, -7f, 7f), 58f, 165f);
                int dirSign = (i % 2 == 0) ? startDirectionSign : -startDirectionSign;
                float angularSpeed = Mathf.Round(speedMagnitude) * dirSign;

                // 초기 위상은 360도를 고르게 분산 + 소폭 오프셋
                float initialAngle = Mathf.Repeat(baseAngleOffset + (i * (360f / planetCount)) + NextRange(rng, -18f, 18f), 360f);
                initialAngle = Mathf.Round(initialAngle);

                // 행성 중력: 스윙바이 커브 손맛을 살리되 후반부일수록 강하게
                float gravityBase = Mathf.Lerp(14.5f, 24.5f, progress) + (i * 1.4f);
                if (tier == StarEvolutionTier.WhiteDwarf || tier == StarEvolutionTier.NeutronStar)
                {
                    gravityBase += 2.0f;
                }
                float gravityStrength = Mathf.Round(Mathf.Clamp(gravityBase + NextRange(rng, -1.2f, 1.2f), 13.5f, 28.0f) * 10f) * 0.1f;

                float influenceRadius = Mathf.Round(Mathf.Clamp(3.15f + (gravityStrength - 14f) * 0.055f, 3.1f, 4.1f) * 10f) * 0.1f;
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

        private static int DeterminePlanetCount(int stageNumber, System.Random rng)
        {
            if (stageNumber <= 1)
            {
                return 1;
            }

            if (stageNumber >= 10 && stageNumber % 10 == 0)
            {
                return stageNumber >= 30 ? 3 : 2;
            }

            if (stageNumber <= 7)
            {
                return rng.NextDouble() < 0.22 ? 1 : 2;
            }

            if (stageNumber <= 18)
            {
                return rng.NextDouble() < 0.65 ? 2 : 3;
            }

            if (stageNumber <= 34)
            {
                return rng.NextDouble() < 0.32 ? 2 : 3;
            }

            return rng.NextDouble() < 0.15 ? 2 : 3;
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
        /// PlanetOrbitConfig 리스트를 CSV customPlanets 호환 문자열로 직렬화합니다 (Export / 무손실 왕복용).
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
                StarEvolutionTier.Subgiant => 1.04f,
                StarEvolutionTier.RedGiant => 1.06f,
                StarEvolutionTier.Supergiant => 1.12f,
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
