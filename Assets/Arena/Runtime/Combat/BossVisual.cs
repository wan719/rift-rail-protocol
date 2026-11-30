using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 墨龙 Boss：把原来的守卫模型藏起来，用 primitive 拼一条朝左的黑墨长龙，
    /// 红眼 + 墨色身体，血条仍然走 HUD。
    /// </summary>
    public sealed class BossVisual : MonoBehaviour
    {
        private static readonly Color Ink = new Color(0.05f, 0.055f, 0.07f);
        private static readonly Color InkSoft = new Color(0.11f, 0.12f, 0.15f);
        private static readonly Color Eye = new Color(1f, 0.18f, 0.12f);

        public static void Attach(Transform guardian)
        {
            if (Application.isBatchMode || guardian == null)
                return;
            if (guardian.GetComponentInChildren<BossVisual>(true) != null)
                return;

            Renderer[] oldParts = guardian.GetComponentsInChildren<Renderer>(true);
            var body = new GameObject("Ink dragon");
            body.transform.SetParent(guardian, false);
            body.AddComponent<BossVisual>().Build();
            foreach (Renderer part in oldParts)
                if (part != null && part.transform.IsChildOf(guardian) && !part.transform.IsChildOf(body.transform))
                    part.enabled = false;
        }

        private void Build()
        {
            Part("Body", PrimitiveType.Capsule, new Vector3(0.55f, 0f, 0f),
                new Vector3(1.15f, 0.75f, 1.0f), Ink, Quaternion.Euler(0f, 0f, 90f));
            Part("Chest", PrimitiveType.Sphere, new Vector3(-0.45f, 0.12f, 0f),
                new Vector3(0.95f, 0.9f, 0.9f), Ink, Quaternion.identity);
            Part("Head", PrimitiveType.Sphere, new Vector3(-1.15f, 0.24f, 0f),
                new Vector3(0.62f, 0.56f, 0.56f), Ink, Quaternion.identity);
            Part("Snout", PrimitiveType.Cube, new Vector3(-1.5f, 0.18f, 0f),
                new Vector3(0.5f, 0.22f, 0.34f), Ink, Quaternion.Euler(0f, 0f, -8f));
            Part("Jaw", PrimitiveType.Cube, new Vector3(-1.42f, 0.02f, 0f),
                new Vector3(0.42f, 0.10f, 0.30f), InkSoft, Quaternion.Euler(0f, 0f, 6f));

            Part("Eye L", PrimitiveType.Sphere, new Vector3(-1.28f, 0.32f, 0.20f),
                new Vector3(0.10f, 0.08f, 0.08f), Eye, Quaternion.identity);
            Part("Eye R", PrimitiveType.Sphere, new Vector3(-1.28f, 0.32f, -0.20f),
                new Vector3(0.10f, 0.08f, 0.08f), Eye, Quaternion.identity);

            Part("Horn L", PrimitiveType.Cube, new Vector3(-0.98f, 0.55f, 0.16f),
                new Vector3(0.42f, 0.08f, 0.08f), InkSoft, Quaternion.Euler(0f, 0f, 38f));
            Part("Horn R", PrimitiveType.Cube, new Vector3(-0.98f, 0.55f, -0.16f),
                new Vector3(0.42f, 0.08f, 0.08f), InkSoft, Quaternion.Euler(0f, 0f, 38f));

            Part("Wing L", PrimitiveType.Cube, new Vector3(0.4f, 0.55f, 0.55f),
                new Vector3(1.5f, 0.9f, 0.05f), InkSoft, Quaternion.Euler(-28f, 0f, 14f));
            Part("Wing R", PrimitiveType.Cube, new Vector3(0.4f, 0.55f, -0.55f),
                new Vector3(1.5f, 0.9f, 0.05f), InkSoft, Quaternion.Euler(28f, 0f, 14f));

            Part("Tail", PrimitiveType.Capsule, new Vector3(1.9f, -0.12f, 0f),
                new Vector3(0.55f, 1.0f, 0.5f), Ink, Quaternion.Euler(0f, 0f, 120f));
            Part("Tail tip", PrimitiveType.Cube, new Vector3(2.75f, -0.34f, 0f),
                new Vector3(0.7f, 0.12f, 0.16f), InkSoft, Quaternion.Euler(0f, 0f, -22f));
        }

        private void Part(string name, PrimitiveType type, Vector3 position, Vector3 scale,
            Color color, Quaternion rotation)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            var material = new Material(shader) { name = name, color = color };
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 0.08f);
            if (color == Eye && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 2f);
            }
            go.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
