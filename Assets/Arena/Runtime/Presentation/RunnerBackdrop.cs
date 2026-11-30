using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 水墨背景：浅色天空 + 三层远山剪影 + 近景竹林，全部程序化生成。
    /// 图层跟着相机做视差，批处理模式下不构建。
    /// </summary>
    public sealed class RunnerBackdrop : MonoBehaviour
    {
        private struct Band
        {
            public Transform Transform;
            public float BaseX;
            public float Parallax;
            public float Span;
        }

        private Camera view;
        private Band[] bands;
        private Material mountainMaterial;
        private Material bambooMaterial;

        private void Start()
        {
            if (Application.isBatchMode)
                return;

            view = GetComponent<Camera>();
            if (view == null)
                return;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0085f;
            RenderSettings.fogColor = new Color(0.83f, 0.88f, 0.91f);

            mountainMaterial = CreateMaterial("Ink mountain");
            bambooMaterial = CreateMaterial("Ink bamboo");

            BuildSky();
            BuildMountains();
            BuildBamboo();
        }

        private void LateUpdate()
        {
            if (view == null || bands == null)
                return;

            float cameraX = view.transform.position.x;
            for (int i = 0; i < bands.Length; i++)
            {
                Band band = bands[i];
                float span = band.Span;
                float localX = Mathf.Repeat(band.BaseX - cameraX * band.Parallax + span * 0.5f, span) - span * 0.5f;
                band.Transform.localPosition = new Vector3(localX, band.Transform.localPosition.y,
                    band.Transform.localPosition.z);
            }
        }

        private void BuildSky()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Ink sky";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 120f);
            go.transform.localScale = new Vector3(60f, 34f, 1f);

            Shader shader = Shader.Find("RiftRail/Sky Unlit");
            if (shader == null)
                shader = Shader.Find("Unlit/Texture");
            var material = new Material(shader) { name = "Ink sky" };
            material.mainTexture = CreateSkyTexture();
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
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

            Color top = new Color(0.62f, 0.76f, 0.86f);
            Color bottom = new Color(0.90f, 0.93f, 0.94f);
            Color cloud = new Color(0.97f, 0.97f, 0.96f);
            Color sun = new Color(1f, 0.97f, 0.88f);

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float t = y / (height - 1f);
                Color sky = Color.Lerp(bottom, top, Mathf.Pow(t, 0.85f));

                for (int x = 0; x < width; x++)
                {
                    float u = x / (width - 1f);

                    // 淡淡的云带：低频正弦 + 哈希，做出水墨的湿边。
                    float band = Mathf.Sin(u * 9.5f + t * 3.1f) * 0.5f + 0.5f;
                    float band2 = Mathf.Sin(u * 21f - t * 5.5f) * 0.5f + 0.5f;
                    float cloudMask = Mathf.SmoothStep(0.55f, 0.95f, band * 0.65f + band2 * 0.35f);
                    cloudMask *= Mathf.SmoothStep(0.15f, 0.75f, t) * (1f - Mathf.SmoothStep(0.75f, 1f, t));

                    Color pixel = Color.Lerp(sky, cloud, cloudMask * 0.55f);

                    // 低处的太阳：一个很淡的圆盘，呼应原作的月/日。
                    float dx = (u - 0.24f) * 1.9f;
                    float dy = (t - 0.42f) * 1.9f;
                    float disc = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / 0.16f);
                    pixel = Color.Lerp(pixel, sun, Mathf.SmoothStep(0f, 1f, disc) * 0.7f);

                    pixels[y * width + x] = pixel;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private void BuildMountains()
        {
            int perLayer = 8;
            bands = new Band[perLayer * 3];
            int cursor = 0;
            float[] depths = { 95f, 62f, 38f };
            float[] parallax = { 0.12f, 0.24f, 0.42f };
            float[] heights = { 4.5f, 6f, 7.5f };
            Color[] colors =
            {
                new Color(0.55f, 0.65f, 0.72f),
                new Color(0.38f, 0.50f, 0.60f),
                new Color(0.22f, 0.33f, 0.42f)
            };

            for (int layer = 0; layer < 3; layer++)
            {
                for (int i = 0; i < perLayer; i++)
                {
                    float width = 8f + Random.Range(0f, 8f);
                    float height = heights[layer] * (0.8f + Random.Range(0f, 0.6f));
                    float x = -18f + i * (36f / (perLayer - 1)) + Random.Range(-2f, 2f);

                    var go = new GameObject($"Ink peak {layer}-{i}");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = new Vector3(x, -8.6f, depths[layer] + 6f);

                    var filter = go.AddComponent<MeshFilter>();
                    filter.sharedMesh = BuildMountainMesh(width, height, i * 131 + layer * 17);
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = PeakMaterial(colors[layer]);
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;

                    bands[cursor++] = new Band
                    {
                        Transform = go.transform,
                        BaseX = x,
                        Parallax = parallax[layer],
                        Span = 36f
                    };
                }
            }

            for (int i = 0; i < 10; i++)
            {
                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = "Ink bridge";
                Object.Destroy(strip.GetComponent<Collider>());
                strip.transform.SetParent(transform, false);
                strip.transform.localPosition = new Vector3(-16f + i * 3.6f, -2.2f + (i % 3) * 1.6f, 52f);
                strip.transform.localScale = new Vector3(5.5f, 0.12f, 0.3f);
                strip.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-4f, 4f));
                var renderer = strip.GetComponent<Renderer>();
                renderer.sharedMaterial = new Material(mountainMaterial) { color = new Color(0.12f, 0.16f, 0.20f) };
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        /// <summary>把山形做成真正的剪影网格：底边贴地，山脊按 2–3 个峰随机起伏。</summary>
        private static Mesh BuildMountainMesh(float width, float height, int seed)
        {
            var random = new System.Random(seed);
            const int points = 11;
            int peaks = 2 + random.Next(2);
            var apexT = new float[peaks];
            var apexH = new float[peaks];
            for (int i = 0; i < peaks; i++)
            {
                apexT[i] = (i + 0.5f) / peaks + (float)(random.NextDouble() - 0.5) * 0.14f / peaks;
                apexH[i] = 0.55f + (float)random.NextDouble() * 0.45f;
            }

            var vertices = new Vector3[points * 2];
            for (int i = 0; i < points; i++)
            {
                float t = i / (points - 1f);
                float ridge = 0f;
                for (int p = 0; p < peaks; p++)
                {
                    float halfWidth = 0.62f / peaks;
                    float d = Mathf.Abs(t - apexT[p]) / halfWidth;
                    ridge = Mathf.Max(ridge, apexH[p] * Mathf.Max(0f, 1f - d));
                }

                float x = -width * 0.5f + width * t;
                vertices[i] = new Vector3(x, ridge * height, 0f);
                vertices[points + i] = new Vector3(x, -0.6f, 0f);
            }

            var triangles = new System.Collections.Generic.List<int>((points - 1) * 12);
            for (int i = 0; i < points - 1; i++)
            {
                int tl = i, tr = i + 1;
                int bl = points + i, br = points + i + 1;
                // 正反两面都铺，剪影从任意角度看都成立。
                triangles.AddRange(new[] { bl, tl, tr, bl, tr, br });
                triangles.AddRange(new[] { bl, tr, tl, bl, br, tr });
            }

            var mesh = new Mesh { name = "Ink peak" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material PeakMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            var material = new Material(shader) { name = "Ink peak", color = color };
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            return material;
        }

        private void BuildBamboo()
        {
            for (int i = 0; i < 10; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = $"Bamboo {i}";
                Object.Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);

                float x = -16f + i * 3.4f + Random.Range(-1f, 1f);
                float height = 16f + Random.Range(0f, 8f);
                go.transform.localPosition = new Vector3(x, -7f + height * 0.5f, 24f + Random.Range(0f, 6f));
                go.transform.localScale = new Vector3(0.22f, height * 0.5f, 0.22f);
                go.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-3f, 3f));

                var renderer = go.GetComponent<Renderer>();
                renderer.sharedMaterial = new Material(bambooMaterial) { color = new Color(0.16f, 0.24f, 0.20f) };
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        private static Material CreateMaterial(string name)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = name };
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 0.05f);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", 0f);
            return material;
        }
    }
}
