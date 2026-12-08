using System.Collections.Generic;
using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 角色骨骼的轻量封装：按名字找关键骨骼，记下绑定姿势，再按「相对绑定姿势的欧拉角」摆 Pose。
    /// 用于跳跃、翻滚、挂绳这些模型自带的动画里没有的动作。
    /// </summary>
    public sealed class CharacterRig
    {
        private readonly Dictionary<Transform, Pose> bind = new Dictionary<Transform, Pose>();
        private readonly Transform[] bones = new Transform[20];

        public const int Hips = 0, Torso = 1, Head = 2, ArmL = 3, ArmR = 4, ForearmL = 5, ForearmR = 6,
            LegL = 7, LegR = 8, ShinL = 9, ShinR = 10, FootL = 11, FootR = 12, ToeL = 13, ToeR = 14,
            HandL = 15, HandR = 16, AnkleL = 17, AnkleR = 18, Body = 19;

        public bool Valid => bones[Hips] != null || bones[ArmL] != null;

        public static CharacterRig Build(GameObject root)
        {
            var rig = new CharacterRig();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string name = t.name.ToLowerInvariant();
                if (rig.bones[Hips] == null && name == "hips") rig.bones[Hips] = t;
                else if (rig.bones[Torso] == null && (name == "torso" || name == "abdomen")) rig.bones[Torso] = t;
                else if (rig.bones[Head] == null && name == "head") rig.bones[Head] = t;
                else if (rig.bones[ArmL] == null && name.Contains("upperarm") && name.EndsWith(".l")) rig.bones[ArmL] = t;
                else if (rig.bones[ArmR] == null && name.Contains("upperarm") && name.EndsWith(".r")) rig.bones[ArmR] = t;
                else if (rig.bones[ForearmL] == null && name.Contains("lowerarm") && name.EndsWith(".l")) rig.bones[ForearmL] = t;
                else if (rig.bones[ForearmR] == null && name.Contains("lowerarm") && name.EndsWith(".r")) rig.bones[ForearmR] = t;
                else if (rig.bones[LegL] == null && name.Contains("upperleg") && name.EndsWith(".l")) rig.bones[LegL] = t;
                else if (rig.bones[LegR] == null && name.Contains("upperleg") && name.EndsWith(".r")) rig.bones[LegR] = t;
                else if (rig.bones[ShinL] == null && name.Contains("lowerleg") && name.EndsWith(".l")) rig.bones[ShinL] = t;
                else if (rig.bones[ShinR] == null && name.Contains("lowerleg") && name.EndsWith(".r")) rig.bones[ShinR] = t;
                else if (rig.bones[FootL] == null && name.StartsWith("foot") && name.EndsWith(".l")) rig.bones[FootL] = t;
                else if (rig.bones[FootR] == null && name.StartsWith("foot") && name.EndsWith(".r")) rig.bones[FootR] = t;
                else if (rig.bones[ToeL] == null && name.EndsWith("foot.l_end")) rig.bones[ToeL] = t;
                else if (rig.bones[ToeR] == null && name.EndsWith("foot.r_end")) rig.bones[ToeR] = t;
                else if (rig.bones[AnkleL] == null && name == "lowerleg.l_end") rig.bones[AnkleL] = t;
                else if (rig.bones[AnkleR] == null && name == "lowerleg.r_end") rig.bones[AnkleR] = t;
                else if (rig.bones[Body] == null && name == "body") rig.bones[Body] = t;
                else if (rig.bones[HandL] == null && (name == "wrist.l" || name == "fist.l")) rig.bones[HandL] = t;
                else if (rig.bones[HandR] == null && (name == "wrist.r" || name == "fist.r")) rig.bones[HandR] = t;
            }

            foreach (Transform bone in rig.bones)
                if (bone != null && !rig.bind.ContainsKey(bone))
                    rig.bind[bone] = new Pose(bone.localPosition, bone.localRotation);

            return rig;
        }

        /// <summary>把所有记录的骨骼复位到绑定姿势。</summary>
        public void ResetAll()
        {
            foreach (var pair in bind)
                pair.Key.SetLocalPositionAndRotation(pair.Value.position, pair.Value.rotation);
        }

        public void Rotate(int slot, Vector3 euler)
        {
            Transform bone = bones[slot];
            if (bone == null || !bind.TryGetValue(bone, out Pose rest))
                return;
            bone.localRotation = rest.rotation * Quaternion.Euler(euler);
        }

        /// <summary>把上臂指向世界方向（抓绳、举手用）。不受骨骼局部轴影响，换骨架也能用。</summary>
        public void AimArm(int armSlot, int foreSlot, Vector3 worldDirection)
        {
            Transform arm = bones[armSlot];
            Transform fore = bones[foreSlot];
            if (arm == null || fore == null || worldDirection.sqrMagnitude < 0.0001f)
                return;

            Vector3 current = fore.position - arm.position;
            if (current.sqrMagnitude < 0.0001f)
                return;

            Quaternion delta = Quaternion.FromToRotation(current.normalized, worldDirection.normalized);
            arm.rotation = delta * arm.rotation;
        }

        /// <summary>把某根骨骼指向某个世界方向（用它和子骨骼的连线算当前朝向）。</summary>
        public void AimBone(int fromSlot, int toSlot, Vector3 worldDirection, float weight = 1f)
        {
            Transform from = bones[fromSlot];
            Transform to = bones[toSlot];
            if (from == null || to == null || worldDirection.sqrMagnitude < 0.0001f)
                return;

            Vector3 current = to.position - from.position;
            if (current.sqrMagnitude < 0.0001f)
                return;

            Quaternion delta = Quaternion.FromToRotation(current.normalized, worldDirection.normalized);
            from.rotation = Quaternion.Slerp(Quaternion.identity, delta, weight) * from.rotation;
        }

        public bool TryGetRopeContact(float under, out Vector3 contact)
        {
            Transform left = bones[FootL] ?? bones[AnkleL];
            Transform right = bones[FootR] ?? bones[AnkleR];
            contact = Vector3.zero;
            if (left == null || right == null)
                return false;

            Vector3 leftFoot = left.position;
            Vector3 rightFoot = right.position;
            float support = Mathf.InverseLerp(-0.08f, 0.08f, leftFoot.y - rightFoot.y);
            Vector3 plantedFoot = Vector3.Lerp(leftFoot, rightFoot, support);
            plantedFoot.y = Mathf.Min(leftFoot.y, rightFoot.y);
            float hook = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.55f, under));
            contact = Vector3.Lerp(plantedFoot, (leftFoot + rightFoot) * 0.5f, hook);
            return true;
        }

        public void AimLeg(bool left, Vector3 thighDirection, Vector3 shinDirection, float weight)
        {
            int thighSlot = left ? LegL : LegR;
            int shinSlot = left ? ShinL : ShinR;
            int footSlot = left ? FootL : FootR;
            int ankleSlot = left ? AnkleL : AnkleR;
            Transform shin = bones[shinSlot];
            Transform foot = bones[footSlot];
            if (shin == null || weight <= 0f)
                return;

            // 蒙皮脚骨挂在 Root 下，膝盖改姿势后要同步搬动脚骨。
            bool detachedFoot = foot != null && !foot.IsChildOf(shin);
            Vector3 footOffset = detachedFoot ? shin.InverseTransformPoint(foot.position) : Vector3.zero;
            Quaternion footRotation = detachedFoot ? Quaternion.Inverse(shin.rotation) * foot.rotation : Quaternion.identity;
            AimBone(thighSlot, shinSlot, thighDirection, weight);
            AimBone(shinSlot, bones[ankleSlot] != null ? ankleSlot : footSlot, shinDirection, weight);
            if (detachedFoot)
                foot.SetPositionAndRotation(shin.TransformPoint(footOffset), shin.rotation * footRotation);
        }

        public void TuckLegs(float amount)
        {
            // 双腿对称收起，膝盖往前顶、小腿往后折
            Rotate(LegL, new Vector3(-65f * amount, 0f, 0f));
            Rotate(LegR, new Vector3(-65f * amount, 0f, 0f));
            Rotate(ShinL, new Vector3(95f * amount, 0f, 0f));
            Rotate(ShinR, new Vector3(95f * amount, 0f, 0f));

        }

        /// <summary>另一种抬手：绕 Z 轴把手臂从体侧抬起来（不同骨架局部轴不一样，可以切换试）。</summary>
        public void RaiseArmsZ(float amount)
        {
            Rotate(ArmL, new Vector3(0f, 0f, -120f * amount));
            Rotate(ArmR, new Vector3(0f, 0f, 120f * amount));
        }

        public void RaiseArms(float amount)
        {
            // 手臂从身体两侧抬到头顶（抓绳/起跳摆手）
            Rotate(ArmL, new Vector3(-165f * amount, 0f, 14f * amount));
            Rotate(ArmR, new Vector3(-165f * amount, 0f, -14f * amount));
            Rotate(ForearmL, new Vector3(-25f * amount, 0f, 0f));
            Rotate(ForearmR, new Vector3(-25f * amount, 0f, 0f));
        }

        /// <summary>滑铲：腿往前伸、上身往后仰。</summary>
        public void SlidePose(float amount)
        {
            Rotate(LegL, new Vector3(55f * amount, 0f, 0f));
            Rotate(LegR, new Vector3(42f * amount, 0f, 0f));
            Rotate(ShinL, new Vector3(-15f * amount, 0f, 0f));
            Rotate(ShinR, new Vector3(-25f * amount, 0f, 0f));

            Rotate(Torso, new Vector3(-30f * amount, 0f, 0f));
        }

        public void LeanTorso(float amount)
        {
            Rotate(Torso, new Vector3(35f * amount, 0f, 0f));
        }
    }
}
