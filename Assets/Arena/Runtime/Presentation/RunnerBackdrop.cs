using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// Three cheap parallax bands and a few speed streaks. It is deliberately
    /// generated at runtime so the scene stays small and the gameplay plane is untouched.
    /// </summary>
    public sealed class RunnerBackdrop : MonoBehaviour
    {
        private struct Band
        {
            public Transform Transform;
            public float BaseX;
            public float Parallax;
        }

        private struct Streak
        {
            public Transform Transform;
            public float BaseX;
            public float Drift;
        }

        private Camera view;
        private Band[] bands;
        private Streak[] streaks;
        private Material buildingMaterial;
        private Material streakMaterial;
        private Material skyMaterial;
        private Material bridgeMaterial;

        private void Start()
        {
            if (Application.isBatchMode)
                return;

            view = GetComponent<Camera>();
            if (view == null)
                return;

            buildingMaterial = CreateMaterial("Backdrop", new Color(0.10f, 0.19f, 0.31f, 1f));
            streakMaterial = CreateMaterial("Speed streak", new Color(0.30f, 0.88f, 1f, 0.16f));
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.016f;
            RenderSettings.fogColor = new Color(0.05f, 0.08f, 0.13f);
            BuildSky();
            BuildBridges();
            BuildBuildings();
            BuildStreaks();
        }

        private void LateUpdate()
        {
            if (view == null || bands == null)
                return;

            float cameraX = view.transform.position.x;
            for (int i = 0; i < bands.Length; i++)
            {
                Band band = bands[i];
                float localX = Mathf.Repeat(band.BaseX - cameraX * band.Parallax + 15f, 30f) - 15f;
                band.Transform.localPosition = new Vector3(localX, band.Transform.localPosition.y,
                    band.Transform.localPosition.z);
            }

            for (int i = 0; i < streaks.Length; i++)
            {
                Streak streak = streaks[i];
                float localX = Mathf.Repeat(streak.BaseX - cameraX * streak.Drift + 14f, 28f) - 14f;
                streak.Transform.localPosition = new Vector3(localX, streak.Transform.localPosition.y,
                    streak.Transform.localPosition.z);
            }
        }

        private void BuildSky()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Rift sky";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 120f);
            go.transform.localScale = new Vector3(48f, 26f, 1f);

            Shader shader = Shader.Find("RiftRail/Sky Unlit");
            if (shader == null)
                shader = Shader.Find("Unlit/Texture");
            skyMaterial = new Material(shader) { name = "Rift sky" };
            skyMaterial.mainTexture = CreateSkyTexture();
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = skyMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Texture2D CreateSkyTexture()
        {
            const int width = 512;
            const int height = 256;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color deep = new Color(0.012f, 0.022f, 0.042f);
            Color horizon = new Color(0.06f, 0.13f, 0.19f);
            Color rift = new Color(0.55f, 0.95f, 1f);

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float t = y / (height - 1f);
                Color sky = Color.Lerp(horizon, deep, Mathf.Pow(t, 0.65f));
                sky += new Color(0.04f, 0.09f, 0.11f) * Mathf.Exp(-Mathf.Pow((t - 0.22f) * 5.5f, 2f));

                for (int x = 0; x < width; x++)
                {
                    float u = x / (width - 1f);

                    // 裂隙：一条带抖动的竖光，核心很亮、外圈衰减。
                    float center = 0.70f + Mathf.Sin(t * 7.5f) * 0.016f + Mathf.Sin(t * 21f) * 0.007f;
                    float d = Mathf.Abs(u - center);
                    float core = Mathf.Exp(-Mathf.Pow(d / 0.007f, 2f));
                    float glow = Mathf.Exp(-d / 0.055f);
                    float vertical = Mathf.SmoothStep(0.08f, 0.92f, t);

                    Color pixel = sky;
                    pixel += rift * (core * 1.6f + glow * 0.42f) * vertical;

                    // 远景窗光：稀疏亮点，压得很暗。
                    float hash = Mathf.Abs(Mathf.Sin(u * 91.7f + t * 411.3f) * 43758.5453f);
                    float sparkle = Mathf.Pow(hash % 1f, 60f) * 0.25f * Mathf.SmoothStep(0.05f, 0.55f, t);
                    pixel += new Color(0.5f, 0.85f, 1f) * sparkle;

                    pixels[y * width + x] = pixel;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private void BuildBridges()
        {
            bridgeMaterial = CreateMaterial("Bridge", new Color(0.035f, 0.055f, 0.075f));
            for (int i = 0; i < 3; i++)
            {
                float depth = 42f + i * 10f;
                float y = -1.4f + i * 1.9f;
                var bridge = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bridge.name = $"Bridge {i + 1}";
                Object.Destroy(bridge.GetComponent<Collider>());
                bridge.transform.SetParent(transform, false);
                bridge.transform.localPosition = new Vector3(i % 2 == 0 ? 4f : -6f, y, depth);
                bridge.transform.localScale = new Vector3(64f, 0.26f, 0.6f);
                var renderer = bridge.GetComponent<Renderer>();
                renderer.sharedMaterial = bridgeMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = "Bridge lights";
                Object.Destroy(strip.GetComponent<Collider>());
                strip.transform.SetParent(bridge.transform, false);
                strip.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                strip.transform.localScale = new Vector3(1f, 0.04f, 0.2f);
                var stripRenderer = strip.GetComponent<Renderer>();
                stripRenderer.sharedMaterial = new Material(streakMaterial) { color = new Color(0.18f, 0.72f, 0.82f, 1f) };
                stripRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                stripRenderer.receiveShadows = false;
            }
        }

        private void BuildBuildings()
        {
            int count = 14;
            bands = new Band[count * 3];
            int cursor = 0;
            float[] depths = { 26f, 22f, 18f };
            float[] parallaxes = { 0.18f, 0.34f, 0.52f };
            float[] heights = { 3.2f, 4.2f, 5.2f };
            Color[] colors =
            {
                new Color(0.08f, 0.15f, 0.25f, 1f),
                new Color(0.10f, 0.21f, 0.34f, 1f),
                new Color(0.12f, 0.27f, 0.42f, 1f)
            };

            for (int layer = 0; layer < 3; layer++)
            {
                for (int i = 0; i < count; i++)
                {
                    GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = $"Backdrop {layer}-{i}";
                    Object.Destroy(go.GetComponent<Collider>());
                    go.transform.SetParent(transform, false);
                    float width = 1.5f + Random.Range(0f, 1.6f);
                    float height = heights[layer] * (0.55f + Random.Range(0f, 0.5f));
                    float x = -22f + i * (44f / (count - 1)) + Random.Range(-0.9f, 0.9f);
                    go.transform.localPosition = new Vector3(x, -5.2f + height * 0.5f, depths[layer]);
                    go.transform.localScale = new Vector3(width, height, 0.45f);
                    // 微微转一点，让侧面吃到光；正交相机下这就是最便宜的立体感来源。
                    go.transform.localRotation = Quaternion.Euler(0f, Random.Range(7f, 16f) * (i % 2 == 0 ? 1f : -1f), 0f);
                    var renderer = go.GetComponent<Renderer>();
                    renderer.sharedMaterial = new Material(buildingMaterial) { color = colors[layer] };
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;

                    if (layer < 2 && i % 4 == 0 && height > 2.4f)
                        AddWindowStrip(go.transform, width, height);
                    bands[cursor++] = new Band
                    {
                        Transform = go.transform,
                        BaseX = x,
                        Parallax = parallaxes[layer]
                    };
                }
            }
        }

        private void AddWindowStrip(Transform building, float width, float height)
        {
            GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = "Window strip";
            Object.Destroy(strip.GetComponent<Collider>());
            strip.transform.SetParent(building, false);
            strip.transform.localPosition = new Vector3(0f, 0.12f, -0.52f);
            strip.transform.localScale = new Vector3(0.16f, 0.42f, 0.05f);
            var renderer = strip.GetComponent<Renderer>();
            renderer.sharedMaterial = new Material(streakMaterial) { color = new Color(0.10f, 0.42f, 0.52f, 1f) };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void BuildStreaks()
        {
            streaks = new Streak[12];
            for (int i = 0; i < streaks.Length; i++)
            {
                GameObject go = new GameObject($"Speed streak {i}");
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.positionCount = 2;
                line.startWidth = 0.018f;
                line.endWidth = 0.018f;
                line.sharedMaterial = streakMaterial;
                line.startColor = new Color(0.30f, 0.88f, 1f, 0.16f);
                line.endColor = new Color(0.30f, 0.88f, 1f, 0.02f);
                line.sortingOrder = 4;
                float length = Random.Range(0.35f, 1.1f);
                line.SetPosition(0, new Vector3(-length * 0.5f, 0f, 0f));
                line.SetPosition(1, new Vector3(length * 0.5f, 0f, 0f));
                float x = Random.Range(-14f, 14f);
                float y = Random.Range(-4.2f, 4.2f);
                go.transform.localPosition = new Vector3(x, y, 8f);
                streaks[i] = new Streak
                {
                    Transform = go.transform,
                    BaseX = x,
                    Drift = 0.55f + Random.Range(0f, 0.5f)
                };
            }
        }

        private static Material CreateMaterial(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = name, color = color };
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 0.08f);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", 0f);
            return material;
        }
    }
}
