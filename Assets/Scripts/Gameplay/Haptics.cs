using UnityEngine;

namespace ArrowQuest.Gameplay
{
    /// <summary>
    /// Short vibration feedback. On Android uses the platform Vibrator for crisp 15-40 ms
    /// pulses (the VIBRATE permission is added automatically because Handheld.Vibrate is
    /// referenced below). No-op on other platforms or when disabled in Settings.
    /// </summary>
    public static class Haptics
    {
        public static bool Enabled = true;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject _vibrator;
        private static bool _initialized;
        private static int _sdk;

        private static void Init()
        {
            if (_initialized) return;
            _initialized = true;
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    _sdk = version.GetStatic<int>("SDK_INT");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ArrowQuest] Vibrator unavailable: " + e.Message);
                _vibrator = null;
            }
        }

        private static void Vibrate(long ms, int amplitude)
        {
            Init();
            if (_vibrator == null)
            {
                Handheld.Vibrate();
                return;
            }
            try
            {
                if (_sdk >= 26)
                {
                    using (var effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                    using (AndroidJavaObject effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", ms, amplitude))
                    {
                        _vibrator.Call("vibrate", effect);
                    }
                }
                else
                {
                    _vibrator.Call("vibrate", ms);
                }
            }
            catch (System.Exception)
            {
                // Some devices have no vibrator; ignore.
            }
        }
#else
        private static void Vibrate(long ms, int amplitude)
        {
            // Editor / desktop: no vibration hardware. (Handheld only exists on mobile targets.)
        }
#endif

        public static void Light() { if (Enabled) Vibrate(15, 60); }
        public static void Medium() { if (Enabled) Vibrate(30, 140); }
        public static void Success() { if (Enabled) Vibrate(60, 200); }
    }
}
