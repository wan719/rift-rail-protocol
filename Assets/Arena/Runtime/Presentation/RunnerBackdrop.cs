using System.Collections.Generic;
using UnityEngine;

namespace RiftRail
{
    /// <summary>Hand-placed railway scenery painted in depth behind the play lane.</summary>
    [DefaultExecutionOrder(30)]
    public sealed class RunnerBackdrop : MonoBehaviour
    {
        private const float TileWidth = 44f;
        private static readonly float[][] Ridges =
        {
            new[] { 0.0f, 0.8f, 2.5f, 2.0f, 3.2f, 2.9f, 1.6f, 1.2f, 2.4f, 3.0f, 2.6f, 1.1f, 0.0f },
            new[] { 0.0f, 1.1f, 2.9f, 1.7f, 0.8f, 0.3f, 1.6f, 2.4f, 2.1f, 1f, 1.1f, 1.9f, 0.0f },
            new[] { 0.0f, 1.4f, 1.7f, 0.6f, -0.3f, 0.4f, 1.2f, 1.5f, 0.8f, -0.2f, 0.7f, 1.1f, 0.0f }
        };
        private static readonly float[][] WorkshopRidges =
        {
            new[] { 0f, 0.3f, 0.7f, 1.25f, 1.18f, 0.36f, 0.05f, 0.19f, 0.5f, 0.8f, 1.06f, 0.58f, 0f },
            new[] { 0f, 0.35f, 0.6f, 0.61f, 0.43f, 0.3f, 0.24f, 0.7f, 0.9f, 0.8f, 0.5f, 0.25f, 0f },
            new[] { 0f, 0.2f, 0.5f, 0.65f, 0.62f, 0.58f, 0.5f, 0.29f, 0.45f, 0.6f, 0.6f, 0.35f, 0f }
        };
        private static readonly float[][] SnowRidges =
        {
            new[] { 0f, 2.1f, 4.7f, 2.6f, 3.6f, 1.25f, 0.7f, 1.8f, 4.3f, 2.6f, 1.4f, 1.9f, 0f },
            new[] { 0f, 0.7f, 2.3f, 1.7f, 3.8f, 2.5f, 0.8f, 0.9f, 1.9f, 3.2f, 1.8f, 0.6f, 0f },
            new[] { 0f, 0.7f, 1.2f, 0.75f, 0.3f, 1.6f, 2.1f, 1.4f, 0.5f, 0.6f, 0.95f, 1.0f, 0f }
        };

        // Sky, far ridge, middle ridge and near ridge.
        private static readonly Color[][] Palette =
        {
            new[] { C(238, 234, 213), C(177, 183, 159), C(126, 153, 134), C(73, 110, 97) },
            new[] { C(236, 226, 212), C(186, 177, 164), C(153, 144, 134), C(108, 106, 100) },
            new[] { C(225, 239, 246), C(166, 193, 207), C(126, 166, 183), C(77, 121, 140) }
        };

        private readonly List<Object> generated = new();
        private readonly Material[] layers = new Material[4];
        private readonly Material[] landmarks = new Material[3];
        private readonly List<(Transform Strip, float Rate, float Phase)> strips = new();
        private RailBossEncounter encounter;
        private Shader sceneryShader;
        private static readonly Vector3[] DistrictWeights = { Vector3.right, Vector3.up, Vector3.forward };
        private Vector3 districtWeights = Vector3.right;
        private Vector3 transitionFrom;
        private float transition = 1f;
        private int district;

        private void Start()
        {
            if (Application.isBatchMode)
                return;

            encounter = FindFirstObjectByType<RailBossEncounter>();
            sceneryShader = Resources.Load<Shader>("RailScenery");
            BuildSky();
            for (int layer = 0; layer < Ridges.Length; layer++)
                BuildRidge(layer);
            BuildLandmarks();
            ApplyDistrict();
        }

        private void LateUpdate()
        {
            if (sceneryShader == null)
                return;

            float x = transform.position.x;
            foreach (var (strip, rate, phase) in strips)
            {
                Vector3 position = strip.localPosition;
                position.x = -Mathf.Repeat(x * rate + phase + TileWidth / 2f, TileWidth) + TileWidth / 2f;
                strip.localPosition = position;
            }

            int passed = encounter == null ? 0 : encounter.PassedBosses;
            int nextDistrict = passed >= 7 ? 2 : passed >= 5 ? 1 : 0;
            if (district != nextDistrict)
            {
                district = nextDistrict;
                transitionFrom = districtWeights;
                transition = 0f;
            }

            if (transition < 1f)
            {
                transition = Mathf.MoveTowards(transition, 1f, Time.deltaTime * 0.72f);
                districtWeights = Vector3.Lerp(transitionFrom, DistrictWeights[district], Mathf.SmoothStep(0f, 1f, transition));
                ApplyDistrict();
            }
        }

        private void ApplyDistrict()
        {
            GroundTrapBuilder.SetDeckDistrictBlend(districtWeights);
            for (int layer = 0; layer < layers.Length; layer++)
            {
                Color tint = Palette[0][layer] * districtWeights[0] + Palette[1][layer] * districtWeights[1] +
                    Palette[2][layer] * districtWeights[2];
                tint.a = 1f;
                layers[layer].SetColor("_Color", tint);
                if (layer > 0)
                    layers[layer].SetVector("_TerrainBlend", new Vector4(districtWeights.y, districtWeights.z, 0f, 0f));
            }

            for (int i = 0; i < landmarks.Length; i++)
                landmarks[i].SetColor("_Color", new Color(1f, 1f, 1f, districtWeights[i]));
        }

        private void BuildSky()
        {
            var sky = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sky.name = "Paper sky";
            Destroy(sky.GetComponent<Collider>());
            sky.transform.SetParent(transform, false);
            sky.transform.localPosition = new Vector3(0f, 0f, 110f);
            sky.transform.localScale = new Vector3(52f, 24f, 1f);
            Material material = Own(new Material(Resources.Load<Shader>("SkyUnlit")));
            material.mainTexture = Own(PaintSky());
            sky.GetComponent<MeshRenderer>().sharedMaterial = material;
            layers[0] = material;
        }

        private static Texture2D PaintSky()
        {
            const int width = 512;
            const int height = 256;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "Paper grain and sky wash"
            };
            var pixels = new Color32[width * height];
            var grain = new System.Random(54);
            for (int y = 0; y < height; y++)
            {
                float v = y / (height - 1f);
                for (int x = 0; x < width; x++)
                {
                    float u = x / (width - 1f);
                    float cloudNoise = Mathf.PerlinNoise(u * 4.6f + v * 1.8f, v * 15f);
                    float cloud = Mathf.SmoothStep(0.0f, 0.070f, Mathf.InverseLerp(0.46f, 0.78f, cloudNoise));
                    float wash = Mathf.PerlinNoise(u * 2.6f + 8f, v * 4.5f) * 0.034f;
                    float sunDistance = Vector2.Distance(new Vector2((u - 0.39f) * 2f, v - 0.65f), Vector2.zero);
                    float sun = 0.055f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.046f, 0.078f, sunDistance)));
                    float value = 0.98f - v * 0.14f + cloud + wash + sun + ((float)grain.NextDouble() - 0.5f) * 0.012f;
                    pixels[y * width + x] = new Color(value, value, value);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void BuildRidge(int depth)
        {
            string name = "Ridge " + depth;
            Mesh mesh = PaintRidge(Ridges[depth], depth).Build(name,
                PaintRidge(WorkshopRidges[depth], depth), PaintRidge(SnowRidges[depth], depth));
            Material material = Own(new Material(sceneryShader));
            layers[depth + 1] = material;
            CreateStrip(name, mesh, 83f - depth * 18f, 0.11f + depth * 0.13f, depth * 11f, depth - 8, material);
        }

        private static Painting PaintRidge(float[] ridge, int depth)
        {
            var painting = new Painting();
            float baseY = 0.62f - depth * 1.63f;
            for (int i = 0; i < ridge.Length - 1; i++)
            {
                float x = i * TileWidth / (ridge.Length - 1);
                float nextX = (i + 1) * TileWidth / (ridge.Length - 1);
                Vector2 left = new Vector2(x, baseY + ridge[i] * 0.74f);
                Vector2 right = new Vector2(nextX, baseY + ridge[i + 1] * 0.74f);
                Vector2 previous = left;
                for (int sample = 1; sample <= 8; sample++)
                {
                    float t = sample / 8f;
                    float eased = Mathf.Lerp(t, Mathf.SmoothStep(0f, 1f, t), 0.32f);
                    float detail = Mathf.Sin(t * Mathf.PI * 2f) * Mathf.Sin(t * Mathf.PI) * 0.090f;
                    Vector2 top = new Vector2(Mathf.Lerp(x, nextX, t), Mathf.Lerp(left.y, right.y, eased) + detail);
                    painting.GradientQuad(Color.white, C(187, 198, 196), previous, top, V(top.x, -9f), V(previous.x, -9f));
                    previous = top;
                }

                Vector2 shoulder = Vector2.Lerp(left, right, 0.37f) + Vector2.down * 0.38f;
                float faceDepth = 0.82f + (i % 5) * 0.26f;
                painting.GradientQuad(C(235, 242, 231, 65), C(222, 237, 224, 0), shoulder,
                    right + new Vector2(-0.12f, -0.38f), right + new Vector2(-0.7f, -faceDepth - 0.75f),
                    shoulder + new Vector2(-0.45f, -faceDepth));
            }

            return painting;
        }

        private void BuildLandmarks()
        {
            for (int district = 0; district < landmarks.Length; district++)
            {
                var painting = new Painting();
                if (district == 0)
                    PaintCanyon(painting);
                else if (district == 1)
                    PaintWorkshop(painting);
                else
                    PaintSnow(painting);

                Material material = Own(new Material(sceneryShader));
                landmarks[district] = material;
                string name = new[] { "Canyon trestle", "Workshop sheds", "Snow viaduct" }[district];
                CreateStrip(name, painting.Build(name), 29f, 0.64f, 9f, -3 + district, material);
            }
        }

        private static void PaintCanyon(Painting p)
        {
            Color stone = C(80, 118, 105);
            Color timber = C(100, 116, 94);
            Color faded = C(177, 159, 117, 154);
            RockFace(p, stone, V(0, -2), V(2, -0.05f), V(3.1f, 0.36f), V(5, 1.18f), V(6.1f, 0.69f), V(7, 0.35f),
                V(8, -1.3f), V(9.5f, -1.85f), V(12, -2.8f), V(13, -8));
            RockFace(p, stone, V(30, -8), V(31, -3.1f), V(32.5f, -2.45f), V(34, -0.4f), V(35.8f, -0.22f),
                V(37, 0.15f), V(40, -0.85f), V(43, -1.5f), V(44, -2));
            var river = new[] { V(0, -4.62f), V(5, -4.46f), V(10, -4.91f), V(15, -5.20f), V(21, -4.87f),
                V(27, -4.18f), V(32, -4.23f), V(38, -4.67f), V(44, -4.62f) };
            for (int i = 0; i < river.Length - 1; i++)
            {
                Vector2 left = river[i];
                Vector2 right = river[i + 1];
                p.GradientQuad(C(124, 167, 154, 203), C(104, 153, 143, 26),
                    left, right, right + Vector2.down * 1.6f, left + Vector2.down * 1.6f);
                Vector2 bank = Vector2.Lerp(left, right, 0.1f) + Vector2.down * 0.24f;
                p.Stroke(C(181, 199, 165, 110), bank, Vector2.Lerp(left, right, 0.76f) + Vector2.down * 0.24f, 0.045f);
            }
            p.Stroke(faded, V(3, -0.7f), V(8.9f, -3.1f), 0.12f);
            p.Stroke(faded, V(3.2f, -1.9f), V(9.5f, -4.8f), 0.1f);
            p.Stroke(faded, V(34, -2.65f), V(40, -1.01f), 0.14f);
            p.Rect(timber, 7f, -2.85f, 30f, 0.24f);
            p.Rect(faded, 7f, -2.56f, 30f, 0.065f);
            for (int i = 0; i < 6; i++)
            {
                float x = 8.6f + i * 4.8f;
                p.Rect(timber, x, -6.7f, 0.20f, 4f);
                p.Stroke(timber, V(x, -4.5f), V(x + 2.2f, -2.8f), 0.15f);
                p.Stroke(timber, V(x, -4.5f), V(x - 2.2f, -2.8f), 0.15f);
            }
            for (int i = 0; i < 11; i++)
                Pine(p, 32.8f + i * 0.83f, -1.8f - (i % 3) * 0.34f, 0.62f + (i % 4) * 0.16f, timber);
        }

        private static void RockFace(Painting p, Color color, params Vector2[] crest)
        {
            for (int i = 0; i < crest.Length - 1; i++)
            {
                Vector2 a = crest[i];
                Vector2 b = crest[i + 1];
                p.Shape(color, a, b, V(b.x, -8f), V(a.x, -8f));
            }
        }

        private static void PaintWorkshop(Painting p)
        {
            Color wall = C(126, 123, 113);
            Color roof = C(107, 108, 102);
            Color frame = C(96, 100, 95);
            Color glass = C(192, 165, 115);
            for (int shed = 0; shed < 2; shed++)
            {
                float x = 2.4f + shed * 15.4f;
                float top = -1.16f + shed * 0.26f;
                p.Rect(wall, x, -3.5f, 10.7f, top + 3.5f);
                p.Shape(roof, V(x - 0.7f, top - 0.1f), V(x + 1.8f, top + 0.72f),
                    V(x + 9.3f, top + 0.72f), V(x + 11.5f, top - 0.1f));
                p.Rect(C(159, 150, 131), x - 0.25f, top - 0.24f, 11.2f, 0.065f);
                for (int i = 0; i < 4; i++)
                {
                    p.Rect(frame, x + 0.4f + i * 2.6f, -3.5f, 0.12f, top + 3.5f);
                    float windowX = x + 0.9f + i * 2.6f;
                    p.Rect(i == shed ? frame : glass, windowX, top - 1.28f, 1.38f, 0.62f);
                    p.Rect(frame, windowX + 0.64f, top - 1.28f, 0.065f, 0.62f);
                    p.Rect(frame, windowX, top - 1.02f, 1.38f, 0.04f);
                }
                p.Rect(frame, x + 8.1f, top + 0.47f, 0.32f, 0.88f);
            }

            // The gantry sits behind the running plane, with its hanging load below rail level.
            p.Rect(frame, 33.4f, -4.6f, 0.24f, 3.89f);
            p.Rect(frame, 41.5f, -4.6f, 0.28f, 3.89f);
            p.Rect(roof, 32.6f, -1.06f, 10.3f, 0.34f);
            for (int i = 0; i < 6; i++)
            {
                float x = 33.0f + i * 1.57f;
                p.Stroke(wall, V(x, -1.02f), V(x + 1.38f, -0.75f), 0.075f);
            }
            p.Stroke(frame, V(34.6f, -1.05f), V(33.52f, -2.03f), 0.13f);
            p.Stroke(frame, V(40.3f, -1.05f), V(41.62f, -2.03f), 0.13f);
            p.Rect(frame, 38.1f, -2.3f, 0.065f, 1.25f);
            p.Rect(wall, 37.58f, -2.85f, 1.12f, 0.63f);
            p.Stroke(frame, V(37.68f, -2.24f), V(38.55f, -2.80f), 0.06f);

            p.Rect(roof, 0f, -3.55f, TileWidth, 0.19f);
            for (int i = 0; i < 9; i++)
            {
                float x = 1.1f + i * 5f;
                p.Rect(frame, x, -5.8f, 0.25f, 2.3f);
                p.Stroke(frame, V(x, -4.7f), V(x + 1.8f, -3.45f), 0.10f);
            }
        }

        private static void PaintSnow(Painting p)
        {
            Color bridge = C(106, 145, 161);
            Color snow = C(195, 217, 223);
            for (int i = 0; i < 15; i++)
            {
                float size = 0.5f + i % 5 * 0.13f;
                Pine(p, 1.3f + i * 2.8f, -4.92f + Mathf.Sin(i * 1.9f) * 0.48f, size, C(114, 155, 163));
            }
            for (int i = 0; i < 6; i++)
            {
                float x = 1.3f + i * 7.25f;
                p.Shape(bridge, V(x - 0.2f, -7.8f), V(x + 0.22f, -2.51f), V(x + 0.76f, -2.51f), V(x + 1.12f, -7.8f));
                if (i == 3)
                {
                    p.Rect(snow, x - 0.08f, -2.53f, 1.06f, 0.095f);
                    continue;
                }

                const float deck = -2.33f;
                float right = Mathf.Min(x + 7.25f, TileWidth);
                p.Rect(snow, x, deck, right - x, 0.095f);
                Vector2 previous = V(x, -5.18f);
                for (int j = 1; j <= 14; j++)
                {
                    float t = j / 14f;
                    Vector2 arch = V(Mathf.Lerp(x, right, t), -5.18f + Mathf.Sin(t * Mathf.PI) * 2.27f);
                    p.GradientQuad(bridge, C(93, 131, 150), V(previous.x, deck), V(arch.x, deck), arch, previous);
                    previous = arch;
                }
            }
            for (int i = 0; i < 46; i++)
            {
                float x = Mathf.Repeat(i * 3.79f, TileWidth);
                float y = Mathf.Repeat(i * 1.281f, 7.6f) - 3f;
                p.Stroke(C(247, 251, 246, 77), V(x, y), V(x + 0.08f, y + 0.019f), 0.022f);
            }
        }

        private static void Pine(Painting p, float x, float y, float h, Color color)
        {
            p.Rect(color, x - 0.026f, y, 0.052f, h * 0.44f);
            for (int i = 0; i < 3; i++)
            {
                float stem = y + h * (0.21f + i * 0.22f);
                float width = h * (0.32f - i * 0.05f);
                p.Shape(color, V(x - width, stem), V(x + h * 0.06f, stem + h * 0.48f), V(x + width, stem + h * 0.035f));
            }
        }

        private void CreateStrip(string name, Mesh mesh, float z, float rate, float phase, int sorting, Material material)
        {
            var parent = new GameObject(name).transform;
            parent.SetParent(transform, false);
            parent.localPosition = new Vector3(0f, 0f, z);
            Own(mesh);
            for (int i = -1; i <= 1; i++)
            {
                var tile = new GameObject("Scenery tile");
                tile.transform.SetParent(parent, false);
                tile.transform.localPosition = Vector3.right * i * TileWidth;
                tile.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = tile.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.sortingOrder = sorting;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            strips.Add((parent, rate, phase));
        }

        private T Own<T>(T resource) where T : Object
        {
            generated.Add(resource);
            return resource;
        }

        private void OnDestroy()
        {
            foreach (Object resource in generated)
                Destroy(resource);
        }

        private static Color C(byte r, byte g, byte b, byte a = 255) => new Color32(r, g, b, a);
        private static Vector2 V(float x, float y) => new Vector2(x, y);

        private sealed class Painting
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<Color> colors = new();
            private readonly List<int> indices = new();

            public void Shape(Color color, params Vector2[] polygon)
            {
                int first = vertices.Count;
                foreach (Vector2 point in polygon)
                {
                    vertices.Add(point);
                    colors.Add(QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color);
                }

                for (int i = 1; i < polygon.Length - 1; i++)
                {
                    indices.Add(first);
                    indices.Add(first + i);
                    indices.Add(first + i + 1);
                }
            }

            public void Rect(Color color, float x, float y, float width, float height)
                => Shape(color, V(x, y), V(x + width, y), V(x + width, y + height), V(x, y + height));

            public void GradientQuad(Color topColor, Color lowerColor, Vector2 topLeft, Vector2 topRight,
                Vector2 lowerRight, Vector2 lowerLeft)
            {
                Shape(topColor, topLeft, topRight, lowerRight, lowerLeft);
                Color lower = QualitySettings.activeColorSpace == ColorSpace.Linear ? lowerColor.linear : lowerColor;
                colors[colors.Count - 2] = lower;
                colors[colors.Count - 1] = lower;
            }

            public void Stroke(Color color, Vector2 from, Vector2 to, float width)
            {
                Vector2 side = Vector2.Perpendicular(to - from).normalized * width / 2f;
                Shape(color, from - side, to - side, to + side, from + side);
            }

            public Mesh Build(string meshName, Painting workshop = null, Painting snow = null)
            {
                var mesh = new Mesh { name = meshName };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices, 0);
                if (workshop != null && snow != null)
                {
                    var offsets = new List<Vector2>(vertices.Count);
                    float highest = mesh.bounds.max.y;
                    for (int i = 0; i < vertices.Count; i++)
                    {
                        offsets.Add(new Vector2(workshop.vertices[i].y - vertices[i].y, snow.vertices[i].y - vertices[i].y));
                        highest = Mathf.Max(highest, workshop.vertices[i].y, snow.vertices[i].y);
                    }
                    mesh.SetUVs(1, offsets);
                    Bounds bounds = mesh.bounds;
                    bounds.Encapsulate(new Vector3(bounds.center.x, highest, 0f));
                    mesh.bounds = bounds;
                }
                return mesh;
            }
        }
    }
}
