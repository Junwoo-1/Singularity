using UnityEngine;

namespace StarForger.Visuals
{
    /// <summary>
    /// FullOrbit 궤도 카메라 회전 시 입체적인 우주 공전감을 제공하기 위한 2D 도트 패럴랙스 별빛 배경입니다.
    /// Awake에서 외부 에셋 없이 프로시저럴 원형 도트 스프라이트와 3개 깊이 레이어(근경/중경/원경, 약 105개 별)를
    /// 1회 생성·캐싱하며, LateUpdate에서 Zero-GC로 미세 패럴랙스 회전·이동 및 은은한 반짝임을 적용합니다.
    /// </summary>
    [DefaultExecutionOrder(70)]
    public class StarfieldBackground : MonoBehaviour
    {
        private struct StarDotEntry
        {
            public SpriteRenderer Renderer;
            public Color BaseColor;
            public float BaseAlpha;
            public float TwinkleSpeed;
            public float TwinklePhase;
            public float TwinkleDepth;
        }

        private const int DotTextureSize = 16;

        private static Sprite s_sharedStarDotSprite;
        private static Texture2D s_sharedStarDotTexture;

        private static readonly Color[] StarTintPalette =
        {
            new Color(0.84f, 0.92f, 1.00f, 1f), // 차가운 청백색
            new Color(0.95f, 0.96f, 1.00f, 1f), // 순백색
            new Color(1.00f, 0.94f, 0.80f, 1f), // 따뜻한 연금색
            new Color(0.72f, 0.88f, 1.00f, 1f), // 옅은 하늘색
            new Color(0.92f, 0.86f, 1.00f, 1f)  // 옅은 라벤더
        };

        [Header("카메라 및 배경 배치 설정")]
        [Tooltip("패럴랙스 기준이 될 메인 카메라 (비워 두면 Awake에서 Camera.main 캐싱)")]
        [SerializeField] private Camera _mainCamera = null;

        [Tooltip("별빛 배경 레이어가 배치될 월드 Z 좌표 (행성·별·레일보다 뒤쪽)")]
        [SerializeField] private float _backgroundZ = 4f;

        [Tooltip("별빛 레이어 스프라이트 Sorting Order (행성·트레일보다 낮은 음수 권장)")]
        [SerializeField] private int _baseSortingOrder = -50;

        [Tooltip("20:9 세로 기기 및 360° 회전 시 빈 모서리가 보이지 않도록 별을 분포시킬 원형 반경 (월드 단위)")]
        [SerializeField, Min(8f)] private float _fieldRadius = 15.5f;

        [Tooltip("배경 별빛 배치 재현용 결정론적 시드")]
        [SerializeField] private int _randomSeed = 202605;

        [Header("3단 깊이 패럴랙스 레이어 설정 (총 80~120개 권장)")]
        [Tooltip("원경 레이어 별 개수")]
        [SerializeField, Range(15, 60)] private int _farStarCount = 45;

        [Tooltip("원경 레이어 패럴랙스 비율 (낮을수록 아주 멀리 있는 심우주 느낌)")]
        [SerializeField, Range(0.05f, 0.9f)] private float _farParallaxRatio = 0.15f;

        [Tooltip("중경 레이어 별 개수")]
        [SerializeField, Range(15, 50)] private int _midStarCount = 35;

        [Tooltip("중경 레이어 패럴랙스 비율")]
        [SerializeField, Range(0.1f, 0.95f)] private float _midParallaxRatio = 0.35f;

        [Tooltip("근경 레이어 별 개수")]
        [SerializeField, Range(10, 40)] private int _nearStarCount = 25;

        [Tooltip("근경 레이어 패럴랙스 비율")]
        [SerializeField, Range(0.2f, 0.98f)] private float _nearParallaxRatio = 0.60f;

        [Header("시인성 보호용 알파 및 반짝임(Twinkle) 설정")]
        [Tooltip("별빛 최소 투명도 (인게임 행성·운석 시인성 보호를 위해 0.15~0.45 절제 권장)")]
        [SerializeField, Range(0.05f, 0.5f)] private float _minAlpha = 0.15f;

        [Tooltip("별빛 최대 투명도")]
        [SerializeField, Range(0.15f, 0.65f)] private float _maxAlpha = 0.44f;

        [Tooltip("은은한 별빛 반짝임 효과 활성화 여부")]
        [SerializeField] private bool _enableTwinkle = true;

        private Transform _cameraTransform;
        private Transform _farLayerTransform;
        private Transform _midLayerTransform;
        private Transform _nearLayerTransform;
        private StarDotEntry[] _stars;
        private bool _isBuilt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticResources()
        {
            s_sharedStarDotSprite = null;
            s_sharedStarDotTexture = null;
        }

        private void Awake()
        {
            ResolveCamera();
            BuildStarfieldOnce();
        }

        private void LateUpdate()
        {
            if (!_isBuilt)
            {
                return;
            }

            if (_cameraTransform == null)
            {
                ResolveCamera();
            }

            if (_cameraTransform != null)
            {
                Vector3 camPos = _cameraTransform.position;
                float camAngleZ = _cameraTransform.eulerAngles.z;

                ApplyLayerParallax(_farLayerTransform, camPos, camAngleZ, _farParallaxRatio, _backgroundZ + 1.2f);
                ApplyLayerParallax(_midLayerTransform, camPos, camAngleZ, _midParallaxRatio, _backgroundZ + 0.6f);
                ApplyLayerParallax(_nearLayerTransform, camPos, camAngleZ, _nearParallaxRatio, _backgroundZ);
            }

            if (_enableTwinkle && _stars != null)
            {
                float now = Time.unscaledTime;
                int count = _stars.Length;
                for (int i = 0; i < count; i++)
                {
                    StarDotEntry entry = _stars[i];
                    if (entry.Renderer == null)
                    {
                        continue;
                    }

                    float wave = 0.5f + (0.5f * Mathf.Sin((now * entry.TwinkleSpeed) + entry.TwinklePhase));
                    float alpha = entry.BaseAlpha * Mathf.Lerp(1f - entry.TwinkleDepth, 1f, wave);
                    Color c = entry.BaseColor;
                    c.a = alpha;
                    entry.Renderer.color = c;
                }
            }
        }

        private void ApplyLayerParallax(
            Transform layerTransform,
            Vector3 camPos,
            float camAngleZ,
            float parallaxRatio,
            float layerZ)
        {
            if (layerTransform == null)
            {
                return;
            }

            // 카메라가 +θ 회전할 때 레이어가 (1 - p)*θ 만큼 같이 회전하면
            // 화면상에서는 -p*θ 로 회전하여 깊이별 패럴랙스가 자연스럽게 발생한다.
            float counterFollow = 1f - parallaxRatio;
            layerTransform.position = new Vector3(
                camPos.x * counterFollow,
                camPos.y * counterFollow,
                layerZ);
            layerTransform.rotation = Quaternion.Euler(0f, 0f, camAngleZ * counterFollow);
        }

        private void ResolveCamera()
        {
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
            }

            if (_mainCamera != null)
            {
                _cameraTransform = _mainCamera.transform;
            }
        }

        private void BuildStarfieldOnce()
        {
            if (_isBuilt)
            {
                return;
            }

            Sprite dotSprite = GetOrCreateStarDotSprite();
            System.Random rng = new System.Random(_randomSeed);

            _farLayerTransform = CreateLayerContainer("StarLayer_Far");
            _midLayerTransform = CreateLayerContainer("StarLayer_Mid");
            _nearLayerTransform = CreateLayerContainer("StarLayer_Near");

            int totalStars = _farStarCount + _midStarCount + _nearStarCount;
            _stars = new StarDotEntry[totalStars];

            int cursor = 0;
            PopulateLayer(_farLayerTransform, dotSprite, rng, _farStarCount, 0.045f, 0.075f, _minAlpha, Mathf.Lerp(_minAlpha, _maxAlpha, 0.42f), _baseSortingOrder, ref cursor);
            PopulateLayer(_midLayerTransform, dotSprite, rng, _midStarCount, 0.068f, 0.105f, Mathf.Lerp(_minAlpha, _maxAlpha, 0.22f), Mathf.Lerp(_minAlpha, _maxAlpha, 0.72f), _baseSortingOrder + 1, ref cursor);
            PopulateLayer(_nearLayerTransform, dotSprite, rng, _nearStarCount, 0.090f, 0.138f, Mathf.Lerp(_minAlpha, _maxAlpha, 0.42f), _maxAlpha, _baseSortingOrder + 2, ref cursor);

            _isBuilt = true;
        }

        private Transform CreateLayerContainer(string layerName)
        {
            GameObject layerObj = new GameObject(layerName);
            Transform tf = layerObj.transform;
            tf.SetParent(transform, false);
            tf.localPosition = new Vector3(0f, 0f, _backgroundZ);
            tf.localRotation = Quaternion.identity;
            tf.localScale = Vector3.one;
            return tf;
        }

        private void PopulateLayer(
            Transform layerParent,
            Sprite dotSprite,
            System.Random rng,
            int count,
            float minScale,
            float maxScale,
            float minAlpha,
            float maxAlpha,
            int sortingOrder,
            ref int cursor)
        {
            for (int i = 0; i < count; i++)
            {
                // 원판 내부 균등 분포: r = R * sqrt(u)
                float u = (float)rng.NextDouble();
                float radius = _fieldRadius * Mathf.Sqrt(u);
                float angle = (float)(rng.NextDouble() * Mathf.PI * 2.0);

                float x = Mathf.Cos(angle) * radius;
                float y = Mathf.Sin(angle) * radius;
                float scale = Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
                float baseAlpha = Mathf.Lerp(minAlpha, maxAlpha, (float)rng.NextDouble());
                Color tint = StarTintPalette[rng.Next(0, StarTintPalette.Length)];

                GameObject starObj = new GameObject($"Star_{cursor}");
                Transform starTf = starObj.transform;
                starTf.SetParent(layerParent, false);
                starTf.localPosition = new Vector3(x, y, 0f);
                starTf.localRotation = Quaternion.identity;
                starTf.localScale = new Vector3(scale, scale, 1f);

                SpriteRenderer sr = starObj.AddComponent<SpriteRenderer>();
                sr.sprite = dotSprite;
                sr.sortingOrder = sortingOrder;
                Color initialColor = tint;
                initialColor.a = baseAlpha;
                sr.color = initialColor;

                _stars[cursor++] = new StarDotEntry
                {
                    Renderer = sr,
                    BaseColor = tint,
                    BaseAlpha = baseAlpha,
                    TwinkleSpeed = Mathf.Lerp(0.9f, 2.8f, (float)rng.NextDouble()),
                    TwinklePhase = (float)(rng.NextDouble() * Mathf.PI * 2.0),
                    TwinkleDepth = Mathf.Lerp(0.22f, 0.48f, (float)rng.NextDouble())
                };
            }
        }

        private static Sprite GetOrCreateStarDotSprite()
        {
            if (s_sharedStarDotSprite != null)
            {
                return s_sharedStarDotSprite;
            }

            s_sharedStarDotTexture = new Texture2D(DotTextureSize, DotTextureSize, TextureFormat.RGBA32, false)
            {
                name = "StarForger_StarDotTex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float half = (DotTextureSize - 1) * 0.5f;
            float invHalf = 1f / Mathf.Max(1f, half);
            Color32[] pixels = new Color32[DotTextureSize * DotTextureSize];

            for (int y = 0; y < DotTextureSize; y++)
            {
                for (int x = 0; x < DotTextureSize; x++)
                {
                    float dx = (x - half) * invHalf;
                    float dy = (y - half) * invHalf;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float falloff = Mathf.Clamp01(1f - dist);
                    // 중심은 또렷한 도트, 가장자리는 부드러운 원형 페이드
                    float alpha = falloff * falloff;
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[(y * DotTextureSize) + x] = new Color32(255, 255, 255, a);
                }
            }

            s_sharedStarDotTexture.SetPixels32(pixels);
            s_sharedStarDotTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);

            s_sharedStarDotSprite = Sprite.Create(
                s_sharedStarDotTexture,
                new Rect(0f, 0f, DotTextureSize, DotTextureSize),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit: DotTextureSize);
            s_sharedStarDotSprite.name = "StarForger_StarDotSprite";
            return s_sharedStarDotSprite;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _fieldRadius = Mathf.Max(8f, _fieldRadius);
            _maxAlpha = Mathf.Max(_minAlpha, _maxAlpha);
        }
#endif
    }
}
