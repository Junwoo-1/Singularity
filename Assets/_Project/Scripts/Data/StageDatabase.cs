using System.Collections.Generic;
using UnityEngine;

namespace StarForger.Data
{
    /// <summary>
    /// 게임에 포함된 모든 스테이지(StarStageData) 목록을 순서대로 관리하는 데이터베이스 ScriptableObject입니다.
    /// </summary>
    [CreateAssetMenu(fileName = "StageDatabase", menuName = "StarForger/Stage Database")]
    public class StageDatabase : ScriptableObject
    {
        [Header("스테이지 목록")]
        [Tooltip("플레이 순서대로 등록된 StarStageData 에셋 리스트")]
        public List<StarStageData> stages = new List<StarStageData>();

        /// <summary>데이터베이스에 등록된 전체 스테이지 수</summary>
        public int TotalStages => stages != null ? stages.Count : 0;

        /// <summary>
        /// 인덱스에 해당하는 스테이지 데이터를 범위 검사 후 안전하게 반환합니다. 유효하지 않으면 null을 반환합니다.
        /// </summary>
        public StarStageData GetStage(int index)
        {
            if (stages == null || index < 0 || index >= stages.Count)
            {
                return null;
            }

            return stages[index];
        }
    }
}
