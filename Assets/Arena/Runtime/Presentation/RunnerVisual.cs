using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 火柴人跑者：头 + 一根躯干 + 四条肢体 + 围巾，全部用高亮浅色，
    /// 在 45 像素高度也能一眼看清手脚。尺寸对齐 1.6 米胶囊，挂在原 Visuals 下。
    /// </summary>
    public sealed class RunnerVisual : MonoBehaviour
    {
        private static readonly Color Stick = new Color(0.93f, 0.95f, 0.99f);
        private static readonly Color Glow = new Color(0.22f, 0.95f, 1f);
        private static readonly Color Scarf = new Color(0.96f, 0.34f, 0.20f);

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

            torso = Part("Torso", PrimitiveType.Capsule, new Vector3(0f, 0.30f, 0f),
                new Vector3(0.075f, 0.26f, 0.075f), Stick);

            head = Part("Head", PrimitiveType.Sphere, new Vector3(0.01f, 0.63f, 0f),
                new Vector3(0.26f, 0.28f, 0.26f), Stick);
            Part("Visor", PrimitiveType.Cube, new Vector3(0.12f, 0.64f, 0f),
                new Vector3(0.05f, 0.07f, 0.19f), Glow, head);

            frontArm = Limb("Front arm", new Vector3(0.01f, 0.50f, 0.07f), 0.034f, 0.44f, 38f);
            backArm = Limb("Back arm", new Vector3(0.01f, 0.50f, -0.07f), 0.034f, 0.44f, -56f);
            frontLeg = Limb("Front leg", new Vector3(0f, 0.02f, 0.06f), 0.038f, 0.66f, -24f);
            backLeg = Limb("Back leg", new Vector3(0f, 0.02f, -0.06f), 0.038f, 0.66f, 28f);

            scarfSegments = new Transform[3];
            for (int i = 0; i < scarfSegments.Length; i++)
            {
                scarfSegments[i] = Part($"Scarf {i + 1}", PrimitiveType.Cube,
                    new Vector3(-0.13f - i * 0.11f, 0.56f + i * 0.02f, 0f),
                    new Vector3(0.13f, 0.07f, 0.08f), Scarf, torso);
            }
        }

        private Transform Limb(string name, Vector3 pivot, float radius, float length, float angle)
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
            Paint(mesh, Stick);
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

            float swing = Mathf.Sin(cycle) * (running ? 28f : 9f);
            if (frontLeg != null)
                frontLeg.localRotation = Quaternion.Euler(0f, 0f, -24f - swing);
            if (backLeg != null)
                backLeg.localRotation = Quaternion.Euler(0f, 0f, 28f + swing);
            if (frontArm != null)
                frontArm.localRotation = Quaternion.Euler(0f, 0f, 38f + swing * 0.9f);
            if (backArm != null)
                backArm.localRotation = Quaternion.Euler(0f, 0f, -56f - swing * 0.9f);

            lean = Mathf.Lerp(lean, running ? -10f : 0f, 1f - Mathf.Exp(-6f * Time.deltaTime));
            if (torso != null)
                torso.localRotation = Quaternion.Euler(0f, 0f, lean);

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
