using StarForger.Core;
using UnityEngine;

namespace StarForger.Gameplay
{
    /// <summary>
    /// SlingshotController의 조준 이벤트를 구독하여
    /// GravitySimulator 기반의 미래 궤적 예측선을 LineRenderer로 시각화합니다.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class TrajectoryPredictor : MonoBehaviour
    {
        [Header("참조 설정")]
        [Tooltip("조준 이벤트를 구독할 SlingshotController (비워 두면 Awake에서 자동 탐색)")]
        [SerializeField] private SlingshotController _slingshotController;

        [Header("궤적 시뮬레이션 설정")]
        [Tooltip("시뮬레이션할 미래 물리 스텝 수 (Time.fixedDeltaTime 간격 기준)")]
        [SerializeField, Min(1)] private int _stepCount = 30;

        [Tooltip("2D 씬에서 예측선이 렌더링될 Z 좌표")]
        [SerializeField] private float _lineZPosition = 0f;

        private LineRenderer _lineRenderer;
        private Vector3[] _trajectoryPoints;

        private void Awake()
        {
            _lineRenderer = GetComponent<LineRenderer>();

            if (_slingshotController == null)
            {
                _slingshotController = GetComponent<SlingshotController>();
                if (_slingshotController == null)
                {
                    _slingshotController = FindFirstObjectByType<SlingshotController>();
                }
            }

            if (_slingshotController == null)
            {
                Debug.LogWarning($"[{nameof(TrajectoryPredictor)}] SlingshotController를 찾을 수 없어 궤적 예측선이 동작하지 않습니다.", this);
            }

            AllocateTrajectoryBuffer();
            _lineRenderer.useWorldSpace = true;
            _lineRenderer.enabled = false;
        }

        private void OnEnable()
        {
            if (_slingshotController == null)
            {
                return;
            }

            _slingshotController.OnAimStarted += HandleAimStarted;
            _slingshotController.OnAimUpdated += HandleAimUpdated;
            _slingshotController.OnAimCancelled += HandleAimCancelled;
            _slingshotController.OnLaunched += HandleLaunched;
        }

        private void OnDisable()
        {
            if (_slingshotController != null)
            {
                _slingshotController.OnAimStarted -= HandleAimStarted;
                _slingshotController.OnAimUpdated -= HandleAimUpdated;
                _slingshotController.OnAimCancelled -= HandleAimCancelled;
                _slingshotController.OnLaunched -= HandleLaunched;
            }

            HideTrajectory();
        }

        private void AllocateTrajectoryBuffer()
        {
            // 시작 위치(1개) + 미래 N 스텝(_stepCount개) 버퍼를 Awake에서 1회만 할당해 드래그 중 GC 발생 방지
            _trajectoryPoints = new Vector3[_stepCount + 1];
            _lineRenderer.positionCount = _trajectoryPoints.Length;
        }

        private void HandleAimStarted()
        {
            HideTrajectory();
        }

        private void HandleAimUpdated(Vector2 launchVelocity)
        {
            // 최소 드래그 거리 미만(발사 취소 구간)일 때는 예측선을 숨김
            if (launchVelocity.sqrMagnitude <= Mathf.Epsilon || _slingshotController == null)
            {
                HideTrajectory();
                return;
            }

            int pointCount = GravitySimulator.SimulateTrajectory(
                _slingshotController.LaunchPosition,
                launchVelocity,
                _trajectoryPoints,
                _trajectoryPoints.Length,
                _lineZPosition);

            if (pointCount <= 1)
            {
                HideTrajectory();
                return;
            }

            if (_lineRenderer.positionCount != pointCount)
            {
                _lineRenderer.positionCount = pointCount;
            }

            _lineRenderer.SetPositions(_trajectoryPoints);
            _lineRenderer.enabled = true;
        }

        private void HandleAimCancelled()
        {
            HideTrajectory();
        }

        private void HandleLaunched(Vector2 _)
        {
            HideTrajectory();
        }

        private void HideTrajectory()
        {
            if (_lineRenderer != null && _lineRenderer.enabled)
            {
                _lineRenderer.enabled = false;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _stepCount = Mathf.Max(1, _stepCount);

            if (Application.isPlaying && _lineRenderer != null &&
                (_trajectoryPoints == null || _trajectoryPoints.Length != _stepCount + 1))
            {
                AllocateTrajectoryBuffer();
            }
        }
#endif
    }
}
