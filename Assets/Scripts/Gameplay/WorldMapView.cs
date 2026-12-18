using System;
using System.Collections.Generic;
using ArrowQuest.Controls;
using ArrowQuest.Data;
using ArrowQuest.Economy;
using ArrowQuest.Progression;
using ArrowQuest.UI;
using ArrowQuest.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArrowQuest.Gameplay
{
    /// <summary>
    /// 3D adventure map for one area (10 levels of a world, in that area's own environment): a winding trail through the themed valley with one
    /// pedestal per level (completed = gold with stars, current = glowing, locked = grey with
    /// a lock), milestone chests and a goal flag. Drag to scroll, tap a node to play.
    /// Built from the same reusable scenery system as the gameplay area.
    /// </summary>
    public sealed class WorldMapView : MonoBehaviour
    {
        public const float NodeSpacing = 3.3f;
        private static readonly Vector3 MapOrigin = new Vector3(1000f, 0f, 0f);

        private MaterialLibrary _materials;
        private EnvironmentBuilder _env;
        private CameraRig _rig;
        private InputManager _input;
        private readonly Dictionary<int, Transform> _worldRoots = new Dictionary<int, Transform>();
        private readonly List<MapNode> _nodes = new List<MapNode>();
        private Transform _dynamicRoot;
        private Transform _marker;
        private float _scroll, _velocity;
        private float _minScroll, _maxScroll;
        private bool _active;
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        public int World { get; private set; } = -1;
        public int Stage { get; private set; } = -1;
        private int _area = -1;
        private int _first = 1;
        public event Action<int> LevelTapped;      // unlocked level
        public event Action<int> LockedTapped;     // locked level

        public void Initialize(MaterialLibrary materials, EnvironmentBuilder env, CameraRig rig, InputManager input)
        {
            _materials = materials;
            _env = env;
            _rig = rig;
            _input = input;
            _input.Drag += OnDrag;
            _input.PointerUp += OnPointerUp;
        }

        public static Vector3 NodePosition(int indexInWorld)
        {
            float z = (indexInWorld - 1) * NodeSpacing;
            float x = Mathf.Sin(indexInWorld * 0.75f) * 3.2f + Mathf.Sin(indexInWorld * 0.23f) * 1.2f;
            return MapOrigin + new Vector3(x, 0f, z);
        }

        private static List<Vector3> TrailPoints()
        {
            var pts = new List<Vector3>();
            for (float i = 0.2f; i <= LevelCatalog.LevelsPerStage + 1.2f; i += 0.25f)
            {
                float z = (i - 1) * NodeSpacing;
                float x = Mathf.Sin(i * 0.75f) * 3.2f + Mathf.Sin(i * 0.23f) * 1.2f;
                pts.Add(MapOrigin + new Vector3(x, 0f, z));
            }
            return pts;
        }

        /// <summary>Shows (building on first use) the map of a world and refreshes node states.</summary>
        public void Show(int world, int stage, WorldData theme, ProgressManager progress, RewardManager rewards)
        {
            _active = true;
            int area = LevelCatalog.AreaIndex(world, stage);
            _first = LevelCatalog.FirstLevelOfStage(world, stage);
            if (_area != area)
            {
                // Keep at most three area maps alive (memory on WebGL / phones).
                if (!_worldRoots.ContainsKey(area) && _worldRoots.Count >= 3)
                {
                    int drop = -1;
                    foreach (int k in _worldRoots.Keys) if (drop < 0 || Mathf.Abs(k - area) > Mathf.Abs(drop - area)) drop = k;
                    Destroy(_worldRoots[drop].gameObject);
                    _worldRoots.Remove(drop);
                }
                foreach (KeyValuePair<int, Transform> kv in _worldRoots) kv.Value.gameObject.SetActive(kv.Key == area);
                if (!_worldRoots.ContainsKey(area)) _worldRoots[area] = BuildStatic(area, theme);
                _area = area;
            }
            World = world;
            Stage = stage;
            _worldRoots[area].gameObject.SetActive(true);
            RebuildNodes(world, theme, progress);

            int count = LevelCatalog.LastLevelOfStage(world, stage) - _first + 1;
            int current = Mathf.Clamp(progress.CurrentLevel - _first + 1, 1, count);
            if (!progress.IsLevelUnlocked(_first)) current = 1;
            _minScroll = -1f;
            _maxScroll = (count - 1) * NodeSpacing + 2f;
            _scroll = Mathf.Clamp(NodePosition(current).z - MapOrigin.z + 2.5f, _minScroll, _maxScroll);
            _velocity = 0f;
            _rig.ShowMap(new Vector3(MapOrigin.x, 0f, MapOrigin.z), _scroll);
        }

        public void Hide()
        {
            _active = false;
        }

        private Transform BuildStatic(int world, WorldData theme)
        {
            var root = new GameObject("Map_Area" + (world + 1)).transform;
            root.SetParent(transform, false);
            List<Vector3> trail = TrailPoints();

            // Trail ribbon with a soft darker border underneath.
            EnvironmentBuilder.Spawn(root, "TrailEdge", ProceduralMeshes.Ribbon(trail, 2.1f, 0.03f), new[] { _materials.Lit(Color.Lerp(theme.Trail, theme.Ground, 0.4f) * 0.85f, 0f, 0.2f, "trailedge") }, Vector3.zero, Quaternion.identity, Vector3.one, false, true);
            EnvironmentBuilder.Spawn(root, "Trail", ProceduralMeshes.Ribbon(trail, 1.5f, 0.05f), new[] { _materials.Lit(theme.Trail, 0f, 0.35f, "trail") }, Vector3.zero, Quaternion.identity, Vector3.one, false, true);

            // A river crossing the valley diagonally.
            var river = new List<Vector3>();
            for (int i = 0; i <= 16; i++)
            {
                float z = Mathf.Lerp(-30f, 95f, i / 16f);
                river.Add(MapOrigin + new Vector3(-24f + i * 3.2f + Mathf.Sin(i * 0.9f) * 3f, 0f, z));
            }

            var area = new EnvironmentBuilder.Area
            {
                Center = MapOrigin + new Vector3(0f, 0f, LevelCatalog.LevelsPerStage * NodeSpacing * 0.5f),
                HalfWidth = 26f,
                HalfDepth = LevelCatalog.LevelsPerStage * NodeSpacing * 0.5f + 16f,
                Seed = 500 + world, // world here is the area index
                MountainsMostlyBehind = false,
                River = river,
                KeepClear = p =>
                {
                    foreach (Vector3 t in trail)
                        if ((new Vector2(p.x - t.x, p.z - t.z)).sqrMagnitude < 9f) return true;
                    foreach (Vector3 r in river)
                        if ((new Vector2(p.x - r.x, p.z - r.z)).sqrMagnitude < 6f) return true;
                    return false;
                }
            };
            _env.BuildScenery(root, theme, area);

            // Goal flag at the end of the trail.
            Vector3 goal = NodePosition(LevelCatalog.LevelsPerStage) + new Vector3(0f, 0f, NodeSpacing * 0.9f);
            EnvironmentBuilder.Spawn(root, "FlagPole", ProceduralMeshes.Cylinder(0.06f, 2.4f, 6), new[] { _materials.Lit(new Color(0.85f, 0.85f, 0.9f), 0.6f, 0.6f, "pole") }, goal, Quaternion.identity, Vector3.one, true, false);
            Transform flag = EnvironmentBuilder.Spawn(root, "Flag", ProceduralMeshes.RoundedBox(new Vector3(0.9f, 0.55f, 0.05f), 0.02f, 1), new[] { _materials.Lit(theme.UiAccent, 0f, 0.4f, "flag") }, goal + new Vector3(0.45f, 2.05f, 0f), Quaternion.identity, Vector3.one, true, false);
            flag.gameObject.isStatic = false;
            return root;
        }

        private void RebuildNodes(int world, WorldData theme, ProgressManager progress)
        {
            if (_dynamicRoot != null) Destroy(_dynamicRoot.gameObject);
            _nodes.Clear();
            _dynamicRoot = new GameObject("MapNodes").transform;
            _dynamicRoot.SetParent(transform, false);

            Material gold = _materials.Lit(new Color(1f, 0.78f, 0.2f), 0.3f, 0.7f, "nodegold");
            Material current = _materials.Lit(theme.UiAccent, 0.1f, 0.8f, "nodecur");
            Material locked = _materials.Lit(new Color(0.62f, 0.66f, 0.74f), 0f, 0.3f, "nodelock");
            Material baseMat = _materials.Lit(new Color(0.95f, 0.97f, 1f), 0f, 0.4f, "nodebase");
            Material starOn = _materials.Lit(new Color(1f, 0.82f, 0.15f), 0.2f, 0.8f, "staron");
            Material starOff = _materials.Lit(new Color(0.45f, 0.5f, 0.62f), 0f, 0.3f, "staroff");
            int first = _first;
            int currentLevel = progress.CurrentLevel;
            int count = LevelCatalog.LastLevelOfStage(world, Stage) - first + 1;

            for (int i = 1; i <= count; i++)
            {
                int level = first + i - 1;
                bool unlocked = progress.IsLevelUnlocked(level);
                bool done = progress.IsCompleted(level);
                bool isCurrent = level == currentLevel && unlocked;
                Vector3 pos = NodePosition(i);

                var nodeGo = new GameObject("Node" + level);
                nodeGo.transform.SetParent(_dynamicRoot, false);
                nodeGo.transform.position = pos;
                var node = nodeGo.AddComponent<MapNode>();
                node.Level = level;
                node.Unlocked = unlocked;
                var col = nodeGo.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.6f, 0f);
                col.size = new Vector3(2f, 1.6f, 2f);

                Snake.LevelTag tag = Snake.LevelTags.Of(level);
                Material ringMat = tag == Snake.LevelTag.None ? baseMat : _materials.Lit(PuzzleManager.Hex(Snake.LevelTags.Color(tag)), 0.2f, 0.7f, "tag" + (int)tag);
                // Special levels (Hard, Boss, ...) stand on a bigger pedestal in their colour.
                Child(nodeGo.transform, "Base", ProceduralMeshes.Cylinder(tag == Snake.LevelTag.None ? 0.95f : 1.12f, 0.18f, 20), ringMat, Vector3.zero, true);
                Transform top = Child(nodeGo.transform, "Top", ProceduralMeshes.Cylinder(0.75f, 0.22f, 20), done ? gold : isCurrent ? current : unlocked ? gold : locked, new Vector3(0f, 0.18f, 0f), true);
                node.Pulse = isCurrent ? top : null;

                if (unlocked)
                {
                    TextMeshPro label = Label(nodeGo.transform, level.ToString(), new Vector3(0f, 0.42f, 0f), 6f, Color.white);
                    label.outlineWidth = 0.25f;
                    label.outlineColor = new Color32(20, 50, 110, 255);
                }
                else
                {
                    Transform lockT = Child(nodeGo.transform, "Lock", ProceduralMeshes.RoundedBox(new Vector3(0.5f, 0.42f, 0.22f), 0.06f, 2), _materials.Lit(new Color(0.4f, 0.44f, 0.55f), 0.3f, 0.5f, "lock"), new Vector3(0f, 0.75f, 0f), true);
                    lockT.rotation = Quaternion.Euler(-20f, 0f, 0f); // lean toward the camera
                    Label(nodeGo.transform, level.ToString(), new Vector3(0f, 0.42f, -0.5f), 3.5f, new Color(1f, 1f, 1f, 0.75f));
                }

                if (done)
                {
                    int stars = progress.GetStars(level);
                    for (int s = 0; s < 3; s++)
                    {
                        Transform st = Child(nodeGo.transform, "Star" + s, ProceduralMeshes.Star(), s < stars ? starOn : starOff,
                            new Vector3((s - 1) * 0.55f, 1.0f + (s == 1 ? 0.15f : 0f), 0.2f), false);
                        st.rotation = Quaternion.Euler(CameraRig.MapPitch * 0.6f, 0f, (s - 1) * -12f);
                        st.localScale = Vector3.one * 0.85f;
                    }
                }
                _nodes.Add(node);
            }

            // Player marker: a small arrow tile hovering over the current node.
            int markerIndex = Mathf.Clamp(currentLevel - first + 1, 1, count);
            if (currentLevel > first + count - 1) markerIndex = 0; // area finished: no marker
            if (!progress.IsLevelUnlocked(first)) markerIndex = 0;
            if (markerIndex > 0)
            {
                _marker = new GameObject("Marker").transform;
                _marker.SetParent(_dynamicRoot, false);
                _marker.position = NodePosition(markerIndex) + Vector3.up * 1.9f;
                Child(_marker, "Tile", ProceduralMeshes.RoundedBox(new Vector3(0.7f, 0.28f, 0.7f), 0.1f, 3), _materials.Lit(new Color(0.94f, 0.24f, 0.24f), 0f, 0.75f, "tile"), Vector3.zero, true);
                Transform sym = Child(_marker, "Arrow", ProceduralMeshes.ArrowSymbol(0.5f, 0.4f, 0.04f), _materials.Lit(Color.white, 0f, 0.6f, "arrowsym"), new Vector3(0f, 0.14f, 0f), false);
                sym.localRotation = Quaternion.identity;
                _marker.rotation = Quaternion.Euler(-35f, 0f, 0f);
            }
            else _marker = null;
        }

        private Transform Child(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go.transform;
        }

        private static TextMeshPro Label(Transform parent, string text, Vector3 localPos, float size, Color color)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var tmp = go.AddComponent<TextMeshPro>();
            if (UIFactory.Font != null) tmp.font = UIFactory.Font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.rectTransform.sizeDelta = new Vector2(2f, 1f);
            return tmp;
        }

        // ------------------------------------------------------------------ Input / scrolling
        private void OnDrag(Vector2 delta)
        {
            if (!_active) return;
            float unitsPerPixel = 40f / Mathf.Max(1, Screen.height);
            float dz = -delta.y * unitsPerPixel;
            _scroll = Mathf.Clamp(_scroll + dz, _minScroll - 1f, _maxScroll + 1f);
            _velocity = dz / Mathf.Max(0.001f, Time.unscaledDeltaTime);
            _rig.SetMapScroll(_scroll);
        }

        private void OnPointerUp(Vector2 pos, bool isTap)
        {
            if (!_active || !isTap) return;
            Ray ray = _rig.Camera.ScreenPointToRay(pos);
            int n = Physics.RaycastNonAlloc(ray, _hits, 300f);
            for (int i = 0; i < n; i++)
            {
                var node = _hits[i].collider.GetComponent<MapNode>();
                if (node == null) continue;
                if (node.Unlocked) LevelTapped?.Invoke(node.Level);
                else LockedTapped?.Invoke(node.Level);
                return;
            }
        }

        /// <summary>Mouse wheel scroll for desktop / WebGL.</summary>
        private void Update()
        {
            if (!_active) return;
            float wheel = UnityEngine.Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f) { _scroll += wheel * 1.5f; _velocity = 0f; }
            else if (!_input.IsPointerDown)
            {
                _scroll += _velocity * Time.unscaledDeltaTime;
                _velocity = Mathf.Lerp(_velocity, 0f, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f));
                if (_scroll < _minScroll) _scroll = Mathf.Lerp(_scroll, _minScroll, 0.2f);
                if (_scroll > _maxScroll) _scroll = Mathf.Lerp(_scroll, _maxScroll, 0.2f);
            }
            _scroll = Mathf.Clamp(_scroll, _minScroll - 1f, _maxScroll + 1f);
            _rig.SetMapScroll(_scroll);

            if (_marker != null)
            {
                Vector3 p = _marker.position;
                p.y = 1.9f + Mathf.Sin(Time.unscaledTime * 3f) * 0.15f;
                _marker.position = p;
            }
            foreach (MapNode node in _nodes)
            {
                if (node.Pulse == null) continue;
                float s = 1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.06f;
                node.Pulse.localScale = new Vector3(s, 1f, s);
            }
        }

        /// <summary>Screen position of a level node (used by the tutorial hand on the map).</summary>
        public Vector2 NodeScreenPosition(int level)
        {
            foreach (MapNode n in _nodes)
                if (n.Level == level) return _rig.Camera.WorldToScreenPoint(n.transform.position + Vector3.up * 0.5f);
            return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }
    }

    public sealed class MapNode : MonoBehaviour
    {
        public int Level;
        public bool Unlocked;
        public Transform Pulse;
    }
}
