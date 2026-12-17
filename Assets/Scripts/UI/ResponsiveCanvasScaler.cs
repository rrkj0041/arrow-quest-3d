using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>
    /// Chooses the CanvasScaler match so layouts fit both tall phones (20:9) and wider
    /// tablets (4:3): match width on tall screens, height on wide ones.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public sealed class ResponsiveCanvasScaler : MonoBehaviour
    {
        private CanvasScaler _scaler;
        private float _lastAspect;

        private void Awake()
        {
            _scaler = GetComponent<CanvasScaler>();
            Apply();
        }

        private void Update()
        {
            if (!Mathf.Approximately(_lastAspect, Aspect)) Apply();
        }

        private static float Aspect => Screen.height > 0 ? Screen.width / (float)Screen.height : 0.5625f;

        private void Apply()
        {
            _lastAspect = Aspect;
            const float reference = 1080f / 1920f;
            _scaler.matchWidthOrHeight = _lastAspect < reference ? 0f : 1f;
        }
    }
}
