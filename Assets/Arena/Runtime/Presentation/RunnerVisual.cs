using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 忍者版火柴人：浅色头身 + 墨色四肢 + 红围巾、青目镜。
    /// 四肢加粗并补上手脚，45 像素高度也能看清动作。
    /// </summary>
    public sealed class RunnerVisual : MonoBehaviour
    {
        private static readonly Color Skin = new Color(0.95f, 0.96f, 0.99f);
        private static readonly Color Ink = new Color(0.09f, 0.10f, 0.13f);
        private static readonly Color Glow = new Color(0.22f, 0.95f, 1f);
        private static readonly Color Scarf = new Color(0.96f, 0.34f, 0.20f);

        private Transform pivot;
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
            transform.localScale = Vector3.one * 1.12f;
            // 视觉整体下压，让脚底贴住墨线（碰撞胶囊比视觉低）。
            transform.localPosition = new Vector3(0f, -0.14f, 0f);

            // 四肢挂在没有缩放的 pivot 上，否则会被躯干的非等比缩放压成一条线。
            pivot = new GameObject("Pivot").transform;
            pivot.SetParent(transform, false);

            torso = Part("Torso", PrimitiveType.Capsule, new Vector3(0f, 0.30f, 0f),
                new Vector3(0.11f, 0.25f, 0.11f), Skin, pivot);

            head = Part("Head", PrimitiveType.Sphere, new Vector3(0.01f, 0.64f, 0f),
                new Vector3(0.28f, 0.30f, 0.28f), Skin, pivot);
            Part("Visor", PrimitiveType.Cube, new Vector3(0.13f, 0.65f, 0f),
                new Vector3(0.05f, 0.07f, 0.20f), Glow, head);
            Part("Hair", PrimitiveType.Cube, new Vector3(-0.05f, 0.80f, 0f),
                new Vector3(0.20f, 0.07f, 0.16f), Ink, head);

            frontArm = Limb("Front arm", new Vector3(0.01f, 0.48f, 0.09f), 0.058f, 0.46f, 40f);
            backArm = Limb("Back arm", new Vector3(0.01f, 0.48f, -0.09f), 0.058f, 0.46f, -58f);
            frontLeg = Limb("Front leg", new Vector3(0f, 0.06f, 0.075f), 0.066f, 0.62f, -22f);
            backLeg = Limb("Back leg", new Vector3(0f, 0.06f, -0.075f), 0.066f, 0.62f, 26f);

            scarfSegments = new Transform[3];
            for (int i = 0; i < scarfSegments.Length; i++)
            {
                scarfSegments[i] = Part($"Scarf {i + 1}", PrimitiveType.Cube,
                    new Vector3(-0.14f - i * 0.12f, 0.56f + i * 0.02f, 0f),
                    new Vector3(0.14f, 0.08f, 0.09f), Scarf, pivot);
            }
        }

        private Transform Limb(string name, Vector3 anchor, float radius, float length, float angle)
        {
            var root = new GameObject(name).transform;
            root.SetParent(pivot, false);
            root.localPosition = anchor;
            root.localRotation = Quaternion.Euler(0f, 0f, angle);

            var mesh = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            mesh.name = name + " mesh";
            Object.Destroy(mesh.GetComponent<Collider>());
            mesh.transform.SetParent(root, false);
            mesh.transform.localPosition = new Vector3(0f, -length * 0.5f, 0f);
            mesh.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
            Paint(mesh, Ink);

            // 手 / 脚：让末端有个明确的形状，远看也知道四肢朝哪。
            var end = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            end.name = name + " end";
            Object.Destroy(end.GetComponent<Collider>());
            end.transform.SetParent(root, false);
            end.transform.localPosition = new Vector3(0f, -length, 0f);
            end.transform.localScale = Vector3.one * (radius * 2.6f);
            Paint(end, Ink);
            return root;
        }

        private Transform Part(string name, PrimitiveType type, Vector3 position, Vector3 scale,
            Color color, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.localPosition = position;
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
                material.SetFloat("_Smoothness", 0.2f);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", 0f);
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        private void LateUpdate()
        {
            bool running = controller != null && controller.Phase == RunnerController.RunPhase.Running;
            float speed = running ? (controller.IsSliding ? 4f : 12f) : 2.4f;
            cycle += Time.deltaTime * speed;

            float swing = Mathf.Sin(cycle) * (running ? 32f : 9f);
            if (frontLeg != null)
                frontLeg.localRotation = Quaternion.Euler(0f, 0f, -22f - swing);
            if (backLeg != null)
                backLeg.localRotation = Quaternion.Euler(0f, 0f, 26f + swing);
            if (frontArm != null)
                frontArm.localRotation = Quaternion.Euler(0f, 0f, 40f + swing * 0.95f);
            if (backArm != null)
                backArm.localRotation = Quaternion.Euler(0f, 0f, -58f - swing * 0.95f);

            lean = Mathf.Lerp(lean, running ? -10f : 0f, 1f - Mathf.Exp(-6f * Time.deltaTime));
            if (pivot != null)
                pivot.localRotation = Quaternion.Euler(0f, 0f, lean);

            if (scarfSegments != null)
            {
                for (int i = 0; i < scarfSegments.Length; i++)
                {
                    float wave = Mathf.Sin(cycle * 1.6f - i * 0.6f) * (running ? 10f : 3f);
                    scarfSegments[i].localRotation = Quaternion.Euler(0f, 0f, 10f + i * 7f + wave);
                }
            }
        }
    }
}
