using UnityEngine;

namespace RiftRail
{
    /// <summary>Layered armor and articulated attack tells for the three guardian families.</summary>
    public sealed class BossVisual : MonoBehaviour
    {
        private static readonly string[] Names =
        {
            "铁脊", "赤角", "寒翼", "镜鳞", "雷牙", "霜刃", "暮铠", "焰尾", "裂穹"
        };

        private static readonly Color32[] Palettes =
        {
            new Color32(97, 214, 230, 255), new Color32(252, 136, 80, 255), new Color32(136, 174, 255, 255),
            new Color32(113, 236, 178, 255), new Color32(247, 203, 93, 255), new Color32(141, 240, 255, 255),
            new Color32(206, 164, 252, 255), new Color32(250, 109, 117, 255), new Color32(255, 215, 167, 255)
        };

        private readonly Transform[] tail = new Transform[6];
        private readonly Transform[] crests = new Transform[3];
        private readonly Transform[] fins = new Transform[3];
        private Transform body;
        private Transform head;
        private Transform jaw;
        private Transform exposedCore;
        private Transform upperShutter;
        private Transform lowerShutter;
        private LineRenderer swingEdge;
        private LineRenderer swingGlow;
        private Material swingMaterial;
        private Material armor;
        private Material shell;
        private Material trim;
        private Material glow;
        private Material core;
        private Mesh facet;
        private bool low;
        private bool sweeping;
        private bool exposed;
        private bool recovering;
        private float charge;
        private Vector3 poseOffset;
        private Vector3 strikeAt;
        private Color swingColor;
        private float approachProgress = -1f;
        private float impactProgress = -1f;
        private float coreHitAt = float.NegativeInfinity;
        private float coreKick;

        public static string NameFor(int index) => Names[Mathf.Clamp(index, 0, Names.Length - 1)];

        public static BossVisual Attach(Transform guardian)
        {
            if (guardian == null)
                return null;

            Renderer[] oldParts = guardian.GetComponentsInChildren<Renderer>(true);
            var root = new GameObject("Armored Guardian");
            root.transform.SetParent(guardian, false);
            var visual = root.AddComponent<BossVisual>();
            visual.Build();
            foreach (Renderer part in oldParts)
                part.enabled = false;

            return visual;
        }

        private void Build()
        {
            armor = Surface("Guardian Armor", new Color(0.12f, 0.16f, 0.22f), 0.5f);
            shell = Surface("Guardian Body", new Color(0.055f, 0.08f, 0.105f), 0.25f);
            trim = Surface("Guardian Trim", Color.cyan, 0.5f);
            glow = Surface("Guardian Lights", Color.cyan, 0.15f);
            core = Surface("Exposed Weak Point", new Color(1f, 0.65f, 0.21f), 0.3f);
            Tint(core, new Color(1f, 0.65f, 0.21f), 1.5f);
            facet = BuildFacet();

            body = Joint("Articulated Body", transform, Vector3.zero);
            Plate("Chest", body, new Vector3(0.10f, 0.35f, 0f), new Vector3(0.98f, 0.84f, 0.73f), shell);
            Plate("Chest Armor", body, new Vector3(0.12f, 0.42f, -0.43f), new Vector3(0.85f, 0.68f, 0.30f), armor, 13f);
            Plate("Chest Seam", body, new Vector3(0.12f, 0.46f, -0.66f), new Vector3(0.63f, 0.075f, 0.025f), trim, 13f);
            Plate("Shoulder Brace", body, new Vector3(0.44f, 0.71f, 0f), new Vector3(0.59f, 0.39f, 0.75f), armor, 34f);
            Plate("Neck", body, new Vector3(-0.63f, 0.57f, 0f), new Vector3(0.77f, 0.54f, 0.47f), shell, -26f);
            head = Joint("Head", body, new Vector3(-0.97f, 0.79f, 0f));
            Plate("Face", head, new Vector3(-0.25f, 0f, 0f), new Vector3(0.74f, 0.46f, 0.51f), armor, 11f);
            Plate("Snout", head, new Vector3(-0.65f, -0.13f, 0f), new Vector3(0.48f, 0.25f, 0.38f), shell, 8f);
            Plate("Brow", head, new Vector3(-0.28f, 0.16f, -0.29f), new Vector3(0.50f, 0.19f, 0.18f), trim, 22f);
            Plate("Eye", head, new Vector3(-0.43f, 0.055f, -0.41f), new Vector3(0.15f, 0.073f, 0.05f), glow, 18f);
            jaw = Joint("Jaw", head, new Vector3(-0.03f, -0.19f, 0f));
            Plate("Jaw Armor", jaw, new Vector3(-0.53f, -0.05f, 0f), new Vector3(0.51f, 0.14f, 0.33f), armor, 10f);
            for (int i = 0; i < 3; i++)
                Plate("Fang", head, new Vector3(-0.59f - i * 0.14f, -0.25f, -0.19f),
                    new Vector3(0.13f, 0.065f, 0.045f), trim, 74f);

            for (int i = 0; i < tail.Length; i++)
            {
                float size = 1f - i * 0.115f;
                tail[i] = Joint($"Tail Joint {i + 1}", i == 0 ? body : tail[i - 1],
                    i == 0 ? new Vector3(0.69f, 0.30f, 0f) : Vector3.right * (0.57f - i * 0.042f));
                Plate("Tail Armor", tail[i], Vector3.zero, new Vector3(0.57f, 0.40f, 0.45f) * size, armor);
                Plate("Tail Inlay", tail[i], new Vector3(0f, 0.02f, -0.32f * size),
                    new Vector3(0.42f, 0.11f, 0.04f) * size, trim, 13f);
                Plate("Dorsal Blade", tail[i], new Vector3(0.06f, 0.26f * size, 0f),
                    new Vector3(0.28f, 0.14f, 0.10f) * size, trim, 56f);
            }

            for (int type = 0; type < crests.Length; type++)
            {
                crests[type] = Joint("Crest " + type, head, new Vector3(-0.05f, 0.25f, 0f));
                fins[type] = Joint("Fin " + type, body, new Vector3(0.46f, 0.59f, 0.24f));
            }

            for (int i = 0; i < 3; i++)
                Plate("Crown Tooth", crests[0], new Vector3(-0.20f + i * 0.22f, 0.24f + i * 0.05f, 0f),
                    new Vector3(0.38f, 0.13f, 0.15f), trim, 68f - i * 12f);
            Plate("Dorsal Shield", fins[0], new Vector3(0.31f, 0.26f, 0f), new Vector3(0.86f, 0.44f, 0.17f), armor, 31f);
            Plate("Shield Ridge", fins[0], new Vector3(0.42f, 0.53f, -0.10f), new Vector3(0.54f, 0.12f, 0.09f), trim, 26f);

            for (int side = -1; side <= 1; side += 2)
            {
                Plate("Swept Horn", crests[1], new Vector3(0.33f, 0.19f, side * 0.26f),
                    new Vector3(0.61f, 0.18f, 0.13f), trim, 29f);
                Plate("Horn Tip", crests[1], new Vector3(0.67f, 0.38f, side * 0.26f),
                    new Vector3(0.28f, 0.09f, 0.10f), armor, 47f);
            }
            Plate("Cleaver Fin", fins[1], new Vector3(0.54f, 0.58f, 0f), new Vector3(0.99f, 0.23f, 0.20f), trim, 43f);

            Plate("Winged Crown", crests[2], new Vector3(0.28f, 0.29f, 0f), new Vector3(0.72f, 0.16f, 0.22f), trim, 31f);
            for (int i = 0; i < 3; i++)
                Plate("Wing Blade", fins[2], new Vector3(0.38f + i * 0.21f, 0.59f - i * 0.16f, i * 0.11f),
                    new Vector3(1.01f - i * 0.13f, 0.18f, 0.11f), i == 1 ? trim : armor, 48f - i * 18f);

            exposedCore = Joint("Weak Point Light", transform, new Vector3(-0.68f, -0.12f, -0.66f));
            Plate("Core Bezel", exposedCore, Vector3.zero, new Vector3(0.41f, 0.41f, 0.15f), armor);
            Plate("Core Crystal", exposedCore, new Vector3(0f, 0f, -0.19f), new Vector3(0.20f, 0.26f, 0.10f), core);
            upperShutter = Joint("Upper Core Shutter", transform, new Vector3(-0.68f, 0.10f, -0.89f));
            lowerShutter = Joint("Lower Core Shutter", transform, new Vector3(-0.68f, -0.33f, -0.89f));
            Plate("Upper Armor Jaw", upperShutter, new Vector3(0f, -0.10f, 0f), new Vector3(0.39f, 0.17f, 0.13f), armor);
            Plate("Lower Armor Jaw", lowerShutter, new Vector3(0f, 0.10f, 0f), new Vector3(0.39f, 0.17f, 0.13f), armor);
            Plate("Core Seal", upperShutter, new Vector3(0f, -0.12f, -0.11f), new Vector3(0.24f, 0.026f, 0.027f), trim);
            swingMaterial = new Material(Shader.Find("Sprites/Default"));
            swingGlow = CreateSwingLine("Sweep glow", new[] { 0.5f, 1f, 0.07f });
            swingEdge = CreateSwingLine("Sweep edge", new[] { 0.64f, 1f, 0.04f });
            ShowGuardian(0);
        }

        public void ShowGuardian(int index)
        {
            int profile = Mathf.Clamp(index, 0, Palettes.Length - 1);
            int family = profile % crests.Length;
            Color accent = Palettes[profile];
            Tint(armor, Color.Lerp(new Color(0.11f, 0.17f, 0.23f), accent, 0.27f));
            Tint(trim, accent, 0.27f);
            Tint(glow, accent, 1.6f);

            for (int i = 0; i < crests.Length; i++)
            {
                crests[i].gameObject.SetActive(i == family);
                fins[i].gameObject.SetActive(i == family);
                fins[i].localScale = Vector3.one * (1f + profile / 3 * 0.16f);
            }
            body.localScale = Vector3.one * (1f + profile / 3 * 0.075f);
            body.localPosition = poseOffset = Vector3.zero;
            upperShutter.localRotation = lowerShutter.localRotation = Quaternion.identity;
            coreHitAt = float.NegativeInfinity;
            SetSweep(Vector3.zero, Color.clear, -1f, -1f);
            SetPose(true, 0f, false, false);
        }

        public void SetPose(bool lowSweep, float windup, bool attacking, bool vulnerable, bool betweenStrikes = false)
        {
            low = lowSweep;
            charge = windup;
            sweeping = attacking;
            exposed = vulnerable;
            recovering = betweenStrikes;
            exposedCore.gameObject.SetActive(vulnerable);
        }

        public void FlashCore(bool counter)
        {
            coreHitAt = Time.time;
            coreKick = counter ? 0.42f : 0.23f;
        }

        public void SetSweep(Vector3 playerHitPoint, Color tint, float approach, float impact)
        {
            strikeAt = playerHitPoint;
            swingColor = tint;
            approachProgress = approach;
            impactProgress = impact;
            swingEdge.enabled = swingGlow.enabled = approach >= 0f || impact >= 0f;
        }

        private void LateUpdate()
        {
            float t = Time.time;
            float direction = low ? -1f : 1f;
            float y = exposed ? -0.30f : recovering ? 0.03f : sweeping ? direction * 0.42f : direction * 0.40f * charge;
            float x = sweeping ? -0.64f : recovering ? 0.52f : exposed ? 0f : 0.40f * charge;
            Vector3 target = new Vector3(x, y + Mathf.Sin(t * 3.3f) * 0.09f, 0f);
            float ease = 1f - Mathf.Exp(-Time.deltaTime * 16f);
            poseOffset = Vector3.Lerp(poseOffset, target, ease);
            body.localPosition = poseOffset;
            Rotate(head, sweeping ? -direction * 24f : exposed ? 18f : recovering ? 10f : direction * 21f * charge, ease);
            Rotate(jaw, exposed ? 22f : sweeping ? 24f : recovering ? 3f : 7f + charge * 8f, ease);

            for (int i = 0; i < tail.Length; i++)
            {
                float ripple = Mathf.Sin(t * 4.2f - i * 0.68f) * (5f + i);
                float curl = low && !exposed && !recovering ? sweeping ? -17f + i * 7f : -22f * charge : 0f;
                Rotate(tail[i], ripple + curl, ease);
            }

            foreach (Transform fin in fins)
                Rotate(fin, low || recovering ? -14f : sweeping ? -47f : 45f * charge, ease);
            Rotate(upperShutter, exposed ? -32f : 0f, ease);
            Rotate(lowerShutter, exposed ? 39f : 0f, ease);
            upperShutter.localPosition = Vector3.Lerp(upperShutter.localPosition,
                new Vector3(-0.68f, exposed ? 0.27f : 0.10f, -0.89f), ease);
            lowerShutter.localPosition = Vector3.Lerp(lowerShutter.localPosition,
                new Vector3(-0.68f, exposed ? -0.49f : -0.33f, -0.89f), ease);

            if (exposed)
            {
                float hit = Mathf.Clamp01(1f - (t - coreHitAt) / 0.23f) * coreKick;
                exposedCore.localScale = Vector3.one * (1f + 0.075f * Mathf.Sin(t * 11f) + hit);
                exposedCore.localPosition = new Vector3(-0.68f + Mathf.Sin(t * 72f) * hit * 0.22f, -0.12f, -0.66f);
                Tint(core, new Color(1f, 0.65f, 0.21f), 1.5f + hit * 4f);
            }

            if (swingEdge.enabled)
                AnimateSweep();
        }

        private LineRenderer CreateSwingLine(string name, float[] profile)
        {
            var line = Joint(name, transform, Vector3.zero).gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 5;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, profile[0]), new Keyframe(0.24f, profile[1]), new Keyframe(1f, profile[2]));
            line.sharedMaterial = swingMaterial;
            line.numCapVertices = 3;
            line.numCornerVertices = 3;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.enabled = false;
            return line;
        }

        private void AnimateSweep()
        {
            bool impact = impactProgress >= 0f;
            Vector3 source = low ? tail[tail.Length - 1].position : head.position + new Vector3(-0.6f, 0.37f, 0f);
            source.z = strikeAt.z;
            Vector3 front = impact
                ? strikeAt + Vector3.left * (0.18f + impactProgress * 2.7f)
                : Vector3.Lerp(source, strikeAt, approachProgress);
            Vector3 back = impact
                ? strikeAt + Vector3.right * Mathf.Lerp(3.8f, 0.32f, impactProgress)
                : Vector3.Lerp(source, strikeAt, approachProgress * 0.68f);
            float width = low ? 0.25f : 0.40f;
            float opacity = impact ? Mathf.Lerp(0.97f, 0.37f, impactProgress) : Mathf.Lerp(0.36f, 0.88f, approachProgress);
            swingEdge.widthMultiplier = width * 0.44f;
            swingGlow.widthMultiplier = width * 1.82f;
            Color edge = Color.Lerp(swingColor, Color.white, 0.58f);
            swingEdge.startColor = new Color(edge.r, edge.g, edge.b, opacity);
            swingEdge.endColor = new Color(edge.r, edge.g, edge.b, opacity * 0.40f);
            swingGlow.startColor = new Color(swingColor.r, swingColor.g, swingColor.b, opacity * 0.54f);
            swingGlow.endColor = new Color(swingColor.r, swingColor.g, swingColor.b, opacity * 0.13f);
            for (int i = 0; i < swingEdge.positionCount; i++)
            {
                float position = i / (swingEdge.positionCount - 1f);
                Vector3 point = Vector3.Lerp(front, back, position);
                // 活跃的扫击贴着预警线掠过角色，弧度集中在离开角色判定区的尾部。
                point.y += Mathf.Pow(position, 2f) * Mathf.Sin(position * Mathf.PI) * (low ? -0.15f : 0.44f);
                swingEdge.SetPosition(i, point);
                swingGlow.SetPosition(i, point + Vector3.forward * 0.015f);
            }
        }

        private static void Rotate(Transform part, float degrees, float ease)
            => part.localRotation = Quaternion.Slerp(part.localRotation, Quaternion.Euler(0f, 0f, degrees), ease);

        private static Transform Joint(string name, Transform parent, Vector3 position)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = position;
            return joint;
        }

        private void Plate(string name, Transform parent, Vector3 position, Vector3 size, Material material, float angle = 0f)
        {
            Transform part = Joint(name, parent, position);
            part.localRotation = Quaternion.Euler(0f, 0f, angle);
            part.localScale = size;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = facet;
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Mesh BuildFacet()
        {
            Vector3 left = Vector3.left;
            Vector3 right = Vector3.right;
            Vector3[] ring =
            {
                Vector3.up, Vector3.back, Vector3.down, Vector3.forward
            };
            var vertices = new Vector3[24];
            var triangles = new int[24];
            for (int i = 0; i < ring.Length; i++)
            {
                int start = i * 6;
                Vector3 a = ring[i];
                Vector3 b = ring[(i + 1) % ring.Length];
                vertices[start] = left;
                vertices[start + 1] = a;
                vertices[start + 2] = b;
                vertices[start + 3] = right;
                vertices[start + 4] = b;
                vertices[start + 5] = a;
                for (int j = 0; j < 6; j++)
                    triangles[start + j] = start + j;
            }
            var mesh = new Mesh { name = "Guardian Armor Facet", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Material Surface(string name, Color color, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = name };
            material.SetFloat("_Smoothness", smoothness);
            Tint(material, color);
            return material;
        }

        private static void Tint(Material material, Color color, float emission = 0f)
        {
            material.color = color;
            if (emission <= 0f)
                return;
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * emission);
        }

        private void OnDestroy()
        {
            Destroy(facet);
            Destroy(armor);
            Destroy(shell);
            Destroy(trim);
            Destroy(glow);
            Destroy(core);
            Destroy(swingMaterial);
        }
    }
}
