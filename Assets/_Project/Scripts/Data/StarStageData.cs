using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarForger.Data
{
    /// <summary>
    /// 스테이지 내 발사대(LaunchOrigin)의 동적 위치 이동 모드입니다.
    /// </summary>
    public enum LaunchOriginMode
    {
        /// <summary>하단 정중앙 고정 (튜토리얼/기본 스테이지)</summary>
        FixedCenter = 0,

        /// <summary>운석을 1발 쏠 때마다 화면 하단 호(Arc)를 따라 반대편/새 각도로 슬라이드 이동</summary>
        ShiftOnShot = 1,

        /// <summary>화면 하단 호(Arc)를 따라 좌우로 천천히 왕복 이동 (조준 중 실시간 이동)</summary>
        PendulumOrbit = 2,

        /// <summary>중심 별(또는 쌍성계 무게중심) 주위를 360° 원형 공전하며 궤도 회전 카메라와 연동</summary>
        FullOrbit = 3,

        /// <summary>중심 별(또는 쌍성계 무게중심) 주위를 케플러식 속도 변조(근일점 가속/원일점 감속)로 타원 공전</summary>
        EllipticalOrbit = 4
    }

    /// <summary>
    /// 스테이지 내 개별 공전 행성의 궤도, 중력 및 외형 배치 설정 구조체입니다.
    /// </summary>
    [Serializable]
    public struct PlanetOrbitConfig
    {
        [Tooltip("중심 별로부터의 공전 반지름 (월드 단위)")]
        [Min(0.1f)] public float orbitRadius;

        [Tooltip("초당 공전 각속도 (도/초. 양수 = 반시계 방향, 음수 = 시계 방향)")]
        public float angularSpeed;

        [Tooltip("스테이지 시작 시 배치될 초기 공전 각도 (도 단위)")]
        public float initialAngle;

        [Tooltip("행성이 주변 발사체에 가하는 국지 중력 세기")]
        [Min(0f)] public float gravityStrength;

        [Tooltip("행성 중력이 작용하는 최대 영향 반경 (월드 단위)")]
        [Min(0.1f)] public float influenceRadius;

        [Tooltip("행성의 로컬 스케일 크기")]
        [Min(0.1f)] public float planetScale;

        [Tooltip("행성 스프라이트에 적용할 색상")]
        public Color planetColor;
    }

    /// <summary>
    /// 실제 우주 천체 정보, 게임플레이 밸런스 수치, 공전 행성 구성을 담는 스테이지 단위 ScriptableObject입니다.
    /// CSV/JSON 일괄 임포트 확장을 고려해 모든 필드를 직렬화 가능 구조로 설계했습니다.
    /// </summary>
    [CreateAssetMenu(fileName = "Stage_", menuName = "StarForger/Star Stage Data")]
    public class StarStageData : ScriptableObject
    {
        [Header("스테이지 및 천문 도감 메타데이터")]
        [Tooltip("스테이지 순서 번호 (1부터 시작)")]
        [Min(1)] public int stageNumber = 1;

        [Tooltip("UI 및 도감에 표시될 실제 별 이름 (예: 프록시마 센타우리)")]
        public string starName = "새로운 별";

        [Tooltip("천문 카탈로그 식별 명칭 (예: Alpha Centauri C)")]
        public string catalogId = string.Empty;

        [Tooltip("항성 분광형 표기 (예: M5.5Ve, G2V)")]
        public string spectralType = string.Empty;

        [Tooltip("지구로부터의 거리 (광년 단위)")]
        [Min(0f)] public float distanceLightYears = 0f;

        [Tooltip("천체 도감에 표시할 천문학적 특징 설명")]
        [TextArea(3, 6)]
        public string encyclopediaDescription = string.Empty;

        [Header("은하 / 별자리 챕터 소속 정보")]
        [Tooltip("소속 챕터 고유 식별자 (예: CH01_LOCAL, CH02_ORION)")]
        public string chapterId = string.Empty;

        [Tooltip("상위 은하/우주 구역명 (예: 태양계 이웃, 우리 은하 별자리, 은하 중심 & 외은하)")]
        public string regionName = string.Empty;

        [Tooltip("소속 별자리 또는 성단/은하 명칭 (예: 오리온자리, 대마젤란은하)")]
        public string constellationName = string.Empty;

        [Tooltip("챕터 마지막 10번째 보스 스테이지 여부")]
        public bool isBossStage = false;

        [Header("패치 3 엔드게임 · 기믹 예약 필드")]
        [Tooltip("3성 마스터리 기준 최소 발사 횟수 (CSV 미입력 시 StageBalanceGenerator가 자동 계산)")]
        [Min(1)] public int parShots = 3;

        [Tooltip("패치 3 천체 기믹 연동 태그 (None, ArcShield, BinaryStar, BlackHole, Wormhole 등)")]
        public string gimmickTag = "None";

        [Header("게임플레이 밸런스 데이터")]
        [Tooltip("유형별 외형·기본 스케일 프리셋(StarArchetypeData) 참조")]
        public StarArchetypeData archetype = null;

        [Tooltip("스테이지 클리어에 필요한 목표 질량 점수")]
        [Min(0.1f)] public float targetMassScore = 100f;

        [Tooltip("스테이지 시작 시 주어지는 기본 운석 개수")]
        [Min(1)] public int startingAmmo = 5;

        [Tooltip("중심 별의 중력 세기 (G * M)")]
        [Min(0f)] public float starGravityStrength = 25f;

        [Tooltip("중심 별 중력이 작용하는 최대 영향 반경 (월드 단위)")]
        [Min(0.1f)] public float starInfluenceRadius = 6f;

        [Header("동적 발사대 (Dynamic Launch Origin) 설정")]
        [Tooltip("스테이지에서 발사대가 동작하는 방식 (FixedCenter / ShiftOnShot / PendulumOrbit / FullOrbit / EllipticalOrbit)")]
        public LaunchOriginMode launchOriginMode = LaunchOriginMode.FixedCenter;

        [Tooltip("동적 발사대가 하단 중앙(0도)을 기준으로 좌우로 이동할 최대 각도 범위 (도 단위)")]
        [Range(0f, 65f)] public float launchArcHalfAngle = 32f;

        [Tooltip("FullOrbit / EllipticalOrbit 스테이지별 공전 각속도 (도/초, 양수=반시계 / 음수=시계, 0이면 기본값 자동 적용)")]
        public float launchOrbitSpeedDeg = 0f;

        [Tooltip("EllipticalOrbit 모드 시 타원 이심률 (원형 = 0, 권장 타원 = 0.25 ~ 0.42)")]
        [Range(0f, 0.55f)] public float launchOrbitEccentricity = 0f;

        [Tooltip("EllipticalOrbit 모드 시 타원 장축 회전 각도 (0° ~ 180°)")]
        [Range(0f, 180f)] public float launchOrbitTiltDeg = 0f;

        [Header("공전 행성 구성 리스트")]
        [Tooltip("이 스테이지에 배치할 공전 행성들의 궤도 및 중력 설정 목록")]
        public List<PlanetOrbitConfig> planets = new List<PlanetOrbitConfig>();

#if UNITY_EDITOR
        private void OnValidate()
        {
            stageNumber = Mathf.Max(1, stageNumber);
            distanceLightYears = Mathf.Max(0f, distanceLightYears);
            targetMassScore = Mathf.Max(0.1f, targetMassScore);
            startingAmmo = Mathf.Max(1, startingAmmo);
            starGravityStrength = Mathf.Max(0f, starGravityStrength);
            starInfluenceRadius = Mathf.Max(0.1f, starInfluenceRadius);
            launchArcHalfAngle = Mathf.Clamp(launchArcHalfAngle, 0f, 65f);
            launchOrbitSpeedDeg = Mathf.Clamp(launchOrbitSpeedDeg, -35f, 35f);
            launchOrbitEccentricity = Mathf.Clamp(launchOrbitEccentricity, 0f, 0.55f);
            launchOrbitTiltDeg = Mathf.Repeat(launchOrbitTiltDeg, 180f);
            parShots = Mathf.Max(1, parShots);
            if (string.IsNullOrWhiteSpace(gimmickTag))
            {
                gimmickTag = "None";
            }

            if (planets != null)
            {
                for (int i = 0; i < planets.Count; i++)
                {
                    PlanetOrbitConfig config = planets[i];
                    config.orbitRadius = Mathf.Max(0.1f, config.orbitRadius);
                    config.gravityStrength = Mathf.Max(0f, config.gravityStrength);
                    config.influenceRadius = Mathf.Max(0.1f, config.influenceRadius);
                    config.planetScale = Mathf.Max(0.1f, config.planetScale);
                    planets[i] = config;
                }
            }
        }
#endif
    }
}
