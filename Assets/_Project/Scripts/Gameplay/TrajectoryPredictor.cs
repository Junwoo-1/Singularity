using StarForger.Core;
using UnityEngine;

namespace StarForger.Gameplay
{
    /// <summary>
    /// SlingshotController의 조준 이벤트를 구독하여 UpgradeManager의 멀티 샷 개수만큼
    /// GravitySimulator 기반의 미래 궤적 예측선을 다중 LineRenderer로 동시 시각화합니다.
    /// Awake에서 최대 개수(5개)의 LineRenderer와 Vector3[] 버퍼를 사전 할당해 드래그 중 GC를 방지합니다.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class TrajectoryPredictor : MonoBehaviour
    {
        [Header("참조 설정")]
        [Tooltip("조준 이벤트를 구독할 SlingshotController (비워 두면 Awake에서 자동 탐색)")]
        [SerializeField] private SlingshotController _slingshotController = null;

        [Tooltip("멀티 샷 발사 수와 확산 각도를 조회할 UpgradeManager (비워 두면 Awake에서 자동 탐색)")]
        [SerializeField] private UpgradeManager _upgradeManager = null;

        [Tooltip("멀티 샷 다중 궤적 생성에 사용할 LineRenderer 프리팹 (비워 두면 현재 오브젝트의 LineRenderer 설정을 복제해 자식 생성)")]
        [SerializeField] private LineRenderer _linePrefab = null;

        [Header("궤적 시뮬레이션 설정")]
        [Tooltip("시뮬레이션할 미래 물리 스텝 수 (Time.fixedDeltaTime 간격 기준)")]
        [SerializeField, Min(1)] private int _stepCount = 30;

        [Tooltip("2D 씬에서 예측선이 렌더링될 Z 좌표")]
        [SerializeField] private float _lineZPosition = 0f;

        [Header("궤적 페이드아웃 설정")]
        [Tooltip("체크 시 궤적 예측선 끝단에 투명 페이드아웃 그라데이션을 자동 적용합니다.")]
        [SerializeField] private bool _applyFadeGradient = true;

        [Tooltip("궤적 시작점(0%)의 알파 값 (선명도)")]
        [SerializeField, Range(0f, 1f)] private float _startAlpha = 0.9f;

        [Tooltip("예측선이 서서히 투명해지기 시작하는 경로 비율 (0 ~ 1, 기본 0.55)")]
        [SerializeField, Range(0f, 1f)] private float _fadeStartRatio = 0.55f;

        [Tooltip("예측선이 완전히 투명해지는 경로 비율 (0 ~ 1, 기본 0.75)")]
        [SerializeField, Range(0f, 1f)] private float _fadeEndRatio = 0.75f;

        private AsteroidSpawner _asteroidSpawner;
        private LineRenderer[] _lineRenderers;
        private Vector3[][] _trajectoryBuffers;
        private GradientColorKey[] _baseColorKeys;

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
            _trajectoryBuffers = new Vector3[maxLines][];

            LineRenderer templateLine = GetComponent<LineRenderer>();
            templateLine.useWorldSpace = true;
            templateLine.enabled = false;

            LineRenderer colorSourceLine = _linePrefab != null ? _linePrefab : templateLine;
            CacheBaseColorKeys(colorSourceLine);
            Gradient fadeGradient = _applyFadeGradient ? BuildFadeGradient() : null;

            int pointCapacity = _stepCount + 1;

            for (int i = 0; i < maxLines; i++)
            {
                _trajectoryBuffers[i] = new Vector3[pointCapacity];

                LineRenderer line;
                if (_linePrefab != null)
                {
                    line = Instantiate(_linePrefab, transform);
                    line.name = $"TrajectoryLine_{i}";
                    line.useWorldSpace = true;
                }
                else if (i == 0)
                {
                    line = templateLine;
                }
                else
                {
                    GameObject child = new GameObject($"TrajectoryLine_{i}");
                    child.transform.SetParent(transform, false);
                    line = child.AddComponent<LineRenderer>();
                    CopyLineRendererSettings(templateLine, line);
                }

                if (fadeGradient != null)
                {
                    line.colorGradient = fadeGradient;
                }

                line.positionCount = pointCapacity;
                line.enabled = false;
                _lineRenderers[i] = line;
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

        private Gradient BuildFadeGradient()
        {
            float fadeStart = Mathf.Clamp(_fadeStartRatio, 0.01f, 0.98f);
            float fadeEnd = Mathf.Clamp(_fadeEndRatio, fadeStart + 0.01f, 0.99f);

            Gradient gradient = new Gradient();
            gradient.SetKeys(
                _baseColorKeys ?? new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(_startAlpha, 0f),
                    new GradientAlphaKey(_startAlpha, fadeStart),
                    new GradientAlphaKey(0f, fadeEnd),
                    new GradientAlphaKey(0f, 1f)
                });
            return gradient;
        }

        private void ApplyFadeGradientToAllLines()
        {
            if (!_applyFadeGradient || _lineRenderers == null)
            {
                return;
            }

            Gradient fadeGradient = BuildFadeGradient();
            for (int i = 0; i < _lineRenderers.Length; i++)
            {
                if (_lineRenderers[i] != null)
                {
                    _lineRenderers[i].colorGradient = fadeGradient;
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
            Vector2 launchOrigin = _asteroidSpawner != null
                ? _asteroidSpawner.LaunchPosition
                : _slingshotController.LaunchPosition;
            float halfSpan = (projectileCount - 1) * 0.5f;

            for (int i = 0; i < projectileCount; i++)
            {
                float angleOffset = (i - halfSpan) * spreadAngleStep;
                Vector2 branchVelocity = GravitySimulator.RotateVector2(launchVelocity, angleOffset);
                Vector3[] buffer = _trajectoryBuffers[i];
                LineRenderer line = _lineRenderers[i];

                int pointCount = GravitySimulator.SimulateTrajectory(
                    launchOrigin,
                    branchVelocity,
                    buffer,
                    buffer.Length,
                    _lineZPosition);

                if (pointCount <= 1)
                {
                    if (line.enabled)
                    {
                        line.enabled = false;
                    }
                    continue;
                }

                if (line.positionCount != pointCount)
                {
                    line.positionCount = pointCount;
                }

                line.SetPositions(buffer);
                if (!line.enabled)
                {
                    line.enabled = true;
                }
            }

            for (int i = projectileCount; i < _lineRenderers.Length; i++)
            {
                LineRenderer unusedLine = _lineRenderers[i];
                if (unusedLine != null && unusedLine.enabled)
                {
                    unusedLine.enabled = false;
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
                LineRenderer line = _lineRenderers[i];
                if (line != null && line.enabled)
                {
                    line.enabled = false;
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
            _startAlpha = Mathf.Clamp01(_startAlpha);
            _fadeStartRatio = Mathf.Clamp(_fadeStartRatio, 0.01f, 0.98f);
            _fadeEndRatio = Mathf.Clamp(_fadeEndRatio, _fadeStartRatio + 0.01f, 0.99f);

            if (Application.isPlaying && _trajectoryBuffers != null)
            {
                int targetLength = _stepCount + 1;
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

                ApplyFadeGradientToAllLines();
            }
        }
#endif
    }
}
