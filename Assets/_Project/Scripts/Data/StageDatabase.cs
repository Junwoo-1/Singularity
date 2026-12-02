using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarForger.Data
{
    /// <summary>
    /// 게임에 포함된 모든 스테이지(StarStageData) 목록을 순서대로 관리하는 데이터베이스 ScriptableObject입니다.
    /// 수백 개 이상의 스테이지 확장 시에도 O(1) 조회와 null/범위 이탈 방어를 지원합니다.
    /// </summary>
    [CreateAssetMenu(fileName = "StageDatabase", menuName = "StarForger/Stage Database")]
    public class StageDatabase : ScriptableObject
    {
        [Header("스테이지 목록")]
        [Tooltip("플레이 순서대로 등록된 StarStageData 에셋 리스트")]
        public List<StarStageData> stages = new List<StarStageData>();

        [NonSerialized] private Dictionary<StarStageData, int> _indexByStage;
        [NonSerialized] private Dictionary<int, int> _indexByStageNumber;
        [NonSerialized] private int _cachedListCount = -1;
        [NonSerialized] private int _cachedValidStageCount;

        /// <summary>데이터베이스에 등록된 전체 스테이지 슬롯 수</summary>
        public int TotalStages => stages != null ? stages.Count : 0;

        /// <summary>null 슬롯을 제외한 유효한 스테이지 개수</summary>
        public int ValidStageCount
        {
            get
            {
                EnsureLookupCache();
                return _cachedValidStageCount;
            }
        }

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

        /// <summary>
        /// 요청된 인덱스가 범위를 벗어나거나 null 슬롯인 경우 가장 가까운 유효 스테이지 인덱스를 찾아 반환합니다.
        /// </summary>
        public bool TryGetValidStageIndex(int requestedIndex, out int validIndex)
        {
            validIndex = -1;
            if (stages == null || stages.Count == 0)
            {
                return false;
            }

            int clampedIndex = Mathf.Clamp(requestedIndex, 0, stages.Count - 1);
            if (stages[clampedIndex] != null)
            {
                validIndex = clampedIndex;
                return true;
            }

            for (int offset = 1; offset < stages.Count; offset++)
            {
                int forward = clampedIndex + offset;
                if (forward < stages.Count && stages[forward] != null)
                {
                    validIndex = forward;
                    return true;
                }

                int backward = clampedIndex - offset;
                if (backward >= 0 && stages[backward] != null)
                {
                    validIndex = backward;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 현재 스테이지 인덱스 이후의 다음 유효 스테이지 인덱스를 반환합니다. 끝을 넘으면 처음 유효 스테이지로 순환합니다.
        /// </summary>
        public bool TryGetNextValidStageIndex(int currentIndex, out int nextValidIndex)
        {
            nextValidIndex = -1;
            if (stages == null || stages.Count == 0)
            {
                return false;
            }

            int count = stages.Count;
            int start = ((currentIndex + 1) % count + count) % count;
            for (int step = 0; step < count; step++)
            {
                int candidate = (start + step) % count;
                if (stages[candidate] != null)
                {
                    nextValidIndex = candidate;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 현재 스테이지 인덱스 뒤에 유효한 스테이지가 남아 있는지 여부를 반환합니다.
        /// </summary>
        public bool HasValidStageAfter(int currentIndex)
        {
            if (stages == null || stages.Count == 0)
            {
                return false;
            }

            for (int i = Mathf.Max(0, currentIndex + 1); i < stages.Count; i++)
            {
                if (stages[i] != null)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 지정한 StarStageData 에셋의 리스트 인덱스를 O(1) 캐시로 조회합니다. 없으면 -1을 반환합니다.
        /// </summary>
        public int IndexOfStage(StarStageData targetData)
        {
            if (targetData == null || stages == null || stages.Count == 0)
            {
                return -1;
            }

            EnsureLookupCache();
            if (_indexByStage.TryGetValue(targetData, out int cachedIndex)
                && cachedIndex >= 0
                && cachedIndex < stages.Count
                && stages[cachedIndex] == targetData)
            {
                return cachedIndex;
            }

            RebuildLookupCache();
            return _indexByStage.TryGetValue(targetData, out int refreshedIndex) ? refreshedIndex : -1;
        }

        /// <summary>
        /// 지정한 stageNumber에 해당하는 스테이지 리스트 인덱스를 O(1) 캐시로 조회합니다. 없으면 -1을 반환합니다.
        /// </summary>
        public int IndexOfStageNumber(int stageNumber)
        {
            if (stageNumber <= 0 || stages == null || stages.Count == 0)
            {
                return -1;
            }

            EnsureLookupCache();
            if (_indexByStageNumber.TryGetValue(stageNumber, out int cachedIndex)
                && cachedIndex >= 0
                && cachedIndex < stages.Count
                && stages[cachedIndex] != null
                && stages[cachedIndex].stageNumber == stageNumber)
            {
                return cachedIndex;
            }

            RebuildLookupCache();
            return _indexByStageNumber.TryGetValue(stageNumber, out int refreshedIndex) ? refreshedIndex : -1;
        }

        /// <summary>
        /// 런타임 또는 에디터에서 stages 리스트를 직접 변경한 뒤 캐시를 무효화합니다.
        /// </summary>
        public void InvalidateLookupCache()
        {
            _cachedListCount = -1;
            _indexByStage?.Clear();
            _indexByStageNumber?.Clear();
        }

        private void EnsureLookupCache()
        {
            int count = stages != null ? stages.Count : 0;
            if (_indexByStage != null && _indexByStageNumber != null && _cachedListCount == count)
            {
                return;
            }

            RebuildLookupCache();
        }

        private void RebuildLookupCache()
        {
            int count = stages != null ? stages.Count : 0;
            if (_indexByStage == null)
            {
                _indexByStage = new Dictionary<StarStageData, int>(Mathf.Max(16, count));
            }
            else
            {
                _indexByStage.Clear();
            }

            if (_indexByStageNumber == null)
            {
                _indexByStageNumber = new Dictionary<int, int>(Mathf.Max(16, count));
            }
            else
            {
                _indexByStageNumber.Clear();
            }

            _cachedValidStageCount = 0;
            _cachedListCount = count;

            if (stages == null)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                StarStageData stage = stages[i];
                if (stage == null)
                {
                    continue;
                }

                _cachedValidStageCount++;
                if (!_indexByStage.ContainsKey(stage))
                {
                    _indexByStage.Add(stage, i);
                }

                int stageNumber = stage.stageNumber;
                if (stageNumber > 0 && !_indexByStageNumber.ContainsKey(stageNumber))
                {
                    _indexByStageNumber.Add(stageNumber, i);
                }
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            InvalidateLookupCache();

            if (stages == null || stages.Count == 0)
            {
                return;
            }

            HashSet<int> seenStageNumbers = new HashSet<int>();
            for (int i = 0; i < stages.Count; i++)
            {
                StarStageData stage = stages[i];
                if (stage == null)
                {
                    Debug.LogWarning($"[{nameof(StageDatabase)}] stages[{i}]가 비어(null) 있습니다. 에셋 참조를 확인하세요.", this);
                    continue;
                }

                if (!seenStageNumbers.Add(stage.stageNumber))
                {
                    Debug.LogWarning(
                        $"[{nameof(StageDatabase)}] 중복된 stageNumber({stage.stageNumber})가 감지되었습니다: stages[{i}] ({stage.starName}). 도감 기록 식별을 위해 고유한 번호를 부여하세요.",
                        this);
                }
            }
        }
#endif
    }
}
