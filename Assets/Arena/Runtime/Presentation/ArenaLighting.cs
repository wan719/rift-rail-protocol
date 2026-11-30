using UnityEngine;
using UnityEngine.Rendering;

namespace RiftRail
{
    /// <summary>
    /// 让侧视画面读得出体积：把方向光斜过来、开软阴影、压低环境光。
    /// 只改运行时状态，不动场景和管线资产；批量模式下直接跳过。
    /// </summary>
    public sealed class ArenaLighting : MonoBehaviour
    {
        private void Start()
        {
            if (Application.isBatchMode)
                return;

            Light sun = FindSun();
            if (sun == null)
                return;

            sun.transform.rotation = Quaternion.Euler(42f, -36f, 0f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.45f;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.26f, 0.30f, 0.37f);
        }

        private static Light FindSun()
        {
            Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (Light light in lights)
                if (light.type == LightType.Directional)
                    return light;
            return null;
        }
    }
}
