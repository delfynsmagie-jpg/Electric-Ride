using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ElectricRide.Core
{
    public enum GraphicsLevel { Low, Medium, High, Ultra }

    /// <summary>
    /// Runtime graphics tiers (Faible, Moyen, Élevé, Ultra) applied to the active URP asset.
    /// The level is picked from the device memory on first launch and saved.
    /// </summary>
    public static class GraphicsQuality
    {
        const string PrefKey = "er_graphics_level";
        public static GraphicsLevel Current { get; private set; } = GraphicsLevel.High;

        public static GraphicsLevel DetectDefault()
        {
            int mem = SystemInfo.systemMemorySize;
            int gpu = SystemInfo.graphicsMemorySize;
            if (mem >= 10000 && gpu >= 3000) return GraphicsLevel.Ultra;
            if (mem >= 6000) return GraphicsLevel.High;
            if (mem >= 3500) return GraphicsLevel.Medium;
            return GraphicsLevel.Low;
        }

        public static void ApplySaved()
        {
            var level = PlayerPrefs.HasKey(PrefKey) ? (GraphicsLevel)PlayerPrefs.GetInt(PrefKey) : DetectDefault();
            Apply(level);
        }

        public static void Apply(GraphicsLevel level)
        {
            Current = level;
            PlayerPrefs.SetInt(PrefKey, (int)level);
            Application.targetFrameRate = level == GraphicsLevel.Low ? 30 : 60;
            QualitySettings.vSyncCount = 0;
            // detailed models switch to their light version sooner on modest devices
            QualitySettings.lodBias = level == GraphicsLevel.Low ? 0.55f : level == GraphicsLevel.Medium ? 0.8f : level == GraphicsLevel.High ? 1f : 1.6f;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;
            switch (level)
            {
                case GraphicsLevel.Low:
                    urp.renderScale = 0.7f; urp.shadowDistance = 35f; urp.msaaSampleCount = 1; urp.shadowCascadeCount = 1;
                    break;
                case GraphicsLevel.Medium:
                    urp.renderScale = 0.85f; urp.shadowDistance = 60f; urp.msaaSampleCount = 1; urp.shadowCascadeCount = 1;
                    break;
                case GraphicsLevel.High:
                    urp.renderScale = 1f; urp.shadowDistance = 70f; urp.msaaSampleCount = 2; urp.shadowCascadeCount = 2;
                    break;
                default:
                    urp.renderScale = 1f; urp.shadowDistance = 110f; urp.msaaSampleCount = 4; urp.shadowCascadeCount = 2;
                    break;
            }
        }
    }
}
