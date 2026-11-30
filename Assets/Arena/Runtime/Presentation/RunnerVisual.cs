using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 用 primitive 拼的跑者：深色紧身衣、青色目镜、红围巾。
    /// 尺寸对齐 1.6 米胶囊，脚底在 -0.8、头顶在 +0.8，挂在原 Visuals 下面，
    /// 这样挤压/翻转仍由 RunnerController 驱动，四肢摆动由这里补。
    /// </summary>
    public sealed class RunnerVisual : MonoBehaviour
    {
        private static readonly Color Suit = new Color(0.66f, 0.70f, 0.77f);
        private static readonly Color Plate = new Color(0.20f, 0.23f, 0.29f);
        private static readonly Color Glow = new Color(0.22f, 0.95f, 1f);
        private static readonly Color Scarf = new Color(0.94f, 0.34f, 0.20f);

        private Transform torso;
        private Transform head;
        private Transform frontArm;
        private Transform backArm;
        private Transform frontLeg;
        private Transform backLeg;
        private Transform[] scarfSegments;
        private RunnerController controller;
        private float cycle;
        private float lean;

        public static void Attach(Transform root)
        {
            if (Application.isBatchMode || root == null)
                return;
            if (root.GetComponentInChildren<RunnerVisual>(true) != null)
                return;

            Renderer[] oldParts = root.GetComponentsInChildren<Renderer>(true);
            var body = new GameObject("Body");
            body.transform.SetParent(root, false);
            var visual = body.AddComponent<RunnerVisual>();
            visual.Build();
            foreach (Renderer part in oldParts)
                if (part != null && part.transform.IsChildOf(root) && !part.transform.IsChildOf(body.transform))
                    part.enabled = false;
        }

        private void Build()
        {
            controller = GetComponentInParent<RunnerController>();
            // 视觉上放大 12%，让 45 像素高的角色也能看出是人形；碰撞体仍是 1.6 米胶囊。
            transform.localScale = Vector3.one * 1.12f;

            torso = Part("Torso", PrimitiveType.Cube, new Vector3(0f, 0.28f, 0f),
                new Vector3(0.36f, 0.44f, 0.24f), Suit, Vector3.zero);
            Part("Chest plate", PrimitiveType.Cube, new Vector3(0.03f, 0.34f, 0f),
                new Vector3(0.30f, 0.20f, 0.26f), Plate, Vector3.zero, torso);

            head = Part("Head", PrimitiveType.Sphere, new Vector3(0.02f, 0.62f, 0f),
                new Vector3(0.26f, 0.28f, 0.26f), Suit, Vector3.zero);
            Part("Visor", PrimitiveType.Cube, new Vector3(0.12f, 0.63f, 0f),
                new Vector3(0.05f, 0.07f, 0.19f), Glow, Vector3.zero, head);
            Part("Hood", PrimitiveType.Cube, new Vector3(-0.06f, 0.70f, 0f),
                new Vector3(0.16f, 0.10f, 0.22f), Plate, Vector3.zero, head);

            Part("Chest strip", PrimitiveType.Cube, new Vector3(0.16f, 0.36f, 0f),
                new Vector3(0.04f, 0.05f, 0.24f), Glow, Vector3.zero, torso);
            Part("Hips", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0f),
                new Vector3(0.30f, 0.16f, 0.22f), Plate, Vector3.zero, torso);

            frontArm = Limb("Front arm", new Vector3(0.02f, 0.44f, 0.17f), 0.095f, 0.46f, Suit, 34f);
            backArm = Limb("Back arm", new Vector3(0.02f, 0.44f, -0.17f), 0.095f, 0.46f, Suit, -52f);
            frontLeg = Limb("Front leg", new Vector3(0f, -0.10f, 0.10f), 0.11f, 0.60f, Suit, -26f);
            backLeg = Limb("Back leg", new Vector3(0f, -0.10f, -0.10f), 0.11f, 0.60f, Suit, 30f);

            Part("Boot front", PrimitiveType.Cube, new Vector3(0.04f, -0.74f, 0.14f),
                new Vector3(0.18f, 0.10f, 0.14f), Plate, Vector3.zero, torso);
            Part("Boot back", PrimitiveType.Cube, new Vector3(0.02f, -0.74f, -0.10f),
                new Vector3(0.18f, 0.10f, 0.14f), Plate, new Vector3(0f, 0f, 0f), torso);

            scarfSegments = new Transform[3];
            for (int i = 0; i < scarfSegments.Length; i++)
            {
                float x = -0.20f - i * 0.13f;
                scarfSegments[i] = Part($"Scarf {i + 1}", PrimitiveType.Cube,
                    new Vector3(x, 0.50f + i * 0.02f, 0f),
                    new Vector3(0.16f, 0.09f, 0.11f), Scarf, new Vector3(0f, 0f, 8f + i * 6f), torso);
            }
        }

        private Transform Limb(string name, Vector3 pivot, float radius, float length, Color color, float angle)
        {
            var root = new GameObject(name).transform;
            root.SetParent(torso, false);
            root.localPosition = pivot;
            root.localRotation = Quaternion.Euler(0f, 0f, angle);

            var mesh = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            mesh.name = name + " mesh";
            Object.Destroy(mesh.GetComponent<Collider>());
            mesh.transform.SetParent(root, false);
            mesh.transform.localPosition = new Vector3(0f, -length * 0.5f, 0f);
            mesh.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
            Paint(mesh, color);
            return root;
        }

        private Transform Part(string name, PrimitiveType type, Vector3 position, Vector3 scale,
            Color color, Vector3 euler, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            Paint(go, color);
            return go.transform;
        }

        private static void Paint(GameObject go, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            var material = new Material(shader) { name = go.name, color = color };
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 0.18f);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", 0.1f);
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        private void LateUpdate()
        {
            bool running = controller != null && controller.Phase == RunnerController.RunPhase.Running;
            float speed = running ? (controller.IsSliding ? 4f : 12f) : 2.4f;
            cycle += Time.deltaTime * speed;

            float swing = Mathf.Sin(cycle) * (running ? 26f : 8f);
            if (frontLeg != null)
                frontLeg.localRotation = Quaternion.Euler(0f, 0f, -26f - swing);
            if (backLeg != null)
                backLeg.localRotation = Quaternion.Euler(0f, 0f, 30f + swing);
            if (frontArm != null)
                frontArm.localRotation = Quaternion.Euler(0f, 0f, 34f + swing * 0.8f);
            if (backArm != null)
                backArm.localRotation = Quaternion.Euler(0f, 0f, -52f - swing * 0.8f);

            lean = Mathf.Lerp(lean, running ? -12f : 0f, 1f - Mathf.Exp(-6f * Time.deltaTime));
            if (torso != null)
                torso.localRotation = Quaternion.Euler(0f, 0f, lean);

            if (scarfSegments != null)
            {
                for (int i = 0; i < scarfSegments.Length; i++)
                {
                    float wave = Mathf.Sin(cycle * 1.6f - i * 0.6f) * (running ? 9f : 3f);
                    scarfSegments[i].localRotation = Quaternion.Euler(0f, 0f, 10f + i * 6f + wave);
                }
            }
        }
    }
}
