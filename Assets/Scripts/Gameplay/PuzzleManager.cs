using System;
using System.Collections.Generic;
using ArrowQuest.Audio;
using ArrowQuest.Data;
using ArrowQuest.Progression;
using ArrowQuest.Puzzle;
using ArrowQuest.Visuals;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArrowQuest.Gameplay
{
    /// <summary>
    /// Bridges the logic <see cref="PuzzleSession"/> and the 3D board: builds the board for a
    /// level, spawns pooled arrow views, forwards taps to the session and animates the results
    /// (exit, blocked bump, slide, undo, restart, hint). Contains no puzzle rules itself.
    /// </summary>
    public sealed class PuzzleManager : MonoBehaviour
    {
        private MaterialLibrary _materials;
        private EffectsManager _fx;
        private AudioManager _audio;
        private ArrowPool _pool;
        private CameraRig _rig;
        private GameConfig _config;

        private Transform _boardRoot;
        private readonly List<GameObject> _boardParts = new List<GameObject>();
        private readonly Dictionary<int, ArrowController> _views = new Dictionary<int, ArrowController>();
        private int _hinted = -1;
        private float _hintUntil;

        public PuzzleSession Session { get; private set; }
        public bool InputEnabled { get; set; }
        public int Width { get; private set; }
        public int Height { get; private set; }

        public event Action<MoveResult> MoveAnimated;
        public event Action<SessionStatus> SessionFinished;
        public event Action StateChanged;

        public void Initialize(MaterialLibrary materials, EffectsManager fx, AudioManager audio, ArrowPool pool, CameraRig rig, GameConfig config)
        {
            _materials = materials;
            _fx = fx;
            _audio = audio;
            _pool = pool;
            _rig = rig;
            _config = config;
            _boardRoot = new GameObject("Board").transform;
            _boardRoot.SetParent(transform, false);
        }

        public Vector3 CellToWorld(int x, int y) =>
            _boardRoot.position + new Vector3(x - (Width - 1) * 0.5f, 0f, y - (Height - 1) * 0.5f);

        // ------------------------------------------------------------------ Load
        public void Load(LevelDefinition level, BoardState board, WorldData theme, PuzzleRules rules)
        {
            Clear();
            Width = board.Width;
            Height = board.Height;
            if (Session != null) Unsubscribe(Session);
            Session = new PuzzleSession(level, board, rules);
            Session.MoveMade += OnMoveMade;
            Session.MoveUndone += OnUndo;
            Session.Restarted += OnRestarted;
            Session.Finished += OnFinished;

            BuildBoard(theme);
            SpawnArrows(true);
            _rig.FrameBoard(_boardRoot.position, Width, Height);
            InputEnabled = true;
            StateChanged?.Invoke();
        }

        private void Unsubscribe(PuzzleSession s)
        {
            s.MoveMade -= OnMoveMade;
            s.MoveUndone -= OnUndo;
            s.Restarted -= OnRestarted;
            s.Finished -= OnFinished;
        }

        public void Clear()
        {
            foreach (ArrowController a in _views.Values) _pool.Release(a);
            _views.Clear();
            foreach (GameObject g in _boardParts) if (g != null) Destroy(g);
            _boardParts.Clear();
            _hinted = -1;
            InputEnabled = false;
        }

        private void BuildBoard(WorldData t)
        {
            float w = Width + 0.7f, d = Height + 0.7f;
            Part("Slab", ProceduralMeshes.RoundedBoard(w, d, 0.45f, 0.6f), _materials.Lit(t.BoardTop, 0f, 0.55f, "boardtop"), Vector3.zero, true);
            Part("Base", ProceduralMeshes.RoundedBoard(w + 0.5f, d + 0.5f, 0.6f, 0.4f), _materials.Lit(t.BoardSide, 0f, 0.3f, "boardside"), new Vector3(0f, -0.35f, 0f), true);

            // Checker cell insets as one mesh (two sub-meshes) to keep draw calls low.
            var mb = new MeshBuilder();
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    mb.SubMesh = (x + y) % 2;
                    Vector3 c = new Vector3(x - (Width - 1) * 0.5f, 0.012f, y - (Height - 1) * 0.5f);
                    const float h = 0.46f;
                    int a = mb.Add(c + new Vector3(-h, 0, -h), Vector3.up);
                    int b = mb.Add(c + new Vector3(-h, 0, h), Vector3.up);
                    int cc = mb.Add(c + new Vector3(h, 0, h), Vector3.up);
                    int dd = mb.Add(c + new Vector3(h, 0, -h), Vector3.up);
                    mb.Quad(a, b, cc, dd, Vector3.up);
                }
            }
            mb.SubMesh = 1;
            Mesh cells = mb.Build("Cells");
            GameObject cellGo = Part("Cells", cells, _materials.Lit(t.CellDark, 0f, 0.4f, "cellA"), Vector3.zero, false);
            cellGo.GetComponent<MeshRenderer>().sharedMaterials = new[]
            {
                _materials.Lit(t.CellDark, 0f, 0.4f, "cellA"),
                _materials.Lit(Color.Lerp(t.CellDark, t.BoardTop, 0.5f), 0f, 0.4f, "cellB")
            };

            // Glowing exit border: arrows leave the board across this line.
            Part("ExitBorder", ProceduralMeshes.FrameStrip(Width, Height, 0.07f), _materials.Unlit(Color.Lerp(t.UiAccent, Color.white, 0.35f), "exitborder"), new Vector3(0f, 0.015f, 0f), false);

            // Ice blocks (obstacles).
            Material ice = _materials.Lit(new Color(0.7f, 0.9f, 1f), 0.05f, 0.95f, "iceblock");
            Material crystal = _materials.Lit(new Color(0.85f, 0.97f, 1f), 0.1f, 1f, "icecrystal");
            foreach (CellPos o in Session.Board.Obstacles())
            {
                Vector3 p = CellToWorld(o.X, o.Y) - _boardRoot.position;
                GameObject block = Part("Ice", ProceduralMeshes.RoundedBox(new Vector3(0.9f, 0.5f, 0.9f), 0.08f, 2), ice, p + new Vector3(0f, 0.25f, 0f), true);
                block.transform.localRotation = Quaternion.Euler(0f, (o.X * 37 + o.Y * 11) % 20 - 10, 0f);
                GameObject c = Part("IceCrystal", ProceduralMeshes.Crystal((o.X + o.Y) % 4), crystal, p + new Vector3(0f, 0.5f, 0f), false);
                c.transform.localScale = Vector3.one * 0.45f;
            }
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

        private void SpawnArrows(bool intro)
        {
            foreach (ArrowController a in _views.Values) _pool.Release(a);
            _views.Clear();
            BoardState b = Session.Board;
            float delay = 0f;
            foreach (int id in b.ActiveArrowIds())
            {
                ArrowData data = b.GetArrow(id);
                ArrowController v = _pool.Get();
                v.transform.SetParent(_boardRoot, false);
                v.CellToWorld = CellToWorld;
                v.Setup(id, data.X, data.Y, data.Direction);
                if (intro)
                {
                    v.PlayIntro(delay);
                    delay += 0.025f;
                }
                _views[id] = v;
            }
        }

        // ------------------------------------------------------------------ Player actions
        public ArrowController ViewAt(int id) => _views.TryGetValue(id, out ArrowController v) ? v : null;

        public void TapArrow(int id)
        {
            if (!InputEnabled || Session == null || Session.Status != SessionStatus.Playing) return;
            ArrowController v = ViewAt(id);
            if (v == null || !Session.Board.IsActive(id)) return;
            ClearHint();
            Session.Tap(id);
        }

        public bool Undo()
        {
            if (Session == null || !Session.CanUndo) return false;
            ClearHint();
            Session.Undo();
            return true;
        }

        public void Restart()
        {
            if (Session == null) return;
            ClearHint();
            Session.Restart();
        }

        /// <summary>Highlights a safe arrow. Returns false if none (should not happen on valid boards).</summary>
        public bool ShowHint()
        {
            if (Session == null) return false;
            int id = Session.RequestHint();
            if (id < 0) return false;
            ClearHint();
            _hinted = id;
            _hintUntil = Time.unscaledTime + 4f;
            ViewAt(id)?.SetHint(true);
            return true;
        }

        /// <summary>Tutorial pointer: highlight without spending a hint.</summary>
        public void HighlightArrow(int id, bool on)
        {
            ArrowController v = ViewAt(id);
            if (v == null) return;
            v.SetHint(on);
            if (on) { _hinted = id; _hintUntil = float.MaxValue; }
            else if (_hinted == id) _hinted = -1;
        }

        private void ClearHint()
        {
            if (_hinted >= 0) ViewAt(_hinted)?.SetHint(false);
            _hinted = -1;
        }

        private void Update()
        {
            if (_hinted >= 0 && Time.unscaledTime > _hintUntil) ClearHint();
        }

        // ------------------------------------------------------------------ Session callbacks
        private void OnMoveMade(MoveResult m)
        {
            ArrowController v = ViewAt(m.ArrowId);
            float speed = _config.ArrowSpeed;
            switch (m.Outcome)
            {
                case MoveOutcome.Exited:
                    _audio.Play(Sfx.Slide);
                    Haptics.Light();
                    int cells = m.Path.FreeCells;
                    Color c = ArrowController.DirectionColors[(int)m.Direction];
                    v?.PlayExit(cells, speed, pos =>
                    {
                        _fx.Sparkle(pos + Vector3.up * 0.3f, c, 12);
                        _audio.Play(Sfx.Exit, 0.8f, 1f + (Session.ArrowsCleared % 5) * 0.04f);
                    }, null);
                    break;
                case MoveOutcome.Slid:
                    _audio.Play(Sfx.Slide);
                    v?.PlaySlide(m.ToX, m.ToY, speed);
                    break;
                case MoveOutcome.Blocked:
                    Haptics.Medium();
                    v?.PlayBlocked(m.Path.FreeCells, () =>
                    {
                        _audio.Play(Sfx.Blocked);
                        if (m.Path.BlockerArrowId >= 0) ViewAt(m.Path.BlockerArrowId)?.PlayNudge(m.Direction);
                        _rig.Shake(0.06f);
                    });
                    break;
            }
            MoveAnimated?.Invoke(m);
            StateChanged?.Invoke();
        }

        private void OnUndo(UndoRecord r)
        {
            _audio.Play(Sfx.Undo);
            ArrowController v = ViewAt(r.Move.ArrowId);
            if (v == null) return;
            v.Snap();
            if (r.Move.Outcome == MoveOutcome.Exited) v.PlayReturn(r.Move.Path.FreeCells, _config.ArrowSpeed);
            else if (r.Move.Outcome == MoveOutcome.Slid) v.PlaySlide(r.Move.FromX, r.Move.FromY, _config.ArrowSpeed);
            StateChanged?.Invoke();
        }

        private void OnRestarted()
        {
            _audio.Play(Sfx.Undo, 1f, 0.8f);
            SpawnArrows(true);
            InputEnabled = true;
            StateChanged?.Invoke();
        }

        private void OnFinished(SessionStatus s)
        {
            InputEnabled = false;
            SessionFinished?.Invoke(s);
        }

        public Vector3 BoardCenter => _boardRoot.position;
    }
}
