using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// Builds the single ground deck and the trap props at runtime. Keeping the
    /// geometry in code means the level design can change without duplicating prefabs.
    /// </summary>
    public static class GroundTrapBuilder
    {
        private static Material deckMaterial;
        private static Material darkMaterial;
        private static Material orangeMaterial;
        private static Material spikeMaterial;
        private static Material cellMaterial;
        private static Material coinMaterial;
        private static Material mobMaterial;
        private static Material mobEyeMaterial;

        public static void AddGroundDeck(GameObject segment)
        {
            foreach (Renderer renderer in segment.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.gameObject.name != "Rail")
                    continue;
                Transform rail = renderer.transform;
                float width = Mathf.Max(1f, rail.localScale.x);
                float localX = rail.localPosition.x;

                // 原作是一条粗黑墨线：把轨道上所有亮色件都染成墨色，再叠一条薄墨带。
                foreach (Renderer part in segment.GetComponentsInChildren<Renderer>(true))
                {
                    string partName = part.gameObject.name.ToLowerInvariant();
                    if (!partName.Contains("rail") && !partName.Contains("strip") && !partName.Contains("track"))
                        continue;
                    if (part.sharedMaterial == null)
                        continue;
                    part.sharedMaterial = new Material(part.sharedMaterial)
                    {
                        color = new Color(0.04f, 0.045f, 0.05f)
                    };
                    // 轨道本身的方块网格会从墨带边上露出来（接缝像台阶），只留墨带。
                    part.enabled = false;
                }

                // 黑墨线：用一条边缘有起伏的窄带代替方块，接缝处用世界坐标取噪声，保证连续。
                var deck = new GameObject("Ground deck");
                deck.transform.SetParent(segment.transform, false);
                var filter = deck.AddComponent<MeshFilter>();
                filter.sharedMesh = BuildInkRibbon(segment.transform.position.x, rail.localPosition.x, width);
                var deckRenderer = deck.AddComponent<MeshRenderer>();
                deckRenderer.sharedMaterial = DeckMaterial;
                deckRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                deckRenderer.receiveShadows = false;

                // 几滴墨点：让这条线看起来是画上去的，而不是一根干净的长条。
                for (int i = 0; i < 3; i++)
                {
                    float sx = localX + Mathf.Lerp(2f, width - 2f, (i + 0.35f + Random.value * 0.3f) / 3f);
                    float sy = Random.value > 0.5f ? 0.085f : -0.11f;
                    GameObject splash = CreateVisual(segment.transform, PrimitiveType.Quad,
                        new Vector3(sx, sy, 0.24f),
                        new Vector3(0.08f + Random.Range(0f, 0.10f), 0.022f, 1f),
                        DeckMaterial, Quaternion.identity);
                    splash.name = "Ink splash";
                }
            }
        }

        /// <summary>一条有手绘起伏的墨带：上沿略高于轨道，下沿略低，两端按世界坐标取噪声保证跨段连续。</summary>
        private static Mesh BuildInkRibbon(float worldOriginX, float localX, float width)
        {
            const int steps = 14;
            const float z = 0.25f;
            var vertices = new Vector3[steps * 2];
            var triangles = new System.Collections.Generic.List<int>((steps - 1) * 12);

            for (int i = 0; i < steps; i++)
            {
                float t = i / (steps - 1f);
                float x = localX + t * width;
                float worldX = worldOriginX + x;
                float top = 0.085f + (Mathf.PerlinNoise(worldX * 0.55f, 1.3f) - 0.5f) * 0.045f;
                float bottom = -0.115f - (Mathf.PerlinNoise(worldX * 0.45f, 5.1f) - 0.5f) * 0.045f;

                vertices[i * 2] = new Vector3(x, top, z);
                vertices[i * 2 + 1] = new Vector3(x, bottom, z);
            }

            for (int i = 0; i < steps - 1; i++)
            {
                int topA = i * 2, bottomA = i * 2 + 1;
                int topB = (i + 1) * 2, bottomB = (i + 1) * 2 + 1;
                triangles.AddRange(new[] { topA, bottomA, topB, topB, bottomA, bottomB });
                triangles.AddRange(new[] { topA, topB, bottomA, topB, bottomB, bottomA });
            }

            var mesh = new Mesh { name = "Ink ribbon" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static void AddSpikes(GameObject segment)
        {
            GameObject root = CreateTrap(segment, new Vector3(12f, 0.72f, 0f),
                new Vector3(1.5f, 0.8f, 1.75f), GroundTrap.TrapKind.Spikes, "撞上地刺");

            CreateVisual(root.transform, PrimitiveType.Cube, new Vector3(0f, -0.46f, 0f),
                new Vector3(2.65f, 0.12f, 1.55f), DarkMaterial, Quaternion.identity);
            for (int i = 0; i < 5; i++)
            {
                GameObject spike = CreateVisual(root.transform, PrimitiveType.Cube,
                    new Vector3(-1.05f + i * 0.525f, -0.08f, 0f),
                    new Vector3(0.34f, 0.52f, 0.34f), SpikeMaterial, Quaternion.Euler(0f, 0f, 45f));
                spike.name = "Spike";
            }

            CreateVisual(segment.transform, PrimitiveType.Cube, new Vector3(9.5f, 0.23f, -0.73f),
                new Vector3(1.4f, 0.04f, 0.03f), OrangeMaterial, Quaternion.identity);
        }

        public static void AddHangingSpikes(GameObject segment)
        {
            GameObject root = CreateTrap(segment, new Vector3(12f, 1.95f, 0f),
                new Vector3(2.65f, 0.65f, 1.75f), GroundTrap.TrapKind.LowBlade, "撞上悬刺");

            CreateVisual(root.transform, PrimitiveType.Cube, Vector3.zero,
                new Vector3(2.65f, 0.18f, 1.52f), OrangeMaterial, Quaternion.identity);
            for (int i = 0; i < 5; i++)
            {
                GameObject spike = CreateVisual(root.transform, PrimitiveType.Cube,
                    new Vector3(-1.05f + i * 0.525f, -0.26f, 0f),
                    new Vector3(0.34f, 0.34f, 0.34f), SpikeMaterial, Quaternion.Euler(0f, 0f, 45f));
                spike.name = "Hanging spike";
            }

            for (int side = -1; side <= 1; side += 2)
            {
                CreateVisual(root.transform, PrimitiveType.Cube,
                    new Vector3(side * 1.18f, 0.95f, 0f),
                    new Vector3(0.06f, 1.7f, 0.06f), DarkMaterial, Quaternion.identity);
            }
        }

        public static void AddEnergyCells(GameObject segment)
        {
            for (int i = 0; i < 6; i++)
            {
                var pickup = new GameObject($"Energy Cell {i + 1}");
                pickup.transform.SetParent(segment.transform, false);
                pickup.transform.localPosition = new Vector3(4f + i * 2f, 1.15f, 0f);
                var collider = pickup.AddComponent<BoxCollider>();
                collider.isTrigger = true;
                collider.size = new Vector3(0.62f, 0.62f, 0.8f);
                var cell = pickup.AddComponent<EnergyCell>();
                GameObject visual = CreateVisual(pickup.transform, PrimitiveType.Cube, Vector3.zero,
                    new Vector3(0.26f, 0.26f, 0.26f), CellMaterial, Quaternion.Euler(45f, 0f, 45f));
                visual.name = "Cell visual";
                cell.SetVisuals(visual);
            }
        }

        public static void AddMobs(GameObject segment)
        {
            var root = new GameObject("Mob");
            root.layer = 9;
            root.transform.SetParent(segment.transform, false);
            root.transform.localPosition = new Vector3(10f, 0.62f, 0f);

            var collider = root.AddComponent<CapsuleCollider>();
            collider.isTrigger = true;
            collider.radius = 0.3f;
            collider.height = 1.1f;

            var mob = root.AddComponent<Mob>();
            GameObject body = CreateVisual(root.transform, PrimitiveType.Capsule, Vector3.zero,
                new Vector3(0.5f, 0.55f, 0.5f), MobMaterial, Quaternion.identity);
            body.name = "Mob visual";
            CreateVisual(body.transform, PrimitiveType.Sphere, new Vector3(0.16f, 0.18f, 0f),
                new Vector3(0.10f, 0.10f, 0.10f), MobEyeMaterial, Quaternion.identity);
            mob.SetVisuals(body);
        }

        public static void AddCoinArc(GameObject segment)
        {
            for (int i = 0; i < 8; i++)
            {
                float t = i / 7f;
                var pickup = new GameObject($"Coin {i + 1}");
                pickup.transform.SetParent(segment.transform, false);
                pickup.transform.localPosition = new Vector3(
                    4f + i * 2f, 1.15f + Mathf.Sin(t * Mathf.PI) * 2.65f, 0.35f);
                var collider = pickup.AddComponent<SphereCollider>();
                collider.isTrigger = true;
                collider.radius = 0.65f;
                var coin = pickup.AddComponent<Coin>();
                coin.Configure(10);
                GameObject visual = CreateVisual(pickup.transform, PrimitiveType.Cylinder, Vector3.zero,
                    new Vector3(0.34f, 0.06f, 0.34f), CoinMaterial, Quaternion.Euler(90f, 0f, 0f));
                visual.name = "Coin visual";
                coin.SetVisual(visual.transform);
            }
        }

        private static GameObject CreateTrap(GameObject segment, Vector3 localPosition, Vector3 size,
            GroundTrap.TrapKind kind, string failure)
        {
            var root = new GameObject(kind.ToString());
            root.layer = 7;
            root.transform.SetParent(segment.transform, false);
            root.transform.localPosition = localPosition;
            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = size;
            root.AddComponent<GroundTrap>().Configure(kind, failure);
            return root;
        }

        private static GameObject CreateVisual(Transform parent, PrimitiveType type, Vector3 localPosition,
            Vector3 localScale, Material material, Quaternion rotation)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Collider primitiveCollider = go.GetComponent<Collider>();
            if (primitiveCollider != null)
            {
                primitiveCollider.enabled = false;
                Object.Destroy(primitiveCollider);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = rotation;
            go.transform.localScale = localScale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        private static Material DeckMaterial => deckMaterial ??= MakeMaterial(
            "Ground deck", new Color(0.045f, 0.05f, 0.06f), new Color(0.02f, 0.02f, 0.03f));

        private static Material DarkMaterial => darkMaterial ??= MakeMaterial(
            "Trap dark", new Color(0.06f, 0.065f, 0.08f), new Color(0.03f, 0.03f, 0.04f));

        private static Material OrangeMaterial => orangeMaterial ??= MakeMaterial(
            "Trap orange", new Color(0.95f, 0.32f, 0.16f), new Color(0.95f, 0.32f, 0.16f));

        private static Material SpikeMaterial => spikeMaterial ??= MakeMaterial(
            "Trap spikes", new Color(0.10f, 0.10f, 0.12f), new Color(0.05f, 0.05f, 0.06f));

        private static Material CellMaterial => cellMaterial ??= MakeMaterial(
            "Energy cell", new Color(0.45f, 1f, 0.62f), new Color(0.45f, 1f, 0.62f));

        private static Material CoinMaterial => coinMaterial ??= MakeMaterial(
            "Coin", new Color(1f, 0.82f, 0.28f), new Color(1f, 0.72f, 0.24f));

        private static Material MobMaterial => mobMaterial ??= MakeMaterial(
            "Mob", new Color(0.055f, 0.06f, 0.075f), new Color(0.05f, 0.05f, 0.06f));

        private static Material MobEyeMaterial => mobEyeMaterial ??= MakeMaterial(
            "Mob eye", new Color(1f, 0.16f, 0.12f), new Color(1f, 0.2f, 0.15f) * 2.4f);

        private static Material MakeMaterial(string name, Color color, Color emission)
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
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            return material;
        }
    }
}
