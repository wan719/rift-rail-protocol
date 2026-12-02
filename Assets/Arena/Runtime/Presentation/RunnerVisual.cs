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
        private float slideBlend;
        private float slideTime;

        // 滑铲：入铲 0.07 秒、收势 0.10 秒；整体后仰和下沉都按这个权重插值，避免两处叠加。
        private const float SlideEnterTime = 0.07f;
        private const float SlideExitTime = 0.10f;
        private const float SlideTilt = 38f;
        private const float SlideDrop = 0.265f;
        private const float SlideTorsoLean = 6f;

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
            if (controller == null)
                return;

            bool running = controller.Phase == RunnerController.RunPhase.Running;
            bool sliding = running && controller.IsSliding;
            bool grounded = !running || controller.IsGrounded;
            bool airborne = running && !grounded;

            float dt = Time.deltaTime;
            float speed = running ? (sliding ? 3f : 13f) : 2.2f;
            cycle += dt * speed;

            // 滑铲完全由 IsSliding 驱动：前 0.07 秒压下去，最后 0.10 秒收势，中间贴地保持。
            // 滑出断轨（不在地面）时权重直接归零，交给空中姿势。
            float slideTarget = 0f;
            if (sliding && grounded)
            {
                float enter = controller.SlideElapsed / SlideEnterTime;
                float exit = controller.SlideTimeRemaining / SlideExitTime;
                slideTarget = Mathf.Clamp01(Mathf.Min(enter, exit));
            }

            float rate = slideTarget > slideBlend ? 1f / SlideEnterTime : 1f / SlideExitTime;
            slideBlend = running ? Mathf.MoveTowards(slideBlend, slideTarget, rate * dt) : 0f;
            slideTime += dt;

            bool onRope = running && controller.IsOnRope;
            float ropeUnder = onRope ? controller.RopeUnderBlend : 0f;

            Pose pose;
            float slideEase = 0f;
            float headEase = 0f;
            float pivotTilt = 0f;
            float pivotDrop = 0f;
            float pivotLift = 0f;
            float pivotRoll = 0f;
            float torsoExtra = 0f;

            if (onRope)
            {
                // 绳上侧照常跑；翻到绳下侧时整体倒转 180°，脚勾住绳面、人往下垂。
                pose = Pose.Lerp(RunPose(running), HangPose(), ropeUnder);
                pivotRoll = 180f * ropeUnder;
                pivotLift = 0.16f * ropeUnder;
            }
            else if (slideBlend > 0.001f)
            {
                slideEase = Mathf.SmoothStep(0f, 1f, slideBlend);

                // 收势时先收前腿、再抬髋：腿的权重落得更快，后仰和下沉稍慢回正。
                float legEase = slideEase;
                float bodyEase = slideEase;
                if (slideTarget < slideBlend)
                {
                    legEase = Mathf.SmoothStep(0f, 1f, Mathf.Sqrt(slideBlend));
                    bodyEase = slideEase * slideEase;
                }

                Pose from = airborne ? AirPose() : RunPose(running);
                pose = Pose.Lerp(from, SlidePose(slideTime), legEase);
                pivotTilt = SlideTilt * bodyEase;
                pivotDrop = -SlideDrop * bodyEase;
                torsoExtra = SlideTorsoLean * bodyEase;
                headEase = bodyEase;
            }
            else if (airborne)
            {
                pose = AirPose();
            }
            else
            {
                pose = RunPose(running);
            }

            Apply(pose);

            float targetLean = (running ? -18f : 0f) + torsoExtra;
            lean = Mathf.Lerp(lean, targetLean, 1f - Mathf.Exp(-9f * dt));
            float targetBob = running && !airborne && slideBlend <= 0.001f
                ? Mathf.Abs(Mathf.Sin(cycle)) * 0.035f
                : 0f;
            bob = Mathf.Lerp(bob, targetBob, 1f - Mathf.Exp(-12f * dt));

            if (pivot != null)
            {
                pivot.localPosition = new Vector3(0f, bob + pivotDrop + pivotLift, 0f);
                pivot.localRotation = Quaternion.Euler(0f, 0f, pivotTilt + pivotRoll);
            }

            if (torso != null)
                torso.localRotation = Quaternion.Euler(0f, 0f, lean);

            // 头是 pivot 的子节点，要反向抵消后仰，才能保持朝前看。
            float headTilt = Mathf.Lerp(running ? 10f : 0f, 6f - SlideTilt, headEase);
            headTilt = Mathf.Lerp(headTilt, 0f, ropeUnder);
            if (head != null)
                head.localRotation = Quaternion.Euler(0f, 0f, headTilt);

            if (scarfSegments != null)
            {
                float waveSpeed = running ? 1.9f : 1.1f;
                float waveAmp = Mathf.Lerp(running ? 12f : 4f, 5f, slideEase);
                float lift = Mathf.Lerp(running ? (airborne ? 18f : 8f) : 0f, -28f, slideEase);
                for (int i = 0; i < scarfSegments.Length; i++)
                {
                    float wave = Mathf.Sin(cycle * waveSpeed - i * 0.7f) * waveAmp;
                    scarfSegments[i].localRotation = Quaternion.Euler(lift, 0f, 12f + i * 8f + wave);
                }
            }
        }

        /// <summary>一组关节角度。滑铲就是把跑步姿势和滑行姿势按权重混起来。</summary>
        private struct Pose
        {
            public float FrontHip;
            public float BackHip;
            public float FrontKnee;
            public float BackKnee;
            public float FrontShoulder;
            public float BackShoulder;
            public float FrontElbow;
            public float BackElbow;

            public static Pose Lerp(Pose a, Pose b, float t)
            {
                return new Pose
                {
                    FrontHip = Mathf.Lerp(a.FrontHip, b.FrontHip, t),
                    BackHip = Mathf.Lerp(a.BackHip, b.BackHip, t),
                    FrontKnee = Mathf.Lerp(a.FrontKnee, b.FrontKnee, t),
                    BackKnee = Mathf.Lerp(a.BackKnee, b.BackKnee, t),
                    FrontShoulder = Mathf.Lerp(a.FrontShoulder, b.FrontShoulder, t),
                    BackShoulder = Mathf.Lerp(a.BackShoulder, b.BackShoulder, t),
                    FrontElbow = Mathf.Lerp(a.FrontElbow, b.FrontElbow, t),
                    BackElbow = Mathf.Lerp(a.BackElbow, b.BackElbow, t),
                };
            }
        }

        private void Apply(Pose pose)
        {
            Set(frontHip, pose.FrontHip);
            Set(backHip, pose.BackHip);
            Set(frontKnee, pose.FrontKnee);
            Set(backKnee, pose.BackKnee);
            Set(frontShoulder, pose.FrontShoulder);
            Set(backShoulder, pose.BackShoulder);
            Set(frontElbow, pose.FrontElbow);
            Set(backElbow, pose.BackElbow);
        }

        // 约定：绕 Z 正角 = 肢体末端朝 +X（前进方向）摆。
        // 腿：髋正角向前跨，膝盖负角把小腿收向身后；臂：肩正角向前，手肘正角把前臂收向胸前。
        private Pose RunPose(bool running)
        {
            float s = Mathf.Sin(cycle) * (running ? 1f : 0.08f);
            float frontHipAngle = 18f + s * 32f;
            float backHipAngle = -18f - s * 32f;

            // 同侧手臂与腿反相：腿在前时手臂在后。
            return new Pose
            {
                FrontHip = frontHipAngle,
                BackHip = backHipAngle,
                FrontKnee = -KneeBend(frontHipAngle),
                BackKnee = -KneeBend(backHipAngle),
                FrontShoulder = -16f - s * 30f,
                BackShoulder = 16f + s * 30f,
                FrontElbow = 68f + Mathf.Max(0f, -s) * 14f,
                BackElbow = 74f + Mathf.Max(0f, s) * 14f,
            };
        }

        private static Pose AirPose()
        {
            return new Pose
            {
                FrontHip = 46f,
                BackHip = 26f,
                FrontKnee = -78f,
                BackKnee = -62f,
                FrontShoulder = -34f,
                BackShoulder = 28f,
                FrontElbow = 62f,
                BackElbow = 70f,
            };
        }

        /// <summary>倒挂在绳下侧：整体先转 180°，腿朝绳面、手臂自然垂着。</summary>
        private static Pose HangPose()
        {
            return new Pose
            {
                FrontHip = 8f,
                BackHip = -12f,
                FrontKnee = -24f,
                BackKnee = -40f,
                FrontShoulder = 126f,
                BackShoulder = 102f,
                FrontElbow = 44f,
                BackElbow = 58f,
            };
        }

        /// <summary>贴地滑行：前腿沿前进方向伸出，后腿收在身侧，双臂不对称，只留很小的起伏。</summary>
        private static Pose SlidePose(float time)
        {
            float sway = Mathf.Sin(time * 5.2f) * 1.4f;
            return new Pose
            {
                FrontHip = 28f + sway,
                BackHip = -10f - sway,
                FrontKnee = -6f - sway * 0.5f,
                BackKnee = -120f,
                FrontShoulder = 26f + sway,
                BackShoulder = -44f - sway * 0.6f,
                FrontElbow = 20f,
                BackElbow = 50f,
            };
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
