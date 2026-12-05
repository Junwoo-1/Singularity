using System;
using UnityEngine;

namespace StarForger.Data
{
    /// <summary>
    /// 은하 구역(Region) → 별자리/챕터(Chapter) → 개별 천체(Stage) 3단계 우주 계층 구조에서
    /// 하나의 별자리/우주 챕터 메타데이터를 표현하는 직렬화 데이터 클래스입니다.
    /// </summary>
    [Serializable]
    public class StarChapterData
    {
        [Tooltip("챕터 고유 식별자 (예: CH01_LOCAL, CH02_ORION)")]
        public string chapterId = string.Empty;

        [Tooltip("챕터 순서 번호 (1부터 시작)")]
        [Min(1)] public int chapterNumber = 1;

        [Tooltip("상위 우주/은하 구역 이름 (예: 태양계 이웃, 우리 은하 별자리, 은하 중심 & 외은하)")]
        public string regionName = string.Empty;

        [Tooltip("UI 및 도감에 표시될 챕터/별자리 이름 (예: 오리온 & 겨울 대삼각형)")]
        public string chapterName = string.Empty;

        [Tooltip("챕터의 천문학적 테마를 설명하는 짧은 부제")]
        public string chapterSubtitle = string.Empty;

        [Tooltip("챕터 대표 포인트 색상 (도감 필터, 헤더 강조 등에 사용)")]
        public Color themeColor = new Color(0.32f, 0.78f, 1.00f, 1f);

        [Tooltip("이 챕터에 포함된 시작 스테이지 번호")]
        [Min(1)] public int startStageNumber = 1;

        [Tooltip("이 챕터에 포함된 마지막 스테이지 번호")]
        [Min(1)] public int endStageNumber = 10;

        [Tooltip("패치 3 챕터 완성 영구 패시브 보상 연동용 예약 태그 (예: CH01_MASS_5)")]
        public string passiveRewardTag = string.Empty;

        /// <summary>유효한 챕터 ID가 설정되어 있는지 여부</summary>
        public bool IsValid => !string.IsNullOrEmpty(chapterId);

        /// <summary>지정된 스테이지 번호가 이 챕터의 번호 범위에 포함되는지 확인합니다.</summary>
        public bool ContainsStageNumber(int stageNumber)
        {
            return stageNumber >= startStageNumber && stageNumber <= endStageNumber;
        }
    }
}
