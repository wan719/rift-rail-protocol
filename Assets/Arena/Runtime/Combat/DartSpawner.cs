using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 弹幕发射器：按间隔从前方生成红色飞镖，照原作的节奏横向飞来。
    /// 批处理（跑测试）时不自动发射，测试用 SpawnOne 单独触发。
    /// </summary>
    public sealed class DartSpawner : MonoBehaviour
    {
        internal const float TrackLaunchDistance = 14f;
        internal const float DefaultDartSpeed = 9f;
        [SerializeField] private RunnerController runner;
        [SerializeField, Min(0.2f)] private float interval = 2.2f;
        [SerializeField, Min(1f)] private float speed = DefaultDartSpeed;

        private float nextAt;
        private static Material dartMaterial;
        private static Material trailMaterial;
        private Transform muzzle;
        private Transform warningLamp;
        private float trackLaunchDistance = TrackLaunchDistance;
        private float flashUntil;
        private GameObject trackDart;
        private bool fired;

        public void ConfigureTrackLauncher(RunnerController owner, Transform firingPoint, float launchDistance, Transform lamp)
        {
            runner = owner;
            muzzle = firingPoint;
            trackLaunchDistance = launchDistance;
            warningLamp = lamp;
            warningLamp.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            fired = false;
            flashUntil = 0f;
            if (warningLamp != null)
                warningLamp.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (warningLamp != null)
                warningLamp.gameObject.SetActive(false);
            if (trackDart == null)
                return;
            trackDart.SetActive(false);
            Destroy(trackDart);
            trackDart = null;
        }

        public void SpawnOne() => SpawnAt(Random.Range(1.2f, 3.4f));

        public void SpawnAt(float y)
        {
            if (runner == null)
                runner = FindFirstObjectByType<RunnerController>();
            if (runner == null)
                return;

            SpawnDart(new Vector3(runner.TrackX + 16f, y, 0f), null);
        }

        private GameObject SpawnDart(Vector3 position, Transform parent)
        {
            var root = new GameObject("Dart");
            root.layer = 9;
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            var collider = root.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(0.55f, 0.55f, 0.55f);

            root.AddComponent<Dart>().Launch(speed, 900f);
            var trail = root.AddComponent<TrailRenderer>();
            trailMaterial ??= new Material(Shader.Find("Sprites/Default"));
            trail.sharedMaterial = trailMaterial;
            trail.time = 0.13f;
            trail.startWidth = 0.075f;
            trail.endWidth = 0f;
            trail.startColor = new Color(0.97f, 0.53f, 0.23f, 0.72f);
            trail.endColor = new Color(0.95f, 0.24f, 0.12f, 0f);

            Material material = DartMaterial();
            for (int i = 0; i < 4; i++)
            {
                var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blade.name = "Dart blade";
                Object.Destroy(blade.GetComponent<Collider>());
                blade.transform.SetParent(root.transform, false);
                blade.transform.localRotation = Quaternion.Euler(0f, 0f, 45f + i * 90f);
                blade.transform.localScale = new Vector3(0.42f, 0.10f, 0.06f);
                blade.GetComponent<Renderer>().sharedMaterial = material;
            }

            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "Dart core";
            Object.Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(root.transform, false);
            core.transform.localScale = Vector3.one * 0.16f;
            core.GetComponent<Renderer>().sharedMaterial = material;
            return root;
        }

        private static Material DartMaterial()
        {
            if (dartMaterial != null)
                return dartMaterial;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            var color = new Color(0.85f, 0.12f, 0.10f);
            dartMaterial = new Material(shader) { name = "Dart", color = color };
            if (dartMaterial.HasProperty("_BaseColor"))
                dartMaterial.SetColor("_BaseColor", color);
            if (dartMaterial.HasProperty("_EmissionColor"))
            {
                dartMaterial.EnableKeyword("_EMISSION");
                dartMaterial.SetColor("_EmissionColor", color * 1.6f);
            }
            return dartMaterial;
        }

        private void Update()
        {
            if (muzzle != null || Application.isBatchMode || runner == null)
                return;
            if (runner.Phase != RunnerController.RunPhase.Running)
                return;
            if (Time.time < nextAt)
                return;

            nextAt = Time.time + interval;
            SpawnOne();
        }

        private void FixedUpdate()
        {
            if (muzzle == null || runner == null)
                return;

            if (runner.Phase != RunnerController.RunPhase.Running || runner.IsFlying)
            {
                warningLamp.gameObject.SetActive(false);
                return;
            }
            float distance = muzzle.position.x - runner.TrackX;
            bool charging = !fired && distance > trackLaunchDistance && distance < trackLaunchDistance + 5f;
            warningLamp.gameObject.SetActive(charging || Time.time < flashUntil);
            if (fired)
                return;

            if (distance > trackLaunchDistance || distance < 3f)
                return;
            fired = true;
            flashUntil = Time.time + 0.15f;
            warningLamp.gameObject.SetActive(true);
            trackDart = SpawnDart(muzzle.position, transform);
        }
    }
}
