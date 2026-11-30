using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 墨龙 Boss：整条龙做成朝左的平面剪影（薄片 + 层次），
    /// 和相机 8° 偏航下的水墨风格一致，避免实体块面糊成一团。
    /// </summary>
    public sealed class BossVisual : MonoBehaviour
    {
        private static readonly Color Ink = new Color(0.045f, 0.05f, 0.065f);
        private static readonly Color InkSoft = new Color(0.10f, 0.11f, 0.14f);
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
            // 龙头原本会被顶部血条面板挡住：整体下移并缩小一档，让剪影完整露出来。
            body.transform.localPosition = new Vector3(0f, -0.75f, 0f);
            body.transform.localScale = Vector3.one * 0.9f;
            body.AddComponent<BossVisual>().Build();
            foreach (Renderer part in oldParts)
                if (part != null && part.transform.IsChildOf(guardian) && !part.transform.IsChildOf(body.transform))
                    part.enabled = false;
        }

        private void Build()
        {
            // 背后的翼：一整片蝙蝠翼剪影，先画在后面。
            Part("Wing", PrimitiveType.Cube, new Vector3(0.45f, 0.62f, 0.14f),
                new Vector3(2.6f, 1.25f, 0.03f), InkSoft, Quaternion.Euler(0f, 0f, -12f));
            Part("Wing notch", PrimitiveType.Cube, new Vector3(1.45f, 0.18f, 0.15f),
                new Vector3(1.15f, 0.85f, 0.03f), Ink, Quaternion.Euler(0f, 0f, 24f));

            // 身体：横向长条，z 方向压薄，读起来是剪影。
            Part("Body", PrimitiveType.Capsule, new Vector3(0.55f, 0f, 0f),
                new Vector3(0.85f, 1.25f, 0.30f), Ink, Quaternion.Euler(0f, 0f, 90f));
            Part("Chest", PrimitiveType.Sphere, new Vector3(-0.45f, 0.05f, -0.02f),
                new Vector3(0.85f, 0.8f, 0.32f), Ink, Quaternion.identity);

            // 脖子：两段 S 形，头抬到画面上方。
            Part("Neck lower", PrimitiveType.Capsule, new Vector3(0.05f, 0.52f, -0.02f),
                new Vector3(0.38f, 0.62f, 0.28f), Ink, Quaternion.Euler(0f, 0f, 46f));
            Part("Neck upper", PrimitiveType.Capsule, new Vector3(-0.62f, 0.82f, -0.02f),
                new Vector3(0.32f, 0.55f, 0.26f), Ink, Quaternion.Euler(0f, 0f, 12f));

            // 头：朝左，吻部前伸，角向后。
            Part("Head", PrimitiveType.Sphere, new Vector3(-1.15f, 0.95f, -0.02f),
                new Vector3(0.62f, 0.52f, 0.30f), Ink, Quaternion.identity);
            Part("Snout", PrimitiveType.Cube, new Vector3(-1.52f, 0.86f, -0.02f),
                new Vector3(0.55f, 0.20f, 0.26f), Ink, Quaternion.Euler(0f, 0f, -14f));
            Part("Jaw", PrimitiveType.Cube, new Vector3(-1.42f, 0.72f, -0.02f),
                new Vector3(0.45f, 0.08f, 0.24f), InkSoft, Quaternion.Euler(0f, 0f, 4f));

            Part("Eye", PrimitiveType.Sphere, new Vector3(-1.28f, 1.00f, -0.18f),
                new Vector3(0.10f, 0.09f, 0.05f), Eye, Quaternion.identity);

            Part("Horn", PrimitiveType.Cube, new Vector3(-0.95f, 1.22f, -0.02f),
                new Vector3(0.55f, 0.08f, 0.06f), InkSoft, Quaternion.Euler(0f, 0f, 26f));

            // 背刺：给上缘加锯齿。
            for (int i = 0; i < 5; i++)
                Part($"Spine {i}", PrimitiveType.Cube,
                    new Vector3(0.0f + i * 0.36f, 0.52f - i * 0.015f, 0.02f),
                    new Vector3(0.14f, 0.26f, 0.05f), InkSoft, Quaternion.Euler(0f, 0f, -30f));

            // 尾巴：两段收细，末端上挑。
            Part("Tail 1", PrimitiveType.Capsule, new Vector3(1.75f, -0.10f, 0f),
                new Vector3(0.42f, 1.05f, 0.26f), Ink, Quaternion.Euler(0f, 0f, 100f));
            Part("Tail 2", PrimitiveType.Capsule, new Vector3(2.85f, -0.42f, 0f),
                new Vector3(0.30f, 0.85f, 0.22f), Ink, Quaternion.Euler(0f, 0f, 112f));
            Part("Tail tip", PrimitiveType.Cube, new Vector3(3.6f, -0.72f, 0f),
                new Vector3(0.75f, 0.10f, 0.10f), InkSoft, Quaternion.Euler(0f, 0f, -32f));

            // 前爪：垂在身体下方。
            Part("Claw", PrimitiveType.Cube, new Vector3(-0.35f, -0.55f, -0.05f),
                new Vector3(0.30f, 0.40f, 0.12f), InkSoft, Quaternion.Euler(0f, 0f, 22f));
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
