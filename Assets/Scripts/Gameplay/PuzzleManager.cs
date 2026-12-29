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

        // Long-press path preview
        private LineRenderer _pathLine;
        private Material _trailMat, _redDarkMat;
        // Wrongly tapped arrows stay red; each leaves by itself as soon as its way is clear.
        private readonly HashSet<int> _reds = new HashSet<int>();
        private bool _releasing, _bravoMid, _bravoLate;
        /// <summary>A short cheer to show on screen ("Bravo!", "Chain x3!").</summary>
        public event Action<string> Cheer;
        private Material _pathClearMat, _pathBlockedMat, _blockerMat, _glowMat;
        private int _pathArrow = -1;
        private readonly List<int> _pathBlockers = new List<int>();

        // Idle hint: movable arrows glow after this many seconds without input
        public const float IdleHintSeconds = 20f;
        private float _lastInput;
        private bool _idleGlow;
        private readonly List<int> _glowing = new List<int>();

        // 3D picture reveal
        private GameObject _model;
        private Light _revealLight;
        private bool _showcase;
        private Vector3 _showcasePos;
        private Quaternion _showcaseRot;
        private Vector3 _showcaseScale;

        /// <summary>Okabe-Ito colours: tell-apart-able with the common kinds of colour blindness.</summary>
        public static readonly uint[] ColorblindPalette = { 0xE69F00, 0x56B4E9, 0x009E73, 0xF0E442, 0x0072B2, 0xD55E00 };

        /// <summary>Arrow look; set before <see cref="Load"/> (or call <see cref="ApplyLook"/>).</summary>
        public ArrowSkinDef Skin = ShopManager.Skins[0];
        public bool Colorblind;
        public bool IdleHintsEnabled = true;
        /// <summary>Time Attack: no hearts shown, no picture reveal, the next board follows at once.</summary>
        public bool QuickMode;
        /// <summary>Rotate booster armed: the next tapped arrow turns instead of moving.</summary>
        public bool RotateArmed { get; private set; }
        /// <summary>Power-ups used on this board (for the "no help" achievement).</summary>
        public int PowerUpsUsed { get; private set; }
        /// <summary>Rotate found no clear direction for the tapped arrow.</summary>
        public event Action RotateFailed;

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
            _input.LongPress += OnLongPress;
            _input.LongPressEnd += HidePath;
            _input.AnyInput += () => { _lastInput = Time.unscaledTime; StopIdleGlow(); };
            _highlightMat = _materials.Unlit(new Color(1f, 1f, 0.75f), "snakehint");
            _pathClearMat = _materials.Unlit(new Color(0.25f, 0.9f, 0.35f), "pathclear");
            _pathBlockedMat = _materials.Unlit(new Color(1f, 0.25f, 0.25f), "pathblocked");
            _blockerMat = _materials.Unlit(new Color(1f, 0.18f, 0.18f), "blocker");
            _glowMat = _materials.Unlit(new Color(1f, 0.95f, 0.55f), "idleglow");

            _trailMat = _materials.Transparent(Color.white, null, "exittrail");
            _redDarkMat = _materials.Unlit(new Color(0.62f, 0f, 0.08f), "reddark");
            var lineGo = new GameObject("PathPreview");
            lineGo.transform.SetParent(_boardRoot, false);
            _pathLine = lineGo.AddComponent<LineRenderer>();
            _pathLine.useWorldSpace = false;
            _pathLine.positionCount = 2;
            _pathLine.widthMultiplier = 0.16f;
            _pathLine.numCapVertices = 6;
            _pathLine.alignment = LineAlignment.TransformZ;
            lineGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // lie flat on the board
            _pathLine.shadowCastingMode = ShadowCastingMode.Off;
            _pathLine.receiveShadows = false;
            _pathLine.enabled = false;
        }

        // ------------------------------------------------------------------ Load
        public void Load(LevelDefinition level, SnakeLevel snake, WorldData theme, ArrowThemeDef palette, int bonusHearts = 0)
        {
            Clear();
            Level = level;
            _sample = SampleLook.Simple || (SampleLook.IsSampleLevel(level != null ? level.Number : 0) && SampleLook.PlainLevel);
            _bonusHearts = bonusHearts;
            Board = new SnakeBoard(snake, bonusHearts);
            _reds.Clear(); _releasing = false; _bravoMid = _bravoLate = false;
            FreeHints = snake.Config.Hints;
            FreeAutos = snake.Config.Pulls;
            FreeErasers = snake.Config.Erasers;

            MakePalette(palette);
            PowerUpsUsed = 0;
            RotateArmed = false;
            _lastInput = Time.unscaledTime;

            BuildBoard(theme);
            SpawnArrows();
            _rig.FrameBoard(_boardRoot.position, Board.N, Board.N);
            // Huge boards open zoomed in (bigger than the screen, like the reference); pinch or wheel to zoom, drag to pan.
            if (_sample && Board.N >= 56) _rig.ZoomBoard(Mathf.Min(2.2f, _rig.MaxZoom), new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            InputEnabled = true;
            StateChanged?.Invoke();
        }

        private bool _sample;
        private Material[] _glowMats, _headGlowMats;
        private Material _shineMat, _outlineMat;

        private void MakePalette(ArrowThemeDef palette)
        {
            uint[] colors = Colorblind ? ColorblindPalette : (_sample ? SampleLook.Neon : palette.Colors);
            _arrowMats = new Material[colors.Length];
            _glowMats = _sample ? new Material[colors.Length] : null;
            _headGlowMats = _sample ? new Material[colors.Length] : null;
            for (int i = 0; i < _arrowMats.Length; i++)
            {
                Color c = Hex(colors[i]);
                if (_sample)
                {
                    _arrowMats[i] = _materials.Unlit(c, "neon");
                    _glowMats[i] = _materials.Transparent(new Color(c.r, c.g, c.b, 0.95f), null, "neonglow");
                    _headGlowMats[i] = _materials.Transparent(new Color(c.r, c.g, c.b, 0.9f), TextureFactory.SoftDot, "neonhead");
                }
                else _arrowMats[i] = _materials.Lit(c, 0.05f, 0.65f, "snake");
            }
            if (_sample && SampleLook.BoardMode != 0) _outlineMat = _materials.Transparent(new Color(0.02f, 0.02f, 0.08f, 0.62f), null, "neonoutline");
            if (_sample) _shineMat = _materials.Transparent(new Color(1f, 1f, 1f, 0.6f), null, "neonshine");
        }

        /// <summary>Recolours the arrows on the board (theme picked in the shop).</summary>
        public void ApplyPalette(ArrowThemeDef palette) => ApplyLook(palette, Skin, Colorblind);

        /// <summary>New colours / skin / colourblind mode for the arrows already on the board.</summary>
        public void ApplyLook(ArrowThemeDef palette, ArrowSkinDef skin, bool colorblind)
        {
            Skin = skin ?? ShopManager.Skins[0];
            Colorblind = colorblind;
            if (Board == null) return;
            MakePalette(palette);
            if (_animating.Count == 0) SpawnArrows();
            else foreach (KeyValuePair<int, SnakeArrowView> kv in _views) kv.Value.SetMaterial(_arrowMats[kv.Key % _arrowMats.Length]);
        }

        private SnakeArrowView.Style StyleFor(int id)
        {
            var st = new SnakeArrowView.Style { Head = Skin.Head, Thickness = Skin.Thickness, Ribbon = Skin.Ribbon };
            // Colourblind: every colour also gets its own head shape.
            // Sample open look: one flat, matte style for every level (no glow layers), thicker on bigger boards.
            if (_sample && !Skin.Ribbon && SampleLook.BoardMode == 1 && Board != null)
            {
                st.Thickness = Skin.Thickness * Mathf.Clamp(1.9f + (Board.N - 20) * 0.011f, 1.9f, 2.7f);
                st.Flat = 0.5f;
                st.Contrast = true;
                st.Head = 6; // one big, clear triangle head in every mode (colourblind mode uses its own palette)
                return st;
            }
            if (Colorblind) st.Head = (id % _arrowMats.Length) % 6;
            // Mega boards (hundreds of arrows): no glow or shine layers, so the phone keeps a smooth frame rate.
            if (_sample && !Skin.Ribbon && Board != null && Board.N >= 56) { st.OutlineMat = _outlineMat; return st; }
            if (_sample && !Skin.Ribbon) { st.GlowMat = _glowMats[id % _glowMats.Length]; st.HeadGlowMat = _headGlowMats[id % _glowMats.Length]; st.ShineMat = _shineMat; st.OutlineMat = _outlineMat; }
            return st;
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
            HidePath();
            _glowing.Clear();
            _idleGlow = false;
            RotateArmed = false;
            _showcase = false;
            if (_model != null) Destroy(_model);
            _model = null;
            if (_revealLight != null) Destroy(_revealLight.gameObject);
            _revealLight = null;
            InputEnabled = false;
            Board = null;
            _rig.ResetBoardZoom();
        }

        private void BuildBoard(WorldData t)
        {
            int n = Board.N;
            float w = n + 1.2f;
            if (_sample && SampleLook.BoardMode != 0)
            {
                // Open board: the scenery shows through (clear = no panel, glass = light tinted panel).
                bool glass = SampleLook.BoardMode == 2;
                Part("Slab", ProceduralMeshes.RoundedBoard(w, w, 0.6f, 0.6f), _materials.Transparent(glass ? new Color(0.85f, 0.93f, 1f, 0.22f) : new Color(1f, 1f, 1f, 0f), null, glass ? "sglass" : "sclear"), Vector3.zero, true);
                if (glass) Part("RimGlow", ProceduralMeshes.RoundedBoard(w + 0.5f, w + 0.5f, 0.9f, 0.1f), _materials.Transparent(new Color(0.8f, 0.95f, 1f, 0.20f), null, "sglassrim"), new Vector3(0f, -0.1f, 0f), false);
            }
            else if (_sample)
            {
                // Deep indigo slab with a glowing cyan rim.
                Part("RimGlow", ProceduralMeshes.RoundedBoard(w + 1.5f, w + 1.5f, 0.9f, 0.1f), _materials.Transparent(new Color(0.25f, 0.85f, 1f, 0.30f), null, "boardrimglow"), new Vector3(0f, -0.2f, 0f), false);
                Part("Rim", ProceduralMeshes.RoundedBoard(w + 0.34f, w + 0.34f, 0.65f, 0.5f), _materials.Unlit(SampleLook.BoardRim, "boardrim"), new Vector3(0f, -0.05f, 0f), false);
                Part("Slab", ProceduralMeshes.RoundedBoard(w, w, 0.6f, 0.6f), _materials.Lit(SampleLook.BoardTop, 0f, 0.7f, "sboardtop"), Vector3.zero, true);
                var faceMat = new Material(_materials.Lit(Color.white, 0f, 0.35f, "sboardface")) { mainTexture = SampleArt.BoardFace() };
                _owned.Add(faceMat);
                Part("Face", Quad(n + 0.5f), faceMat, new Vector3(0f, 0.012f, 0f), false);
                Part("Base", ProceduralMeshes.RoundedBoard(w + 0.6f, w + 0.6f, 0.8f, 0.4f), _materials.Lit(SampleLook.BoardSide, 0f, 0.5f, "sboardside"), new Vector3(0f, -0.35f, 0f), true);
            }
            else
            {
                Part("Slab", ProceduralMeshes.RoundedBoard(w, w, 0.6f, 0.6f), _materials.Lit(t.BoardTop, 0f, 0.5f, "boardtop"), Vector3.zero, true);
                Part("Base", ProceduralMeshes.RoundedBoard(w + 0.6f, w + 0.6f, 0.8f, 0.4f), _materials.Lit(t.BoardSide, 0f, 0.3f, "boardside"), new Vector3(0f, -0.35f, 0f), true);
            }

            // Picture-shaped dot grid (the "pegs") drawn into one texture.
            Texture2D pegs = PegTexture(Board.Level, t, _sample);
            _owned.Add(pegs);
            var pegMat = new Material(_materials.Transparent(Color.white, null, "pegbase")) { mainTexture = pegs };
            _owned.Add(pegMat);
            Part("Pegs", Quad(n), pegMat, new Vector3(0f, 0.02f, 0f), false);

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

        private Mesh Quad(float n)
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
        private static Texture2D PegTexture(SnakeLevel lv, WorldData t, bool sample)
        {
            int n = lv.N, px = Mathf.Clamp(1024 / n, 20, 64), size = n * px;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var cols = new Color32[size * size];
            Color cell = Color.Lerp(t.CellDark, Color.white, 0.35f);
            Color dot = Color.Lerp(t.BoardSide, Color.black, 0.35f); dot.a = 0.55f;
            float rDot = px * 0.065f;
            if (sample) { cell = SampleLook.Cell; dot = SampleLook.Dot; dot.a = 0.95f; rDot = px * 0.085f; }
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    if (!lv.Mask[r, c]) continue;
                    // texture row 0 is the bottom: board row 0 is the top
                    int oy = (n - 1 - r) * px, ox = c * px;
                    if (sample) { SampleArt.PaintCell(cols, size, ox, oy, px, true); continue; }
                    for (int y = 0; y < px; y++)
                        for (int x = 0; x < px; x++)
                        {
                            float dx = x + 0.5f - px * 0.5f, dy = y + 0.5f - px * 0.5f;
                            float d = Mathf.Sqrt(dx * dx + dy * dy);
                            Color col = cell; col.a = sample ? 0.5f : 0.32f;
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
                v.Build(p, Board.N, _arrowMats[p.Id % _arrowMats.Length], _highlightMat, Board.DirOf(p), StyleFor(p.Id));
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
            if (Board == null || !InputEnabled || UnityEngine.Input.touchCount > 1 || _input.IsLongPressing) return;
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

            // Long-press preview: blockers pulse red.
            if (_pathArrow >= 0)
            {
                bool on = Mathf.Repeat(Time.unscaledTime * 4f, 1f) < 0.6f;
                foreach (int id in _pathBlockers) ViewAt(id)?.SetTint(on ? _blockerMat : RestTint(id));
            }

            PulseReds();

            // Idle hint: after 20 s without input, every arrow that can leave glows softly.
            if (!_idleGlow && IdleHintsEnabled && !QuickMode && TapFilter == null && _pathArrow < 0 && !Board.Won
                && Time.unscaledTime - _lastInput > IdleHintSeconds)
                StartIdleGlow();
            if (_idleGlow)
            {
                bool on = Mathf.Sin(Time.unscaledTime * 4f) > 0f;
                foreach (int id in _glowing) ViewAt(id)?.SetTint(on ? _glowMat : RestTint(id));
            }
        }

        /// <summary>The tint an arrow rests in: red if it was tapped wrongly, otherwise none.</summary>
        private Material RestTint(int id) => _reds.Contains(id) ? _blockerMat : null;

        private void PulseReds()
        {
            if (_reds.Count == 0) return;
            bool bright = Mathf.Sin(Time.unscaledTime * 5f) > -0.2f;
            foreach (int id in _reds)
            {
                if (_animating.Contains(id) || _pathBlockers.Contains(id) || (_idleGlow && _glowing.Contains(id))) continue;
                ViewAt(id)?.SetTint(bright ? _blockerMat : _redDarkMat);
            }
        }

        private void StartIdleGlow()
        {
            _idleGlow = true;
            _glowing.Clear();
            _glowing.AddRange(FreeArrowIds());
        }

        private void StopIdleGlow()
        {
            if (!_idleGlow) return;
            _idleGlow = false;
            foreach (int id in _glowing) ViewAt(id)?.SetTint(RestTint(id));
            _glowing.Clear();
        }

        // ------------------------------------------------------------------ Path preview
        private void OnLongPress(Vector2 screen)
        {
            if (Board == null || !InputEnabled || Board.Won || Board.Lost) return;
            int id = PickArrow(screen);
            if (id > 0) ShowPath(id);
        }

        /// <summary>
        /// Shows where an arrow would go: a line from its head to the board edge, green if the
        /// way is clear; red if not, with every arrow in the way pulsing red.
        /// </summary>
        public void ShowPath(int id)
        {
            HidePath();
            SnakeArrowView v = ViewAt(id);
            if (v == null || Board == null) return;
            StopIdleGlow();
            SnakePath path = Board.PathOf(id);
            Vector3 dir = SnakeArrowView.DirVector(Board.DirOf(id));
            Vector3 head = v.HeadLocal;
            Vector3 end = path.Cells.Count > 0
                ? SnakeArrowView.CellLocal(path.Cells[path.Cells.Count - 1].r, path.Cells[path.Cells.Count - 1].c, Board.N) + dir * 0.6f
                : head + dir * 0.6f;
            float y = SnakeArrowView.Height + 0.03f;
            // The line object is turned 90° about X so the ribbon lies flat:
            // board point (x, y, z) is line-local (x, z, -y).
            _pathLine.SetPosition(0, new Vector3(head.x, head.z, -y));
            _pathLine.SetPosition(1, new Vector3(end.x, end.z, -y));
            _pathLine.sharedMaterial = path.Clear ? _pathClearMat : _pathBlockedMat;
            _pathLine.enabled = true;
            _pathArrow = id;
            _pathBlockers.Clear();
            _pathBlockers.AddRange(path.Blockers);
            v.SetHighlight(true);
            Haptics.Light();
            _audio.Play(Sfx.Select, 0.5f, path.Clear ? 1.2f : 0.8f);
            ArrowPreviewed?.Invoke(id, path.Clear);
        }

        /// <summary>A long-press preview was shown (tutorial listens).</summary>
        public event Action<int, bool> ArrowPreviewed;

        public void HidePath()
        {
            if (_pathLine != null) _pathLine.enabled = false;
            if (_pathArrow >= 0) ViewAt(_pathArrow)?.SetHighlight(_pathArrow == _hinted);
            foreach (int id in _pathBlockers) ViewAt(id)?.SetTint(RestTint(id));
            _pathBlockers.Clear();
            _pathArrow = -1;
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
            HidePath();
            StopIdleGlow();
            _lastInput = Time.unscaledTime;
            if (RotateArmed) { TryRotate(id); return; }
            SpawnRing(id);
            SnakeTapResult r = Board.Tap(id, out var blocker);
            switch (r)
            {
                case SnakeTapResult.Removed:
                case SnakeTapResult.Erased:
                    AnimateExit(id, r == SnakeTapResult.Erased);
                    break;
                case SnakeTapResult.Blocked:
                    _reds.Add(id);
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
            _reds.Remove(id);
            StartCoroutine(Trail(v.HeadLocal, v.FacingDir, c));
            StartCoroutine(Exit(v));
            CheckMilestones();
            ScheduleRelease();
        }

        // ------------------------------------------------------------------ Wrong arrows stay red
        private void ScheduleRelease()
        {
            if (!_releasing && _reds.Count > 0 && Board != null && !Board.Won && !Board.Lost) StartCoroutine(ReleaseReds());
        }

        private IEnumerator ReleaseReds()
        {
            _releasing = true;
            int chain = 0;
            while (Board != null && !Board.Won && !Board.Lost)
            {
                int found = -1;
                foreach (int rid in _reds)
                {
                    if (!Board.IsLive(rid)) continue;
                    if (!_animating.Contains(rid) && Board.IsFree(rid)) { found = rid; break; }
                }
                if (found < 0) break;
                yield return new WaitForSecondsRealtime(0.28f);
                _reds.Remove(found);
                if (Board == null || !Board.IsLive(found) || Board.Lost) continue;
                SnakeTapResult r = Board.Tap(found, out var _);
                if (r != SnakeTapResult.Removed && r != SnakeTapResult.Erased) continue;
                chain++;
                AnimateExit(found, false);
                _audio.Play(Sfx.Unlock, 0.5f, 1f + 0.08f * chain);
                ArrowTapped?.Invoke(found, r);
                StateChanged?.Invoke();
                CheckEnd();
            }
            _reds.RemoveWhere(x => Board == null || !Board.IsLive(x));
            _releasing = false;
            if (chain >= 2) Cheer?.Invoke("Chain x" + chain + "!");
        }

        private void CheckMilestones()
        {
            if (Board == null || QuickMode) return;
            int total = Board.Total, done = total - Board.Remaining;
            if (!_bravoMid && total >= 15 && done * 2 >= total) { _bravoMid = true; Cheer?.Invoke("Bravo!"); }
            else if (!_bravoLate && total >= 40 && done * 100 >= total * 85) { _bravoLate = true; Cheer?.Invoke("Bravo!"); }
        }

        // ------------------------------------------------------------------ Trail and tap ring
        private LineRenderer NewFlatLine(string name, int points, float width, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_boardRoot, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = points;
            lr.widthMultiplier = width;
            lr.numCapVertices = 6;
            lr.loop = loop;
            lr.alignment = LineAlignment.TransformZ;
            lr.sharedMaterial = _trailMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private static void SetLineColor(LineRenderer lr, Color c) { lr.startColor = c; lr.endColor = c; }

        /// <summary>A long white streak shooting out the way the arrow leaves.</summary>
        private IEnumerator Trail(Vector3 head, Vector3 dir, Color tint)
        {
            float len = (Board != null ? Board.N : 20) + 4f;
            float y = SnakeArrowView.Height + 0.05f;
            LineRenderer lr = NewFlatLine("ExitTrail", 2, 0.16f, false);
            lr.SetPosition(0, new Vector3(head.x, head.z, -y));
            lr.SetPosition(1, new Vector3(head.x + dir.x * len, head.z + dir.z * len, -y));
            Color tail = Color.Lerp(Color.white, tint, 0.25f);
            const float life = 0.55f;
            float t = 0f;
            while (t < 1f && lr != null)
            {
                t += Time.unscaledDeltaTime / life;
                lr.widthMultiplier = Mathf.Lerp(0.16f, 0.02f, t);
                SetLineColor(lr, new Color(tail.r, tail.g, tail.b, 0.9f * (1f - t)));
                yield return null;
            }
            if (lr != null) Destroy(lr.gameObject);
        }

        /// <summary>A small ring where the player tapped.</summary>
        private void SpawnRing(int id)
        {
            SnakeArrowView v = ViewAt(id);
            if (v != null) StartCoroutine(Ring(v.HeadLocal));
        }

        private IEnumerator Ring(Vector3 at)
        {
            const int seg = 28;
            float y = SnakeArrowView.Height + 0.06f;
            LineRenderer lr = NewFlatLine("TapRing", seg, 0.07f, true);
            Color c0 = new Color(0.9f, 0.95f, 1f, 0.95f);
            const float life = 0.32f;
            float t = 0f;
            while (t < 1f && lr != null)
            {
                t += Time.unscaledDeltaTime / life;
                float rad = Mathf.Lerp(0.25f, 0.95f, 1f - (1f - t) * (1f - t));
                for (int i = 0; i < seg; i++)
                {
                    float a = i * Mathf.PI * 2f / seg;
                    lr.SetPosition(i, new Vector3(at.x + Mathf.Cos(a) * rad, at.z + Mathf.Sin(a) * rad, -y));
                }
                SetLineColor(lr, new Color(c0.r, c0.g, c0.b, c0.a * (1f - t)));
                yield return null;
            }
            if (lr != null) Destroy(lr.gameObject);
        }

        private IEnumerator Exit(SnakeArrowView v)
        {
            float dist = Board != null ? Board.N + v.BodyLength + 3f : 20f;
            float dur = Mathf.Min(0.5f, 0.18f + dist * 0.007f); // quick, like a dart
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
            if (v != null) { v.SetOffset(0f); v.SetTint(_blockerMat); v.SetHighlight(false); } // stays red until it can leave
            _animating.Remove(id);
            ScheduleRelease();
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

        private void TryRotate(int id)
        {
            if (!Board.Rotate(id, out SnakeDir d))
            {
                _audio.Play(Sfx.Blocked, 0.6f);
                RotateFailed?.Invoke();
                return; // stays armed: pick another arrow
            }
            RotateArmed = false;
            SnakeArrowView v = ViewAt(id);
            if (v != null)
            {
                v.Build(Board.Get(id), Board.N, _arrowMats[id % _arrowMats.Length], _highlightMat, d, StyleFor(id));
                _fx.Sparkle(v.transform.TransformPoint(v.HeadPosition) + Vector3.up * 0.2f, Color.white, 12);
            }
            _audio.Play(Sfx.Select, 1f, 1.3f);
            Haptics.Light();
            StateChanged?.Invoke();
        }

        public void CancelRotate()
        {
            RotateArmed = false;
            StateChanged?.Invoke();
        }

        /// <summary>Buys back the heart lost on the last wrong tap (the caller has already taken the coins).</summary>
        public bool BuyBackHeart()
        {
            if (Board == null || !Board.BuyBackHeart()) return false;
            _audio.Play(Sfx.Unlock);
            StateChanged?.Invoke();
            return true;
        }

        private void CheckEnd()
        {
            if (Board.Won)
            {
                InputEnabled = false;
                if (QuickMode) StartCoroutine(After(0.3f, () => SessionFinished?.Invoke(true)));
                else StartCoroutine(Reveal());
            }
            else if (Board.Lost)
            {
                InputEnabled = false;
                StartCoroutine(After(0.6f, () => SessionFinished?.Invoke(false)));
            }
        }

        /// <summary>
        /// Board cleared: the picture rises out of the board as a glossy 3D model, a golden light
        /// flashes, then it floats up towards the camera (above the victory panel) and keeps
        /// gently turning so its depth shows.
        /// </summary>
        private IEnumerator Reveal()
        {
            yield return new WaitForSecondsRealtime(0.45f);
            _rig.ResetBoardZoom();
            SnakeLevel lv = Board.Level;
            int n = Board.N;
            float height = Mathf.Clamp(n * 0.16f, 1.4f, 6f);
            Texture2D polTex = PolaroidFor(lv);
            Texture2D objTex = polTex != null ? Resources.Load<Texture2D>("ArrowQuest/obj_" + PolaroidSlug(lv)) : null;
            float objAr = objTex != null ? (float)objTex.width / objTex.height : 1f;
            Mesh mesh = polTex != null ? (objTex != null ? ObjectQuad(n, objAr) : PolaroidQuad(n, 1f)) : PictureModel.Build(lv, n, height);
            _owned.Add(mesh);
            Color baseCol = PictureColor(lv);
            Material top = _materials.Lit(baseCol, 0.15f, 0.9f, "picturetop");
            if (polTex != null) { top = new Material(_materials.Transparent(Color.white, null, "polbase")) { mainTexture = objTex != null ? objTex : polTex }; _owned.Add(top); }
            _model = new GameObject("PictureModel");
            _model.transform.SetParent(_boardRoot, false);
            _model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = _model.AddComponent<MeshRenderer>();
            mr.sharedMaterial = top;
            mr.shadowCastingMode = ShadowCastingMode.Off; // its shadow on the snow looked like a ghost copy
            _model.transform.localScale = new Vector3(1f, 0.01f, 1f);
            _model.transform.localPosition = new Vector3(0f, 0.04f, 0f);

            var lightGo = new GameObject("RevealLight");
            lightGo.transform.SetParent(_boardRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, n * 0.6f, -n * 0.3f);
            _revealLight = lightGo.AddComponent<Light>();
            _revealLight.type = LightType.Point;
            _revealLight.color = new Color(1f, 0.85f, 0.55f);
            _revealLight.range = n * 2.5f;
            _revealLight.intensity = 0f;

            // 1) Rise out of the board while the flat picture fades in underneath.
            _audio.Play(Sfx.Unlock, 1f, 0.9f);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / 0.65f;
                float k = Mathf.Clamp01(t);
                SetAlpha(_pictureMat, Mathf.SmoothStep(0f, 0.6f, k));
                float s = Ease.OutBack(k);
                _model.transform.localScale = polTex != null ? Vector3.one * Mathf.Max(0.01f, s) : new Vector3(1f, Mathf.Max(0.01f, s), 1f);
                _revealLight.intensity = 3f * Mathf.Sin(k * Mathf.PI);
                yield return null;
            }
            Vector3 c = _boardRoot.TransformPoint(Vector3.up * height);
            _fx.Confetti(c + new Vector3(-n * 0.25f, 0.5f, 0f));
            _fx.Confetti(c + new Vector3(n * 0.25f, 0.5f, 0f));
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                _fx.Sparkle(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * n * 0.35f, baseCol, 10);
            }
            Haptics.Success();

            // The object sat exactly on the board; now put the same picture into its polaroid frame (object stays the same size).
            if (objTex != null)
            {
                Mesh pm = PolaroidQuad(n, objAr); _owned.Add(pm);
                _model.GetComponent<MeshFilter>().sharedMesh = pm;
                mr.sharedMaterial.mainTexture = polTex;
            }

            // 2) Fly up towards the camera, turned to face it, into the space above the victory panel.
            ComputeShowcasePose(n);
            Vector3 p0 = _model.transform.position;
            Quaternion r0 = _model.transform.rotation;
            Vector3 s0 = _model.transform.lossyScale;
            t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / 0.8f;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                _model.transform.position = Vector3.Lerp(p0, _showcasePos, k);
                _model.transform.rotation = Quaternion.Slerp(r0, _showcaseRot, k);
                SetWorldScale(_model.transform, Vector3.Lerp(s0, _showcaseScale, k));
                _revealLight.intensity = Mathf.Lerp(0f, 1.6f, k);
                yield return null;
            }
            _showcase = true;
            StartCoroutine(Showcase());
            SessionFinished?.Invoke(true);
        }

        private static readonly Dictionary<string, string> PolSlug = new Dictionary<string, string>
        {
            { "Apple", "apple" }, { "Hammer", "hammer" }, { "Banana", "banana" }, { "Carrot", "carrot" }, { "Pear", "pear" }, { "Cherries", "cherries" },
            { "Mushroom", "mushroom" }, { "Donut", "donut" }, { "Pumpkin", "pumpkin" }, { "Cupcake", "cupcake" }, { "Ice cream", "icecream" },
            { "Gift", "gift" }, { "Balloon", "balloon" }, { "Crown", "crown" }, { "Key", "key" }, { "Cup", "cup" }, { "Bell", "bell" },
            { "Lighthouse", "lighthouse" }, { "Sailboat", "sailboat" }, { "Flower", "flower" }, { "Anchor", "anchor" }, { "Moon", "moon" }, { "Umbrella", "umbrella" }, { "Guitar", "guitar" }, { "Cactus", "cactus" }, { "Spiral", "spiral" }, { "Ring", "ring" }, { "Gear", "gear" }, { "Squircle", "cushion" },
            { "House", "house" }, { "Acorn", "acorn" }, { "Cat", "cat" }, { "Bear", "bear" }, { "Snail", "snail" }, { "Butterfly", "butterfly" }, { "Rocket", "rocket" }, { "Fish", "fish" },
            { "Star", "star" }, { "Gem", "gem" }, { "Trophy", "trophy" }, { "Light bulb", "bulb" }, { "Heart", "heart" }, { "Diamond", "diamond" }, { "Tree", "tree" },
        };

        /// <summary>Sample open look: a rendered picture on a taped polaroid for shapes that have one (null = the old 3D model).</summary>
        private static Texture2D PolaroidFor(SnakeLevel lv)
        {
            if (!SampleLook.Simple) return null;
            string name = lv.PictureName;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-forcePic") name = args[i + 1];
            return PolSlug.TryGetValue(ArrowQuest.Snake.ShapeLibrary.ObjectKey(name) ?? "", out string slug) ? Resources.Load<Texture2D>("ArrowQuest/pol_" + slug) : null;
        }

        /// <summary>Slug of the rendered object for a picture name (null if it has none).</summary>
        public static string SlugOf(string pictureName) => PolSlug.TryGetValue(ArrowQuest.Snake.ShapeLibrary.ObjectKey(pictureName) ?? "", out string s) ? s : null;

        private static string PolaroidSlug(SnakeLevel lv)
        {
            string name = lv.PictureName;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-forcePic") name = args[i + 1];
            return PolSlug.TryGetValue(ArrowQuest.Snake.ShapeLibrary.ObjectKey(name) ?? "", out string slug) ? slug : null;
        }

        /// <summary>Quad of the cropped object picture, as big and as placed as its board (long side = n cells).</summary>
        private static Mesh ObjectQuad(int n, float ar)
        {
            float w = (ar >= 1f ? n : n * ar) * 0.5f, h = (ar >= 1f ? n / ar : n) * 0.5f;
            var m = new Mesh { name = "ObjectOnBoard" };
            m.vertices = new[] { new Vector3(-w, 0, -h), new Vector3(-w, 0, h), new Vector3(w, 0, h), new Vector3(w, 0, -h) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Polaroid (512x614 texture, picture window centre at 256,256 from the top) sized so its object keeps the board size.</summary>
        private static Mesh PolaroidQuad(int n, float ar)
        {
            float k = n / (452f * 0.96f);
            float x0 = -256f * k, x1 = 256f * k, zTop = 256f * k, zBot = -358f * k;
            var m = new Mesh { name = "Polaroid" };
            m.vertices = new[] { new Vector3(x0, 0, zBot), new Vector3(x0, 0, zTop), new Vector3(x1, 0, zTop), new Vector3(x1, 0, zBot) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Color PictureColor(SnakeLevel lv)
        {
            uint[] palette = { 0xFF8787, 0x74C0FC, 0xFFD43B, 0xB197FC, 0x63E6BE, 0xFFA94D, 0xF783AC, 0x8CE99A };
            return Hex(palette[Mathf.Abs(lv.Level) % palette.Length]);
        }

        private void ComputeShowcasePose(int n)
        {
            Camera cam = _rig.Camera;
            Transform ct = cam.transform;
            // A point on the ray through the upper part of the screen, a bit in front of the board.
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.805f, 0f));
            float dist = Vector3.Distance(ct.position, _boardRoot.position) * 0.6f;
            _showcasePos = ray.GetPoint(dist);
            float viewH = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float viewW = viewH * cam.aspect;
            float target = Mathf.Min(viewW * 0.52f, viewH * 0.27f);
            float k = target / Mathf.Max(1f, n);
            _showcaseScale = new Vector3(k, k, k);
            // Model "up" (its top face) points at the camera; model "forward" (picture top) stays screen-up.
            // Then tip it back a little so the camera sees its rounded depth, not a flat face.
            _showcaseRot = Quaternion.AngleAxis(-32f, ct.right) * Quaternion.LookRotation(ct.up, -ct.forward);
        }

        private static void SetWorldScale(Transform t, Vector3 world)
        {
            Vector3 parent = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(world.x / parent.x, world.y / parent.y, world.z / parent.z);
        }

        /// <summary>Keeps the revealed model gently swinging and bobbing while the victory screen is up.</summary>
        private IEnumerator Showcase()
        {
            Transform ct = _rig.Camera.transform;
            float t0 = Time.unscaledTime;
            while (_showcase && _model != null)
            {
                float t = Time.unscaledTime - t0;
                Quaternion swing = Quaternion.AngleAxis(Mathf.Sin(t * 1.1f) * 38f, ct.up) * Quaternion.AngleAxis(Mathf.Sin(t * 0.8f) * 8f, ct.right);
                _model.transform.rotation = swing * _showcaseRot;
                _model.transform.position = _showcasePos + ct.up * (Mathf.Sin(t * 2f) * 0.08f * _showcaseScale.x * 10f);
                yield return null;
            }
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
            _reds.Clear(); _releasing = false; _bravoMid = _bravoLate = false;
            SetAlpha(_pictureMat, 0f);
            _showcase = false;
            if (_model != null) Destroy(_model);
            _model = null;
            if (_revealLight != null) Destroy(_revealLight.gameObject);
            _revealLight = null;
            HidePath();
            _glowing.Clear();
            _idleGlow = false;
            RotateArmed = false;
            PowerUpsUsed = 0;
            _lastInput = Time.unscaledTime;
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
            ScheduleRelease();
        }

        /// <summary>Continue with every heart back (the out-of-lives popup).</summary>
        public void ReviveFull()
        {
            if (Board == null) return;
            Board.RefillHearts();
            InputEnabled = true;
            StateChanged?.Invoke();
            ScheduleRelease();
        }

        // ------------------------------------------------------------------ Power-ups
        public int FreeLeft(PowerUp p) => p == PowerUp.Hint ? FreeHints : p == PowerUp.Auto ? FreeAutos : p == PowerUp.Eraser ? FreeErasers : 0;

        /// <summary>Uses one from the level allowance if any; returns false if none left.</summary>
        public bool ConsumeFree(PowerUp p)
        {
            if (FreeLeft(p) <= 0) return false;
            if (p == PowerUp.Hint) FreeHints--;
            else if (p == PowerUp.Auto) FreeAutos--;
            else if (p == PowerUp.Eraser) FreeErasers--;
            return true;
        }

        public bool CanUsePowerUp(PowerUp p)
        {
            if (Board == null || Board.Won || Board.Lost || !InputEnabled) return false;
            if (p == PowerUp.Eraser) return !Board.EraserArmed;
            if (p == PowerUp.Rotate) return !RotateArmed;
            return FreeArrowIds().Count > 0;
        }

        private List<int> FreeArrowIds()
        {
            List<int> f = Board.FreeIds();
            f.RemoveAll(_animating.Contains);
            return f;
        }

        /// <summary>Win-streak bonus: extra free boosters for this board.</summary>
        public void GrantStreakBonus(int hints, int autos, int erasers)
        {
            FreeHints += Mathf.Max(0, hints);
            FreeAutos += Mathf.Max(0, autos);
            FreeErasers += Mathf.Max(0, erasers);
            StateChanged?.Invoke();
        }

        public void ApplyPowerUp(PowerUp p)
        {
            List<int> free = FreeArrowIds();
            PowerUpsUsed++;
            HidePath();
            StopIdleGlow();
            switch (p)
            {
                case PowerUp.Wand:
                    StartCoroutine(ArrowQuest.Economy.ShopManager.WandIsWhoosh ? Whoosh() : Wand(3));
                    break;
                case PowerUp.Rotate:
                    RotateArmed = true;
                    break;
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

        /// <summary>Whoosh: every arrow free right now leaves in a quick staggered wave; arrows freed by that stay for the player.</summary>
        private IEnumerator Whoosh()
        {
            List<int> wave = FreeArrowIds();
            float gap = Mathf.Min(0.07f, 1.0f / Mathf.Max(1, wave.Count));
            for (int i = 0; i < wave.Count; i++)
            {
                if (Board == null || Board.Won) yield break;
                int id = wave[i];
                if (!Board.IsLive(id) || !Board.IsFree(id)) continue;
                SnakeArrowView v = ViewAt(id);
                if (v != null) _fx.Sparkle(v.transform.TransformPoint(v.HeadPosition) + Vector3.up * 0.3f, new Color(0.7f, 0.9f, 1f), 10);
                _reds.Remove(id);
                Board.ForceRemove(id);
                AnimateExit(id, false);
                ArrowTapped?.Invoke(id, SnakeTapResult.Removed);
                StateChanged?.Invoke();
                CheckEnd();
                yield return new WaitForSecondsRealtime(gap);
            }
        }

        /// <summary>Magic Wand: removes up to <paramref name="count"/> free arrows one after another.</summary>
        private IEnumerator Wand(int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (Board == null || Board.Won) yield break;
                List<int> free = FreeArrowIds();
                if (free.Count == 0) yield break;
                int id = free[UnityEngine.Random.Range(0, free.Count)];
                SnakeArrowView v = ViewAt(id);
                if (v != null) _fx.Sparkle(v.transform.TransformPoint(v.HeadPosition) + Vector3.up * 0.3f, new Color(0.8f, 0.6f, 1f), 18);
                Board.ForceRemove(id);
                AnimateExit(id, false);
                ArrowTapped?.Invoke(id, SnakeTapResult.Removed);
                StateChanged?.Invoke();
                CheckEnd();
                yield return new WaitForSecondsRealtime(0.18f);
            }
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
