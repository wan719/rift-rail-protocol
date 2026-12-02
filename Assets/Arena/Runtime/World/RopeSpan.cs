using System.Collections.Generic;
using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// A runnable rope above the ground route. As in NMD3, the player jumps,
    /// presses down to fast-fall, then presses up near the cable to land on it.
    /// S drops back to the ground and up/Space jumps off. It is deliberately
    /// separate from the ground collider so the two routes can coexist.
    /// </summary>
    public sealed class RopeSpan : MonoBehaviour
    {
        public static readonly List<RopeSpan> Active = new();

        [SerializeField] private float startLocalX;
        [SerializeField] private float endLocalX;
        [SerializeField] private float surfaceY = 1.55f;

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
            line.startWidth = 0.075f;
            line.endWidth = 0.075f;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.textureMode = LineTextureMode.Stretch;
            line.sharedMaterial = RopeMaterial;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;

            CreatePost(startLocalX, height);
            CreatePost(endLocalX, height);

            for (float x = startLocalX + 2.5f; x < endLocalX; x += 5f)
            {
                GameObject knot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                RemoveCollider(knot);
                knot.name = "Rope knot";
                knot.transform.SetParent(transform, false);
                knot.transform.localPosition = new Vector3(x, height + 0.045f, -0.025f);
                knot.transform.localScale = new Vector3(0.07f, 0.09f, 0.07f);
                knot.GetComponent<Renderer>().sharedMaterial = KnotMaterial;
            }
        }

        private void CreatePost(float x, float height)
        {
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            RemoveCollider(post);
            post.name = "Rope post";
            post.transform.SetParent(transform, false);
            float bottom = 0.2f;
            float top = height + 0.30f;
            post.transform.localPosition = new Vector3(x, (bottom + top) * 0.5f, 0f);
            post.transform.localScale = new Vector3(0.13f, top - bottom, 0.13f);
            post.GetComponent<Renderer>().sharedMaterial = PostMaterial;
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
        private static Material postMaterial;

        private static Material RopeMaterial => ropeMaterial ??= MakeMaterial(
            "Rope cable", new Color(0.86f, 0.57f, 0.27f));

        private static Material KnotMaterial => knotMaterial ??= MakeMaterial(
            "Rope knot", new Color(0.58f, 0.34f, 0.16f));

        private static Material PostMaterial => postMaterial ??= MakeMaterial(
            "Rope post", new Color(0.30f, 0.19f, 0.12f));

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
