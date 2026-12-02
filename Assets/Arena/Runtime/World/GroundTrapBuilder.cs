using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// Builds the single ground deck and the trap props at runtime. Keeping the
    /// geometry in code means the level design can change without duplicating prefabs.
    /// </summary>
    public static class GroundTrapBuilder
    {
        // 分段桥梁：厚度全部从站立面往下加，侧面厚度约等于跑者身高的一半（视觉高度 1.5 m → 0.66 m）。
        private const float GirderDepth = 0.66f;
        private const float CapDepth = 0.07f;
        private const float ShoulderDepth = 0.11f;
        private const float FootDepth = 0.11f;
        private const float PanelPitch = 2.4f;
        private const float SeamWidth = 0.075f;
        private const float PanelLift = 0.012f;

        private static Material capMaterial;
        private static Material shoulderMaterial;
        private static Material panelMaterial;
        private static Material seamMaterial;
        private static Material footMaterial;
        private static Material darkMaterial;
        private static Material orangeMaterial;
        private static Material spikeMaterial;
        private static Material cellMaterial;
        private static Material coinMaterial;
        private static Material mobMaterial;
        private static Material mobEyeMaterial;

        /// <summary>整条赛道的地面：每个 Rail 碰撞体各生成一段箱梁，旧方块只留碰撞。</summary>
        public static void AddGroundDeck(GameObject segment)
        {
            // 旧的方块轨道和薄片会从梁体边上露出来，只留碰撞体。
            foreach (Renderer renderer in segment.GetComponentsInChildren<Renderer>(true))
            {
                string partName = renderer.gameObject.name.ToLowerInvariant();
                if (partName.Contains("rail") || partName.Contains("strip") || partName.Contains("track"))
                    renderer.enabled = false;
            }

            Transform deck = null;
            foreach (BoxCollider rail in segment.GetComponentsInChildren<BoxCollider>(true))
            {
                if (!string.Equals(rail.gameObject.name, "Rail", System.StringComparison.OrdinalIgnoreCase))
                    continue;

                if (deck == null)
                {
                    deck = new GameObject("Ground deck").transform;
                    deck.SetParent(segment.transform, false);
                }

                BuildGirder(segment.transform, deck, rail);
            }
        }

        /// <summary>
        /// 一段箱梁：顶面严格取 Rail 碰撞体的实际顶面，左右到碰撞体的实际边界。
        /// 厚度全部往下加，站立高度与碰撞不动；断轨处两截梁体各自停在断口，缺口完整露空。
        /// </summary>
        private static void BuildGirder(Transform segment, Transform deck, BoxCollider rail)
        {
            Vector3 center = rail.transform.TransformPoint(rail.center);
            Vector3 half = Vector3.Scale(rail.size, rail.transform.lossyScale) * 0.5f;
            Vector3 localMin = segment.InverseTransformPoint(center - half);
            Vector3 localMax = segment.InverseTransformPoint(center + half);

            float xMin = Mathf.Min(localMin.x, localMax.x);
            float xMax = Mathf.Max(localMin.x, localMax.x);
            float top = Mathf.Max(localMin.y, localMax.y);
            float zMin = Mathf.Min(localMin.z, localMax.z);
            float zMax = Mathf.Max(localMin.z, localMax.z);
            if (xMax - xMin < 0.01f)
                return;

            float capBottom = top - CapDepth;
            float shoulderBottom = capBottom - ShoulderDepth;
            float footTop = top - GirderDepth + FootDepth;
            float footBottom = top - GirderDepth;

            // 顶盖：一整条黑板，顶面平直连续，分段缝不上脸。
            var cap = new DeckMesh();
            cap.AddBox(xMin, xMax, capBottom, top, zMin, zMax);
            CreateDeckBand(deck, "Bridge cap", cap, CapMaterial);

            // 盖板下沿压低一档，把黑顶和灰面板分开。
            var shoulder = new DeckMesh();
            shoulder.AddBox(xMin, xMax, shoulderBottom, capBottom, zMin, zMax);
            CreateDeckBand(deck, "Bridge shoulder", shoulder, ShoulderMaterial);

            // 缝底：整条凹槽退后一点，只在面板之间露出来。
            var groove = new DeckMesh();
            groove.AddBox(xMin, xMax, footTop, shoulderBottom, zMin + PanelLift, zMax);
            CreateDeckBand(deck, "Bridge grooves", groove, SeamMaterial);

            // 矩形面板：两端和断口齐平，跨段按同一节距排，接缝处不出现半块。
            int panelCount = Mathf.Max(1, Mathf.RoundToInt((xMax - xMin) / PanelPitch));
            float pitch = (xMax - xMin) / panelCount;
            var panels = new DeckMesh();
            for (int i = 0; i < panelCount; i++)
            {
                float left = xMin + i * pitch + (i == 0 ? 0f : SeamWidth * 0.5f);
                float right = xMin + (i + 1) * pitch - (i == panelCount - 1 ? 0f : SeamWidth * 0.5f);
                if (right - left <= 0.02f)
                    continue;
                panels.AddBox(left, right, footTop, shoulderBottom, zMin, zMax);
            }
            CreateDeckBand(deck, "Bridge panels", panels, PanelMaterial);

            // 底部横边收口，比面板深一档。
            var foot = new DeckMesh();
            foot.AddBox(xMin, xMax, footBottom, footTop, zMin, zMax);
            CreateDeckBand(deck, "Bridge foot", foot, FootMaterial);
        }

        private static void CreateDeckBand(Transform deck, string name, DeckMesh mesh, Material material)
        {
            var band = new GameObject(name);
            band.transform.SetParent(deck, false);
            band.AddComponent<MeshFilter>().sharedMesh = mesh.Build(name);
            var renderer = band.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>用盒体拼一段梁：每个面按 Unity 的顺时针正面绕序写入。</summary>
        private sealed class DeckMesh
        {
            private readonly System.Collections.Generic.List<Vector3> vertices = new(96);
            private readonly System.Collections.Generic.List<int> triangles = new(144);

            public void AddBox(float xMin, float xMax, float yMin, float yMax, float zMin, float zMax)
            {
                AddQuad(new Vector3(xMin, yMin, zMin), new Vector3(xMin, yMax, zMin),
                    new Vector3(xMax, yMax, zMin), new Vector3(xMax, yMin, zMin));
                AddQuad(new Vector3(xMax, yMin, zMax), new Vector3(xMax, yMax, zMax),
                    new Vector3(xMin, yMax, zMax), new Vector3(xMin, yMin, zMax));
                AddQuad(new Vector3(xMin, yMax, zMin), new Vector3(xMin, yMax, zMax),
                    new Vector3(xMax, yMax, zMax), new Vector3(xMax, yMax, zMin));
                AddQuad(new Vector3(xMin, yMin, zMax), new Vector3(xMin, yMin, zMin),
                    new Vector3(xMax, yMin, zMin), new Vector3(xMax, yMin, zMax));
                AddQuad(new Vector3(xMin, yMin, zMax), new Vector3(xMin, yMax, zMax),
                    new Vector3(xMin, yMax, zMin), new Vector3(xMin, yMin, zMin));
                AddQuad(new Vector3(xMax, yMin, zMin), new Vector3(xMax, yMax, zMin),
                    new Vector3(xMax, yMax, zMax), new Vector3(xMax, yMin, zMax));
            }

            private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int start = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                vertices.Add(d);
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
                triangles.Add(start);
                triangles.Add(start + 2);
                triangles.Add(start + 3);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        public static void AddSpikes(GameObject segment, float localX = 12f)
        {
            GameObject root = CreateTrap(segment, new Vector3(localX, 0.72f, 0f),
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

            CreateVisual(segment.transform, PrimitiveType.Cube, new Vector3(localX - 2.5f, 0.23f, -0.73f),
                new Vector3(1.4f, 0.04f, 0.03f), OrangeMaterial, Quaternion.identity);
        }

        public static void AddHangingSpikes(GameObject segment, float localX = 12f)
        {
            // 触发器比视觉略窄，给滑铲留出可操作的窗口（视觉横杆仍是 2.65 米）。
            GameObject root = CreateTrap(segment, new Vector3(localX, 1.95f, 0f),
                new Vector3(1.9f, 0.65f, 1.75f), GroundTrap.TrapKind.LowBlade, "撞上悬刺");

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

        /// <summary>双面绳索教学段：绳跨 2–22 米（世界 74–94），绳上障碍 10 米、绳下障碍 16 米。</summary>
        public static void AddRopeCourse(GameObject segment)
        {
            RopeSpan rope = RopeSpan.Create(segment.transform, 2f, 22f, 1.55f);
            rope.AddBlocker(10f, true, false, "撞上绳上障碍");
            rope.AddBlocker(16f, false, true, "撞上绳下障碍");

            // 绳上侧：横杆 + 下探的刺，逼玩家按 S 翻到绳下。
            GameObject over = CreateTrap(segment, new Vector3(10f, 2.05f, 0f),
                new Vector3(1.9f, 0.9f, 1.7f), GroundTrap.TrapKind.LowBlade, "撞上绳上障碍");
            CreateVisual(over.transform, PrimitiveType.Cube, new Vector3(0f, 0.34f, 0f),
                new Vector3(2.1f, 0.14f, 1.5f), OrangeMaterial, Quaternion.identity);
            for (int i = 0; i < 3; i++)
                CreateVisual(over.transform, PrimitiveType.Cube, new Vector3(-0.5f + i * 0.5f, -0.08f, 0f),
                    new Vector3(0.32f, 0.36f, 0.32f), SpikeMaterial, Quaternion.Euler(0f, 0f, 45f));

            // 绳下侧：绳子下面挂一排刺，逼玩家按 W 翻回绳上。
            GameObject below = CreateTrap(segment, new Vector3(16f, 0.95f, 0f),
                new Vector3(1.9f, 0.8f, 1.7f), GroundTrap.TrapKind.Spikes, "撞上绳下障碍");
            CreateVisual(below.transform, PrimitiveType.Cube, new Vector3(0f, -0.4f, 0f),
                new Vector3(2.1f, 0.12f, 1.5f), DarkMaterial, Quaternion.identity);
            for (int i = 0; i < 3; i++)
                CreateVisual(below.transform, PrimitiveType.Cube, new Vector3(-0.5f + i * 0.5f, 0.04f, 0f),
                    new Vector3(0.32f, 0.36f, 0.32f), SpikeMaterial, Quaternion.Euler(0f, 0f, 45f));
        }

        /// <summary>起跑段：低位金币指向正前方，末段一小条弧线提示起跳。</summary>
        public static void AddStartCoins(GameObject segment)
        {
            for (int i = 0; i < 4; i++)
                SpawnCoin(segment, 4f + i * 3f, 1.05f, 0.2f);
            SpawnCoin(segment, 16f, 1.35f, 0.3f);
            SpawnCoin(segment, 19f, 1.85f, 0.3f);
            SpawnCoin(segment, 22f, 1.35f, 0.3f);
        }

        /// <summary>地刺 + 悬刺组合：先跳过 7 米处的地刺，落地后再滑过 17 米处的悬刺。</summary>
        public static void AddCombo(GameObject segment)
        {
            AddSpikes(segment, 7f);
            AddHangingSpikes(segment, 17f);
        }

        /// <summary>断轨落地后的拾取：缺口在 10–12.5 米，拾取放在落地之后的 15–21 米。</summary>
        public static void AddGapPickups(GameObject segment)
        {
            for (int i = 0; i < 3; i++)
                SpawnCoin(segment, 15f + i * 2.5f, 1.15f, 0.25f);
            for (int i = 0; i < 2; i++)
            {
                var pickup = new GameObject($"Energy Cell {i + 1}");
                pickup.transform.SetParent(segment.transform, false);
                pickup.transform.localPosition = new Vector3(20f + i * 1.6f, 1.15f, 0f);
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

        private static void SpawnCoin(GameObject segment, float localX, float localY, float localZ)
        {
            var pickup = new GameObject("Coin");
            pickup.transform.SetParent(segment.transform, false);
            pickup.transform.localPosition = new Vector3(localX, localY, localZ);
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

        // 梁体取附图 C 的配色：黑顶盖、深灰肩带、低对比分段面板、更深一档的底边。
        private static Material CapMaterial => capMaterial ??= MakeFlatMaterial(
            "Bridge cap", new Color(0.02f, 0.02f, 0.02f));

        private static Material ShoulderMaterial => shoulderMaterial ??= MakeFlatMaterial(
            "Bridge shoulder", new Color(0.133f, 0.133f, 0.135f));

        private static Material PanelMaterial => panelMaterial ??= MakeFlatMaterial(
            "Bridge panel", new Color(0.224f, 0.239f, 0.259f));

        private static Material SeamMaterial => seamMaterial ??= MakeFlatMaterial(
            "Bridge seam", new Color(0.161f, 0.161f, 0.165f));

        private static Material FootMaterial => footMaterial ??= MakeFlatMaterial(
            "Bridge foot", new Color(0.125f, 0.125f, 0.13f));

        private static Material MakeFlatMaterial(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            var material = new Material(shader) { name = name, color = color };
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            return material;
        }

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
