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

        private void BuildBuildings()
        {
            int count = 9;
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
                    float x = -14f + i * (28f / (count - 1)) + Random.Range(-0.8f, 0.8f);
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
