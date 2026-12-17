using System;
using System.Collections;
using ArrowQuest.Puzzle;
using ArrowQuest.Visuals;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArrowQuest.Gameplay
{
    /// <summary>
    /// View of one arrow tile: rounded 3D tile, arrow symbol, glow ring, collider for picking.
    /// It only animates; every rule decision comes from the logic layer (PuzzleSession /
    /// ArrowMovementSystem), so behavior stays deterministic and testable.
    /// </summary>
    public sealed class ArrowController : MonoBehaviour
    {
        public const float TileSize = 0.86f;
        public const float TileHeight = 0.34f;

        public static readonly Color[] DirectionColors =
        {
            new Color(0.22f, 0.80f, 0.96f), // Up: cyan
            new Color(1.00f, 0.78f, 0.14f), // Right: yellow
            new Color(1.00f, 0.50f, 0.16f), // Down: orange
            new Color(0.62f, 0.40f, 0.96f), // Left: purple
        };

        private MeshRenderer _body;
        private MeshRenderer _symbol;
        private MeshRenderer _glow;
        private Transform _visual;
        private MaterialLibrary _materials;
        private Material _baseMat, _litMat, _errorMat;
        private Coroutine _anim;
        private float _hover, _hoverTarget;
        private bool _hinted;

        public int Id { get; private set; } = -1;
        public ArrowDirection Direction { get; private set; }
        public Vector2Int Cell { get; private set; }
        public bool IsAnimating => _anim != null;
        public Func<int, int, Vector3> CellToWorld;

        public void Build(MaterialLibrary materials)
        {
            _materials = materials;
            gameObject.layer = 0;
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);

            var body = new GameObject("Tile");
            body.transform.SetParent(_visual, false);
            body.transform.localPosition = new Vector3(0f, TileHeight * 0.5f, 0f);
            body.AddComponent<MeshFilter>().sharedMesh = ProceduralMeshes.RoundedBox(new Vector3(TileSize, TileHeight, TileSize), 0.13f, 4);
            _body = body.AddComponent<MeshRenderer>();
            _body.shadowCastingMode = ShadowCastingMode.On;

            var sym = new GameObject("Arrow");
            sym.transform.SetParent(_visual, false);
            sym.transform.localPosition = new Vector3(0f, TileHeight - 0.005f, 0f);
            sym.AddComponent<MeshFilter>().sharedMesh = ProceduralMeshes.ArrowSymbol();
            _symbol = sym.AddComponent<MeshRenderer>();
            _symbol.sharedMaterial = materials.Lit(Color.white, 0f, 0.6f, "arrowsym");
            _symbol.shadowCastingMode = ShadowCastingMode.Off;

            var glow = new GameObject("Glow");
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            glow.transform.localScale = Vector3.one * 1.5f;
            glow.AddComponent<MeshFilter>().sharedMesh = ProceduralMeshes.FlatQuad();
            _glow = glow.AddComponent<MeshRenderer>();
            _glow.sharedMaterial = materials.Transparent(new Color(1f, 1f, 0.7f, 0.9f), TextureFactory.GlowRing, "arrowglow");
            _glow.shadowCastingMode = ShadowCastingMode.Off;
            _glow.receiveShadows = false;
            _glow.enabled = false;

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, TileHeight * 0.5f, 0f);
            col.size = new Vector3(1f, TileHeight + 0.2f, 1f); // full cell: easy to tap on phones
        }

        public void Setup(int id, int x, int y, ArrowDirection d)
        {
            Id = id;
            Direction = d;
            Cell = new Vector2Int(x, y);
            Color c = DirectionColors[(int)d];
            _baseMat = _materials.Lit(c, 0f, 0.75f, "tile");
            _litMat = _materials.Lit(UITint(c, 0.35f), 0f, 0.85f, "tileLit");
            _errorMat = _materials.Lit(new Color(1f, 0.3f, 0.3f), 0f, 0.7f, "tileErr");
            _body.sharedMaterial = _baseMat;
            _visual.localRotation = Quaternion.Euler(0f, d.Degrees(), 0f);
            _visual.localPosition = Vector3.zero;
            _visual.localScale = Vector3.one;
            transform.position = CellToWorld(x, y);
            _hover = _hoverTarget = 0f;
            _hinted = false;
            _glow.enabled = false;
            GetComponent<Collider>().enabled = true;
            gameObject.SetActive(true);
        }

        private static Color UITint(Color c, float k) => Color.Lerp(c, Color.white, k);

        // ------------------------------------------------------------------ Highlight
        public void SetHover(bool on) => _hoverTarget = on ? 1f : 0f;

        public void SetPressed(bool on)
        {
            _hoverTarget = on ? 1.6f : 0f;
            _body.sharedMaterial = on ? _litMat : _baseMat;
        }

        public void SetHint(bool on)
        {
            _hinted = on;
            _glow.enabled = on;
            if (!on) _glow.transform.localScale = Vector3.one * 1.5f;
        }

        private void Update()
        {
            _hover = Mathf.Lerp(_hover, _hoverTarget, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 18f));
            if (_anim == null) _visual.localPosition = new Vector3(0f, _hover * 0.12f, 0f);
            if (_hinted)
            {
                float p = 1.45f + Mathf.Sin(Time.unscaledTime * 6f) * 0.12f;
                _glow.transform.localScale = new Vector3(p, 1f, p);
            }
        }

        // ------------------------------------------------------------------ Animations
        private void Run(IEnumerator routine)
        {
            if (_anim != null) StopCoroutine(_anim);
            _anim = StartCoroutine(Wrap(routine));
        }

        private IEnumerator Wrap(IEnumerator routine)
        {
            yield return routine;
            _anim = null;
        }

        /// <summary>Instantly completes any running animation (used before undo/restart).</summary>
        public void Snap()
        {
            if (_anim != null) StopCoroutine(_anim);
            _anim = null;
            _visual.localPosition = Vector3.zero;
            _visual.localScale = Vector3.one;
            _body.sharedMaterial = _baseMat;
        }

        public void PlayIntro(float delay)
        {
            Run(IntroRoutine(delay));
        }

        private IEnumerator IntroRoutine(float delay)
        {
            _visual.localScale = Vector3.zero;
            yield return Tween.Delay(delay, null);
            yield return Tween.Run(0.35f, Ease.OutBack, k =>
            {
                _visual.localScale = Vector3.one * k;
                _visual.localPosition = new Vector3(0f, (1f - k) * 1.2f, 0f);
            });
        }

        /// <summary>Slides along its direction off the board, then shrinks away.</summary>
        public void PlayExit(int cellsToEdge, float speed, Action<Vector3> onLeaveBoard, Action onDone)
        {
            GetComponent<Collider>().enabled = false;
            SetHint(false);
            Run(ExitRoutine(cellsToEdge, speed, onLeaveBoard, onDone));
        }

        private IEnumerator ExitRoutine(int cellsToEdge, float speed, Action<Vector3> onLeaveBoard, Action onDone)
        {
            _body.sharedMaterial = _litMat;
            Vector3 start = transform.position;
            Vector3 dir = new Vector3(Direction.Dx(), 0f, Direction.Dy());
            float travel = cellsToEdge + 1.6f;
            float duration = Mathf.Max(0.18f, travel / speed);
            bool left = false;
            yield return Tween.Run(duration, Ease.InQuad, k =>
            {
                float d = travel * k;
                transform.position = start + dir * d;
                if (!left && d >= cellsToEdge + 0.5f)
                {
                    left = true;
                    onLeaveBoard?.Invoke(transform.position);
                }
            }, null, false);
            yield return Tween.Run(0.14f, Ease.InQuad, k => _visual.localScale = Vector3.one * (1f - k), null, false);
            gameObject.SetActive(false);
            onDone?.Invoke();
        }

        /// <summary>Bumps toward the blocker and springs back (rejected move feedback).</summary>
        public void PlayBlocked(int freeCells, Action onImpact)
        {
            Run(BlockedRoutine(freeCells, onImpact));
        }

        private IEnumerator BlockedRoutine(int freeCells, Action onImpact)
        {
            Vector3 dir = new Vector3(Direction.Dx(), 0f, Direction.Dy());
            float reach = freeCells + 0.16f;
            float outT = Mathf.Max(0.08f, reach / 16f);
            yield return Tween.Run(outT, Ease.InQuad, k => _visual.position = transform.position + dir * reach * k, null, false);
            onImpact?.Invoke();
            _body.sharedMaterial = _errorMat;
            yield return Tween.Run(0.28f, Ease.OutBack, k => _visual.position = transform.position + dir * reach * (1f - k), null, false);
            _visual.localPosition = Vector3.zero;
            yield return Tween.Delay(0.12f, null);
            _body.sharedMaterial = _baseMat;
        }

        /// <summary>Short wobble when another arrow bumps into this one.</summary>
        public void PlayNudge(ArrowDirection from)
        {
            if (_anim != null) return;
            Run(NudgeRoutine(new Vector3(from.Dx(), 0f, from.Dy())));
        }

        private IEnumerator NudgeRoutine(Vector3 dir)
        {
            yield return Tween.Run(0.25f, Ease.Linear, k =>
            {
                float s = Mathf.Sin(k * Mathf.PI * 3f) * (1f - k) * 0.09f;
                _visual.localPosition = transform.InverseTransformVector(dir * s);
            }, null, false);
            _visual.localPosition = Vector3.zero;
        }

        /// <summary>Slides to a new cell (SlideToBlocker rule) or back during undo.</summary>
        public void PlaySlide(int toX, int toY, float speed)
        {
            Vector3 from = transform.position;
            Vector3 to = CellToWorld(toX, toY);
            Cell = new Vector2Int(toX, toY);
            float duration = Mathf.Max(0.12f, Vector3.Distance(from, to) / speed);
            Run(Tween.Run(duration, Ease.OutCubic, k => transform.position = Vector3.Lerp(from, to, k), null, false));
        }

        /// <summary>Undo of an exit: fly back in from beyond the edge.</summary>
        public void PlayReturn(int cellsToEdge, float speed)
        {
            gameObject.SetActive(true);
            GetComponent<Collider>().enabled = true;
            Vector3 home = CellToWorld(Cell.x, Cell.y);
            Vector3 dir = new Vector3(Direction.Dx(), 0f, Direction.Dy());
            Vector3 from = home + dir * (cellsToEdge + 1.6f);
            transform.position = from;
            _visual.localScale = Vector3.one;
            _body.sharedMaterial = _baseMat;
            float duration = Mathf.Max(0.18f, (cellsToEdge + 1.6f) / speed);
            Run(Tween.Run(duration, Ease.OutCubic, k => transform.position = Vector3.Lerp(from, home, k), null, false));
        }
    }
}
