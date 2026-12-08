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
        private string activeId;
        private GameObject spawned;
        private float spin = -22f;
        private float spinVelocity;

        public Texture Texture => target;

        private void Awake() => activeId = CharacterModels.ActiveId;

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

        /// <summary>切换展示的角色（菜单里点底部角色栏时调用）。</summary>
        public void SetCharacter(string id)
        {
            if (id == activeId)
                return;

            activeId = id;
            if (spawned != null)
            {
                Destroy(spawned);
                spawned = null;
            }

            // 表里已经有尺寸，直接重建，不用再等几帧。
            StartCoroutine(RebuildNextFrame());
        }

        /// <summary>等两帧让 Renderer.bounds 刷新，再按模型真实高度取景（不同模型尺寸差很大）。</summary>
        private System.Collections.IEnumerator FitAfterSpawn(GameObject instance)
        {
            yield return null;
            yield return null;
            if (instance == null || view == null)
                yield break;

            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                yield break;

            // 取景高度按表来：不同模型的包围盒来源不一，量出来经常不可靠。
            float height = Mathf.Max(0.5f, CharacterModels.Get(activeId).PortraitHeight);
            view.orthographicSize = height * 0.55f;
            view.transform.localPosition = new Vector3(0f, height * 0.48f, -6f);
        }

        private System.Collections.IEnumerator RebuildNextFrame()
        {
            yield return null;
            built = false;
            if (pivot != null)
                BuildCharacter();
        }

        public void SetSpin(float degrees)
        {
            spin = degrees;
            spinVelocity = 0f;
        }

        /// <summary>把立绘渲染成带透明通道的 PNG，用来做界面稿。</summary>
        public void SavePortrait(string path)
        {
            if (view == null || target == null)
                return;

            view.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
            Destroy(texture);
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

            // 优先用 glTF 角色模型；没有模型时才退回旧的胶囊骨架。
            var profile = CharacterModels.Get(activeId);
            var prefab = Resources.Load<GameObject>(profile.ResourcePath);
            if (prefab != null)
            {
                // 缩放和脚底高度用预量好的表，不再运行时量包围盒，切角色可以立刻重建。
                var instance = Instantiate(prefab, pivot);
                spawned = instance;
                instance.name = "Showcase Character";
                instance.SetActive(true);
                foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                    r.enabled = true;
                instance.transform.localPosition = new Vector3(0f, profile.Lift, 0f);
                instance.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                instance.transform.localScale *= profile.Scale;
                SetLayer(instance);

                // 采样一帧待机动画，立绘就是自然站姿。
                AnimationClip idle = CharacterModels.FindClip(profile.ResourcePath, "Idle");
                if (idle != null)
                    idle.SampleAnimation(instance, idle.length * 0.35f);

                StartCoroutine(FitAfterSpawn(instance));
                return;
            }

            var clone = Instantiate(source.gameObject);
            clone.name = "Showcase Character";
            clone.transform.SetParent(pivot, false);
            clone.transform.localPosition = Vector3.zero;
            clone.transform.localRotation = Quaternion.identity;
            SetLayer(clone);

            // 立绘用自然站姿：腿几乎并拢、手臂自然下垂，不再沿用跑动的迈步姿势。
            var animator = clone.GetComponentInChildren<RunnerVisual>(true);
            if (animator != null)
                Destroy(animator);
            foreach (var part in clone.GetComponentsInChildren<Transform>(true))
                ApplyStandPose(part);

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
            view.orthographicSize = height * 0.56f;
            view.transform.localPosition = new Vector3(0f, height * 0.5f, -6f);
        }

        private static void ApplyStandPose(Transform part)
        {
            switch (part.name)
            {
                // 重心压在后面的腿上，前腿微微放松。
                case "Front leg":
                    part.localRotation = Quaternion.Euler(0f, 0f, 7f);
                    break;
                case "Back leg":
                    part.localRotation = Quaternion.Euler(0f, 0f, -3f);
                    break;
                case "Front leg joint":
                    part.localRotation = Quaternion.Euler(0f, 0f, -9f);
                    break;
                case "Back leg joint":
                    part.localRotation = Quaternion.Euler(0f, 0f, 2f);
                    break;
                // 前手叉腰，后手自然垂；比笔直立正有精神。
                case "Front arm":
                    part.localRotation = Quaternion.Euler(0f, 0f, 24f);
                    break;
                case "Back arm":
                    part.localRotation = Quaternion.Euler(0f, 0f, -9f);
                    break;
                case "Front arm joint":
                    part.localRotation = Quaternion.Euler(0f, 0f, -86f);
                    break;
                case "Back arm joint":
                    part.localRotation = Quaternion.Euler(0f, 0f, -14f);
                    break;
            }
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
