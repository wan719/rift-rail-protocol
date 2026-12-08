using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RiftRail
{
    /// <summary>开始界面背景的下雪：远景小雪 + 近景大雪两层，出界后从顶部重新落下。</summary>
    public sealed class Snowfall : MonoBehaviour
    {
        private const int FarCount = 68;
        private const int NearCount = 12;

        private readonly List<RectTransform> flakes = new List<RectTransform>();
        private readonly List<float> speeds = new List<float>();
        private readonly List<float> drifts = new List<float>();
        private float width = 1280f;
        private float height = 720f;

        public static Snowfall Attach(RectTransform parent)
        {
            var root = new GameObject("Snow", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var snow = root.AddComponent<Snowfall>();
            snow.Build();
            return snow;
        }

        private void Build()
        {
            var random = new System.Random(7);
            for (int i = 0; i < FarCount; i++)
            {
                float size = 2.5f + (float)random.NextDouble() * 5f;
                Add(size, 0.25f + (float)random.NextDouble() * 0.4f,
                    20f + (float)random.NextDouble() * 46f,
                    -8f + (float)random.NextDouble() * 16f, random);
            }

            for (int i = 0; i < NearCount; i++)
            {
                float size = 9f + (float)random.NextDouble() * 11f;
                Add(size, 0.16f + (float)random.NextDouble() * 0.14f,
                    70f + (float)random.NextDouble() * 50f,
                    -14f + (float)random.NextDouble() * 28f, random);
            }
        }

        private void Add(float size, float alpha, float speed, float drift, System.Random random)
        {
            Image flake = MenuSkin.MakeImage(transform, "Flake", HudSkin.Dot(), new Color(1f, 1f, 1f, alpha));
            var rect = flake.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(-width * 0.5f + (float)random.NextDouble() * width,
                -height * 0.5f + (float)random.NextDouble() * height);

            flakes.Add(rect);
            speeds.Add(speed);
            drifts.Add(drift);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < flakes.Count; i++)
            {
                RectTransform flake = flakes[i];
                if (flake == null)
                    continue;

                Vector2 position = flake.anchoredPosition;
                position.y -= speeds[i] * dt;
                position.x += drifts[i] * dt;

                if (position.y < -height * 0.5f - 30f)
                {
                    position.y = height * 0.5f + 30f;
                    position.x = -width * 0.5f + Random.value * width;
                }

                if (position.x < -width * 0.5f - 30f)
                    position.x = width * 0.5f + 30f;
                else if (position.x > width * 0.5f + 30f)
                    position.x = -width * 0.5f - 30f;

                flake.anchoredPosition = position;
            }
        }
    }
}
