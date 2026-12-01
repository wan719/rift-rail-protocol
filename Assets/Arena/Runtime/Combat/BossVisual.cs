using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 墨龙 Boss：把龙画成一张程序化剪影贴图，贴在面向相机的 quad 上。
    /// 贴图用椭圆/胶囊的距离场拼，边缘抗锯齿，红眼画进贴图；
    /// 材质走专用透明 shader（RiftRail/Ink Silhouette），不依赖 URP 面板开关。
    /// </summary>
    public sealed class BossVisual : MonoBehaviour
    {
        private static readonly Color Ink = new Color(0.035f, 0.04f, 0.055f);
        private static readonly Color Eye = new Color(0.95f, 0.16f, 0.12f);

        public static void Attach(Transform guardian)
        {
            if (Application.isBatchMode || guardian == null)
                return;
            if (guardian.GetComponentInChildren<BossVisual>(true) != null)
                return;

            Renderer[] oldParts = guardian.GetComponentsInChildren<Renderer>(true);
            var root = new GameObject("Ink dragon");
            root.transform.SetParent(guardian, false);
            root.transform.localPosition = new Vector3(0.15f, 0.35f, 0f);
            root.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Dragon silhouette";
            Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(root.transform, false);
            quad.transform.localScale = new Vector3(5.6f, 2.8f, 1f);

            Shader shader = Shader.Find("RiftRail/Ink Silhouette");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = "Ink dragon" };
            Texture2D texture = BuildTexture();
            material.mainTexture = texture;
            quad.GetComponent<Renderer>().sharedMaterial = material;

#if UNITY_EDITOR
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-dumpdragon") >= 0)
            {
                string path = System.IO.Path.GetFullPath(
                    System.IO.Path.Combine(Application.dataPath, "..", "dragon_preview.png"));
                System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
            }
#endif

            root.AddComponent<BossVisual>();
            foreach (Renderer part in oldParts)
                if (part != null && part.transform.IsChildOf(guardian))
                    part.enabled = false;
        }

        private static Texture2D BuildTexture()
        {
            const int width = 512;
            const int height = 256;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = y / (height - 1f);
                for (int x = 0; x < width; x++)
                {
                    // 贴图横向镜像画，quad 转 180° 后头部朝左。
                    float u = 1f - x / (width - 1f);
                    float alpha = Coverage(u, v);
                    Color color = Ellipse(u, v, 0.205f, 0.745f, 0.024f, 0.018f, 0f) > 0.45f ? Eye : Ink;
                    pixels[y * width + x] = new Color32(
                        (byte)Mathf.Clamp(color.r * 255f, 0f, 255f),
                        (byte)Mathf.Clamp(color.g * 255f, 0f, 255f),
                        (byte)Mathf.Clamp(color.b * 255f, 0f, 255f),
                        (byte)Mathf.Clamp(alpha * 255f, 0f, 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private static float Coverage(float u, float v)
        {
            float a = 0f;

            a = Mathf.Max(a, Ellipse(u, v, 0.56f, 0.40f, 0.27f, 0.105f, -4f));
            a = Mathf.Max(a, Ellipse(u, v, 0.35f, 0.44f, 0.10f, 0.115f, 6f));

            a = Mathf.Max(a, Capsule(u, v, 0.37f, 0.47f, 0.29f, 0.64f, 0.075f, 0.058f));
            a = Mathf.Max(a, Capsule(u, v, 0.29f, 0.64f, 0.245f, 0.725f, 0.058f, 0.05f));

            a = Mathf.Max(a, Ellipse(u, v, 0.22f, 0.745f, 0.078f, 0.052f, -8f));
            a = Mathf.Max(a, Capsule(u, v, 0.20f, 0.735f, 0.115f, 0.725f, 0.045f, 0.018f));
            a = Mathf.Max(a, Capsule(u, v, 0.19f, 0.715f, 0.13f, 0.705f, 0.03f, 0.012f));

            a = Mathf.Max(a, Capsule(u, v, 0.25f, 0.775f, 0.335f, 0.885f, 0.015f, 0.006f));
            a = Mathf.Max(a, Capsule(u, v, 0.255f, 0.765f, 0.30f, 0.855f, 0.010f, 0.005f));

            a = Mathf.Max(a, Ellipse(u, v, 0.845f, 0.665f, 0.20f, 0.085f, 32f));
            a = Mathf.Max(a, Ellipse(u, v, 0.885f, 0.505f, 0.17f, 0.075f, -18f));
            a = Mathf.Max(a, Capsule(u, v, 0.60f, 0.47f, 0.86f, 0.62f, 0.05f, 0.03f));

            a = Mathf.Max(a, Capsule(u, v, 0.80f, 0.36f, 0.93f, 0.31f, 0.045f, 0.025f));
            a = Mathf.Max(a, Capsule(u, v, 0.93f, 0.31f, 1.00f, 0.42f, 0.025f, 0.008f));

            for (int i = 0; i < 5; i++)
                a = Mathf.Max(a, Capsule(u, v,
                    0.45f + i * 0.09f, 0.50f - i * 0.005f,
                    0.47f + i * 0.09f, 0.575f - i * 0.005f, 0.014f, 0.004f));

            a = Mathf.Max(a, Capsule(u, v, 0.46f, 0.34f, 0.44f, 0.26f, 0.038f, 0.03f));
            a = Mathf.Max(a, Capsule(u, v, 0.63f, 0.33f, 0.61f, 0.25f, 0.036f, 0.028f));
            a = Mathf.Max(a, Capsule(u, v, 0.44f, 0.255f, 0.39f, 0.235f, 0.022f, 0.012f));
            a = Mathf.Max(a, Capsule(u, v, 0.61f, 0.245f, 0.56f, 0.225f, 0.022f, 0.012f));

            return a;
        }

        /// <summary>
        /// 注意：Unity 的 Mathf.SmoothStep 是在 from..to 之间插值，不是按区间归一化；
        /// 这里手写 0..1 的衰减，否则 alpha 只会落在 0.9–1.0，剪影永远是整块。
        /// </summary>
        private static float Falloff(float distance, float inner, float outer)
        {
            float t = Mathf.Clamp01((distance - inner) / Mathf.Max(1e-5f, outer - inner));
            return 1f - t * t * (3f - 2f * t);
        }

        private static float Ellipse(float u, float v, float cx, float cy, float rx, float ry, float rotation)
        {
            float rad = rotation * Mathf.Deg2Rad;
            float dx = u - cx;
            float dy = v - cy;
            float x = dx * Mathf.Cos(rad) + dy * Mathf.Sin(rad);
            float y = -dx * Mathf.Sin(rad) + dy * Mathf.Cos(rad);
            float d = Mathf.Sqrt((x / rx) * (x / rx) + (y / ry) * (y / ry));
            return Falloff(d, 0.90f, 1.0f);
        }

        private static float Capsule(float u, float v, float ax, float ay, float bx, float by, float ra, float rb)
        {
            float dx = bx - ax;
            float dy = by - ay;
            float lengthSq = dx * dx + dy * dy;
            float t = lengthSq <= 1e-6f ? 0f : Mathf.Clamp01(((u - ax) * dx + (v - ay) * dy) / lengthSq);
            float px = ax + dx * t;
            float py = ay + dy * t;
            float radius = Mathf.Lerp(ra, rb, t);
            float d = Mathf.Sqrt((u - px) * (u - px) + (v - py) * (v - py));
            return Falloff(d, radius * 0.82f, radius);
        }
    }
}
