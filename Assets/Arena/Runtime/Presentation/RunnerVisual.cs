using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 忍者火柴人：浅色头身 + 墨色四肢，四肢是两节（大腿/小腿、上臂/前臂），
    /// 跑步时膝盖和手肘会弯，起跳收腿、滑铲后仰、待机轻微呼吸。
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
        private Transform frontHip, frontKnee, backHip, backKnee;
        private Transform frontShoulder, frontElbow, backShoulder, backElbow;
        private Transform[] scarfSegments;
        private RunnerController controller;
        private float cycle;
        private float lean;
        private float bob;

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
            // 面罩做宽一点、贴在脸的正面，远看也能看出朝向 +X（前进方向）。
            Part("Visor", PrimitiveType.Cube, new Vector3(0.145f, 0.635f, 0f),
                new Vector3(0.06f, 0.09f, 0.24f), Glow, head);
            Part("Face", PrimitiveType.Cube, new Vector3(0.10f, 0.60f, 0f),
                new Vector3(0.10f, 0.10f, 0.20f), Skin, head);
            Part("Hair", PrimitiveType.Cube, new Vector3(-0.06f, 0.795f, 0f),
                new Vector3(0.20f, 0.05f, 0.17f), Ink, head);
            Part("Ponytail", PrimitiveType.Cube, new Vector3(-0.17f, 0.70f, 0f),
                new Vector3(0.16f, 0.07f, 0.09f), Ink, head);

            frontShoulder = Chain("Front arm", pivot, new Vector3(0.01f, 0.50f, 0.10f),
                0.24f, 0.22f, 0.052f, out frontElbow);
            backShoulder = Chain("Back arm", pivot, new Vector3(0.01f, 0.50f, -0.10f),
                0.24f, 0.22f, 0.052f, out backElbow);
            frontHip = Chain("Front leg", pivot, new Vector3(0f, 0.05f, 0.075f),
                0.30f, 0.30f, 0.062f, out frontKnee);
            backHip = Chain("Back leg", pivot, new Vector3(0f, 0.05f, -0.075f),
                0.30f, 0.30f, 0.062f, out backKnee);

            scarfSegments = new Transform[4];
            for (int i = 0; i < scarfSegments.Length; i++)
            {
                scarfSegments[i] = Part($"Scarf {i + 1}", PrimitiveType.Cube,
                    new Vector3(-0.13f - i * 0.11f, 0.56f + i * 0.015f, 0f),
                    new Vector3(0.13f, 0.075f, 0.085f), Scarf, pivot);
            }
        }

        /// <summary>两节肢体：根（髋/肩）→ 中段（膝/肘）→ 末端（脚/手）。</summary>
        private Transform Chain(string name, Transform parent, Vector3 anchor,
            float upperLength, float lowerLength, float radius, out Transform joint)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = anchor;

            Segment(root, upperLength, radius, name + " upper");

            joint = new GameObject(name + " joint").transform;
            joint.SetParent(root, false);
            joint.localPosition = new Vector3(0f, -upperLength, 0f);
            Segment(joint, lowerLength, radius * 0.88f, name + " lower");

            var end = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            end.name = name + " end";
            Object.Destroy(end.GetComponent<Collider>());
            end.transform.SetParent(joint, false);
            end.transform.localPosition = new Vector3(0f, -lowerLength, 0f);
            end.transform.localScale = Vector3.one * (radius * 2.5f);
            Paint(end, Ink);
            return root;
        }

        private void Segment(Transform parent, float length, float radius, string name)
        {
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            mesh.name = name;
            Object.Destroy(mesh.GetComponent<Collider>());
            mesh.transform.SetParent(parent, false);
            mesh.transform.localPosition = new Vector3(0f, -length * 0.5f, 0f);
            mesh.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
            Paint(mesh, Ink);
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
            bool sliding = running && controller.IsSliding;
            bool airborne = running && !controller.IsGrounded && !sliding;

            float speed = running ? (sliding ? 3f : 13f) : 2.2f;
            cycle += Time.deltaTime * speed;

            if (airborne)
            {
                PoseAir();
            }
            else if (sliding)
            {
                PoseSlide();
            }
            else
            {
                PoseRunOrIdle(running);
            }

            float targetLean = sliding ? 26f : running ? -18f : 0f;
            lean = Mathf.Lerp(lean, targetLean, 1f - Mathf.Exp(-9f * Time.deltaTime));
            float targetBob = running && !airborne && !sliding
                ? Mathf.Abs(Mathf.Sin(cycle)) * 0.035f
                : 0f;
            bob = Mathf.Lerp(bob, targetBob, 1f - Mathf.Exp(-12f * Time.deltaTime));

            if (pivot != null)
                pivot.localPosition = new Vector3(0f, bob, 0f);
            if (torso != null)
                torso.localRotation = Quaternion.Euler(0f, 0f, lean);

            float headTilt = sliding ? 18f : running ? 10f : 0f;
            if (head != null)
                head.localRotation = Quaternion.Euler(0f, 0f, headTilt);

            if (scarfSegments != null)
            {
                float waveSpeed = running ? 1.9f : 1.1f;
                for (int i = 0; i < scarfSegments.Length; i++)
                {
                    float wave = Mathf.Sin(cycle * waveSpeed - i * 0.7f) * (running ? 12f : 4f);
                    float lift = sliding ? -14f : running ? (airborne ? 18f : 8f) : 0f;
                    scarfSegments[i].localRotation = Quaternion.Euler(lift, 0f, 12f + i * 8f + wave);
                }
            }
        }

        // 约定：绕 Z 正角 = 肢体末端朝 +X（前进方向）摆。
        // 腿：髋正角向前跨，膝盖负角把小腿收向身后；臂：肩正角向前，手肘正角把前臂收向胸前。
        private void PoseRunOrIdle(bool running)
        {
            float s = Mathf.Sin(cycle) * (running ? 1f : 0.08f);

            float frontHipAngle = 18f + s * 32f;
            float backHipAngle = -18f - s * 32f;
            Set(frontHip, frontHipAngle);
            Set(backHip, backHipAngle);
            Set(frontKnee, -KneeBend(frontHipAngle));
            Set(backKnee, -KneeBend(backHipAngle));

            // 同侧手臂与腿反相：腿在前时手臂在后。
            Set(frontShoulder, -16f - s * 30f);
            Set(backShoulder, 16f + s * 30f);
            Set(frontElbow, 68f + Mathf.Max(0f, -s) * 14f);
            Set(backElbow, 74f + Mathf.Max(0f, s) * 14f);
        }

        private void PoseAir()
        {
            Set(frontHip, 46f);
            Set(backHip, 26f);
            Set(frontKnee, -78f);
            Set(backKnee, -62f);
            Set(frontShoulder, -34f);
            Set(backShoulder, 28f);
            Set(frontElbow, 62f);
            Set(backElbow, 70f);
        }

        private void PoseSlide()
        {
            Set(frontHip, 66f);
            Set(backHip, 52f);
            Set(frontKnee, -18f);
            Set(backKnee, -26f);
            Set(frontShoulder, -40f);
            Set(backShoulder, -54f);
            Set(frontElbow, 40f);
            Set(backElbow, 46f);
        }

        private static float KneeBend(float hipAngle)
        {
            // 腿越靠后，小腿收得越多（脚后跟抬向臀部）。
            return 6f + Mathf.Max(0f, -hipAngle) * 1.35f;
        }

        private static void Set(Transform part, float angle)
        {
            if (part != null)
                part.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
