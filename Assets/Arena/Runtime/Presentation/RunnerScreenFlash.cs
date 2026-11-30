using UnityEngine;
using UnityEngine.UI;

namespace RiftRail
{
    /// <summary>
    /// Full-screen colour pulse for damage, boss kills and the start of a run.
    /// It is created by the HUD so the scene does not need another prefab.
    /// </summary>
    public sealed class RunnerScreenFlash : MonoBehaviour
    {
        private static RunnerScreenFlash instance;
        private Image image;
        private Color tint;
        private float duration;
        private float remaining;
        private float peakAlpha;

        public static void Create(Canvas canvas)
        {
            if (instance != null || canvas == null)
                return;

            var host = new GameObject("Screen Flash", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            host.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)host.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.SetAsLastSibling();

            var overlay = host.GetComponent<Image>();
            overlay.raycastTarget = false;
            overlay.color = new Color(1f, 1f, 1f, 0f);

            instance = host.AddComponent<RunnerScreenFlash>();
            instance.image = overlay;
        }

        public static void Flash(Color color, float seconds, float alpha)
        {
            if (instance == null)
                return;

            instance.tint = color;
            instance.duration = Mathf.Max(0.01f, seconds);
            instance.remaining = instance.duration;
            instance.peakAlpha = Mathf.Clamp01(alpha);
            instance.image.color = new Color(color.r, color.g, color.b, instance.peakAlpha);
        }

        private void Update()
        {
            if (remaining <= 0f)
                return;

            remaining = Mathf.Max(0f, remaining - Time.deltaTime);
            float k = remaining / duration;
            image.color = new Color(tint.r, tint.g, tint.b, peakAlpha * k * k);
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }
    }
}
