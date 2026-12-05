using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarForger.Data
{
    /// <summary>
    /// 개별 스테이지(별)의 클리어 여부 및 최고 기록(최소 사용 운석 수)을 저장하는 구조체입니다.
    /// 스테이지 리스트 순서가 변경되어도 고유 stageNumber 기준으로 기록이 유지됩니다.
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
        public const int CurrentSaveVersion = 1;

        [Tooltip("세이브 스키마 마이그레이션용 버전 번호")]
        public int saveVersion = CurrentSaveVersion;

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

        [Tooltip("도감에서 아직 확인하지 않은 신규 해금 천체가 있는지 여부 (Red Dot 알림 배지용)")]
        public bool hasUnseenEncyclopediaStar = false;

        [Tooltip("스테이지별 클리어 및 최소 운석 사용 기록 리스트")]
        public List<StageProgressRecord> stageRecords = new List<StageProgressRecord>();

        /// <summary>
        /// 역직렬화 직후 누락되거나 손상된 필드 범위를 기본값으로 보정하고,
        /// 잘못된 레코드 제거 및 중복 stageNumber 병합을 수행합니다.
        /// </summary>
        public void Sanitize()
        {
            if (saveVersion < CurrentSaveVersion)
            {
                saveVersion = CurrentSaveVersion;
            }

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

            if (stageRecords.Count == 0)
            {
                return;
            }

            // 유효하지 않은 stageNumber(<= 0) 레코드를 제거하고 중복 stageNumber는 최선 기록으로 병합
            Dictionary<int, int> seenByStageNumber = new Dictionary<int, int>(stageRecords.Count);
            int writeIndex = 0;

            for (int i = 0; i < stageRecords.Count; i++)
            {
                StageProgressRecord record = stageRecords[i];
                if (record.stageNumber <= 0)
                {
                    continue;
                }

                record.clearCount = record.isCleared ? Mathf.Max(1, record.clearCount) : 0;
                record.bestUsedAmmo = record.isCleared ? Mathf.Max(0, record.bestUsedAmmo) : 0;

                if (seenByStageNumber.TryGetValue(record.stageNumber, out int existingIndex))
                {
                    StageProgressRecord existing = stageRecords[existingIndex];
                    existing.isCleared |= record.isCleared;
                    if (existing.isCleared)
                    {
                        existing.clearCount = Mathf.Max(1, Mathf.Max(existing.clearCount, record.clearCount));
                        if (record.bestUsedAmmo > 0)
                        {
                            existing.bestUsedAmmo = existing.bestUsedAmmo <= 0
                                ? record.bestUsedAmmo
                                : Mathf.Min(existing.bestUsedAmmo, record.bestUsedAmmo);
                        }
                    }
                    else
                    {
                        existing.clearCount = 0;
                        existing.bestUsedAmmo = 0;
                    }

                    stageRecords[existingIndex] = existing;
                }
                else
                {
                    seenByStageNumber.Add(record.stageNumber, writeIndex);
                    stageRecords[writeIndex] = record;
                    writeIndex++;
                }
            }

            if (writeIndex < stageRecords.Count)
            {
                stageRecords.RemoveRange(writeIndex, stageRecords.Count - writeIndex);
            }
        }
    }
}
