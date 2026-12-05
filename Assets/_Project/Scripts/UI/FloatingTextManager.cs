using System.Collections.Generic;
using StarForger.Celestial;
using StarForger.Core;
using StarForger.Data;
using StarForger.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.Pool;

namespace StarForger.UI
{
    /// <summary>
    /// ObjectPool&lt;TMP_Text&gt;를 사용해 월드 스페이스 플로팅 점수(+10, x2! +20)와
    /// 스윙바이 콤보 알림(SWING-BY x2!)을 GC 할당 없이 띄우고 위로 페이드아웃하는 매니저입니다.
    /// 360° 공전 카메라 회전 중에도 텍스트가 뒤집히지 않도록 카메라 회전에 정립 정렬합니다.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class FloatingTextManager : MonoBehaviour
    {
        private struct ActiveFloatingText
        {
            public TMP_Text Text;
            public Transform CachedTransform;
            public Vector3 StartPosition;
            public Vector3 RiseDirection;
            public Color BaseColor;
            public Vector3 BaseScale;
            public float ElapsedTime;
            public float Duration;
            public float RiseDistance;
        }

        private const string NormalScoreFormat = "+{0}";
        private const string ComboScoreFormat = "x{0}! +{1}";
        private const string FallbackSwingByFormat = "SWING-BY x{0}!";

        private static readonly string[] s_swingByLabels =
        {
            string.Empty,
            "SWING-BY x1!",
            "SWING-BY x2!",
            "SWING-BY x3!",
            "SWING-BY x4!",
            "SWING-BY x5!",
            "SWING-BY x6!"
        };

        [Header("시스템 참조 (비워 두면 Awake에서 자동 탐색)")]
        [Tooltip("스테이지 전환 시 잔여 플로팅 텍스트를 정리할 GameManager")]
        [SerializeField] private GameManager _gameManager = null;

        [Tooltip("별 점수 흡수 이벤트를 구독할 중심 별 TargetStar")]
        [SerializeField] private TargetStar _targetStar = null;

        [Header("프리팹 및 풀링 설정")]
        [Tooltip("풀링할 월드 스페이스 TMP_Text 프리팹 (비워 두면 기본 월드 TextMeshPro를 자동 생성해 동작)")]
        [SerializeField] private TMP_Text _floatingTextPrefab = null;

        [Tooltip("생성된 플로팅 텍스트 오브젝트들을 담을 부모 Transform (비워 두면 현재 오브젝트 사용)")]
        [SerializeField] private Transform _textContainer = null;

        [Tooltip("오브젝트 풀 초기 기본 용량")]
        [SerializeField, Min(1)] private int _defaultPoolCapacity = 12;

        [Tooltip("오브젝트 풀 최대 보관 용량")]
        [SerializeField, Min(1)] private int _maxPoolSize = 32;

        [Tooltip("풀 중복 반환 여부를 검사할지 여부")]
        [SerializeField] private bool _collectionCheck = true;

        [Header("애니메이션 및 배치 설정")]
        [Tooltip("플로팅 텍스트가 배치될 월드 Z 좌표 (별·파티클보다 앞쪽 권장)")]
        [SerializeField] private float _textZPosition = -1f;

        [Tooltip("충돌 지점 위로 텍스트가 생성될 초기 세로 오프셋 (월드 단위)")]
        [SerializeField] private float _spawnYOffset = 0.45f;

        [Tooltip("플로팅 텍스트가 위로 떠오르며 사라지는 총 지속 시간(실시간 초)")]
        [SerializeField, Min(0.15f)] private float _floatDuration = 0.85f;

        [Tooltip("지속 시간 동안 위로 상승하는 총 거리 (월드 단위)")]
        [SerializeField, Min(0.05f)] private float _riseDistance = 1.1f;

        [Tooltip("투명해지기 시작하는 정규화 진행 비율 (0 ~ 0.95)")]
        [SerializeField, Range(0.1f, 0.95f)] private float _fadeStartNormalized = 0.55f;

        [Tooltip("등장 직후 톡 튀어오르는 팝인 스케일 배수")]
        [SerializeField, Min(1f)] private float _popScaleMultiplier = 1.25f;

        [Header("텍스트 색상 및 크기 배율")]
        [Tooltip("일반 별 명중 점수(+10) 텍스트 색상")]
        [SerializeField] private Color _normalScoreColor = Color.white;

        [Tooltip("스윙바이 2~3배수 알림 및 배수 명중 점수 색상 (황금빛)")]
        [SerializeField] private Color _swingByGoldColor = new Color(1f, 0.86f, 0.25f, 1f);

        [Tooltip("스윙바이 4~5배수 고에너지 알림 및 명중 점수 색상 (청백색)")]
        [SerializeField] private Color _swingByOverdriveColor = new Color(0.55f, 0.96f, 1f, 1f);

        [Tooltip("일반 점수 텍스트 기본 스케일 배율")]
        [SerializeField, Min(0.1f)] private float _normalScaleMultiplier = 1f;

        [Tooltip("스윙바이 알림(SWING-BY x2!) 텍스트 스케일 배율")]
        [SerializeField, Min(0.1f)] private float _swingByLabelScaleMultiplier = 1.15f;

        [Tooltip("배수 명중(x2! +20) 텍스트 스케일 배율")]
        [SerializeField, Min(0.1f)] private float _comboScoreScaleMultiplier = 1.32f;

        [Tooltip("_floatingTextPrefab 미할당 시 자동 생성되는 폴백 TextMeshPro의 기본 폰트 크기")]
        [SerializeField, Min(0.5f)] private float _fallbackFontSize = 5.2f;

        [Tooltip("_floatingTextPrefab 미할당 시 적용할 Sorting Order")]
        [SerializeField] private int _fallbackSortingOrder = 25;

        private readonly List<ActiveFloatingText> _activeEntries = new List<ActiveFloatingText>(24);
        private readonly HashSet<TMP_Text> _rentedTexts = new HashSet<TMP_Text>(24);

        private Transform _mainCameraTransform;
        private ObjectPool<TMP_Text> _pool;
        private Vector3 _prefabBaseScale = Vector3.one;
        private bool _isDisposed;

        private void Awake()
        {
            ResolveReferences();

            if (_floatingTextPrefab != null)
            {
                _prefabBaseScale = _floatingTextPrefab.transform.localScale;
            }

            _pool = new ObjectPool<TMP_Text>(
                createFunc: CreatePooledText,
                actionOnGet: OnGetFromPool,
                actionOnRelease: OnReleaseToPool,
                actionOnDestroy: OnDestroyPoolObject,
                collectionCheck: _collectionCheck,
                defaultCapacity: _defaultPoolCapacity,
                maxSize: _maxPoolSize);
        }

        private void OnEnable()
        {
            ResolveReferences();

            AsteroidProjectile.OnSwingByTriggered += HandleSwingByTriggered;

            if (_targetStar != null)
            {
                _targetStar.OnStarScoreAbsorbed += HandleStarScoreAbsorbed;
            }

            if (_gameManager != null)
            {
                _gameManager.OnStageLoaded += HandleStageLoaded;
            }
        }

        private void OnDisable()
        {
            AsteroidProjectile.OnSwingByTriggered -= HandleSwingByTriggered;

            if (_targetStar != null)
            {
                _targetStar.OnStarScoreAbsorbed -= HandleStarScoreAbsorbed;
            }

            if (_gameManager != null)
            {
                _gameManager.OnStageLoaded -= HandleStageLoaded;
            }

            ClearActiveTexts();
        }

        private void OnDestroy()
        {
            _isDisposed = true;
            ClearActiveTexts();
            _rentedTexts.Clear();
            _pool?.Dispose();
            _pool = null;
        }

        private void LateUpdate()
        {
            int count = _activeEntries.Count;
            if (count == 0)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            float fadeDenom = Mathf.Max(0.05f, 1f - _fadeStartNormalized);
            bool hasCamera = _mainCameraTransform != null;
            Quaternion cameraRotation = hasCamera ? _mainCameraTransform.rotation : Quaternion.identity;

            for (int i = count - 1; i >= 0; i--)
            {
                ActiveFloatingText entry = _activeEntries[i];
                if (entry.Text == null)
                {
                    RemoveEntryAtSwapBack(i);
                    continue;
                }

                entry.ElapsedTime += dt;
                float t = entry.Duration > 0f ? entry.ElapsedTime / entry.Duration : 1f;

                if (t >= 1f)
                {
                    RemoveEntryAtSwapBack(i);
                    ReleaseText(entry.Text);
                    continue;
                }

                // 부드러운 감속 상승(EaseOutCubic) — 360° 회전 카메라 기준 화면 위쪽 방향으로 상승
                float inv = 1f - t;
                float easeOut = 1f - (inv * inv * inv);
                Vector3 pos = entry.StartPosition + (entry.RiseDirection * (entry.RiseDistance * easeOut));
                pos.z = _textZPosition;
                entry.CachedTransform.position = pos;

                if (hasCamera)
                {
                    entry.CachedTransform.rotation = cameraRotation;
                }

                // 초반 18% 구간 팝인 스케일 연출
                float scaleFactor = t < 0.18f
                    ? Mathf.Lerp(_popScaleMultiplier, 1f, t / 0.18f)
                    : 1f;
                entry.CachedTransform.localScale = entry.BaseScale * scaleFactor;

                // 후반부 부드러운 알파 페이드아웃
                float alpha = t <= _fadeStartNormalized
                    ? entry.BaseColor.a
                    : entry.BaseColor.a * Mathf.Clamp01(1f - ((t - _fadeStartNormalized) / fadeDenom));

                Color color = entry.BaseColor;
                color.a = alpha;
                entry.Text.color = color;

                _activeEntries[i] = entry;
            }
        }

        /// <summary>
        /// 스윙바이 발동 위치에 황금빛 콤보 알림(SWING-BY x2!) 텍스트를 띄웁니다.
        /// </summary>
        public void ShowSwingByText(Vector2 worldPosition, int multiplier)
        {
            if (_pool == null || _isDisposed)
            {
                return;
            }

            TMP_Text tmp = _pool.Get();
            if (tmp == null)
            {
                return;
            }

            int safeMultiplier = Mathf.Max(2, multiplier);
            if (safeMultiplier < s_swingByLabels.Length)
            {
                tmp.SetText(s_swingByLabels[safeMultiplier]);
            }
            else
            {
                tmp.SetText(FallbackSwingByFormat, safeMultiplier);
            }

            Color color = safeMultiplier >= 4 ? _swingByOverdriveColor : _swingByGoldColor;
            float scale = _swingByLabelScaleMultiplier * (1f + Mathf.Clamp(safeMultiplier - 2, 0, 3) * 0.08f);
            Vector2 upDir = GetCameraUp2D();
            Vector2 spawnPos = worldPosition + (upDir * (_spawnYOffset * 0.8f));

            RegisterActiveEntry(tmp, spawnPos, color, scale, _floatDuration * 0.95f, _riseDistance * 0.85f);
        }

        /// <summary>
        /// 별 명중 위치 위에 획득 점수(+10 또는 x2! +20) 텍스트를 띄웁니다.
        /// </summary>
        public void ShowScoreText(Vector2 worldPosition, float finalScore, int multiplier)
        {
            if (_pool == null || _isDisposed)
            {
                return;
            }

            TMP_Text tmp = _pool.Get();
            if (tmp == null)
            {
                return;
            }

            int roundedScore = Mathf.Max(1, Mathf.RoundToInt(finalScore));
            int safeMultiplier = Mathf.Max(1, multiplier);
            Color color;
            float scale;

            if (safeMultiplier >= 2)
            {
                tmp.SetText(ComboScoreFormat, safeMultiplier, roundedScore);
                color = safeMultiplier >= 4 ? _swingByOverdriveColor : _swingByGoldColor;
                scale = _comboScoreScaleMultiplier * (1f + Mathf.Clamp(safeMultiplier - 2, 0, 3) * 0.08f);
            }
            else
            {
                tmp.SetText(NormalScoreFormat, roundedScore);
                color = _normalScoreColor;
                scale = _normalScaleMultiplier;
            }

            Vector2 upDir = GetCameraUp2D();
            Vector2 spawnPos = worldPosition + (upDir * _spawnYOffset);
            RegisterActiveEntry(tmp, spawnPos, color, scale, _floatDuration, _riseDistance);
        }

        /// <summary>
        /// 현재 화면에 떠 있는 모든 플로팅 텍스트를 즉시 풀로 회수합니다.
        /// </summary>
        public void ClearActiveTexts()
        {
            for (int i = _activeEntries.Count - 1; i >= 0; i--)
            {
                TMP_Text text = _activeEntries[i].Text;
                _activeEntries.RemoveAt(i);
                if (text != null)
                {
                    ReleaseText(text);
                }
            }
        }

        private void RegisterActiveEntry(
            TMP_Text tmp,
            Vector2 spawnPos,
            Color baseColor,
            float scaleMultiplier,
            float duration,
            float riseDistance)
        {
            Transform textTransform = tmp.transform;
            Vector3 startPos = new Vector3(spawnPos.x, spawnPos.y, _textZPosition);
            Vector3 baseScale = _prefabBaseScale * scaleMultiplier;
            Vector2 rise2D = GetCameraUp2D();
            Vector3 riseDirection = new Vector3(rise2D.x, rise2D.y, 0f);

            textTransform.position = startPos;
            if (_mainCameraTransform != null)
            {
                textTransform.rotation = _mainCameraTransform.rotation;
            }
            textTransform.localScale = baseScale * _popScaleMultiplier;
            tmp.color = baseColor;

            _activeEntries.Add(new ActiveFloatingText
            {
                Text = tmp,
                CachedTransform = textTransform,
                StartPosition = startPos,
                RiseDirection = riseDirection,
                BaseColor = baseColor,
                BaseScale = baseScale,
                ElapsedTime = 0f,
                Duration = duration,
                RiseDistance = riseDistance
            });
        }

        private void RemoveEntryAtSwapBack(int index)
        {
            int lastIndex = _activeEntries.Count - 1;
            if (index < lastIndex)
            {
                _activeEntries[index] = _activeEntries[lastIndex];
            }

            _activeEntries.RemoveAt(lastIndex);
        }

        private void ReleaseText(TMP_Text text)
        {
            if (text == null)
            {
                return;
            }

            if (!_rentedTexts.Remove(text))
            {
                if (text.gameObject.activeSelf)
                {
                    text.gameObject.SetActive(false);
                }

                return;
            }

            if (_pool != null && !_isDisposed)
            {
                _pool.Release(text);
            }
            else if (text.gameObject.activeSelf)
            {
                text.gameObject.SetActive(false);
            }
        }

        private Vector2 GetCameraUp2D()
        {
            if (_mainCameraTransform != null)
            {
                Vector3 up = _mainCameraTransform.up;
                return new Vector2(up.x, up.y);
            }

            return Vector2.up;
        }

        private void ResolveReferences()
        {
            if (_mainCameraTransform == null)
            {
                Camera mainCam = Camera.main;
                if (mainCam != null)
                {
                    _mainCameraTransform = mainCam.transform;
                }
            }

            if (_gameManager == null)
            {
                _gameManager = FindFirstObjectByType<GameManager>();
            }

            if (_targetStar == null)
            {
                _targetStar = FindFirstObjectByType<TargetStar>();
            }

            if (_textContainer == null)
            {
                _textContainer = transform;
            }
        }

        private TMP_Text CreatePooledText()
        {
            if (_floatingTextPrefab != null)
            {
                TMP_Text instance = Instantiate(_floatingTextPrefab, _textContainer);
                instance.gameObject.SetActive(false);
                return instance;
            }

            // 프리팹 미할당 시에도 즉시 확인 가능하도록 경량 월드 스페이스 TextMeshPro 자동 생성
            GameObject fallbackObj = new GameObject("FloatingText_World");
            fallbackObj.transform.SetParent(_textContainer, false);

            TextMeshPro worldTmp = fallbackObj.AddComponent<TextMeshPro>();
            if (TMP_Settings.defaultFontAsset != null)
            {
                worldTmp.font = TMP_Settings.defaultFontAsset;
            }

            worldTmp.fontSize = _fallbackFontSize;
            worldTmp.fontStyle = FontStyles.Bold;
            worldTmp.alignment = TextAlignmentOptions.Center;
            worldTmp.textWrappingMode = TextWrappingModes.NoWrap;
            worldTmp.raycastTarget = false;
            worldTmp.sortingOrder = _fallbackSortingOrder;

            fallbackObj.SetActive(false);
            return worldTmp;
        }

        private void OnGetFromPool(TMP_Text text)
        {
            if (text != null)
            {
                _rentedTexts.Add(text);
                if (!text.gameObject.activeSelf)
                {
                    text.gameObject.SetActive(true);
                }
            }
        }

        private void OnReleaseToPool(TMP_Text text)
        {
            if (text != null)
            {
                _rentedTexts.Remove(text);
                if (text.gameObject.activeSelf)
                {
                    text.gameObject.SetActive(false);
                }
            }
        }

        private void OnDestroyPoolObject(TMP_Text text)
        {
            if (text != null)
            {
                _rentedTexts.Remove(text);
                Destroy(text.gameObject);
            }
        }

        private void HandleSwingByTriggered(Vector2 grazePosition, int multiplier)
        {
            ShowSwingByText(grazePosition, multiplier);
        }

        private void HandleStarScoreAbsorbed(Vector2 hitPosition, float finalScore, int multiplier)
        {
            ShowScoreText(hitPosition, finalScore, multiplier);
        }

        private void HandleStageLoaded(StarStageData _, int __)
        {
            ClearActiveTexts();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _defaultPoolCapacity = Mathf.Max(1, _defaultPoolCapacity);
            _maxPoolSize = Mathf.Max(_defaultPoolCapacity, _maxPoolSize);
            _floatDuration = Mathf.Max(0.15f, _floatDuration);
            _riseDistance = Mathf.Max(0.05f, _riseDistance);
            _fadeStartNormalized = Mathf.Clamp(_fadeStartNormalized, 0.1f, 0.95f);
            _popScaleMultiplier = Mathf.Max(1f, _popScaleMultiplier);
            _normalScaleMultiplier = Mathf.Max(0.1f, _normalScaleMultiplier);
            _swingByLabelScaleMultiplier = Mathf.Max(0.1f, _swingByLabelScaleMultiplier);
            _comboScoreScaleMultiplier = Mathf.Max(0.1f, _comboScoreScaleMultiplier);
            _fallbackFontSize = Mathf.Max(0.5f, _fallbackFontSize);
        }
#endif
    }
}
