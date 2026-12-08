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
        internal const float GapCenterX = 11.25f;
        internal const float DoubleHangingFirstX = 7.5f;
        internal const float DoubleHangingSecondX = 17.5f;
        internal const float PulseLowX = 8f;
        internal const float PulseHighX = 18f;
        internal const float SlalomFirstX = 4.5f;
        internal const float SlalomMiddleX = 13f;
        internal const float SlalomLastX = 21f;
        internal const float DartLaunchX = 19f;
        internal const float FollowUpBladeX = 20f;
        internal const float FirstRopeGateX = 11f;
        internal const float SecondRopeGateX = 14.5f;
        internal const float ThirdRopeGateX = 18f;

        private static Material capMaterial;
        private static Material shoulderMaterial;
        private static Material panelMaterial;
        private static Material seamMaterial;
        private static Material footMaterial;
        private static readonly int DeckDistrictBlend = Shader.PropertyToID("_DistrictBlend");
        private static Vector4 deckDistrictBlend = new(1f, 0f, 0f, 0f);
        private static Material darkMaterial;
        private static Material ironMaterial;
        private static Material rustMaterial;
        private static Mesh toothMesh;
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
            Bounds bounds = GetLocalRailBounds(segment, rail);
            float xMin = bounds.min.x;
            float xMax = bounds.max.x;
            float top = bounds.max.y;
            float zMin = bounds.min.z;
            float zMax = bounds.max.z;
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

        private static Bounds GetLocalRailBounds(Transform segment, BoxCollider rail)
        {
            Vector3 center = rail.transform.TransformPoint(rail.center);
            Vector3 half = Vector3.Scale(rail.size, rail.transform.lossyScale) * 0.5f;
            Vector3 first = segment.InverseTransformPoint(center - half);
            Vector3 second = segment.InverseTransformPoint(center + half);
            var bounds = new Bounds();
            bounds.SetMinMax(Vector3.Min(first, second), Vector3.Max(first, second));
            return bounds;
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
            private readonly System.Collections.Generic.List<Vector2> faceCoordinates = new(96);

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
                faceCoordinates.Add(Vector2.zero);
                faceCoordinates.Add(Vector2.up);
                faceCoordinates.Add(Vector2.one);
                faceCoordinates.Add(Vector2.right);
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
                mesh.SetUVs(0, faceCoordinates);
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

            AddBladeAssembly(root.transform, -0.44f, false, 1.55f);

            CreateVisual(segment.transform, PrimitiveType.Cube, new Vector3(localX - 2.5f, 0.23f, -0.73f),
                new Vector3(1.4f, 0.04f, 0.03f), OrangeMaterial, Quaternion.identity);
        }

        public static void AddHangingSpikes(GameObject segment, float localX = 12f)
        {
            // 触发器比视觉略窄，给滑铲留出可操作的窗口（视觉横杆仍是 2.65 米）。
            GameObject root = CreateTrap(segment, new Vector3(localX, 1.95f, 0f),
                new Vector3(1.9f, 0.65f, 1.75f), GroundTrap.TrapKind.LowBlade, "撞上悬刺");

            AddBladeAssembly(root.transform, 0.03f, true, 2.15f);

            for (int side = -1; side <= 1; side += 2)
            {
                CreateVisual(root.transform, PrimitiveType.Cube,
                    new Vector3(side * 1.08f, -0.84f, 0.91f),
                    new Vector3(0.13f, 1.96f, 0.15f), DarkMaterial, Quaternion.identity);
                CreateVisual(root.transform, PrimitiveType.Cylinder,
                    new Vector3(side * 0.85f, 0.02f, -0.78f),
                    new Vector3(0.20f, 0.06f, 0.20f), IronMaterial, Quaternion.Euler(90f, 0f, 0f));
            }
        }

        private static void AddBladeAssembly(Transform root, float y, bool hanging, float width)
        {
            float direction = hanging ? -1f : 1f;
            CreateVisual(root, PrimitiveType.Cube, new Vector3(0f, y, 0f),
                new Vector3(width, 0.16f, 1.38f), DarkMaterial, Quaternion.identity);
            CreateVisual(root, PrimitiveType.Cube, new Vector3(0f, y + 0.045f, -0.71f),
                new Vector3(width * 0.91f, 0.045f, 0.045f), RustMaterial, Quaternion.identity);
            for (int i = -2; i <= 2; i++)
            {
                float x = i * width * 0.175f;
                AddTooth(root, new Vector3(x, y + direction * 0.055f, -0.35f),
                    new Vector3(width * 0.165f, hanging ? 0.33f : 0.65f, 0.76f), hanging);
                if (i is -2 or 2)
                    CreateVisual(root, PrimitiveType.Cylinder, new Vector3(x, y - 0.022f, -0.75f),
                        new Vector3(0.07f, 0.032f, 0.07f), IronMaterial, Quaternion.Euler(90f, 0f, 0f));
            }
        }

        private static void AddTooth(Transform root, Vector3 position, Vector3 size, bool inverted)
        {
            var tooth = new GameObject("Forged tooth");
            tooth.transform.SetParent(root, false);
            tooth.transform.localPosition = position;
            tooth.transform.localScale = size;
            tooth.transform.localRotation = inverted ? Quaternion.Euler(0f, 0f, 180f) : Quaternion.identity;
            tooth.AddComponent<MeshFilter>().sharedMesh = toothMesh ??= BuildTooth();
            var renderer = tooth.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { SpikeMaterial, IronMaterial };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Mesh BuildTooth()
        {
            var mesh = new Mesh
            {
                name = "Cut iron tooth",
                vertices = new[]
                {
                    new Vector3(-0.48f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.13f, 1f, -0.42f),
                    new Vector3(-0.48f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.13f, 1f, 0.42f),
                    new Vector3(0.06f, 0f, -0.51f)
                },
                subMeshCount = 2,
            };
            mesh.SetTriangles(new[] { 0, 2, 6, 3, 4, 5, 0, 3, 5, 0, 5, 2, 2, 5, 4, 2, 4, 1 }, 0);
            mesh.SetTriangles(new[] { 6, 2, 1 }, 1);
            mesh.RecalculateNormals();
            return mesh;
        }

        /// <summary>双面绳索直接跨接两段轨道的断口，与两端轨面齐高。</summary>
        public static void AddRopeCourse(GameObject segment, bool switchback = false)
        {
            Bounds? left = null;
            Bounds? right = null;
            foreach (BoxCollider rail in segment.GetComponentsInChildren<BoxCollider>(true))
            {
                if (!string.Equals(rail.name, "Rail", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                Bounds bounds = GetLocalRailBounds(segment.transform, rail);
                if (!left.HasValue || bounds.min.x < left.Value.min.x)
                    left = bounds;
                if (!right.HasValue || bounds.max.x > right.Value.max.x)
                    right = bounds;
            }

            if (!left.HasValue || !right.HasValue || left.Value.max.x >= right.Value.min.x ||
                !Mathf.Approximately(left.Value.max.y, right.Value.max.y))
            {
                Debug.LogError("绳索段需要两段轨面同高、彼此分离的轨道。", segment);
                return;
            }

            float start = left.Value.max.x;
            float end = right.Value.min.x;
            float height = left.Value.max.y;
            float overX = start + 3f;
            float belowX = end - 5f;
            RopeSpan rope = RopeSpan.Create(segment.transform, start, end, height);
            if (switchback)
            {
                AddRopeGate(segment, rope, FirstRopeGateX, height, true);
                AddRopeGate(segment, rope, SecondRopeGateX, height, false);
                AddRopeGate(segment, rope, ThirdRopeGateX, height, true);
                SpawnCoin(segment, 22f, 0.95f, 0f);
                SpawnEnergyCell(segment, 0, 23f);
                return;
            }
            rope.AddBlocker(overX, true, false, "撞上绳上障碍");
            rope.AddBlocker(belowX, false, true, "撞上绳下障碍");

            // 绳上侧：横杆 + 下探的刺，逼玩家按 S 翻到绳下。
            GameObject over = CreateTrap(segment, new Vector3(overX, height + 0.50f, 0f),
                new Vector3(1.9f, 0.9f, 1.7f), GroundTrap.TrapKind.LowBlade, "撞上绳上障碍");
            AddBladeAssembly(over.transform, 0.34f, true, 1.75f);
            AddRopeBrackets(over.transform, -0.50f, 0.34f);

            // 绳下侧：绳子下面挂一排刺，逼玩家按 W 翻回绳上。
            GameObject below = CreateTrap(segment, new Vector3(belowX, height - 0.60f, 0f),
                new Vector3(1.9f, 0.8f, 1.7f), GroundTrap.TrapKind.Spikes, "撞上绳下障碍");
            AddBladeAssembly(below.transform, -0.40f, false, 1.75f);
            AddRopeBrackets(below.transform, 0.60f, -0.40f);

            SpawnEnergyCell(segment, 0, end + 1.65f);
        }

        private static void AddRopeBrackets(Transform root, float cableY, float assemblyY)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.71f;
                CreateVisual(root, PrimitiveType.Cube, new Vector3(x, (cableY + assemblyY) * 0.5f, 0.51f),
                    new Vector3(0.072f, Mathf.Abs(cableY - assemblyY), 0.07f), IronMaterial, Quaternion.identity);
                CreateVisual(root, PrimitiveType.Cube, new Vector3(x, cableY, 0.24f),
                    new Vector3(0.15f, 0.095f, 0.58f), DarkMaterial, Quaternion.identity);
            }
        }

        private static void AddRopeGate(GameObject segment, RopeSpan rope, float x, float surface, bool above)
        {
            rope.AddBlocker(x, above, !above, above ? "撞上索道上闸" : "撞上索道下闸");
            float side = above ? 1f : -1f;
            Material glow = above ? OrangeMaterial : CellMaterial;
            CreateVisual(segment.transform, PrimitiveType.Cube, new Vector3(x, surface + 0.86f * side, 0f),
                new Vector3(1.15f, 0.14f, 1.25f), DarkMaterial, Quaternion.identity);
            for (int i = -1; i <= 1; i++)
                AddTooth(segment.transform, new Vector3(x + i * 0.29f, surface + 0.79f * side, -0.42f),
                    new Vector3(0.22f, 0.49f, 0.47f), above);
            CreateVisual(segment.transform, PrimitiveType.Cube, new Vector3(x, surface + 0.86f * side, -0.64f),
                new Vector3(0.69f, 0.046f, 0.04f), glow, Quaternion.identity);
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

        public static void AddSlalom(GameObject segment, bool startsWithBlade)
        {
            if (startsWithBlade)
            {
                AddHangingSpikes(segment, SlalomFirstX);
                AddSpikes(segment, SlalomMiddleX);
                AddHangingSpikes(segment, SlalomLastX);
            }
            else
            {
                AddSpikes(segment, SlalomFirstX);
                AddHangingSpikes(segment, SlalomMiddleX);
                AddSpikes(segment, SlalomLastX);
            }

            SpawnCoin(segment, 23.4f, 0.95f, 0f);
        }

        public static void AddDoubleHangingSpikes(GameObject segment)
        {
            AddHangingSpikes(segment, DoubleHangingFirstX);
            AddHangingSpikes(segment, DoubleHangingSecondX);
            SpawnCoin(segment, 20.5f, 0.95f, 0f);
            SpawnCoin(segment, 22f, 0.95f, 0f);
            SpawnEnergyCell(segment, 0, 23.2f);
        }

        public static void AddPulseGates(GameObject segment, RunnerController runner)
        {
            AddPulseGate(segment, runner, PulseLowX, false);
            AddPulseGate(segment, runner, PulseHighX, true);
            SpawnCoin(segment, 21f, 0.95f, 0f);
            SpawnEnergyCell(segment, 0, 22.5f);
        }

        private static void AddPulseGate(GameObject segment, RunnerController runner, float x, bool overhead)
        {
            float y = overhead ? 1.95f : 0.66f;
            var position = new Vector3(x, y, 0f);
            var size = new Vector3(1.25f, 0.8f, 1.6f);
            GameObject gate = CreateTrap(segment, position, size,
                overhead ? GroundTrap.TrapKind.LowBlade : GroundTrap.TrapKind.Spikes,
                overhead ? "撞上落下的脉冲闸" : "撞上升起的脉冲闸");
            CreateVisual(gate.transform, PrimitiveType.Cube, Vector3.zero,
                new Vector3(1.1f, 0.72f, 1.42f), DarkMaterial, Quaternion.identity);
            for (int i = -1; i <= 1; i++)
                CreateVisual(gate.transform, PrimitiveType.Cube, new Vector3(i * 0.32f, 0f, -0.74f),
                    new Vector3(0.19f, 0.57f, 0.045f), IronMaterial, Quaternion.identity);
            CreateVisual(gate.transform, PrimitiveType.Cube, new Vector3(0f, overhead ? -0.30f : 0.30f, -0.78f),
                new Vector3(0.91f, 0.046f, 0.035f), overhead ? CellMaterial : OrangeMaterial, Quaternion.identity);
            for (int i = -1; i <= 1; i += 2)
                CreateVisual(segment.transform, PrimitiveType.Cube, new Vector3(x + i * 0.64f, overhead ? 1.59f : 0.43f, 0.82f),
                    new Vector3(0.13f, overhead ? 2.7f : 0.51f, 0.13f), IronMaterial, Quaternion.identity);
            Transform warning = CreateVisual(segment.transform, PrimitiveType.Cube,
                new Vector3(x, overhead ? 2.58f : 0.23f, -0.76f), new Vector3(2.1f, 0.08f, 0.07f),
                OrangeMaterial, Quaternion.identity).transform;
            gate.AddComponent<RailPulseGate>().Configure(runner, warning, overhead ? 1.3f : -1.15f);
        }

        internal static float DartWarningDistance(EndlessTrack.Segment kind) => kind switch
        {
            EndlessTrack.Segment.DartBatteryEarly => 18f,
            EndlessTrack.Segment.DartBatteryReward => 11f,
            _ => DartSpawner.TrackLaunchDistance,
        };

        internal static float DartBladePosition(EndlessTrack.Segment kind)
            => kind == EndlessTrack.Segment.DartBatteryReward ? 21.5f : FollowUpBladeX;

        public static void AddApproachMarker(GameObject segment, bool duckFirst)
        {
            Material mark = duckFirst ? OrangeMaterial : CellMaterial;
            for (int i = 0; i < 3; i++)
            {
                var stripe = CreateVisual(segment.transform, PrimitiveType.Cube,
                    new Vector3(0.95f + i * 0.57f, 0.23f, -0.68f),
                    new Vector3(0.11f, 0.023f, 0.27f + i * 0.06f), mark, Quaternion.Euler(0f, -24f, 0f));
                stripe.name = "Approach marker";
            }
        }

        public static void AddDartBattery(GameObject segment, RunnerController runner, EndlessTrack.Segment kind)
        {
            var muzzle = new GameObject("Track dart launcher").transform;
            muzzle.SetParent(segment.transform, false);
            muzzle.localPosition = new Vector3(DartLaunchX, 1.1f, 0f);
            CreateVisual(muzzle, PrimitiveType.Cube, new Vector3(0.57f, -0.45f, 0.62f),
                new Vector3(0.58f, 0.94f, 0.32f), DarkMaterial, Quaternion.identity);
            CreateVisual(muzzle, PrimitiveType.Cube, new Vector3(0.59f, 0f, 0.40f),
                new Vector3(0.88f, 0.65f, 0.58f), IronMaterial, Quaternion.identity);
            CreateVisual(muzzle, PrimitiveType.Cylinder, new Vector3(0.23f, 0f, 0.02f),
                new Vector3(0.43f, 0.30f, 0.43f), DarkMaterial, Quaternion.Euler(0f, 0f, 90f));
            CreateVisual(muzzle, PrimitiveType.Cylinder, new Vector3(-0.05f, 0f, 0.02f),
                new Vector3(0.38f, 0.045f, 0.38f), RustMaterial, Quaternion.Euler(0f, 0f, 90f));
            Transform lamp = CreateVisual(muzzle, PrimitiveType.Sphere, new Vector3(0.40f, 0.20f, 0.04f),
                new Vector3(0.14f, 0.14f, 0.13f), OrangeMaterial, Quaternion.identity).transform;
            muzzle.gameObject.AddComponent<DartSpawner>().ConfigureTrackLauncher(runner, muzzle, DartWarningDistance(kind), lamp);
            AddHangingSpikes(segment, DartBladePosition(kind));
            if (kind == EndlessTrack.Segment.DartBatteryReward)
            {
                SpawnCoin(segment, 23.45f, 0.95f, 0.35f);
                SpawnEnergyCell(segment, 0, 23.6f);
                SpawnEnergyCell(segment, 1, 24f);
            }
            else
            {
                SpawnCoin(segment, 22.4f, 0.95f, 0f);
                SpawnEnergyCell(segment, 0, 23.2f);
            }
        }

        public static void WidenGap(GameObject segment)
        {
            const float edgeShift = (4.2f - 2.5f) * 0.5f;
            foreach (Transform piece in segment.transform)
            {
                float direction = piece.localPosition.x < GapCenterX ? -1f : 1f;
                if (piece.name == "Rail")
                {
                    // 保持两端与邻接段的接缝，内侧边缘各向外移。
                    piece.localPosition += Vector3.right * (direction * edgeShift * 0.5f);
                    piece.localScale -= Vector3.right * edgeShift;
                }
                else if (piece.name == "Gap edge")
                {
                    piece.localPosition += Vector3.right * (direction * edgeShift);
                }
            }
        }

        /// <summary>断轨落地后引导金币，翻过后续悬刺再拾取出口补给。</summary>
        public static void AddGapPickups(GameObject segment)
        {
            SpawnCoin(segment, 15f, 1.15f, 0.25f);
            SpawnCoin(segment, 22.4f, 0.95f, 0f);
            SpawnEnergyCell(segment, 0, 23.2f);
        }

        public static void AddSupplies(GameObject segment)
        {
            for (int i = 0; i < 5; i++)
                SpawnCoin(segment, 3f + i * 2.5f, 0.95f, 0f);
            SpawnEnergyCell(segment, 0, 16f);
            SpawnEnergyCell(segment, 1, 19f);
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
                SpawnEnergyCell(segment, i, 4f + i * 2f);
        }

        private static void SpawnEnergyCell(GameObject segment, int index, float localX)
        {
            var pickup = new GameObject($"Energy Cell {index + 1}");
            pickup.transform.SetParent(segment.transform, false);
            pickup.transform.localPosition = new Vector3(localX, 1.15f, 0f);
            var collider = pickup.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(0.62f, 0.62f, 0.8f);
            var cell = pickup.AddComponent<EnergyCell>();
            GameObject visual = CreateVisual(pickup.transform, PrimitiveType.Cube, Vector3.zero,
                new Vector3(0.26f, 0.26f, 0.26f), CellMaterial, Quaternion.Euler(45f, 0f, 45f));
            visual.name = "Cell visual";
            cell.SetVisuals(visual);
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

        // 顶盖和侧板使用低对比度配色，便于识别断口与预警标记。
        private static Material CapMaterial => capMaterial ??= MakeFlatMaterial(
            "Bridge cap", new Color(0.02f, 0.02f, 0.02f));

        private static Material ShoulderMaterial => shoulderMaterial ??= MakeDeckMaterial(
            "Bridge shoulder", new Color(0.133f, 0.133f, 0.135f), true);

        private static Material PanelMaterial => panelMaterial ??= MakeDeckMaterial(
            "Bridge panel", new Color(0.224f, 0.239f, 0.259f), false);

        private static Material SeamMaterial => seamMaterial ??= MakeFlatMaterial(
            "Bridge seam", new Color(0.161f, 0.161f, 0.165f));

        private static Material FootMaterial => footMaterial ??= MakeFlatMaterial(
            "Bridge foot", new Color(0.125f, 0.125f, 0.13f));

        internal static void SetDeckDistrictBlend(Vector3 weights)
        {
            deckDistrictBlend = new Vector4(weights.x, weights.y, weights.z, 0f);
            if (shoulderMaterial != null && shoulderMaterial.HasProperty(DeckDistrictBlend))
                shoulderMaterial.SetVector(DeckDistrictBlend, deckDistrictBlend);
            if (panelMaterial != null && panelMaterial.HasProperty(DeckDistrictBlend))
                panelMaterial.SetVector(DeckDistrictBlend, deckDistrictBlend);
        }

        private static Material MakeDeckMaterial(string name, Color color, bool shoulder)
        {
            Shader shader = Resources.Load<Shader>("RailDeck");
            if (shader == null)
                return MakeFlatMaterial(name, color);

            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Shoulder", shoulder ? 1f : 0f);
            material.SetVector(DeckDistrictBlend, deckDistrictBlend);
            return material;
        }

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

        private static Material IronMaterial => ironMaterial ??= MakeMaterial(
            "Cold forged iron", new Color(0.29f, 0.34f, 0.35f), new Color(0.07f, 0.09f, 0.09f));

        private static Material RustMaterial => rustMaterial ??= MakeMaterial(
            "Worn bronze fastener", new Color(0.51f, 0.36f, 0.23f), new Color(0.12f, 0.065f, 0.025f));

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
