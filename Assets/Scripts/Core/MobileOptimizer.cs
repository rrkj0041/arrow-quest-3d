using UnityEngine;

namespace ArrowQuest.Core
{
    /// <summary>Runtime performance settings for mid-range Android phones.</summary>
    public static class MobileOptimizer
    {
        public static void Apply(int targetFrameRate, bool shadows)
        {
            Application.targetFrameRate = targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            Input.multiTouchEnabled = true; // two-finger pinch zooms big boards

            if (Application.isMobilePlatform)
            {
                Screen.orientation = ScreenOrientation.Portrait;
                Screen.autorotateToLandscapeLeft = false;
                Screen.autorotateToLandscapeRight = false;
                Screen.autorotateToPortraitUpsideDown = false;
                QualitySettings.antiAliasing = SystemInfo.systemMemorySize >= 3000 ? 4 : 2;
                QualitySettings.shadowDistance = 25f;
                QualitySettings.shadowResolution = ShadowResolution.Medium;
                QualitySettings.lodBias = 1f;
                if (SystemInfo.systemMemorySize < 2500) shadows = false;
            }
            if (!shadows) QualitySettings.shadows = ShadowQuality.Disable;
        }
    }
}
