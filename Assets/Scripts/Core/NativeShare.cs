using UnityEngine;

namespace ArrowQuest.Core
{
    /// <summary>
    /// Opens the phone's share sheet (WhatsApp, Instagram, ...) with plain text. Android only;
    /// returns false elsewhere so the caller can copy the text instead.
    /// </summary>
    public static class NativeShare
    {
        public static bool ShareText(string text, string chooserTitle = "Share your result")
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var intentClass = new AndroidJavaClass("android.content.Intent"))
                using (var intent = new AndroidJavaObject("android.content.Intent"))
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    intent.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND"));
                    intent.Call<AndroidJavaObject>("setType", "text/plain");
                    intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), text);
                    using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, chooserTitle))
                        activity.Call("startActivity", chooser);
                }
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ArrowQuest] Share failed: " + e.Message);
                return false;
            }
#else
            return false;
#endif
        }
    }
}
