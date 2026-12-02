using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarForger.Data
{
    /// <summary>
    /// 개별 스테이지(별)의 클리어 여부 및 최고 기록(최소 사용 운석 수)을 저장하는 구조체입니다.
    /// 추후 Phase 3-2 천체 도감 UI 연동에 사용됩니다.
    /// </summary>
    [Serializable]
    public struct StageProgressRecord
    {
        [Tooltip("스테이지 번호 (StarStageData.stageNumber)")]
        public int stageNumber;

        [Tooltip("최소 1회 이상 클리어(도감 해금) 여부")]
        public bool isCleared;

        [Tooltip("클리어에 사용한 최소 운석 수 (0이면 미기록)")]
        public int bestUsedAmmo;

        [Tooltip("총 클리어 횟수")]
        public int clearCount;
    }

    /// <summary>
    /// JSON 로컬 저장 파일에 직렬화되는 플레이어 영구 성장 및 진행 데이터입니다.
    /// </summary>
    [Serializable]
    public class PlayerSaveData
    {
        [Tooltip("플레이어가 현재 보유 중인 영구 성장 재화(StarDust)")]
        public int starDust = 0;

        [Tooltip("현재까지 해금된 최고 스테이지 인덱스 (0부터 시작)")]
        public int unlockedStageIndex = 0;

        [Tooltip("운석 질량 강화 업그레이드 레벨 (최소 1)")]
        public int massLevel = 1;

        [Tooltip("운석 보유량 증가 업그레이드 레벨 (최소 1)")]
        public int ammoLevel = 1;

        [Tooltip("멀티 샷 업그레이드 레벨 (최소 1)")]
        public int multiShotLevel = 1;

        [Tooltip("스테이지별 클리어 및 최소 운석 사용 기록 리스트")]
        public List<StageProgressRecord> stageRecords = new List<StageProgressRecord>();

        /// <summary>
        /// 역직렬화 직후 누락되거나 손상된 필드 범위를 기본값으로 보정합니다.
        /// </summary>
        public void Sanitize()
        {
            starDust = Mathf.Max(0, starDust);
            unlockedStageIndex = Mathf.Max(0, unlockedStageIndex);
            massLevel = Mathf.Max(1, massLevel);
            ammoLevel = Mathf.Max(1, ammoLevel);
            multiShotLevel = Mathf.Max(1, multiShotLevel);

            if (stageRecords == null)
            {
                stageRecords = new List<StageProgressRecord>();
                return;
            }

            for (int i = 0; i < stageRecords.Count; i++)
            {
                StageProgressRecord record = stageRecords[i];
                record.stageNumber = Mathf.Max(1, record.stageNumber);
                record.clearCount = Mathf.Max(0, record.clearCount);
                record.bestUsedAmmo = record.isCleared ? Mathf.Max(0, record.bestUsedAmmo) : 0;
                stageRecords[i] = record;
            }
        }
    }
}
