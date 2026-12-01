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
            Part("Visor", PrimitiveType.Cube, new Vector3(0.13f, 0.65f, 0f),
                new Vector3(0.05f, 0.07f, 0.20f), Glow, head);
            Part("Hair", PrimitiveType.Cube, new Vector3(-0.05f, 0.80f, 0f),
                new Vector3(0.20f, 0.07f, 0.16f), Ink, head);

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

            float targetLean = sliding ? 26f : running ? -11f : 0f;
            lean = Mathf.Lerp(lean, targetLean, 1f - Mathf.Exp(-9f * Time.deltaTime));
            float targetBob = running && !airborne && !sliding
                ? Mathf.Abs(Mathf.Sin(cycle)) * 0.035f
                : 0f;
            bob = Mathf.Lerp(bob, targetBob, 1f - Mathf.Exp(-12f * Time.deltaTime));

            if (pivot != null)
                pivot.localPosition = new Vector3(0f, bob, 0f);
            if (torso != null)
                torso.localRotation = Quaternion.Euler(0f, 0f, lean);

            float headTilt = sliding ? 18f : running ? 6f : 0f;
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

        private void PoseRunOrIdle(bool running)
        {
            float swing = Mathf.Sin(cycle) * (running ? 34f : 3f);
            float bobPhase = Mathf.Cos(cycle);

            Set(frontHip, -18f - swing);
            Set(backHip, 20f + swing);
            Set(frontKnee, KneeBend(swing, true));
            Set(backKnee, KneeBend(swing, false));

            Set(frontShoulder, 30f + swing * 0.8f);
            Set(backShoulder, -40f - swing * 0.8f);
            Set(frontElbow, -55f - bobPhase * 8f);
            Set(backElbow, -65f + bobPhase * 8f);
        }

        private void PoseAir()
        {
            Set(frontHip, -52f);
            Set(backHip, 14f);
            Set(frontKnee, 72f);
            Set(backKnee, 38f);
            Set(frontShoulder, 62f);
            Set(backShoulder, -78f);
            Set(frontElbow, -48f);
            Set(backElbow, -52f);
        }

        private void PoseSlide()
        {
            Set(frontHip, -74f);
            Set(backHip, -58f);
            Set(frontKnee, 26f);
            Set(backKnee, 40f);
            Set(frontShoulder, -46f);
            Set(backShoulder, -62f);
            Set(frontElbow, -40f);
            Set(backElbow, -45f);
        }

        private static float KneeBend(float swing, bool front)
        {
            // 腿向后摆时收小腿；向前跨时几乎伸直。
            float back = front ? Mathf.Max(0f, -swing) : Mathf.Max(0f, swing);
            return 8f + back * 1.6f;
        }

        private static void Set(Transform part, float angle)
        {
            if (part != null)
                part.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
