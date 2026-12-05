using UnityEngine;
using UnityEngine.Rendering;

namespace StarForger.Celestial.Gimmicks
{
    /// <summary>
    /// 4대 특수 천체 기믹(ArcShield / BinaryStar / BlackHole / Wormhole)이 외부 스프라이트 없이도
    /// 깔끔한 원형 코어·링·라인 연출을 렌더링할 수 있도록 공유 머티리얼과 프로시저럴 원형 스프라이트를 제공합니다.
    /// </summary>
    internal static class GimmickVisualUtility
    {
        private const int DiscTextureSize = 64;

        private static Material s_sharedLineMaterial;
        private static Sprite s_sharedDiscSprite;
        private static Texture2D s_sharedDiscTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticResources()
        {
            s_sharedLineMaterial = null;
            s_sharedDiscSprite = null;
            s_sharedDiscTexture = null;
        }

        public static Material GetSharedLineMaterial()
        {
            if (s_sharedLineMaterial != null)
            {
                return s_sharedLineMaterial;
            }

            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null)
            {
                s_sharedLineMaterial = new Material(spriteShader)
                {
                    name = "StarForger_GimmickLine_Mat"
                };
            }

            return s_sharedLineMaterial;
        }

        public static Sprite GetSharedDiscSprite()
        {
            if (s_sharedDiscSprite != null)
            {
                return s_sharedDiscSprite;
            }

            s_sharedDiscTexture = new Texture2D(DiscTextureSize, DiscTextureSize, TextureFormat.RGBA32, false)
            {
                name = "StarForger_GimmickDiscTex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float half = (DiscTextureSize - 1) * 0.5f;
            float invHalf = 1f / Mathf.Max(1f, half);
            Color32[] pixels = new Color32[DiscTextureSize * DiscTextureSize];

            for (int y = 0; y < DiscTextureSize; y++)
            {
                for (int x = 0; x < DiscTextureSize; x++)
                {
                    float dx = (x - half) * invHalf;
                    float dy = (y - half) * invHalf;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float alpha = Mathf.Clamp01((1f - dist) * 6f);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[(y * DiscTextureSize) + x] = new Color32(255, 255, 255, a);
                }
            }

            s_sharedDiscTexture.SetPixels32(pixels);
            s_sharedDiscTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);

            s_sharedDiscSprite = Sprite.Create(
                s_sharedDiscTexture,
                new Rect(0f, 0f, DiscTextureSize, DiscTextureSize),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit: DiscTextureSize);
            s_sharedDiscSprite.name = "StarForger_GimmickDiscSprite";
            return s_sharedDiscSprite;
        }

        public static LineRenderer CreateLineRenderer(
            string objectName,
            Transform parent,
            int sortingOrder,
            bool loop,
            bool useWorldSpace = true)
        {
            GameObject obj = new GameObject(objectName);
            Transform tf = obj.transform;
            tf.SetParent(parent, false);
            tf.localPosition = Vector3.zero;
            tf.localRotation = Quaternion.identity;
            tf.localScale = Vector3.one;

            LineRenderer lr = obj.AddComponent<LineRenderer>();
            lr.useWorldSpace = useWorldSpace;
            lr.loop = loop;
            lr.alignment = LineAlignment.TransformZ;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sortingOrder = sortingOrder;
            lr.sharedMaterial = GetSharedLineMaterial();
            lr.enabled = false;
            return lr;
        }
    }
}
