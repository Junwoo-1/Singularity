using StarForger.Celestial.Gimmicks;
using StarForger.Core;
using UnityEngine;

namespace StarForger.Gameplay
{
    /// <summary>
    /// SlingshotController의 조준 이벤트를 구독하여 UpgradeManager의 멀티 샷 개수만큼
    /// GravitySimulator 단일 진실 공급원 기반의 미래 궤적 예측선을 다중 LineRenderer로 동시 시각화합니다.
    /// 천체·아크 실드·블랙홀 충돌 즉시 절단, 웜홀 포털 세그먼트 분리(화면 횡단 직선 차단),
    /// 최대 호 길이 절단, 끝단 30% 페이드아웃 및 스윙바이 황금빛 예고를 Zero-GC로 처리합니다.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class TrajectoryPredictor : MonoBehaviour
    {
        private const int MaxSegmentsPerBranch = WormholeGimmick.MaxPredictedTeleports + 1;
        [Header("참조 설정")]
        [Tooltip("조준 이벤트를 구독할 SlingshotController (비워 두면 Awake에서 자동 탐색)")]
        [SerializeField] private SlingshotController _slingshotController = null;

        [Tooltip("멀티 샷 발사 수와 확산 각도를 조회할 UpgradeManager (비워 두면 Awake에서 자동 탐색)")]
        [SerializeField] private UpgradeManager _upgradeManager = null;

        [Tooltip("멀티 샷 다중 궤적 생성에 사용할 LineRenderer 프리팹 (비워 두면 현재 오브젝트의 LineRenderer 설정을 복제해 자식 생성)")]
        [SerializeField] private LineRenderer _linePrefab = null;

        [Header("궤적 시뮬레이션 및 절단 설정")]
        [Tooltip("시뮬레이션할 최대 미래 물리 스텝 수 (Time.fixedDeltaTime 간격 기준)")]
        [SerializeField, Min(1)] private int _stepCount = 55;

        [Tooltip("2D 씬에서 예측선이 렌더링될 Z 좌표")]
        [SerializeField] private float _lineZPosition = 0f;

        [Tooltip("천체에 부딪히지 않았을 때 예측선을 절단할 최대 누적 호 길이 (월드 단위, 0 이하면 제한 없음)")]
        [SerializeField, Min(0f)] private float _maxTrajectoryLength = 8.0f;

        [Header("궤적 페이드아웃 및 스윙바이 예고 색상")]
        [Tooltip("체크 시 궤적 예측선 끝단에 투명 페이드아웃 그라데이션을 자동 적용합니다.")]
        [SerializeField] private bool _applyFadeGradient = true;

        [Tooltip("궤적 시작점(0%)의 알파 값 (선명도)")]
        [SerializeField, Range(0f, 1f)] private float _startAlpha = 0.92f;

        [Tooltip("예측선이 서서히 투명해지기 시작하는 경로 비율 (0 ~ 1, 기본 0.70 = 끝단 30% 페이드)")]
        [SerializeField, Range(0f, 1f)] private float _fadeStartRatio = 0.70f;

        [Tooltip("예측선이 완전히 투명해지는 경로 비율 (0 ~ 1, 기본 1.00)")]
        [SerializeField, Range(0f, 1f)] private float _fadeEndRatio = 1.0f;

        [Tooltip("예측 경로가 행성에 부딪히지 않고 스윙바이 반경을 통과할 때 적용할 황금빛 예고 색상")]
        [SerializeField] private Color _swingByPreviewColor = new Color(1f, 0.86f, 0.25f, 1f);

        private AsteroidSpawner _asteroidSpawner;
        private LineRenderer[] _lineRenderers;
        private LineRenderer[,] _branchSegmentLines;
        private Vector3[][] _trajectoryBuffers;
        private Vector3[] _segmentScratchBuffer;
        private bool[] _lineShowingSwingBy;
        private GradientColorKey[] _baseColorKeys;
        private Gradient _normalFadeGradient;
        private Gradient _swingByFadeGradient;
        private Gradient _normalSolidGradient;
        private Gradient _swingBySolidGradient;

        private void Awake()
        {
            ResolveReferences();
            InitializeLineRenderersAndBuffers();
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

        private void ResolveReferences()
        {
            if (_slingshotController == null)
            {
                _slingshotController = GetComponent<SlingshotController>();
                if (_slingshotController == null)
                {
                    _slingshotController = FindFirstObjectByType<SlingshotController>();
                }
            }

            if (_upgradeManager == null)
            {
                _upgradeManager = FindFirstObjectByType<UpgradeManager>();
            }

            if (_asteroidSpawner == null)
            {
                _asteroidSpawner = GetComponent<AsteroidSpawner>();
                if (_asteroidSpawner == null)
                {
                    _asteroidSpawner = FindFirstObjectByType<AsteroidSpawner>();
                }
            }

            if (_slingshotController == null)
            {
                Debug.LogWarning($"[{nameof(TrajectoryPredictor)}] SlingshotController를 찾을 수 없어 궤적 예측선이 동작하지 않습니다.", this);
            }
        }

        private void InitializeLineRenderersAndBuffers()
        {
            int maxLines = UpgradeManager.MaxSupportedMultiShot;
            _lineRenderers = new LineRenderer[maxLines];
            _branchSegmentLines = new LineRenderer[maxLines, MaxSegmentsPerBranch];
            _trajectoryBuffers = new Vector3[maxLines][];
            _lineShowingSwingBy = new bool[maxLines];

            LineRenderer templateLine = GetComponent<LineRenderer>();
            templateLine.useWorldSpace = true;
            templateLine.enabled = false;

            LineRenderer colorSourceLine = _linePrefab != null ? _linePrefab : templateLine;
            CacheBaseColorKeys(colorSourceLine);
            RebuildPreviewGradients();

            int pointCapacity = _stepCount + 1;
            _segmentScratchBuffer = new Vector3[pointCapacity];

            for (int i = 0; i < maxLines; i++)
            {
                _trajectoryBuffers[i] = new Vector3[pointCapacity];
                _lineShowingSwingBy[i] = false;

                for (int s = 0; s < MaxSegmentsPerBranch; s++)
                {
                    LineRenderer line;
                    if (_linePrefab != null)
                    {
                        line = Instantiate(_linePrefab, transform);
                        line.name = s == 0 ? $"TrajectoryLine_{i}" : $"TrajectoryLine_{i}_Seg{s}";
                        line.useWorldSpace = true;
                    }
                    else if (i == 0 && s == 0)
                    {
                        line = templateLine;
                    }
                    else
                    {
                        GameObject child = new GameObject(s == 0 ? $"TrajectoryLine_{i}" : $"TrajectoryLine_{i}_Seg{s}");
                        child.transform.SetParent(transform, false);
                        line = child.AddComponent<LineRenderer>();
                        CopyLineRendererSettings(templateLine, line);
                    }

                    if (_normalFadeGradient != null)
                    {
                        line.colorGradient = _normalFadeGradient;
                    }

                    line.positionCount = pointCapacity;
                    line.enabled = false;
                    _branchSegmentLines[i, s] = line;

                    if (s == 0)
                    {
                        _lineRenderers[i] = line;
                    }
                }
            }
        }

        private void CacheBaseColorKeys(LineRenderer sourceLine)
        {
            if (sourceLine != null && sourceLine.colorGradient != null && sourceLine.colorGradient.colorKeys.Length > 0)
            {
                _baseColorKeys = sourceLine.colorGradient.colorKeys;
                return;
            }

            _baseColorKeys = new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            };
        }

        private void RebuildPreviewGradients()
        {
            GradientColorKey[] baseKeys = _baseColorKeys ?? new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            };

            GradientColorKey[] swingByKeys = new[]
            {
                new GradientColorKey(_swingByPreviewColor, 0f),
                new GradientColorKey(_swingByPreviewColor, 1f)
            };

            _normalFadeGradient = BuildGradient(baseKeys, applyFade: _applyFadeGradient);
            _swingByFadeGradient = BuildGradient(swingByKeys, applyFade: _applyFadeGradient);
            _normalSolidGradient = BuildGradient(baseKeys, applyFade: false);
            _swingBySolidGradient = BuildGradient(swingByKeys, applyFade: false);
        }

        private Gradient BuildGradient(GradientColorKey[] colorKeys, bool applyFade)
        {
            Gradient gradient = new Gradient();

            if (!applyFade)
            {
                gradient.SetKeys(
                    colorKeys,
                    new[]
                    {
                        new GradientAlphaKey(_startAlpha, 0f),
                        new GradientAlphaKey(_startAlpha, 1f)
                    });
                return gradient;
            }

            float fadeStart = Mathf.Clamp(_fadeStartRatio, 0.01f, 0.98f);
            float fadeEnd = Mathf.Clamp(_fadeEndRatio, fadeStart + 0.01f, 1.0f);

            gradient.SetKeys(
                colorKeys,
                new[]
                {
                    new GradientAlphaKey(_startAlpha, 0f),
                    new GradientAlphaKey(_startAlpha, fadeStart),
                    new GradientAlphaKey(0f, fadeEnd),
                    new GradientAlphaKey(0f, 1f)
                });
            return gradient;
        }

        private void ApplyCurrentGradientsToAllLines()
        {
            if (_lineRenderers == null)
            {
                return;
            }

            RebuildPreviewGradients();
            for (int i = 0; i < _lineRenderers.Length; i++)
            {
                if (_lineRenderers[i] != null)
                {
                    bool isSwingBy = _lineShowingSwingBy != null && i < _lineShowingSwingBy.Length && _lineShowingSwingBy[i];
                    _lineRenderers[i].colorGradient = isSwingBy ? _swingByFadeGradient : _normalFadeGradient;
                }
            }
        }

        private void HandleAimStarted()
        {
            HideTrajectory();
        }

        private void HandleAimUpdated(Vector2 launchVelocity)
        {
            // 최소 드래그 거리 미만(발사 취소 구간)일 때는 모든 예측선을 숨김
            if (launchVelocity.sqrMagnitude <= Mathf.Epsilon || _slingshotController == null)
            {
                HideTrajectory();
                return;
            }

            int projectileCount = _upgradeManager != null
                ? Mathf.Clamp(_upgradeManager.CurrentProjectileCount, 1, _lineRenderers.Length)
                : 1;
            float spreadAngleStep = _upgradeManager != null ? _upgradeManager.SpreadAngleStep : 0f;

            // 동적 발사대(ShiftOnShot / PendulumOrbit) 이동 시 매 프레임 실시간 위치 조회
            Vector2 launchOrigin = _asteroidSpawner != null
                ? _asteroidSpawner.LaunchPosition
                : _slingshotController.LaunchPosition;
            float halfSpan = (projectileCount - 1) * 0.5f;

            for (int i = 0; i < projectileCount; i++)
            {
                float angleOffset = (i - halfSpan) * spreadAngleStep;
                Vector2 branchVelocity = GravitySimulator.RotateVector2(launchVelocity, angleOffset);
                Vector3[] buffer = _trajectoryBuffers[i];

                TrajectorySimulationResult simResult = GravitySimulator.SimulateTrajectoryClipped(
                    launchOrigin,
                    branchVelocity,
                    buffer,
                    buffer.Length,
                    _maxTrajectoryLength,
                    _lineZPosition);

                if (simResult.PointCount <= 1)
                {
                    DisableBranchSegments(i);
                    continue;
                }

                int segCount = Mathf.Clamp(simResult.SegmentCount, 1, MaxSegmentsPerBranch);
                bool isSwingBy = simResult.TriggeredSwingBy;
                _lineShowingSwingBy[i] = isSwingBy;

                if (segCount == 1)
                {
                    LineRenderer mainLine = _branchSegmentLines[i, 0];
                    if (mainLine != null)
                    {
                        mainLine.colorGradient = isSwingBy ? _swingByFadeGradient : _normalFadeGradient;
                        if (mainLine.positionCount != simResult.PointCount)
                        {
                            mainLine.positionCount = simResult.PointCount;
                        }

                        mainLine.SetPositions(buffer);
                        if (!mainLine.enabled)
                        {
                            mainLine.enabled = true;
                        }
                    }

                    for (int s = 1; s < MaxSegmentsPerBranch; s++)
                    {
                        LineRenderer extra = _branchSegmentLines[i, s];
                        if (extra != null && extra.enabled)
                        {
                            extra.enabled = false;
                        }
                    }
                }
                else
                {
                    // 웜홀 텔레포트 발생 시 포털 입구·출구 세그먼트를 별도 LineRenderer로 분리해 화면 횡단 직선 차단
                    for (int s = 0; s < MaxSegmentsPerBranch; s++)
                    {
                        LineRenderer segLine = _branchSegmentLines[i, s];
                        if (segLine == null)
                        {
                            continue;
                        }

                        if (s >= segCount)
                        {
                            if (segLine.enabled)
                            {
                                segLine.enabled = false;
                            }
                            continue;
                        }

                        int sliceStart = s == 0 ? 0 : (s == 1 ? simResult.SegmentBreak0 : simResult.SegmentBreak1);
                        int sliceEnd = s == segCount - 1
                            ? simResult.PointCount
                            : (s == 0 ? simResult.SegmentBreak0 : simResult.SegmentBreak1);
                        int sliceCount = sliceEnd - sliceStart;

                        if (sliceCount <= 1 || sliceStart < 0 || sliceEnd > simResult.PointCount)
                        {
                            if (segLine.enabled)
                            {
                                segLine.enabled = false;
                            }
                            continue;
                        }

                        for (int k = 0; k < sliceCount; k++)
                        {
                            _segmentScratchBuffer[k] = buffer[sliceStart + k];
                        }

                        bool isLastSegment = s == segCount - 1;
                        segLine.colorGradient = isLastSegment
                            ? (isSwingBy ? _swingByFadeGradient : _normalFadeGradient)
                            : (isSwingBy ? _swingBySolidGradient : _normalSolidGradient);

                        if (segLine.positionCount != sliceCount)
                        {
                            segLine.positionCount = sliceCount;
                        }

                        segLine.SetPositions(_segmentScratchBuffer);
                        if (!segLine.enabled)
                        {
                            segLine.enabled = true;
                        }
                    }
                }
            }

            for (int i = projectileCount; i < _lineRenderers.Length; i++)
            {
                DisableBranchSegments(i);
            }
        }

        private void DisableBranchSegments(int branchIndex)
        {
            if (_branchSegmentLines == null)
            {
                return;
            }

            for (int s = 0; s < MaxSegmentsPerBranch; s++)
            {
                LineRenderer segLine = _branchSegmentLines[branchIndex, s];
                if (segLine != null && segLine.enabled)
                {
                    segLine.enabled = false;
                }
            }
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
            if (_lineRenderers == null)
            {
                return;
            }

            for (int i = 0; i < _lineRenderers.Length; i++)
            {
                DisableBranchSegments(i);

                if (_lineShowingSwingBy != null && i < _lineShowingSwingBy.Length && _lineShowingSwingBy[i])
                {
                    _lineShowingSwingBy[i] = false;
                    if (_lineRenderers[i] != null && _normalFadeGradient != null)
                    {
                        _lineRenderers[i].colorGradient = _normalFadeGradient;
                    }
                }
            }
        }

        private static void CopyLineRendererSettings(LineRenderer source, LineRenderer target)
        {
            target.sharedMaterial = source.sharedMaterial;
            target.widthMultiplier = source.widthMultiplier;
            target.widthCurve = source.widthCurve;
            target.colorGradient = source.colorGradient;
            target.numCornerVertices = source.numCornerVertices;
            target.numCapVertices = source.numCapVertices;
            target.alignment = source.alignment;
            target.textureMode = source.textureMode;
            target.textureScale = source.textureScale;
            target.shadowCastingMode = source.shadowCastingMode;
            target.receiveShadows = source.receiveShadows;
            target.sortingLayerID = source.sortingLayerID;
            target.sortingOrder = source.sortingOrder;
            target.maskInteraction = source.maskInteraction;
            target.loop = source.loop;
            target.useWorldSpace = true;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _stepCount = Mathf.Max(1, _stepCount);
            _maxTrajectoryLength = Mathf.Max(0f, _maxTrajectoryLength);
            _startAlpha = Mathf.Clamp01(_startAlpha);
            _fadeStartRatio = Mathf.Clamp(_fadeStartRatio, 0.01f, 0.98f);
            _fadeEndRatio = Mathf.Clamp(_fadeEndRatio, _fadeStartRatio + 0.01f, 1.0f);

            if (Application.isPlaying && _trajectoryBuffers != null)
            {
                int targetLength = _stepCount + 1;
                if (_segmentScratchBuffer == null || _segmentScratchBuffer.Length != targetLength)
                {
                    _segmentScratchBuffer = new Vector3[targetLength];
                }

                for (int i = 0; i < _trajectoryBuffers.Length; i++)
                {
                    if (_trajectoryBuffers[i] == null || _trajectoryBuffers[i].Length != targetLength)
                    {
                        _trajectoryBuffers[i] = new Vector3[targetLength];
                        if (_lineRenderers != null && _lineRenderers[i] != null)
                        {
                            _lineRenderers[i].positionCount = targetLength;
                        }
                    }
                }

                ApplyCurrentGradientsToAllLines();
            }
        }
#endif
    }
}
