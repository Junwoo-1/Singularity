using UnityEngine;

namespace StarForger.Data
{
    /// <summary>
    /// 동일한 천체 유형(진화 단계)에 속하는 별들이 공유하는 외형 및 기본 크기 프리셋 데이터입니다.
    /// </summary>
    [CreateAssetMenu(fileName = "Archetype_", menuName = "StarForger/Star Archetype Data")]
    public class StarArchetypeData : ScriptableObject
    {
        [Header("천체 유형 식별")]
        [Tooltip("이 프리셋이 대표하는 항성 진화/분류 단계")]
        public StarEvolutionTier tier = StarEvolutionTier.MainSequence;

        [Tooltip("UI 및 도감에 표시될 천체 유형 한글 이름 (예: 적색왜성, 적색초거성)")]
        public string tierDisplayName = "주계열성";

        [Header("공유 외형 및 기본 크기")]
        [Tooltip("중심 별에 적용할 스프라이트 (비워 두면 씬의 기본 스프라이트 유지)")]
        public Sprite starSprite = null;

        [Tooltip("분광형 및 표면 온도를 표현하는 별 색상 틴트")]
        public Color starTintColor = new Color(1f, 0.85f, 0.35f, 1f);

        [Tooltip("스테이지 시작 시 중심 별의 기본 로컬 스케일 (예: 백색왜성 0.6, 초거성 1.5)")]
        [Min(0.1f)] public float defaultBaseScale = 1f;

#if UNITY_EDITOR
        private void OnValidate()
        {
            defaultBaseScale = Mathf.Max(0.1f, defaultBaseScale);
        }
#endif
    }
}
