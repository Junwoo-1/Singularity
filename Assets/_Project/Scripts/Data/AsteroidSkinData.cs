using System;
using UnityEngine;

namespace StarForger.Data
{
    /// <summary>
    /// 외부 에셋 없이 코드/데이터 기반으로 즉시 적용되는 운석 스킨 및 트레일 비주얼 프리셋입니다.
    /// </summary>
    public sealed class AsteroidSkinPreset
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly string Description;
        public readonly int StarDustCost;
        public readonly int RequiredTotalStars;
        public readonly Color CoreColor;
        public readonly Color TrailHeadColor;
        public readonly Color TrailTailColor;
        public readonly Color ParticleTintColor;
        public readonly float PulseSpeed;
        public readonly float PulseAmount;

        private Gradient _cachedTrailGradient;

        public AsteroidSkinPreset(
            string id,
            string displayName,
            string description,
            int starDustCost,
            int requiredTotalStars,
            Color coreColor,
            Color trailHeadColor,
            Color trailTailColor,
            Color particleTintColor,
            float pulseSpeed,
            float pulseAmount)
        {
            Id = id;
            DisplayName = displayName;
            Description = description;
            StarDustCost = Mathf.Max(0, starDustCost);
            RequiredTotalStars = Mathf.Max(0, requiredTotalStars);
            CoreColor = coreColor;
            TrailHeadColor = trailHeadColor;
            TrailTailColor = trailTailColor;
            ParticleTintColor = particleTintColor;
            PulseSpeed = Mathf.Max(0f, pulseSpeed);
            PulseAmount = Mathf.Clamp(pulseAmount, 0f, 0.3f);
        }

        /// <summary>
        /// TrailRenderer에 즉시 대입할 수 있는 캐싱된 2점 그라데이션 (최초 1회 생성 후 Zero-GC 재사용).
        /// </summary>
        public Gradient TrailGradient
        {
            get
            {
                if (_cachedTrailGradient == null)
                {
                    _cachedTrailGradient = new Gradient();
                    _cachedTrailGradient.SetKeys(
                        new[]
                        {
                            new GradientColorKey(TrailHeadColor, 0f),
                            new GradientColorKey(TrailTailColor, 1f)
                        },
                        new[]
                        {
                            new GradientAlphaKey(TrailHeadColor.a, 0f),
                            new GradientAlphaKey(TrailTailColor.a, 1f)
                        });
                }

                return _cachedTrailGradient;
            }
        }
        internal void ResetCachedGradient()
        {
            _cachedTrailGradient = null;
        }
    }

    /// <summary>
    /// Star Forger 운석 격납고에서 제공하는 6종 도트/네온 운석 스킨 카탈로그입니다.
    /// </summary>
    public static class AsteroidSkinCatalog
    {
        public const string DefaultSkinId = "classic_rock";
        public const string GoldenNovaSkinId = "golden_nova";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            for (int i = 0; i < s_presets.Length; i++)
            {
                s_presets[i].ResetCachedGradient();
            }
        }

        private static readonly AsteroidSkinPreset[] s_presets =
        {
            new AsteroidSkinPreset(
                id: "classic_rock",
                displayName: "기본 운석",
                description: "성간 암석 코어와 은은한 청백 꼬리",
                starDustCost: 0,
                requiredTotalStars: 0,
                coreColor: new Color(0.86f, 0.90f, 0.96f, 1f),
                trailHeadColor: new Color(0.72f, 0.86f, 1.00f, 0.82f),
                trailTailColor: new Color(0.32f, 0.56f, 0.88f, 0f),
                particleTintColor: new Color(0.76f, 0.88f, 1.00f, 1f),
                pulseSpeed: 0f,
                pulseAmount: 0f),

            new AsteroidSkinPreset(
                id: "ice_comet",
                displayName: "얼음 혜성",
                description: "청백색 빙결 코어와 서리빛 긴 꼬리",
                starDustCost: 500,
                requiredTotalStars: 0,
                coreColor: new Color(0.78f, 0.96f, 1.00f, 1f),
                trailHeadColor: new Color(0.46f, 0.94f, 1.00f, 0.94f),
                trailTailColor: new Color(0.16f, 0.58f, 1.00f, 0f),
                particleTintColor: new Color(0.55f, 0.95f, 1.00f, 1f),
                pulseSpeed: 5.5f,
                pulseAmount: 0.06f),

            new AsteroidSkinPreset(
                id: "solar_flare",
                displayName: "태양 플레어",
                description: "타오르는 황금-주황 불꽃 궤적",
                starDustCost: 1200,
                requiredTotalStars: 0,
                coreColor: new Color(1.00f, 0.84f, 0.34f, 1f),
                trailHeadColor: new Color(1.00f, 0.68f, 0.18f, 0.96f),
                trailTailColor: new Color(1.00f, 0.24f, 0.10f, 0f),
                particleTintColor: new Color(1.00f, 0.62f, 0.18f, 1f),
                pulseSpeed: 7.2f,
                pulseAmount: 0.08f),

            new AsteroidSkinPreset(
                id: "plasma_pulse",
                displayName: "플라즈마 펄스",
                description: "네온 시안과 마젠타가 교차하는 고전압 꼬리",
                starDustCost: 2500,
                requiredTotalStars: 0,
                coreColor: new Color(0.42f, 1.00f, 0.96f, 1f),
                trailHeadColor: new Color(0.20f, 0.96f, 1.00f, 0.98f),
                trailTailColor: new Color(0.90f, 0.22f, 1.00f, 0f),
                particleTintColor: new Color(0.76f, 0.38f, 1.00f, 1f),
                pulseSpeed: 9.5f,
                pulseAmount: 0.10f),

            new AsteroidSkinPreset(
                id: "void_core",
                displayName: "공허의 핵",
                description: "심연 보라 오라에 감싸인 백색 특이점 코어",
                starDustCost: 4500,
                requiredTotalStars: 0,
                coreColor: new Color(0.92f, 0.84f, 1.00f, 1f),
                trailHeadColor: new Color(0.62f, 0.26f, 1.00f, 0.96f),
                trailTailColor: new Color(0.16f, 0.04f, 0.34f, 0f),
                particleTintColor: new Color(0.66f, 0.34f, 1.00f, 1f),
                pulseSpeed: 6.8f,
                pulseAmount: 0.11f),

            new AsteroidSkinPreset(
                id: "golden_nova",
                displayName: "황금 초신성",
                description: "찬란한 황금빛 아우라 (8,000 StarDust 또는 150성 달성)",
                starDustCost: 8000,
                requiredTotalStars: 150,
                coreColor: new Color(1.00f, 0.95f, 0.68f, 1f),
                trailHeadColor: new Color(1.00f, 0.88f, 0.24f, 1.00f),
                trailTailColor: new Color(1.00f, 0.56f, 0.10f, 0f),
                particleTintColor: new Color(1.00f, 0.88f, 0.32f, 1f),
                pulseSpeed: 8.5f,
                pulseAmount: 0.12f)
        };

        /// <summary>전체 스킨 프리셋 목록 (6종)</summary>
        public static AsteroidSkinPreset[] Presets => s_presets;

        /// <summary>기본 무료 스킨 프리셋</summary>
        public static AsteroidSkinPreset DefaultPreset => s_presets[0];

        /// <summary>스킨 ID로 프리셋을 조회합니다. 없으면 기본 운석 스킨을 반환합니다.</summary>
        public static AsteroidSkinPreset GetById(string skinId)
        {
            if (string.IsNullOrEmpty(skinId))
            {
                return s_presets[0];
            }

            for (int i = 0; i < s_presets.Length; i++)
            {
                if (string.Equals(s_presets[i].Id, skinId, StringComparison.OrdinalIgnoreCase))
                {
                    return s_presets[i];
                }
            }

            return s_presets[0];
        }
    }
}
