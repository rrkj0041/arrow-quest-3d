using System;
using System.Collections;
using System.Collections.Generic;
using ArrowQuest.Audio;
using ArrowQuest.Controls;
using ArrowQuest.Data;
using ArrowQuest.Economy;
using ArrowQuest.Progression;
using ArrowQuest.Snake;
using ArrowQuest.Visuals;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArrowQuest.Gameplay
{
    /// <summary>
    /// Runs a snake-arrow board in 3D: builds the picture-shaped dot board for a level, spawns
    /// one <see cref="SnakeArrowView"/> per arrow, turns taps into <see cref="SnakeBoard"/> moves
    /// and animates them (slide out along the path, bounce off a blocker, picture reveal).
    /// Also handles board zoom / pan for the big late-game boards.
    /// </summary>
    public sealed class PuzzleManager : MonoBehaviour
    {
        private MaterialLibrary _materials;
        private EffectsManager _fx;
        private AudioManager _audio;
        private CameraRig _rig;
        private InputManager _input;

        private Transform _boardRoot;
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private readonly List<GameObject> _boardParts = new List<GameObject>();
        private readonly Dictionary<int, SnakeArrowView> _views = new Dictionary<int, SnakeArrowView>();
        private readonly HashSet<int> _animating = new HashSet<int>();
        private Material[] _arrowMats;
        private Material _highlightMat;
        private Material _pictureMat;
        private int _hinted = -1;
        private float _hintUntil;
        private float _pinchDist;
        private int _bonusHearts;

        public SnakeBoard Board { get; private set; }
        public LevelDefinition Level { get; private set; }
        public bool InputEnabled { get; set; }
        public int N => Board != null ? Board.N : 0;
        /// <summary>Tutorial filter: return false to ignore a tap on an arrow.</summary>
        public Func<int, bool> TapFilter;

        /// <summary>Free power-ups left from this level's allowance.</summary>
        public int FreeHints { get; private set; }
        public int FreeAutos { get; private set; }
        public int FreeErasers { get; private set; }

        public event Action<int, SnakeTapResult> ArrowTapped;
        public event Action<bool> SessionFinished; // true = board cleared
        public event Action StateChanged;

        public Vector3 BoardCenter => _boardRoot.position;
        public float Progress => Board == null || Board.Total == 0 ? 0f : 1f - Board.Remaining / (float)Board.Total;

        public void Initialize(MaterialLibrary materials, EffectsManager fx, AudioManager audio, CameraRig rig, InputManager input)
        {
            _materials = materials;
            _fx = fx;
            _audio = audio;
            _rig = rig;
            _input = input;
            _boardRoot = new GameObject("Board").transform;
            _boardRoot.SetParent(transform, false);
            _input.PointerUp += OnPointerUp;
            _input.Drag += OnDrag;
            _highlightMat = _materials.Unlit(new Color(1f, 1f, 0.75f), "snakehint");
        }

        // ------------------------------------------------------------------ Load
        public void Load(LevelDefinition level, SnakeLevel snake, WorldData theme, ArrowThemeDef palette, int bonusHearts = 0)
        {
            Clear();
            Level = level;
            _bonusHearts = bonusHearts;
            Board = new SnakeBoard(snake, bonusHearts);
            FreeHints = snake.Config.Hints;
            FreeAutos = snake.Config.Pulls;
            FreeErasers = snake.Config.Erasers;

            MakePalette(palette);

            BuildBoard(theme);
            SpawnArrows();
            _rig.FrameBoard(_boardRoot.position, Board.N, Board.N);
            InputEnabled = true;
            StateChanged?.Invoke();
        }

        private void MakePalette(ArrowThemeDef palette)
        {
            _arrowMats = new Material[palette.Colors.Length];
            for (int i = 0; i < _arrowMats.Length; i++) _arrowMats[i] = _materials.Lit(Hex(palette.Colors[i]), 0.05f, 0.65f, "snake");
        }

        /// <summary>Recolours the arrows on the board (theme picked in the shop).</summary>
        public void ApplyPalette(ArrowThemeDef palette)
        {
            if (Board == null) return;
            MakePalette(palette);
            foreach (KeyValuePair<int, SnakeArrowView> kv in _views) kv.Value.SetMaterial(_arrowMats[kv.Key % _arrowMats.Length]);
        }

        public static Color Hex(uint rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        public void Clear()
        {
            StopAllCoroutines();
            foreach (SnakeArrowView v in _views.Values) if (v != null) Destroy(v.gameObject);
            _views.Clear();
            _animating.Clear();
            foreach (GameObject g in _boardParts) if (g != null) Destroy(g);
            _boardParts.Clear();
            foreach (UnityEngine.Object o in _owned) if (o != null) Destroy(o);
            _owned.Clear();
            _hinted = -1;
            InputEnabled = false;
            Board = null;
            _rig.ResetBoardZoom();
        }

        private void BuildBoard(WorldData t)
        {
            int n = Board.N;
            float w = n + 1.2f;
            Part("Slab", ProceduralMeshes.RoundedBoard(w, w, 0.6f, 0.6f), _materials.Lit(t.BoardTop, 0f, 0.5f, "boardtop"), Vector3.zero, true);
            Part("Base", ProceduralMeshes.RoundedBoard(w + 0.6f, w + 0.6f, 0.8f, 0.4f), _materials.Lit(t.BoardSide, 0f, 0.3f, "boardside"), new Vector3(0f, -0.35f, 0f), true);

            // Picture-shaped dot grid (the "pegs") drawn into one texture.
            Texture2D pegs = PegTexture(Board.Level, t);
            _owned.Add(pegs);
            var pegMat = new Material(_materials.Transparent(Color.white, null, "pegbase")) { mainTexture = pegs };
            _owned.Add(pegMat);
            Part("Pegs", Quad(n), pegMat, new Vector3(0f, 0.01f, 0f), false);

            // Hidden picture, revealed when the board is clear.
            Texture2D pic = PictureTexture(Board.Level);
            _owned.Add(pic);
            _pictureMat = new Material(_materials.Transparent(Color.white, null, "picbase")) { mainTexture = pic };
            SetAlpha(_pictureMat, 0f);
            _owned.Add(_pictureMat);
            Part("Picture", Quad(n), _pictureMat, new Vector3(0f, 0.03f, 0f), false);
        }

        private static void SetAlpha(Material m, float a)
        {
            var c = new Color(1f, 1f, 1f, a);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        private Mesh Quad(int n)
        {
            float h = n * 0.5f;
            var m = new Mesh { name = "BoardQuad" };
            m.vertices = new[] { new Vector3(-h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h), new Vector3(h, 0, -h) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            _owned.Add(m);
            return m;
        }

        /// <summary>Soft tinted cells and a peg dot per board dot; transparent outside the picture.</summary>
        private static Texture2D PegTexture(SnakeLevel lv, WorldData t)
        {
            int n = lv.N, px = Mathf.Clamp(1024 / n, 20, 64), size = n * px;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var cols = new Color32[size * size];
            Color cell = Color.Lerp(t.CellDark, Color.white, 0.35f);
            Color dot = Color.Lerp(t.BoardSide, Color.black, 0.35f); dot.a = 0.55f;
            float rDot = px * 0.065f;
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    if (!lv.Mask[r, c]) continue;
                    // texture row 0 is the bottom: board row 0 is the top
                    int oy = (n - 1 - r) * px, ox = c * px;
                    for (int y = 0; y < px; y++)
                        for (int x = 0; x < px; x++)
                        {
                            float dx = x + 0.5f - px * 0.5f, dy = y + 0.5f - px * 0.5f;
                            float d = Mathf.Sqrt(dx * dx + dy * dy);
                            Color col = cell; col.a = 0.32f;
                            if (d < rDot + 1f) col = Color.Lerp(dot, col, Mathf.Clamp01(d - rDot));
                            cols[(oy + y) * size + ox + x] = col;
                        }
                }
            tex.SetPixels32(cols);
            tex.Apply(true);
            return tex;
        }

        /// <summary>The level's picture drawn smooth at high resolution, shaded with a dark outline (Slinqo reveal).</summary>
        private static Texture2D PictureTexture(SnakeLevel lv)
        {
            const int S = 768;
            var inside = new bool[S * S];
            for (int j = 0; j < S; j++)
                for (int i = 0; i < S; i++)
                    inside[j * S + i] = lv.PictureAt((i + .5) / S * 2 - 1, (j + .5) / S * 2 - 1);
            uint[] palette = { 0xFF8787, 0x74C0FC, 0xFFD43B, 0xB197FC, 0x63E6BE, 0xFFA94D, 0xF783AC, 0x8CE99A };
            Color baseCol = Hex(palette[lv.Level % palette.Length]);
            Color ink = baseCol * 0.45f; ink.a = 1f;
            int y0 = S, y1 = 0;
            for (int j = 0; j < S; j++) for (int i = 0; i < S; i++) if (inside[j * S + i]) { y0 = Mathf.Min(y0, j); y1 = Mathf.Max(y1, j); }
            int T = Mathf.Max(3, S / 110);
            // Erode the picture by T pixels (separable box test) to find the outline band.
            var rowOk = new bool[S * S];
            for (int j = 0; j < S; j++)
            {
                int run = 0;
                var runs = new int[S];
                for (int i = 0; i < S; i++) { run = inside[j * S + i] ? run + 1 : 0; runs[i] = run; }
                for (int i = 0; i < S; i++) { int r = i + T; rowOk[j * S + i] = r < S && i - T >= 0 && runs[r] >= 2 * T + 1; }
            }
            var core = new bool[S * S];
            for (int i = 0; i < S; i++)
            {
                int run = 0;
                var runs = new int[S];
                for (int j = 0; j < S; j++) { run = rowOk[j * S + i] ? run + 1 : 0; runs[j] = run; }
                for (int j = 0; j < S; j++) { int r = j + T; core[j * S + i] = r < S && j - T >= 0 && runs[r] >= 2 * T + 1; }
            }
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var cols = new Color32[S * S];
            for (int j = 0; j < S; j++)
                for (int i = 0; i < S; i++)
                {
                    if (!inside[j * S + i]) continue;
                    bool edge = !core[j * S + i];
                    float tt = (j - y0) / (float)Mathf.Max(1, y1 - y0);
                    float lift = .35f * (1 - tt) - .12f * tt;
                    Color c = edge ? ink : (lift > 0 ? Color.Lerp(baseCol, Color.white, lift) : Color.Lerp(baseCol, Color.black, -lift));
                    c.a = 1f;
                    // picture row j=0 is the top of the board: texture row 0 is the bottom
                    cols[(S - 1 - j) * S + i] = c;
                }
            tex.SetPixels32(cols);
            tex.Apply(true);
            return tex;
        }

        private GameObject Part(string name, Mesh mesh, Material mat, Vector3 localPos, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_boardRoot, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            _boardParts.Add(go);
            return go;
        }

        private void SpawnArrows()
        {
            foreach (SnakeArrowView v in _views.Values) if (v != null) Destroy(v.gameObject);
            _views.Clear();
            foreach (SnakePiece p in Board.Level.Pieces)
            {
                if (!Board.IsLive(p.Id)) continue;
                var go = new GameObject("Arrow" + p.Id);
                go.transform.SetParent(_boardRoot, false);
                var v = go.AddComponent<SnakeArrowView>();
                v.Build(p, Board.N, _arrowMats[p.Id % _arrowMats.Length], _highlightMat);
                _views[p.Id] = v;
            }
        }

        // ------------------------------------------------------------------ Input
        private void OnPointerUp(Vector2 screen, bool isTap)
        {
            if (!isTap || !InputEnabled || Board == null || UnityEngine.Input.touchCount > 1) return;
            int id = PickArrow(screen);
            if (id > 0) TapArrow(id);
        }

        /// <summary>Arrow under a screen point: the board cell under the pointer, or the nearest arrow cell close by.</summary>
        public int PickArrow(Vector2 screen)
        {
            Ray ray = _rig.Camera.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, _boardRoot.position + Vector3.up * SnakeArrowView.Height);
            if (!plane.Raycast(ray, out float dist)) return 0;
            Vector3 local = _boardRoot.InverseTransformPoint(ray.GetPoint(dist));
            int n = Board.N;
            float fc = local.x + (n - 1) * 0.5f, fr = (n - 1) * 0.5f - local.z;
            int c0 = Mathf.RoundToInt(fc), r0 = Mathf.RoundToInt(fr);
            int id = Board.IdAt(r0, c0);
            if (id > 0 && !_animating.Contains(id)) return id;
            // Forgiving taps: nearest live cell within ~0.7 cells.
            float best = 0.7f * 0.7f; int bestId = 0;
            for (int r = r0 - 1; r <= r0 + 1; r++)
                for (int c = c0 - 1; c <= c0 + 1; c++)
                {
                    int q = Board.IdAt(r, c);
                    if (q <= 0 || _animating.Contains(q)) continue;
                    float d = (r - fr) * (r - fr) + (c - fc) * (c - fc);
                    if (d < best) { best = d; bestId = q; }
                }
            return bestId;
        }

        private void OnDrag(Vector2 delta)
        {
            if (Board == null || !InputEnabled || UnityEngine.Input.touchCount > 1) return;
            _rig.PanBoard(delta);
        }

        private void Update()
        {
            if (_hinted >= 0 && Time.unscaledTime > _hintUntil) ClearHint();
            if (Board == null || !InputEnabled) return;

            float wheel = UnityEngine.Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f && !InputManager.IsOverUi()) _rig.ZoomBoard(Mathf.Exp(wheel * 0.18f), UnityEngine.Input.mousePosition);

            if (UnityEngine.Input.touchCount == 2)
            {
                Touch a = UnityEngine.Input.GetTouch(0), b = UnityEngine.Input.GetTouch(1);
                float d = Vector2.Distance(a.position, b.position);
                if (b.phase == TouchPhase.Began || _pinchDist <= 0f) _pinchDist = d;
                else if (d > 1f) { _rig.ZoomBoard(d / _pinchDist, (a.position + b.position) * 0.5f); _pinchDist = d; }
            }
            else _pinchDist = 0f;

            if (_hinted >= 0 && _views.TryGetValue(_hinted, out SnakeArrowView hv))
                hv.SetHighlight(Mathf.Repeat(Time.unscaledTime * 3f, 1f) < 0.6f);
        }

        // ------------------------------------------------------------------ Moves
        public SnakeArrowView ViewAt(int id) => _views.TryGetValue(id, out SnakeArrowView v) ? v : null;

        public Vector3 ArrowWorldPosition(int id)
        {
            SnakeArrowView v = ViewAt(id);
            return v != null ? v.transform.TransformPoint(v.HeadPosition) : _boardRoot.position;
        }

        public void TapArrow(int id)
        {
            if (!InputEnabled || Board == null || Board.Won || Board.Lost || _animating.Contains(id)) return;
            if (TapFilter != null && !TapFilter(id)) return;
            ClearHint();
            SnakeTapResult r = Board.Tap(id, out var blocker);
            switch (r)
            {
                case SnakeTapResult.Removed:
                case SnakeTapResult.Erased:
                    AnimateExit(id, r == SnakeTapResult.Erased);
                    break;
                case SnakeTapResult.Blocked:
                    StartCoroutine(Bounce(id, blocker.Value.id, blocker.Value.steps));
                    break;
                default:
                    return;
            }
            ArrowTapped?.Invoke(id, r);
            StateChanged?.Invoke();
            CheckEnd();
        }

        private void AnimateExit(int id, bool erased)
        {
            SnakeArrowView v = ViewAt(id);
            if (v == null) return;
            _views.Remove(id);
            _audio.Play(Sfx.Slide);
            Haptics.Light();
            Color c = _arrowMats[id % _arrowMats.Length].color;
            _fx.Sparkle(v.transform.TransformPoint(v.HeadPosition) + Vector3.up * 0.2f, erased ? Color.white : c, 10);
            StartCoroutine(Exit(v));
        }

        private IEnumerator Exit(SnakeArrowView v)
        {
            float dist = Board != null ? Board.N + v.BodyLength + 3f : 20f;
            float dur = Mathf.Min(0.9f, 0.3f + dist * 0.018f);
            float t = 0f;
            _audio.Play(Sfx.Exit, 0.6f, 1f + UnityEngine.Random.Range(-0.05f, 0.1f));
            while (t < 1f && v != null)
            {
                t += Time.unscaledDeltaTime / dur;
                v.SetOffset(dist * t * t);
                yield return null;
            }
            if (v != null) Destroy(v.gameObject);
        }

        private IEnumerator Bounce(int id, int blockerId, int steps)
        {
            SnakeArrowView v = ViewAt(id);
            if (v == null) yield break;
            _animating.Add(id);
            Haptics.Medium();
            float reach = steps + 0.32f;
            const float dur = 0.5f;
            float t = 0f;
            bool hit = false;
            while (t < 1f && v != null)
            {
                t += Time.unscaledDeltaTime / dur;
                float k = t < .45f ? t / .45f : 1f - (t - .45f) / .55f;
                v.SetOffset(reach * Mathf.Clamp01(k));
                if (!hit && t >= .45f)
                {
                    hit = true;
                    _audio.Play(Sfx.Blocked);
                    _rig.Shake(0.05f);
                    StartCoroutine(Flash(blockerId));
                }
                yield return null;
            }
            if (v != null) v.SetOffset(0f);
            _animating.Remove(id);
        }

        private IEnumerator Flash(int id)
        {
            SnakeArrowView v = ViewAt(id);
            if (v == null) yield break;
            for (int i = 0; i < 3 && v != null; i++)
            {
                v.SetHighlight(true);
                yield return new WaitForSecondsRealtime(0.08f);
                if (v != null) v.SetHighlight(id == _hinted);
                yield return new WaitForSecondsRealtime(0.06f);
            }
        }

        private void CheckEnd()
        {
            if (Board.Won)
            {
                InputEnabled = false;
                StartCoroutine(Reveal());
            }
            else if (Board.Lost)
            {
                InputEnabled = false;
                StartCoroutine(After(0.6f, () => SessionFinished?.Invoke(false)));
            }
        }

        private IEnumerator Reveal()
        {
            yield return new WaitForSecondsRealtime(0.45f);
            _rig.ResetBoardZoom();
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / 0.7f;
                SetAlpha(_pictureMat, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            SessionFinished?.Invoke(true);
        }

        private static IEnumerator After(float s, Action a)
        {
            yield return new WaitForSecondsRealtime(s);
            a();
        }

        /// <summary>Starts the board again (same level, fresh hearts and free power-ups).</summary>
        public void Restart()
        {
            if (Board == null) return;
            _audio.Play(Sfx.Undo, 1f, 0.8f);
            StopAllCoroutines();
            SnakeLevel lv = Board.Level;
            Board = new SnakeBoard(lv, _bonusHearts);
            FreeHints = lv.Config.Hints; FreeAutos = lv.Config.Pulls; FreeErasers = lv.Config.Erasers;
            _animating.Clear();
            SetAlpha(_pictureMat, 0f);
            SpawnArrows();
            _hinted = -1;
            InputEnabled = true;
            StateChanged?.Invoke();
        }

        /// <summary>Continue after buying a heart on the out-of-hearts screen.</summary>
        public void Revive()
        {
            if (Board == null) return;
            Board.AddHeart();
            InputEnabled = true;
            StateChanged?.Invoke();
        }

        // ------------------------------------------------------------------ Power-ups
        public int FreeLeft(PowerUp p) => p == PowerUp.Hint ? FreeHints : p == PowerUp.Auto ? FreeAutos : FreeErasers;

        /// <summary>Uses one from the level allowance if any; returns false if none left.</summary>
        public bool ConsumeFree(PowerUp p)
        {
            if (FreeLeft(p) <= 0) return false;
            if (p == PowerUp.Hint) FreeHints--;
            else if (p == PowerUp.Auto) FreeAutos--;
            else FreeErasers--;
            return true;
        }

        public bool CanUsePowerUp(PowerUp p)
        {
            if (Board == null || Board.Won || Board.Lost || !InputEnabled) return false;
            if (p == PowerUp.Eraser) return !Board.EraserArmed;
            return FreeArrowIds().Count > 0;
        }

        private List<int> FreeArrowIds()
        {
            List<int> f = Board.FreeIds();
            f.RemoveAll(_animating.Contains);
            return f;
        }

        public void ApplyPowerUp(PowerUp p)
        {
            List<int> free = FreeArrowIds();
            switch (p)
            {
                case PowerUp.Hint:
                    if (free.Count == 0) return;
                    ShowHintOn(free[UnityEngine.Random.Range(0, free.Count)], 4f);
                    _rig.FocusBoard(ArrowWorldPosition(_hinted));
                    break;
                case PowerUp.Auto:
                    if (free.Count == 0) return;
                    int id = free[UnityEngine.Random.Range(0, free.Count)];
                    ClearHint();
                    Board.ForceRemove(id);
                    AnimateExit(id, false);
                    ArrowTapped?.Invoke(id, SnakeTapResult.Removed);
                    CheckEnd();
                    break;
                case PowerUp.Eraser:
                    Board.EraserArmed = true;
                    break;
            }
            StateChanged?.Invoke();
        }

        public void CancelEraser()
        {
            if (Board != null) Board.EraserArmed = false;
            StateChanged?.Invoke();
        }

        private void ShowHintOn(int id, float seconds)
        {
            ClearHint();
            _hinted = id;
            _hintUntil = Time.unscaledTime + seconds;
            ViewAt(id)?.SetHighlight(true);
        }

        /// <summary>Tutorial pointer: highlight without spending a hint.</summary>
        public void HighlightArrow(int id, bool on)
        {
            if (on) ShowHintOn(id, float.MaxValue);
            else if (_hinted == id) ClearHint();
        }

        private void ClearHint()
        {
            if (_hinted >= 0) ViewAt(_hinted)?.SetHighlight(false);
            _hinted = -1;
        }
    }
}
