using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// Builds the single ground deck and the trap props at runtime. Keeping the
    /// geometry in code means the level design can change without duplicating prefabs.
    /// </summary>
    public static class GroundTrapBuilder
    {
        private static Material deckMaterial;
        private static Material darkMaterial;
        private static Material orangeMaterial;
        private static Material spikeMaterial;
        private static Material cellMaterial;

        public static void AddGroundDeck(GameObject segment)
        {
            foreach (Renderer renderer in segment.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.gameObject.name != "Rail")
                    continue;
                Transform rail = renderer.transform;
                float width = Mathf.Max(1f, rail.localScale.x);
                GameObject deck = CreateVisual(segment.transform, PrimitiveType.Cube,
                    new Vector3(rail.localPosition.x, -0.42f, 0.4f),
                    new Vector3(width, 1.24f, 1.2f), DeckMaterial, Quaternion.identity);
                deck.name = "Ground deck";
            }
        }

        public static void AddSpikes(GameObject segment)
        {
            GameObject root = CreateTrap(segment, new Vector3(12f, 0.72f, 0f),
                new Vector3(1.5f, 0.8f, 1.75f), GroundTrap.TrapKind.Spikes, "撞上地刺");

            CreateVisual(root.transform, PrimitiveType.Cube, new Vector3(0f, -0.46f, 0f),
                new Vector3(2.65f, 0.12f, 1.55f), DarkMaterial, Quaternion.identity);
            for (int i = 0; i < 5; i++)
            {
                GameObject spike = CreateVisual(root.transform, PrimitiveType.Cube,
                    new Vector3(-1.05f + i * 0.525f, -0.08f, 0f),
                    new Vector3(0.34f, 0.52f, 0.34f), SpikeMaterial, Quaternion.Euler(0f, 0f, 45f));
                spike.name = "Spike";
            }

            CreateVisual(segment.transform, PrimitiveType.Cube, new Vector3(9.5f, 0.23f, -0.73f),
                new Vector3(1.4f, 0.04f, 0.03f), OrangeMaterial, Quaternion.identity);
        }

        public static void AddLowBlade(GameObject segment)
        {
            GameObject root = CreateTrap(segment, new Vector3(12f, 1.68f, 0f),
                new Vector3(2.65f, 0.58f, 1.75f), GroundTrap.TrapKind.LowBlade, "撞上横刃");

            CreateVisual(root.transform, PrimitiveType.Cube, Vector3.zero,
                new Vector3(2.65f, 0.26f, 1.52f), OrangeMaterial, Quaternion.identity);
            for (int side = -1; side <= 1; side += 2)
            {
                CreateVisual(root.transform, PrimitiveType.Cube,
                    new Vector3(side * 1.18f, -0.72f, 0f),
                    new Vector3(0.12f, 1.6f, 0.12f), DarkMaterial, Quaternion.identity);
            }
        }

        public static void AddSaw(GameObject segment)
        {
            GameObject root = CreateTrap(segment, new Vector3(12f, 0.68f, 0f),
                new Vector3(1.2f, 1.0f, 1.75f), GroundTrap.TrapKind.Saw, "撞上锯齿");

            GameObject disc = CreateVisual(root.transform, PrimitiveType.Cylinder, Vector3.zero,
                new Vector3(1.55f, 0.16f, 1.55f), SpikeMaterial, Quaternion.Euler(90f, 0f, 0f));
            disc.name = "Saw disc";
            CreateVisual(root.transform, PrimitiveType.Cube, Vector3.zero,
                new Vector3(0.26f, 0.26f, 0.26f), DarkMaterial, Quaternion.identity);
        }

        public static void PrepareDroneSegment(GameObject segment)
        {
            int droneIndex = 0;
            foreach (DroneTarget drone in segment.GetComponentsInChildren<DroneTarget>(true))
            {
                Vector3 local = drone.transform.localPosition;
                local.y = 2.4f + droneIndex * 0.35f;
                drone.transform.localPosition = local;
                droneIndex++;
            }

            foreach (EnergyCell cell in segment.GetComponentsInChildren<EnergyCell>(true))
                cell.gameObject.SetActive(false);

            for (int i = 0; i < 6; i++)
            {
                var pickup = new GameObject($"Energy Cell {i + 1}");
                pickup.transform.SetParent(segment.transform, false);
                pickup.transform.localPosition = new Vector3(4f + i * 2f, 1f, 0f);
                var collider = pickup.AddComponent<BoxCollider>();
                collider.isTrigger = true;
                collider.size = new Vector3(0.62f, 0.62f, 0.8f);
                var cell = pickup.AddComponent<EnergyCell>();
                GameObject visual = CreateVisual(pickup.transform, PrimitiveType.Cube, Vector3.zero,
                    new Vector3(0.26f, 0.26f, 0.26f), CellMaterial, Quaternion.Euler(45f, 0f, 45f));
                visual.name = "Cell visual";
                cell.SetVisuals(visual);
            }
        }

        private static GameObject CreateTrap(GameObject segment, Vector3 localPosition, Vector3 size,
            GroundTrap.TrapKind kind, string failure)
        {
            var root = new GameObject(kind.ToString());
            root.layer = 7;
            root.transform.SetParent(segment.transform, false);
            root.transform.localPosition = localPosition;
            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = size;
            root.AddComponent<GroundTrap>().Configure(kind, failure);
            return root;
        }

        private static GameObject CreateVisual(Transform parent, PrimitiveType type, Vector3 localPosition,
            Vector3 localScale, Material material, Quaternion rotation)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Collider primitiveCollider = go.GetComponent<Collider>();
            if (primitiveCollider != null)
            {
                primitiveCollider.enabled = false;
                Object.Destroy(primitiveCollider);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = rotation;
            go.transform.localScale = localScale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        private static Material DeckMaterial => deckMaterial ??= MakeMaterial(
            "Ground deck", new Color(0.12f, 0.20f, 0.34f), new Color(0.07f, 0.13f, 0.23f));

        private static Material DarkMaterial => darkMaterial ??= MakeMaterial(
            "Trap dark", new Color(0.10f, 0.13f, 0.19f), new Color(0.07f, 0.09f, 0.14f));

        private static Material OrangeMaterial => orangeMaterial ??= MakeMaterial(
            "Trap orange", new Color(0.95f, 0.32f, 0.16f), new Color(0.95f, 0.32f, 0.16f));

        private static Material SpikeMaterial => spikeMaterial ??= MakeMaterial(
            "Trap spikes", new Color(0.72f, 0.15f, 0.12f), new Color(0.72f, 0.15f, 0.12f));

        private static Material CellMaterial => cellMaterial ??= MakeMaterial(
            "Energy cell", new Color(0.45f, 1f, 0.62f), new Color(0.45f, 1f, 0.62f));

        private static Material MakeMaterial(string name, Color color, Color emission)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            var material = new Material(shader) { name = name, color = color };
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            return material;
        }
    }
}
