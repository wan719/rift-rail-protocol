using System.Collections.Generic;
using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 跨过断轨的双面绳索。玩家从轨端跑上或从上方落到绳面，再按键切换上下侧。
    /// </summary>
    public sealed class RopeSpan : MonoBehaviour
    {
        public static readonly List<RopeSpan> Active = new();

        [SerializeField] private float startLocalX;
        [SerializeField] private float endLocalX;
        [SerializeField] private float surfaceY;

        public float StartX => transform.position.x + startLocalX;
        public float EndX => transform.position.x + endLocalX;
        public float SurfaceY => surfaceY;

        public bool ContainsX(float worldX) => worldX >= StartX - 0.05f && worldX <= EndX + 0.05f;

        private struct Blocker
        {
            public float LocalX;
            public bool BlocksTop;
            public bool BlocksUnder;
            public string Failure;
        }

        private readonly List<Blocker> blockers = new();

        /// <summary>挂一个绳子上的障碍：只有站在被挡住的那一侧才会吃到。</summary>
        public void AddBlocker(float localX, bool blocksTop, bool blocksUnder, string failure)
        {
            blockers.Add(new Blocker { LocalX = localX, BlocksTop = blocksTop, BlocksUnder = blocksUnder, Failure = failure });
        }

        /// <summary>按当前位置和所在侧判定障碍。走逻辑判定，不依赖触发器的接触回调。</summary>
        public bool TryHitBlocker(float worldX, bool under, out string failure)
        {
            foreach (Blocker blocker in blockers)
            {
                float x = transform.position.x + blocker.LocalX;
                if (Mathf.Abs(worldX - x) > 0.55f)
                    continue;
                if (under ? !blocker.BlocksUnder : !blocker.BlocksTop)
                    continue;

                failure = blocker.Failure;
                return true;
            }

            failure = null;
            return false;
        }

        /// <summary>站在绳上侧时身体中心的高度（脚踩绳面）。</summary>
        public float StandYAbove(float capsuleHeight) => surfaceY + capsuleHeight * 0.5f;

        /// <summary>倒挂在绳下侧时身体中心的高度（头顶贴绳面）。</summary>
        public float StandYUnder(float capsuleHeight) => surfaceY - capsuleHeight * 0.5f;

        private void OnEnable()
        {
            if (!Active.Contains(this))
                Active.Add(this);
        }

        private void OnDisable() => Active.Remove(this);

        public static RopeSpan Create(Transform parent, float startX, float endX, float height)
        {
            var root = new GameObject("Rope span");
            root.transform.SetParent(parent, false);
            var rope = root.AddComponent<RopeSpan>();
            rope.Build(startX, endX, height);
            return rope;
        }

        private void Build(float startX, float endX, float height)
        {
            startLocalX = startX;
            endLocalX = endX;
            surfaceY = height;

            var line = gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = 2;
            line.SetPosition(0, new Vector3(startLocalX, height, -0.02f));
            line.SetPosition(1, new Vector3(endLocalX, height, -0.02f));
            line.startWidth = 0.106f;
            line.endWidth = 0.106f;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.textureMode = LineTextureMode.Stretch;
            line.sharedMaterial = RopeMaterial;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;

            var thread = new GameObject("Cable braid").AddComponent<LineRenderer>();
            thread.transform.SetParent(transform, false);
            thread.useWorldSpace = false;
            thread.positionCount = Mathf.CeilToInt((endLocalX - startLocalX) / 0.085f) + 1;
            thread.widthMultiplier = 0.022f;
            thread.sharedMaterial = KnotMaterial;
            thread.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < thread.positionCount; i++)
            {
                float x = Mathf.Lerp(startLocalX, endLocalX, i / (thread.positionCount - 1f));
                thread.SetPosition(i, new Vector3(x, height + Mathf.Sin((x - startLocalX) * 22f) * 0.031f, -0.077f));
            }

            AddAnchor(startLocalX, height, -1f);
            AddAnchor(endLocalX, height, 1f);
        }

        private void AddAnchor(float x, float height, float railSide)
        {
            Part("Anchor plate", PrimitiveType.Cube, new Vector3(x + railSide * 0.22f, height - 0.15f, 0f),
                new Vector3(0.65f, 0.25f, 1.16f), AnchorMaterial, Quaternion.identity);
            Part("Cable ferrule", PrimitiveType.Cylinder, new Vector3(x + railSide * 0.05f, height - 0.018f, 0f),
                new Vector3(0.19f, 0.14f, 0.19f), AnchorMaterial, Quaternion.Euler(0f, 0f, 90f));
            for (int i = 0; i < 2; i++)
                Part("Anchor rivet", PrimitiveType.Cylinder,
                    new Vector3(x + railSide * (0.12f + i * 0.24f), height - 0.12f, -0.59f),
                    new Vector3(0.08f, 0.032f, 0.08f), KnotMaterial, Quaternion.Euler(90f, 0f, 0f));
        }

        private void Part(string name, PrimitiveType kind, Vector3 position, Vector3 scale, Material material, Quaternion rotation)
        {
            GameObject part = GameObject.CreatePrimitive(kind);
            RemoveCollider(part);
            part.name = name;
            part.transform.SetParent(transform, false);
            part.transform.SetLocalPositionAndRotation(position, rotation);
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void RemoveCollider(GameObject go)
        {
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                Object.Destroy(collider);
            }
        }

        private static Material ropeMaterial;
        private static Material knotMaterial;
        private static Material anchorMaterial;

        private static Material RopeMaterial => ropeMaterial ??= MakeMaterial(
            "Rope cable", new Color(0.71f, 0.49f, 0.29f));

        private static Material KnotMaterial => knotMaterial ??= MakeMaterial(
            "Cable braid", new Color(0.91f, 0.73f, 0.43f));

        private static Material AnchorMaterial => anchorMaterial ??= MakeMaterial(
            "Cable anchor iron", new Color(0.16f, 0.20f, 0.21f));

        private static Material MakeMaterial(string name, Color color)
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
            return material;
        }
    }
}
