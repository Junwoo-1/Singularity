using System.Collections.Generic;
using StarForger.Celestial;
using UnityEngine;

namespace StarForger.Core
{
    /// <summary>
    /// 씬에 활성화된 모든 GravitySource를 관리하고,
    /// 특정 위치의 합산 중력 가속도와 궤적 예측 시뮬레이션을 제공하는 정적 시뮬레이터입니다.
    /// </summary>
    public static class GravitySimulator
    {
        private const float MinSqrDistanceEpsilon = 1e-8f;
        private const float SafeMinDistanceFloor = 0.01f;

        private static readonly List<GravitySource> s_sources = new List<GravitySource>(16);

        /// <summary>
        /// 현재 등록된 활성 중력원 목록 (읽기 전용).
        /// </summary>
        public static IReadOnlyList<GravitySource> ActiveSources => s_sources;

        /// <summary>
        /// Domain Reload 비활성화 환경에서도 Play 시작 시 정적 레지스트리를 초기화합니다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            s_sources.Clear();
        }

        /// <summary>
        /// 활성 중력원을 시뮬레이터에 등록합니다.
        /// </summary>
        public static void Register(GravitySource source)
        {
            if (source != null && !s_sources.Contains(source))
            {
                s_sources.Add(source);
            }
        }

        /// <summary>
        /// 중력원을 시뮬레이터에서 등록 해제합니다.
        /// </summary>
        public static void Unregister(GravitySource source)
        {
            if (source != null)
            {
                s_sources.Remove(source);
            }
        }

        /// <summary>
        /// 지정한 월드 위치에 작용하는 모든 활성 중력원의 총 중력 가속도를 계산해 반환합니다.
        /// </summary>
        /// <param name="position">가속도를 계산할 2D 월드 좌표</param>
        /// <returns>합산된 2D 중력 가속도 벡터</returns>
        public static Vector2 CalculateAcceleration(Vector2 position)
        {
            return CalculateAcceleration(position, 0f);
        }

        /// <summary>
        /// 지정한 시간 오프셋(초) 시점의 천체 위치를 기준으로 특정 월드 위치에 작용하는 총 중력 가속도를 계산합니다.
        /// </summary>
        /// <param name="position">가속도를 계산할 2D 월드 좌표</param>
        /// <param name="timeOffset">현재 시점으로부터의 미래 시간 오프셋(초). 0 이하이면 현재 위치 사용</param>
        /// <returns>합산된 2D 중력 가속도 벡터</returns>
        public static Vector2 CalculateAcceleration(Vector2 position, float timeOffset)
        {
            int count = s_sources.Count;
            if (count == 0)
            {
                return Vector2.zero;
            }

            Vector2 totalAcceleration = Vector2.zero;

            for (int i = count - 1; i >= 0; i--)
            {
                GravitySource source = s_sources[i];
                if (source == null)
                {
                    // 파괴된 중력원 잔여 참조를 지연 정리하여 레지스트리 오염 방지
                    s_sources.RemoveAt(i);
                    continue;
                }

                if (!source.isActiveAndEnabled)
                {
                    continue;
                }

                float strength = source.GravityStrength;
                if (strength <= 0f)
                {
                    continue;
                }

                Vector2 sourcePosition = timeOffset > 0f
                    ? source.GetPositionAtTime(timeOffset)
                    : source.Position;

                Vector2 toSource = sourcePosition - position;
                float sqrDistance = toSource.sqrMagnitude;
                float influenceRadius = source.InfluenceRadius;

                if (sqrDistance <= MinSqrDistanceEpsilon || sqrDistance > influenceRadius * influenceRadius)
                {
                    continue;
                }

                float distance = Mathf.Sqrt(sqrDistance);
                float clampedDistance = Mathf.Max(distance, Mathf.Max(source.MinDistance, SafeMinDistanceFloor));
                float accelMagnitude = strength / (clampedDistance * clampedDistance);

                // (toSource / distance) * accelMagnitude 와 동일하며 추가 제곱근 연산을 생략
                totalAcceleration += toSource * (accelMagnitude / distance);
            }

            return totalAcceleration;
        }

        /// <summary>
        /// 2D 속도 벡터를 지정한 각도(도 단위)만큼 회전시킵니다.
        /// TrajectoryPredictor와 AsteroidSpawner가 동일한 확산 각도 공식을 공유합니다.
        /// </summary>
        public static Vector2 RotateVector2(Vector2 vector, float angleDegrees)
        {
            if (Mathf.Approximately(angleDegrees, 0f))
            {
                return vector;
            }

            float radians = angleDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(
                vector.x * cos - vector.y * sin,
                vector.x * sin + vector.y * cos);
        }

        /// <summary>
        /// 초기 위치와 속도를 기준으로 Time.fixedDeltaTime 간격의 반암시적 오일러(Semi-Implicit Euler) 적분을 수행해
        /// 전달받은 버퍼에 예상 궤적 좌표를 채웁니다. (GC 할당 없음)
        /// </summary>
        /// <param name="startPosition">발사 시작 2D 월드 좌표</param>
        /// <param name="initialVelocity">초기 발사 속도 벡터</param>
        /// <param name="outputPoints">계산된 궤적 좌표를 저장할 사전 할당 버퍼 (인덱스 0은 시작 위치)</param>
        /// <param name="zPosition">궤적 라인에 사용할 Z 좌표</param>
        /// <returns>버퍼에 기록된 총 포인트 수</returns>
        public static int SimulateTrajectory(
            Vector2 startPosition,
            Vector2 initialVelocity,
            Vector3[] outputPoints,
            float zPosition = 0f)
        {
            if (outputPoints == null)
            {
                return 0;
            }

            return SimulateTrajectory(startPosition, initialVelocity, outputPoints, outputPoints.Length, zPosition);
        }

        /// <summary>
        /// 초기 위치와 속도를 기준으로 Time.fixedDeltaTime 간격의 반암시적 오일러(Semi-Implicit Euler) 적분을 수행해
        /// 지정한 포인트 개수만큼 버퍼에 예상 궤적 좌표를 채웁니다. (GC 할당 없음)
        /// </summary>
        /// <param name="startPosition">발사 시작 2D 월드 좌표</param>
        /// <param name="initialVelocity">초기 발사 속도 벡터</param>
        /// <param name="outputPoints">계산된 궤적 좌표를 저장할 사전 할당 버퍼</param>
        /// <param name="pointCount">버퍼에 기록할 최대 포인트 수 (인덱스 0 포함)</param>
        /// <param name="zPosition">궤적 라인에 사용할 Z 좌표</param>
        /// <returns>버퍼에 기록된 총 포인트 수</returns>
        public static int SimulateTrajectory(
            Vector2 startPosition,
            Vector2 initialVelocity,
            Vector3[] outputPoints,
            int pointCount,
            float zPosition = 0f)
        {
            if (outputPoints == null || outputPoints.Length == 0 || pointCount <= 0)
            {
                return 0;
            }

            int count = Mathf.Min(pointCount, outputPoints.Length);
            float dt = Time.fixedDeltaTime;

            Vector2 position = startPosition;
            Vector2 velocity = initialVelocity;

            outputPoints[0] = new Vector3(position.x, position.y, zPosition);

            for (int step = 1; step < count; step++)
            {
                float timeOffset = step * dt;
                Vector2 acceleration = CalculateAcceleration(position, timeOffset);
                velocity += acceleration * dt;
                position += velocity * dt;
                outputPoints[step] = new Vector3(position.x, position.y, zPosition);
            }

            return count;
        }
    }
}
