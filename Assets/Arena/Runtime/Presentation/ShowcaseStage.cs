using UnityEngine;

namespace RiftRail
{
    /// <summary>
    /// 菜单里的角色立绘：把跑者的视觉层克隆一份，放到独立层用离屏相机拍成贴图，
    /// 菜单用 RawImage 显示，拖动可以旋转。相机只拍这一层，不会把世界拍进去。
    /// </summary>
    public sealed class ShowcaseStage : MonoBehaviour
    {
        private const int ShowcaseLayer = 31;

        private Transform source;
        private Transform pivot;
        private Camera view;
        private RenderTexture target;
        private bool built;
        private int startFrame = -1;
        private float spin = -22f;
        private float spinVelocity;

        public Texture Texture => target;

        public static ShowcaseStage Create(Transform visuals)
        {
            var go = new GameObject("Showcase Stage");
            var stage = go.AddComponent<ShowcaseStage>();
            stage.source = visuals;
            stage.BuildCamera();
            return stage;
        }

        public void Rotate(float degrees)
        {
            spinVelocity += degrees;
        }

        private void BuildCamera()
        {
            target = new RenderTexture(512, 640, 16, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4,
                name = "Showcase"
            };
            target.Create();

            var root = new GameObject("Showcase Pivot").transform;
            root.SetParent(transform, false);
            pivot = root;

            var cameraGo = new GameObject("Showcase Camera");
            cameraGo.transform.SetParent(transform, false);
            cameraGo.transform.localPosition = new Vector3(0f, 1f, -6f);
            cameraGo.transform.localRotation = Quaternion.identity;

            view = cameraGo.AddComponent<Camera>();
            view.orthographic = true;
            view.orthographicSize = 1.35f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0f, 0f, 0f, 0f);
            view.cullingMask = 1 << ShowcaseLayer;
            view.targetTexture = target;
            view.nearClipPlane = 0.1f;
            view.farClipPlane = 30f;
            view.allowHDR = false;
            view.allowMSAA = false;
            view.depth = -10;

            Camera mainCamera = Camera.main;
            if (mainCamera != null)
                mainCamera.cullingMask &= ~(1 << ShowcaseLayer);
        }

        private void LateUpdate()
        {
            if (!built)
            {
                if (startFrame < 0)
                    startFrame = Time.frameCount;

                // RunnerVisual 是运行时挂上去的，Awake 时可能还没生成，这里每帧兜底查一次。
                if (source == null)
                {
                    var visual = UnityEngine.Object.FindFirstObjectByType<RunnerVisual>();
                    if (visual != null)
                        source = visual.transform;
                }

                // 等几帧，让 RunnerVisual 把待机姿势摆好再克隆，否则拿到的是建模时的初始姿态。
                if (source != null && Time.frameCount > startFrame + 6)
                    BuildCharacter();
            }

            if (pivot != null)
            {
                spin += spinVelocity * Time.unscaledDeltaTime * 8f;
                spinVelocity = Mathf.Lerp(spinVelocity, 0f, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
                pivot.localRotation = Quaternion.Euler(0f, spin, 0f);
            }
        }

        private void BuildCharacter()
        {
            built = true;

            var clone = Instantiate(source.gameObject);
            clone.name = "Showcase Character";
            clone.transform.SetParent(pivot, false);
            clone.transform.localPosition = Vector3.zero;
            clone.transform.localRotation = Quaternion.identity;
            SetLayer(clone);

            var renderers = clone.GetComponentsInChildren<Renderer>(true);
            bool first = true;
            var bounds = new Bounds(Vector3.zero, Vector3.one);
            foreach (Renderer part in renderers)
            {
                if (part == null || !part.enabled)
                    continue;
                if (first)
                {
                    bounds = part.bounds;
                    first = false;
                }
                else
                {
                    bounds.Encapsulate(part.bounds);
                }
            }

            if (first)
                return;

            clone.transform.position -= new Vector3(0f, bounds.min.y, 0f);
            float height = Mathf.Max(0.5f, bounds.size.y);
            view.orthographicSize = height * 0.76f;
            view.transform.localPosition = new Vector3(0f, height * 0.52f, -6f);
        }

        private void SetLayer(GameObject go)
        {
            go.layer = ShowcaseLayer;
            foreach (Transform child in go.transform)
                SetLayer(child.gameObject);
        }

        private void OnDestroy()
        {
            if (view != null)
                view.targetTexture = null;
            if (target != null)
            {
                target.Release();
                Destroy(target);
            }
        }
    }
}
