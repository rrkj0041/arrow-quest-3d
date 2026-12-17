using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArrowQuest.Visuals
{
    /// <summary>
    /// Creates and caches every material in the game from a couple of base shaders.
    ///
    /// Lit objects use URP/Lit when a render pipeline is active, otherwise Standard.
    /// Transparent effects and particles use "Sprites/Default", which renders correctly in
    /// both the Built-in pipeline and URP and is always included in builds.
    /// The editor setup step saves base materials under Resources/ArrowQuest so the shaders
    /// are guaranteed to be included in Android builds.
    /// </summary>
    public sealed class MaterialLibrary
    {
        private readonly Dictionary<string, Material> _cache = new Dictionary<string, Material>();
        private readonly Shader _lit;
        private readonly Shader _unlitTransparent;
        private readonly bool _isUrp;

        public bool IsUrp => _isUrp;

        public MaterialLibrary()
        {
            _isUrp = GraphicsSettings.currentRenderPipeline != null;
            _lit = ResolveLitShader();
            _unlitTransparent = ResolveShader("ArrowQuest/UnlitTransparent", "Sprites/Default", "Unlit/Transparent");
        }

        private Shader ResolveLitShader()
        {
            var baseMat = Resources.Load<Material>("ArrowQuest/LitBase");
            if (baseMat != null && baseMat.shader != null && baseMat.shader.isSupported)
            {
                bool matIsUrp = baseMat.shader.name.StartsWith("Universal Render Pipeline");
                if (matIsUrp == _isUrp) return baseMat.shader;
            }
            return _isUrp
                ? ResolveShader(null, "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Standard")
                : ResolveShader(null, "Standard", "Legacy Shaders/Diffuse", "Sprites/Default");
        }

        private static Shader ResolveShader(string resourceMaterial, params string[] names)
        {
            if (!string.IsNullOrEmpty(resourceMaterial))
            {
                var m = Resources.Load<Material>(resourceMaterial);
                if (m != null && m.shader != null && m.shader.isSupported) return m.shader;
            }
            foreach (string n in names)
            {
                Shader s = Shader.Find(n);
                if (s != null && s.isSupported) return s;
            }
            Debug.LogWarning("[ArrowQuest] No suitable shader found; falling back to Sprites/Default");
            return Shader.Find("Sprites/Default");
        }

        /// <summary>Glossy lit material (plastic when metallic is 0, metal when 1).</summary>
        public Material Lit(Color color, float metallic, float smoothness, string tag = "")
        {
            string key = $"lit_{ColorUtility.ToHtmlStringRGBA(color)}_{metallic:F2}_{smoothness:F2}_{tag}";
            if (_cache.TryGetValue(key, out Material cached)) return cached;
            var m = new Material(_lit) { name = "Lit_" + tag + ColorUtility.ToHtmlStringRGB(color) };
            m.enableInstancing = true;
            SetColor(m, color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 1f);
            if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 1f);
            _cache[key] = m;
            return m;
        }

        /// <summary>Flat unlit opaque color (glowing lava, exit border, map trail highlights). Not affected by lights.</summary>
        public Material Unlit(Color color, string tag = "")
        {
            string key = $"unlit_{ColorUtility.ToHtmlStringRGBA(color)}_{tag}";
            if (_cache.TryGetValue(key, out Material cached)) return cached;
            if (_unlit == null) _unlit = ResolveShader("ArrowQuest/UnlitBase", "Universal Render Pipeline/Unlit", "Unlit/Color", "Sprites/Default");
            var m = new Material(_unlit) { name = "Unlit_" + tag };
            m.enableInstancing = true;
            SetColor(m, color);
            _cache[key] = m;
            return m;
        }

        private Shader _unlit;

        /// <summary>Vertex-colored unlit material drawn behind everything (sky dome).</summary>
        public Material VertexColorBackground(string tag = "sky")
        {
            string key = "vcbg_" + tag;
            if (_cache.TryGetValue(key, out Material cached)) return cached;
            var m = new Material(_unlitTransparent) { name = "Sky_" + tag };
            SetColor(m, Color.white);
            m.renderQueue = (int)RenderQueue.Background;
            _cache[key] = m;
            return m;
        }

        /// <summary>Unlit alpha-blended material, optionally textured.</summary>
        public Material Transparent(Color color, Texture texture = null, string tag = "")
        {
            string texId = texture != null ? texture.GetInstanceID().ToString() : "none";
            string key = $"tr_{ColorUtility.ToHtmlStringRGBA(color)}_{texId}_{tag}";
            if (_cache.TryGetValue(key, out Material cached)) return cached;
            var m = new Material(_unlitTransparent) { name = "Transparent_" + tag };
            if (texture != null) m.mainTexture = texture;
            SetColor(m, color);
            m.renderQueue = (int)RenderQueue.Transparent;
            _cache[key] = m;
            return m;
        }

        public static void SetColor(Material m, Color color)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        }

        public void Dispose()
        {
            foreach (Material m in _cache.Values)
                if (m != null) Object.Destroy(m);
            _cache.Clear();
        }
    }
}
