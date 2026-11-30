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

            sun.transform.rotation = Quaternion.Euler(48f, -40f, 0f);
            sun.intensity = 1.05f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.35f;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.45f;

            // 水墨背景是浅色，环境光要提上来，否则墨线和角色会糊成一块。
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.60f, 0.65f, 0.70f);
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
