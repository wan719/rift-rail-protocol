using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 跑图角色：glTF 模型 + 骨骼动画。
    /// 跑、站和翻滚用模型自带动画，其余动作叠加骨骼姿势。
    /// </summary>
    public sealed class ModelRunnerView : MonoBehaviour
    {
        private RunnerController controller;
        private Transform pivot;
        private Transform model;
        private GameObject legacyRoot;
        private CharacterRig rig;
        private string characterId;
        private float squash;
        private float clipTime;
        private float airWeight;
        private float ropeTurn;
        private float ropePoseWeight;
        private float ropeCadence;
        private Vector3 ropeOffset;
        private float tuckScale;
        private float balanceScale;
        private float flipCadence;

        private AnimationClip runClip;
        private AnimationClip idleClip;
        private AnimationClip rollClip;
        private AnimationClip current;

        /// <summary>调试用：强制某个动作状态，方便截图检查姿势。</summary>
        public string DebugState;
        public float DebugFlipProgress = 0.5f;

        public void Initialize(RunnerController owner, string characterId)
        {
            controller = owner;
            if (controller == null)
                return;
            ApplyCharacter(characterId);
        }

        private void ApplyCharacter(string id)
        {
            var profile = CharacterModels.Get(id);
            var prefab = Resources.Load<GameObject>(profile.ResourcePath);
            if (prefab == null)
            {
                Debug.LogWarning("[ModelRunnerView] 找不到模型: " + profile.ResourcePath);
                return;
            }

            if (pivot == null)
            {
                pivot = new GameObject("Model Pivot").transform;
                pivot.SetParent(transform, false);
                pivot.localPosition = new Vector3(0f, -0.8f, 0f);
            }

            if (model != null)
                Destroy(model.gameObject);

            var instance = Instantiate(prefab, pivot);
            instance.name = "Model";
            instance.SetActive(true);
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = true;

            instance.transform.localPosition = new Vector3(0f, profile.Lift, 0f);
            instance.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            instance.transform.localScale *= profile.Scale;
            model = instance.transform;
            rig = CharacterRig.Build(instance);

            characterId = id;
            (tuckScale, balanceScale, flipCadence, ropeCadence) = id switch
            {
                "ying" => (1f, 0.78f, 0.9f, 2.35f),
                "lan" => (0.64f, 1.15f, 1.1f, 1.65f),
                _ => (0.82f, 1f, 1f, 2f)
            };
            runClip = CharacterModels.FindClip(profile.ResourcePath, "Run", "Walk");
            idleClip = CharacterModels.FindClip(profile.ResourcePath, "Idle");
            rollClip = CharacterModels.FindClip(profile.ResourcePath, "Roll");
            current = null;
            clipTime = 0f;
        }

        private void LateUpdate()
        {
            if (controller == null || pivot == null || model == null)
                return;
            if (CharacterModels.ActiveId != characterId)
                ApplyCharacter(CharacterModels.ActiveId);

            if (legacyRoot == null)
            {
                var legacy = controller.GetComponentInChildren<RunnerVisual>(true);
                if (legacy != null)
                {
                    legacyRoot = legacy.gameObject;
                    legacyRoot.SetActive(false);
                }
            }

            bool running = controller.Phase == RunnerController.RunPhase.Running;
            bool sliding = running && controller.IsSliding;
            bool onRope = running && controller.IsOnRope;
            bool airborne = running && !onRope && !controller.IsFlying && !controller.IsGrounded;
            float under = onRope ? controller.RopeVisualUnderBlend : 0f;
            float vertical = controller.VerticalSpeed;
            float flip = airborne ? controller.AirFlipProgress : 1f;
            float groundRoll = sliding && !airborne && !onRope ? controller.SlideProgress : 1f;

            if (DebugState != null)
            {
                running = DebugState == "run" || DebugState == "rope_top";
                sliding = DebugState.StartsWith("slide");
                onRope = DebugState.StartsWith("rope");
                under = DebugState == "rope_under" ? 1f : DebugState == "rope_flip" ? 0.5f : 0f;
                airborne = DebugState == "jump" || DebugState == "jump_fall" || DebugState == "flip";
                vertical = DebugState == "jump" ? 5f : DebugState == "jump_fall" ? -5f : 0f;
                flip = DebugState == "flip" ? Mathf.Clamp01(DebugFlipProgress) : 1f;
                groundRoll = sliding ? Mathf.Clamp01(DebugFlipProgress) : 1f;
            }

            bool authoredGroundRoll = rollClip != null && groundRoll < 1f;
            bool loweredSlide = sliding && !onRope && !authoredGroundRoll;
            float dt = Time.deltaTime;
            airWeight = Mathf.MoveTowards(airWeight, airborne ? 1f : 0f, dt * (airborne ? 18f : 10f));
            ropeTurn = onRope ? under : Mathf.MoveTowards(ropeTurn, 0f, dt * 6.5f);
            ropePoseWeight = running ? Mathf.MoveTowards(ropePoseWeight, onRope ? 1f : 0f, dt * (onRope ? 7.5f : 8f)) : 0f;
            squash = Mathf.MoveTowards(squash, loweredSlide ? 1f : 0f, dt * (loweredSlide ? 9f : 6f));
            if (DebugState != null)
            {
                airWeight = airborne ? 1f : 0f;
                ropeTurn = under;
                ropePoseWeight = onRope ? 1f : 0f;
                squash = loweredSlide ? 1f : 0f;
            }

            float ropeWeight = Mathf.SmoothStep(0f, 1f, ropePoseWeight);

            // 绳上保留步伐，翻面和倒挂时停止跑步循环。
            bool stride = running && !airborne && !sliding && (!onRope || under < 0.08f);
            bool onBoard = DebugState == null && controller.IsFlying;
            if (onBoard)
                stride = Mathf.Abs(controller.FlightWalkVelocity) > 0.1f;
            bool authoredRoll = authoredGroundRoll || (rollClip != null && flip < 1f);
            if (authoredRoll)
            {
                rig.ResetAll();
                float progress = authoredGroundRoll ? groundRoll : flip;
                rollClip.SampleAnimation(model.gameObject, Mathf.Pow(progress, flipCadence) * rollClip.length);
            }
            else
            {
                float stepRate = onBoard ? Mathf.Sign(controller.FlightWalkVelocity) * 0.8f : Mathf.Lerp(1.3f, 1.02f, ropeWeight);
                SampleBasePose(stride, stepRate, dt);
            }

            float spin = Mathf.SmoothStep(0f, 1f, Mathf.Pow(flip, flipCadence));
            float tuck = flip < 1f ? Mathf.Sin(spin * Mathf.PI) : 0f;
            float falling = Mathf.InverseLerp(2f, -5f, vertical);
            float airTilt = Mathf.Lerp(-13f, 8f, falling) * airWeight * (1f - tuck) * (1f - ropeWeight);
            Quaternion somersault = authoredRoll ? Quaternion.identity :
                Quaternion.AngleAxis(airTilt - 360f * spin, Vector3.forward);
            float ropeSway = ropeWeight > 0f && DebugState == null
                ? Mathf.Sin(controller.TrackX * ropeCadence) * balanceScale : 0f;
            float ropeLean = ropeSway * Mathf.Lerp(5.5f, 3.5f, ropeTurn) * ropeWeight;
            float swing = ropeSway * ropeTurn * 7f * ropeWeight;
            Quaternion ropeRotation = Quaternion.AngleAxis(180f * ropeTurn + ropeLean, Vector3.right) *
                Quaternion.AngleAxis(swing, Vector3.forward);
            // 前空翻围绕躯干，补偿以脚底为原点的模型偏移。
            Vector3 position = ropeRotation * (-(somersault * (Vector3.up * 0.8f))) - Vector3.up * (squash * 0.28f);
            Quaternion slideTilt = Quaternion.AngleAxis(-22f * squash, Vector3.right);
            pivot.SetLocalPositionAndRotation(position, ropeRotation * somersault * slideTilt);

            if (!authoredRoll)
            {
                if (airWeight > 0f)
                    PoseInAir(falling, tuck);
                if (ropeWeight > 0f)
                    PoseOnRope(ropeTurn, ropeSway, ropeWeight, onRope ? 1f - ropeWeight : 0f);
            }

            // 绳上对准支撑脚，翻面时把支点过渡到双脚勾绳的位置。
            if (onRope && controller.IsOnRope && DebugState == null && rig.TryGetRopeContact(under, out Vector3 feet))
            {
                Vector3 correction = new Vector3(0f,
                    Mathf.Clamp(controller.RopeSurfaceY - feet.y, -2f, 2f),
                    Mathf.Clamp(transform.position.z - feet.z, -1.25f, 1.25f));
                ropeOffset = transform.InverseTransformVector(correction);
            }
            else
            {
                ropeOffset = running && DebugState == null
                    ? Vector3.MoveTowards(ropeOffset, Vector3.zero, 4.5f * dt)
                    : Vector3.zero;
            }
            pivot.localPosition += ropeOffset;
        }

        private void SampleBasePose(bool stride, float runRate, float dt)
        {
            // 从骨骼参考姿势开始，防止没有动画曲线的关节逐帧累积旋转。
            rig.ResetAll();
            AnimationClip clip = stride && runClip != null ? runClip : idleClip;
            if (clip == null)
                return;
            if (clip != current)
            {
                current = clip;
                clipTime = 0f;
            }
            clipTime = Mathf.Repeat(clipTime + dt * (stride ? runRate : 1f), Mathf.Max(0.05f, clip.length));
            clip.SampleAnimation(model.gameObject, clipTime);
        }

        private void PoseInAir(float falling, float tuck)
        {
            float knee = Mathf.Lerp(0.88f, 0.28f, falling) + tuck * 0.56f;
            float trailKnee = Mathf.Lerp(0.2f, 0.04f, falling) + tuck * 0.8f;
            float legs = airWeight * tuckScale;
            AimLeg(true, new Vector3(knee, -0.95f + tuck * 0.42f, -0.10f), new Vector3(-0.52f - tuck * 0.65f, -1f, 0f), legs);
            AimLeg(false, new Vector3(trailKnee, -1f + tuck * 0.46f, 0.10f), new Vector3(-0.66f - tuck * 0.54f, -1f, 0f), legs);

            Aim(CharacterRig.ArmL, CharacterRig.ForearmL, new Vector3(0.55f + tuck * 0.25f, -0.46f, -0.37f), airWeight);
            Aim(CharacterRig.ArmR, CharacterRig.ForearmR, new Vector3(-0.44f + tuck, -0.6f, 0.42f), airWeight);
            Aim(CharacterRig.ForearmL, CharacterRig.HandL, new Vector3(0.75f, 0.36f - tuck * 0.65f, -0.14f), airWeight);
            Aim(CharacterRig.ForearmR, CharacterRig.HandR, new Vector3(0.64f, 0.26f - tuck * 0.6f, 0.14f), airWeight);
        }

        private void PoseOnRope(float under, float sway, float weight, float catchWeight)
        {
            float turn = Mathf.Sin(under * Mathf.PI);
            float spread = Mathf.Lerp(0.88f, 0.38f, under) * balanceScale;
            float reach = Mathf.Lerp(-0.18f, -0.72f, under) + turn * 0.42f;
            float armSwing = sway * Mathf.Lerp(0.32f, 0.16f, under);
            Aim(CharacterRig.ArmL, CharacterRig.ForearmL,
                new Vector3(0.54f - under * 0.26f + armSwing, reach + sway * 0.12f, -spread), weight * 0.9f);
            Aim(CharacterRig.ArmR, CharacterRig.ForearmR,
                new Vector3(-0.48f + under * 0.2f - armSwing, reach - sway * 0.12f, spread), weight * 0.9f);
            Aim(CharacterRig.ForearmL, CharacterRig.HandL, new Vector3(0.6f, reach * 0.5f, -spread * 0.58f), weight * 0.82f);
            Aim(CharacterRig.ForearmR, CharacterRig.HandR, new Vector3(-0.32f + under * 0.5f, reach * 0.5f, spread * 0.58f), weight * 0.82f);

            // 接绳时屈膝缓冲，转到侧身时收紧，两脚落到绳下后保留一点错位。
            float compress = turn + catchWeight * 0.62f;
            float hook = Mathf.Clamp01(under + compress * 0.72f) * tuckScale * weight;
            float stagger = under * (0.08f + sway * 0.06f);
            AimLeg(true, new Vector3(0.34f + compress * 0.68f + stagger, -1f + compress * 0.52f, -0.09f),
                new Vector3(-0.46f - compress * 0.3f, -1f, 0.1f), hook);
            AimLeg(false, new Vector3(0.3f + compress * 0.57f - stagger, -1f + compress * 0.45f, 0.09f),
                new Vector3(-0.45f - compress * 0.26f, -1f, -0.1f), hook);
        }

        private void Aim(int from, int to, Vector3 direction, float weight) =>
            rig.AimBone(from, to, pivot.TransformDirection(direction), weight);

        private void AimLeg(bool left, Vector3 thigh, Vector3 shin, float weight) =>
            rig.AimLeg(left, pivot.TransformDirection(thigh), pivot.TransformDirection(shin), weight);
    }
}
