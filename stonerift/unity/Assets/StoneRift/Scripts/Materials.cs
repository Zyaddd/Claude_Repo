using System.Collections.Generic;
using UnityEngine;

namespace StoneRift.App
{
    /// <summary>Shared materials made in code. The build script keeps these shaders in the APK.</summary>
    public static class Materials
    {
        static readonly Dictionary<Color, Material> _lit = new Dictionary<Color, Material>();
        static readonly Dictionary<Color, Material> _transparent = new Dictionary<Color, Material>();
        static Shader _litShader, _transparentShader;

        // The build script saves a material for each shader under Resources so the shaders ship in the APK.
        static Shader LitShader => _litShader ? _litShader : _litShader = Load("Lit", "Standard");
        static Shader TransparentShader => _transparentShader ? _transparentShader : _transparentShader = Load("Transparent", "Sprites/Default");

        static Shader Load(string material, string shader)
        {
            var m = Resources.Load<Material>("StoneRiftMaterials/" + material);
            if (m != null && m.shader != null) return m.shader;
            return Shader.Find(shader) ?? Shader.Find("Unlit/Color");
        }

        /// <summary>Shared lit material. Don't modify; use Instance() for per-object colours.</summary>
        public static Material Lit(Color c)
        {
            if (_lit.TryGetValue(c, out var m)) return m;
            m = new Material(LitShader) { color = c };
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.35f);
            _lit[c] = m;
            return m;
        }

        public static Material Transparent(Color c)
        {
            if (_transparent.TryGetValue(c, out var m)) return m;
            m = new Material(TransparentShader) { color = c };
            _transparent[c] = m;
            return m;
        }

        /// <summary>A material this object owns, so tinting it doesn't affect others.</summary>
        public static Material Instance(Color c) => new Material(LitShader) { color = c };

        /// <summary>Lit, with its own metal and shine settings (rock is dull, Volt bodies are metal).</summary>
        public static Material LitSurface(Color c, float metallic, float smoothness)
        {
            var m = new Material(LitShader) { color = c };
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            return m;
        }

        /// <summary>
        /// Lit and see-through (water, ice, crystal). Copies a saved "Fade" Standard material so the
        /// transparent shader variant is in the APK; falls back to an unlit transparent look.
        /// </summary>
        public static Material LitTransparent(Color c, float smoothness = 0.6f)
        {
            var saved = Resources.Load<Material>("StoneRiftMaterials/LitFade");
            var m = saved != null ? new Material(saved) : new Material(TransparentShader);
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            return m;
        }

        /// <summary>Flat bright colour that ignores lighting: glowing cores, eyes, lava.</summary>
        public static Material Unlit(Color c)
        {
            var saved = Resources.Load<Material>("StoneRiftMaterials/Unlit");
            var m = saved != null ? new Material(saved) : new Material(Shader.Find("Unlit/Color") ?? TransparentShader);
            m.color = c;
            return m;
        }

        public static GameObject MeshObject(string name, Mesh mesh, Material mat, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3? scale = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            if (scale.HasValue) go.transform.localScale = scale.Value;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        public static GameObject Primitive(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            if (!keepCollider) Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
    }
}
