using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ArrowQuest.Core
{
    /// <summary>
    /// Keeps the picture sharp: on PC the window opens as a tall portrait window sized to the
    /// monitor (a remembered tiny window is ignored), and the 3D view gets more anti-aliasing and
    /// is supersampled when the window has few pixels, within what a laptop GPU handles smoothly.
    /// </summary>
    public sealed class DisplayQuality : MonoBehaviour
    {
        private const float TargetPixels = 2.4e6f; // supersample small windows up to ~2.4 MP
        private int _w, _h;

        public static void Install(GameObject host)
        {
            SizeDesktopWindow();
            host.AddComponent<DisplayQuality>();
        }

        private static bool HasArg(string name)
        {
            foreach (string a in Environment.GetCommandLineArgs()) if (a == name) return true;
            return false;
        }

        private static void SizeDesktopWindow()
        {
            if (Application.isEditor || Application.isMobilePlatform || Application.platform == RuntimePlatform.WebGLPlayer) return;
            if (HasArg("-screen-width") || HasArg("-screen-height")) return; // explicit size (QA tours)
            if (Screen.fullScreenMode != FullScreenMode.Windowed) return;
            Resolution d = Screen.currentResolution;
            int h = Mathf.RoundToInt(d.height * 0.9f);
            int w = Mathf.RoundToInt(h * 9f / 16f);
            if (Screen.height >= h - 4 && Screen.width >= w - 4) return;
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
        }

        private void Update()
        {
            if (Screen.width == _w && Screen.height == _h) return;
            _w = Screen.width;
            _h = Screen.height;
            Apply();
        }

        private void Apply()
        {
            if (Application.isEditor) return; // never rewrite the project's pipeline asset
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            bool mobile = Application.isMobilePlatform;
            bool web = Application.platform == RuntimePlatform.WebGLPlayer;
            urp.msaaSampleCount = mobile ? (SystemInfo.systemMemorySize >= 3000 ? 4 : 2) : 4;
            float pixels = Mathf.Max(1f, _w * (float)_h);
            float scale = mobile || web ? 1f : Mathf.Clamp(Mathf.Sqrt(TargetPixels / pixels), 1f, 2f);
            urp.renderScale = scale;
            if (!mobile) urp.shadowDistance = 40f;
        }
    }
}
