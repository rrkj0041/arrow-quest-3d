using UnityEngine;

namespace ArrowQuest.Gameplay
{
    /// <summary>
    /// Smooth camera that frames the puzzle board for any aspect ratio (tall phones, tablets,
    /// landscape browser windows) and flies over the world map. Small shakes for feedback.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        private Camera _cam;
        private Vector3 _targetPos;
        private Quaternion _targetRot;
        private float _shake;
        private bool _snapNext = true;

        // Board framing (kept so we can re-frame when the window is resized, e.g. WebGL).
        private bool _framingBoard;
        private Vector3 _boardCenter;
        private int _boardW, _boardH;
        private float _lastAspect;
        private float _zoom = 1f;
        private Vector2 _pan;
        private float _boardDist;

        // Map
        private float _mapZ;
        private Vector3 _mapOrigin;

        public Camera Camera => _cam;
        public const float BoardPitch = 62f;
        public const float MapPitch = 52f;

        public void Initialize(Camera cam)
        {
            _cam = cam;
            _targetPos = cam.transform.position;
            _targetRot = cam.transform.rotation;
        }

        public void SnapNext() => _snapNext = true;

        private static float Aspect => Screen.height > 0 ? Screen.width / (float)Screen.height : 0.5625f;

        public void FrameBoard(Vector3 center, int width, int height)
        {
            _framingBoard = true;
            _zoom = 1f;
            _pan = Vector2.zero;
            _boardCenter = center;
            _boardW = width;
            _boardH = height;
            ComputeBoardFraming();
        }

        private void ComputeBoardFraming()
        {
            _lastAspect = Aspect;
            float vHalf = _cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float hHalf = Mathf.Atan(Mathf.Tan(vHalf) * _lastAspect);
            // Board half extents plus a margin for the exit border and arrows leaving.
            float halfW = _boardW * 0.5f * 1.1f + 1.8f; // side margin so no arrow touches the screen edge
            float halfD = _boardH * 0.5f + 1.1f;
            float pitch = BoardPitch * Mathf.Deg2Rad;
            float distW = halfW / Mathf.Tan(hHalf);
            // Depth seen at an angle: vertical extent ~ halfD * sin(pitch). Reserve ~30% for HUD bars.
            float distD = (halfD * Mathf.Sin(pitch) + 0.6f) / Mathf.Tan(vHalf) / 0.72f;
            float dist = Mathf.Max(distW, distD, 7f);
            _boardDist = dist;
            dist /= _zoom;
            Quaternion rot = Quaternion.Euler(BoardPitch, 0f, 0f);
            // Shift the look point slightly toward the camera so the board sits a bit lower
            // than centre (the top HUD is taller than the bottom one).
            Vector3 look = _boardCenter + new Vector3(_pan.x, 0f, 0.25f + _pan.y);
            _targetPos = look - rot * Vector3.forward * dist;
            _targetRot = rot;
        }

        // ---- board zoom / pan (big snake boards) ----
        public float MaxZoom => Mathf.Max(1f, _boardW / 10f);
        public float Zoom => _zoom;

        public void ResetBoardZoom()
        {
            _zoom = 1f;
            _pan = Vector2.zero;
            if (_framingBoard) ComputeBoardFraming();
        }

        private void ClampPan()
        {
            float lim = _boardW * 0.5f * (1f - 1f / _zoom) + 0.5f * (_zoom > 1.01f ? 1f : 0f);
            _pan.x = Mathf.Clamp(_pan.x, -lim, lim);
            _pan.y = Mathf.Clamp(_pan.y, -lim, lim);
            if (_zoom <= 1.001f) _pan = Vector2.zero;
        }

        /// <summary>Zoom by a factor toward a screen point.</summary>
        public void ZoomBoard(float factor, Vector2 screen)
        {
            if (!_framingBoard) return;
            float old = _zoom;
            _zoom = Mathf.Clamp(_zoom * factor, 1f, MaxZoom);
            if (Mathf.Approximately(old, _zoom)) return;
            Ray ray = _cam.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, _boardCenter);
            if (plane.Raycast(ray, out float d))
            {
                Vector3 p = ray.GetPoint(d) - (_boardCenter + new Vector3(_pan.x, 0f, _pan.y));
                float k = 1f - old / _zoom;
                _pan += new Vector2(p.x, p.z) * k;
            }
            ClampPan();
            ComputeBoardFraming();
        }

        /// <summary>Drag the zoomed board by a screen delta in pixels.</summary>
        public void PanBoard(Vector2 deltaPixels)
        {
            if (!_framingBoard || _zoom <= 1.001f) return;
            float vHalf = _cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float unitsPerPixel = 2f * (_boardDist / _zoom) * Mathf.Tan(vHalf) / Mathf.Max(1, Screen.height);
            _pan -= new Vector2(deltaPixels.x, deltaPixels.y / Mathf.Sin(BoardPitch * Mathf.Deg2Rad)) * unitsPerPixel;
            ClampPan();
            ComputeBoardFraming();
        }

        /// <summary>Centre a zoomed-in board on a world point (hint).</summary>
        public void FocusBoard(Vector3 world)
        {
            if (!_framingBoard || _zoom <= 1.001f) return;
            _pan = new Vector2(world.x - _boardCenter.x, world.z - _boardCenter.z);
            ClampPan();
            ComputeBoardFraming();
        }

        public void ShowMap(Vector3 origin, float z)
        {
            _framingBoard = false;
            _mapOrigin = origin;
            SetMapScroll(z);
        }

        public void SetMapScroll(float z)
        {
            _mapZ = z;
            Quaternion rot = Quaternion.Euler(MapPitch, 0f, 0f);
            float dist = Aspect < 1f ? 28f : 18f;
            Vector3 look = _mapOrigin + new Vector3(0f, 0f, z);
            _targetPos = look - rot * Vector3.forward * dist;
            _targetRot = rot;
        }

        public float MapScroll => _mapZ;

        /// <summary>A static menu shot over the current world (behind the main menu).</summary>
        public void ShowMenuShot(Vector3 center)
        {
            _framingBoard = false;
            Quaternion rot = Quaternion.Euler(18f, 0f, 0f);
            _targetPos = center + new Vector3(0f, 6f, -22f);
            _targetRot = rot;
        }

        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        private void LateUpdate()
        {
            if (_cam == null) return;
            if (_framingBoard && !Mathf.Approximately(_lastAspect, Aspect)) ComputeBoardFraming();
            Transform t = _cam.transform;
            if (_snapNext)
            {
                t.SetPositionAndRotation(_targetPos, _targetRot);
                _snapNext = false;
            }
            else
            {
                float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f);
                t.SetPositionAndRotation(Vector3.Lerp(t.position, _targetPos, k), Quaternion.Slerp(t.rotation, _targetRot, k));
            }
            if (_shake > 0.001f)
            {
                t.position += Random.insideUnitSphere * _shake;
                _shake = Mathf.MoveTowards(_shake, 0f, Time.unscaledDeltaTime * 0.6f);
            }
        }
    }
}
