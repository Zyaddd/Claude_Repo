using System.Collections.Generic;
using StoneRift.Core;
using UnityEngine;

namespace StoneRift.App
{
    /// <summary>The moving parts of a built creature, for idle, guard and attack animation.</summary>
    public sealed class CreatureRig
    {
        public Transform Root, Head, Jaw, Mouth;
        public readonly List<Transform> Tail = new List<Transform>();
        public readonly List<Transform> Legs = new List<Transform>();
        public readonly List<Transform> Arms = new List<Transform>();
        public readonly List<Transform> Wings = new List<Transform>();
        public readonly List<Transform> Rings = new List<Transform>();
        public readonly List<Transform> Coil = new List<Transform>();
        public readonly List<LineRenderer> Tentacles = new List<LineRenderer>();
        public Material Glow;
        public Color GlowColor;
        public Faction Faction;
        public bool Float;
        /// <summary>How it attacks: rear, charge, leap, slam, dive, strike or spin.</summary>
        public string Style = "charge";
    }

    /// <summary>
    /// Builds each creature as an animal made of its element: rock plates with lava between them,
    /// living water with ice armour, metal with lightning, crystal, or meteor rock with gravity rings.
    /// Units match the web preview (about 1-3 units long); CreatureView scales the result to the card.
    /// The creature faces +Z.
    /// </summary>
    public static class CreatureBuilder
    {
        sealed class Kit
        {
            public System.Random Rng;
            public Material Body, Dark, Glow, Ice;
            public CreatureRig Rig;
        }

        static Kit K;

        public static CreatureRig Build(CardDefinition def, Transform root)
        {
            var rig = new CreatureRig { Root = root, Faction = def.Faction };
            K = new Kit { Rng = new System.Random(def.Id.GetHashCode() & 0x7fffffff), Rig = rig };
            MakeMaterials(def.Faction);
            rig.Glow = K.Glow;
            rig.GlowColor = K.Glow.color;

            switch (Archetype(def))
            {
                case "dragon": Dragon(); break;
                case "scorpion": Scorpion(); break;
                case "lizard": Lizard(); break;
                case "serpent": Serpent(); break;
                case "whale": Whale(); break;
                case "hawk": Hawk(); break;
                case "fox": Fox(); break;
                case "turtle": Turtle(); break;
                case "rhino": Rhino(); break;
                case "gorilla": Gorilla(); break;
                case "jelly": Jelly(); break;
                default: Bear(); break;
            }
            K = null;
            return rig;
        }

        /// <summary>Known creatures have their own animal; new cards get one that suits their faction.</summary>
        static string Archetype(CardDefinition def)
        {
            switch (def.Id)
            {
                case "magron": return "dragon";
                case "ember_blade": return "scorpion";
                case "wahaj": return "lizard";
                case "tayyar": return "serpent";
                case "ubab": return "whale";
                case "voltix": return "hawk";
                case "wameed": return "fox";
                case "quarton": return "turtle";
                case "mirror_warden": return "rhino";
                case "titanox": return "gorilla";
                case "madar": return "jelly";
                case "thiqal": return "bear";
            }
            switch (def.Faction)
            {
                case Faction.Magma: return def.Cost >= 4 ? "dragon" : "lizard";
                case Faction.Tide: return def.Cost >= 4 ? "whale" : "serpent";
                case Faction.Volt: return def.Cost >= 3 ? "hawk" : "fox";
                case Faction.Crystal: return def.Cost >= 4 ? "rhino" : "turtle";
                case Faction.Gravity: return def.Cost >= 4 ? "bear" : "jelly";
                default: return "bear";
            }
        }

        static Color Hex(int rgb, float a = 1f) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        static void MakeMaterials(Faction f)
        {
            switch (f)
            {
                case Faction.Magma:
                    K.Body = Materials.LitSurface(Hex(0x2b1d18), 0.05f, 0.15f);
                    K.Dark = Materials.LitSurface(Hex(0x17100d), 0.05f, 0.1f);
                    K.Glow = Materials.Unlit(Hex(0xff6a1a));
                    break;
                case Faction.Tide:
                    K.Body = Materials.LitTransparent(Hex(0x2f8fc4, 0.62f), 0.85f);
                    K.Dark = Materials.LitSurface(Hex(0x1d5c80), 0.1f, 0.6f);
                    K.Glow = Materials.Unlit(Hex(0x9fe8ff));
                    break;
                case Faction.Volt:
                    K.Body = Materials.LitSurface(Hex(0x9ea6b2), 0.85f, 0.7f);
                    K.Dark = Materials.LitSurface(Hex(0x57606b), 0.85f, 0.6f);
                    K.Glow = Materials.Unlit(Hex(0xfff07a));
                    break;
                case Faction.Crystal:
                    K.Body = Materials.LitTransparent(Hex(0xcdb9f5, 0.8f), 0.9f);
                    K.Dark = Materials.LitSurface(Hex(0x8f7cc0), 0.2f, 0.6f);
                    K.Glow = Materials.Unlit(Hex(0xf3e2ff));
                    break;
                case Faction.Gravity:
                    K.Body = Materials.LitSurface(Hex(0x1e1629), 0.3f, 0.3f);
                    K.Dark = Materials.LitSurface(Hex(0x120c19), 0.3f, 0.2f);
                    K.Glow = Materials.Unlit(Hex(0xb47cff));
                    break;
                default:
                    K.Body = Materials.LitSurface(Hex(0x8a8a8a), 0.1f, 0.3f);
                    K.Dark = Materials.LitSurface(Hex(0x4a4a4a), 0.1f, 0.3f);
                    K.Glow = Materials.Unlit(Color.white);
                    break;
            }
            K.Ice = Materials.LitTransparent(Hex(0xe6f7ff, 0.85f), 0.9f);
        }

        // ------------------------------------------------------------------ parts (same shapes as the web preview)

        /// <summary>Rotation given in radians, applied X then Y then Z like the preview.</summary>
        static Quaternion Rot(float rx, float ry, float rz) =>
            Quaternion.AngleAxis(rx * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(ry * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(rz * Mathf.Rad2Deg, Vector3.forward);

        static Transform Group(Transform parent, float x = 0, float y = 0, float z = 0)
        {
            var t = new GameObject("Part").transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(x, y, z);
            return t;
        }

        static Transform Place(Mesh mesh, Material mat, Transform parent, float x, float y, float z, float rx = 0, float ry = 0, float rz = 0)
        {
            var go = Materials.MeshObject("Chunk", mesh, mat, parent, new Vector3(x, y, z), Vector3.zero);
            go.transform.localRotation = Rot(rx, ry, rz);
            return go.transform;
        }

        static Transform Rock(Transform parent, float r, float sx, float sy, float sz, float jag, Material mat, float x, float y, float z, float rx = 0, float ry = 0, float rz = 0, int detail = 1) =>
            Place(ProceduralMesh.Rock(r, new Vector3(sx, sy, sz), jag, K.Rng, detail), mat, parent, x, y, z, rx, ry, rz);

        static Transform Prism(Transform parent, float r, float h, Material mat, float x, float y, float z, float rx = 0, float ry = 0, float rz = 0) =>
            Place(ProceduralMesh.Prism(r, h), mat, parent, x, y, z, rx, ry, rz);

        static Transform Cone(Transform parent, float r, float h, Material mat, float x, float y, float z, float rx = 0, float ry = 0, float rz = 0) =>
            Place(ProceduralMesh.Cone(r, h), mat, parent, x, y, z, rx, ry, rz);

        static float R01() => (float)K.Rng.NextDouble();

        /// <summary>Body plates along the spine, each with a glowing core inside that shows through the gaps.</summary>
        static List<Transform> Body(Transform parent, float len, float r, float y, int n = 3)
        {
            var spine = new List<Transform>();
            for (int i = 0; i < n; i++)
            {
                float t = n > 1 ? i / (float)(n - 1) : 0.5f, z = (t - 0.5f) * len;
                Rock(parent, r * 0.78f, 1, 0.86f, 1.05f, 0.12f, K.Glow, 0, y, z, detail: 0);
                spine.Add(Rock(parent, r * (1 - 0.12f * Mathf.Abs(t - 0.4f)), 1.02f, 0.92f, 1.2f, 0.34f, K.Body, 0, y + r * 0.05f, z));
            }
            return spine;
        }

        /// <summary>A chain of segments, each a child of the last, so bending ripples down it (necks, tails).</summary>
        static List<Transform> Chain(Transform parent, int count, float r0, float r1, float step, Vector3 dir, Material mat = null, bool glow = true)
        {
            mat = mat ?? K.Body;
            var segs = new List<Transform>();
            var p = parent;
            for (int i = 0; i < count; i++)
            {
                var g = Group(p);
                if (i > 0) g.localPosition = dir * step;
                float r = r0 + (r1 - r0) * i / Mathf.Max(1, count - 1);
                Rock(g, r, 1, 0.9f, 1.25f, 0.3f, mat, 0, 0, 0);
                if (glow && i % 2 == 0) Rock(g, r * 0.6f, 1, 1, 1, 0.1f, K.Glow, 0, 0, 0, detail: 0);
                segs.Add(g);
                p = g;
            }
            return segs;
        }

        static Transform Leg(Transform parent, float x, float y, float z, float len, float r, float splay = 0)
        {
            var hip = Group(parent, x, y, z);
            hip.localRotation = Rot(0, 0, splay);
            Rock(hip, r, 1, 1.6f, 1, 0.3f, K.Body, 0, -len * 0.28f, 0);
            Rock(hip, r * 0.8f, 1, 1.5f, 1, 0.3f, K.Body, 0, -len * 0.72f, len * 0.05f);
            Rock(hip, r * 0.95f, 1.2f, 0.5f, 1.4f, 0.25f, K.Dark, 0, -len * 0.98f, len * 0.12f);
            K.Rig.Legs.Add(hip);
            return hip;
        }

        static void Head(Transform parent, float x, float y, float z, float s, int horns = 0)
        {
            var h = Group(parent, x, y, z);
            Rock(h, s, 0.8f, 0.7f, 1.25f, 0.3f, K.Body, 0, 0, 0);
            var jaw = Group(h, 0, -s * 0.25f, -s * 0.2f);
            Rock(jaw, s * 0.7f, 0.7f, 0.35f, 1.2f, 0.3f, K.Dark, 0, -s * 0.15f, s * 0.45f);
            foreach (var sx in new[] { -1f, 1f })
                Rock(h, s * 0.13f, 1, 1, 1, 0, K.Glow, sx * s * 0.38f, s * 0.18f, s * 0.62f, detail: 1);
            for (int i = 0; i < horns; i++)
            {
                float sx = i % 2 == 1 ? 1 : -1;
                Cone(h, s * 0.14f, s * 0.9f, K.Dark, sx * s * 0.35f, s * 0.55f, -s * 0.25f - (i / 2) * s * 0.3f, -0.7f, 0, sx * -0.3f);
            }
            K.Rig.Head = h;
            K.Rig.Jaw = jaw;
            K.Rig.Mouth = Group(h, 0, -s * 0.1f, s * 0.75f);
        }

        static void Spikes(Transform parent, float from, float to, float y, int n, float s)
        {
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                Cone(parent, s * 0.22f, s, K.Dark, 0, y, from + (to - from) * t, -0.35f);
            }
        }

        static Transform Wing(Transform parent, float side, float size)
        {
            var w = Group(parent, side * 0.35f, 0, 0);
            for (int i = 0; i < 5; i++)
            {
                float a = 0.25f + i * 0.28f;
                Rock(w, size * 0.26f, 2.8f, 0.12f, 1, 0.25f, i % 2 == 1 ? K.Body : K.Dark,
                    side * size * (0.55f + 0.18f * i), size * 0.12f * i, -size * 0.18f * i, 0, side * a * 0.6f, side * (0.25f + i * 0.06f));
            }
            Rock(w, size * 0.18f, 4.5f, 0.05f, 1.4f, 0.1f, K.Glow, side * size * 0.75f, size * 0.25f, -size * 0.3f, 0, side * 0.3f, side * 0.3f, detail: 0);
            K.Rig.Wings.Add(w);
            return w;
        }

        static Transform Ring(Transform parent, float radius, float y, float rx, float ry)
        {
            var t = Place(ProceduralMesh.Torus(radius, 0.022f), K.Glow, parent, 0, y, 0, rx, ry, 0);
            K.Rig.Rings.Add(t);
            return t;
        }

        // ------------------------------------------------------------------ the twelve animals

        static void Dragon()
        {
            var g = K.Rig.Root;
            K.Rig.Style = "rear";
            var sp = Body(g, 1.5f, 0.42f, 0.82f);
            Spikes(g, 0.6f, -0.7f, 1.27f, 6, 0.32f);
            var neck = Chain(g, 3, 0.27f, 0.22f, 0.3f, new Vector3(0, 0.5f, 0.75f));
            neck[0].localPosition = new Vector3(0, 1f, 0.75f);
            Head(neck[2], 0, 0.1f, 0.35f, 0.33f, 4);
            K.Rig.Tail.AddRange(Chain(g, 6, 0.26f, 0.1f, 0.32f, new Vector3(0, -0.08f, -1f)));
            K.Rig.Tail[0].localPosition = new Vector3(0, 0.86f, -0.85f);
            Leg(g, -0.36f, 0.72f, 0.5f, 0.75f, 0.16f, 0.12f); Leg(g, 0.36f, 0.72f, 0.5f, 0.75f, 0.16f, -0.12f);
            Leg(g, -0.36f, 0.72f, -0.5f, 0.75f, 0.17f, 0.12f); Leg(g, 0.36f, 0.72f, -0.5f, 0.75f, 0.17f, -0.12f);
            Wing(sp[1], -1, 1).localPosition += Vector3.up * 0.25f;
            Wing(sp[1], 1, 1).localPosition += Vector3.up * 0.25f;
        }

        static void Scorpion()
        {
            var g = K.Rig.Root;
            K.Rig.Style = "charge";
            Body(g, 0.9f, 0.3f, 0.38f);
            Head(g, 0, 0.36f, 0.62f, 0.22f);
            for (int i = 0; i < 3; i++)
                foreach (var s in new[] { -1f, 1f })
                {
                    var l = Group(g, s * 0.25f, 0.35f, 0.25f - i * 0.3f);
                    l.localRotation = Rot(0, 0, s * -1f);
                    Rock(l, 0.07f, 1, 4, 1, 0.2f, K.Dark, 0, -0.25f, 0);
                    K.Rig.Legs.Add(l);
                }
            foreach (var s in new[] { -1f, 1f })
            {
                var arm = Group(g, s * 0.3f, 0.4f, 0.55f);
                arm.localRotation = Rot(0, s * -0.5f, 0);
                Rock(arm, 0.11f, 1, 1, 2.6f, 0.25f, K.Body, 0, 0, 0.25f);
                Cone(arm, 0.08f, 0.35f, K.Dark, s * 0.05f, 0, 0.62f, 1.57f);
                Cone(arm, 0.06f, 0.3f, K.Dark, -s * 0.07f, 0, 0.6f, 1.57f);
            }
            K.Rig.Tail.AddRange(Chain(g, 6, 0.14f, 0.08f, 0.2f, new Vector3(0, 0.75f, -0.55f)));
            K.Rig.Tail[0].localPosition = new Vector3(0, 0.42f, -0.55f);
            var blade = Cone(K.Rig.Tail[5], 0.1f, 0.42f, K.Glow, 0, 0.1f, 0.18f, 1.9f);
            blade.localScale = new Vector3(1, 1, 0.35f);
        }

        static void Lizard()
        {
            var g = K.Rig.Root;
            K.Rig.Style = "charge";
            Body(g, 0.8f, 0.2f, 0.24f);
            Head(g, 0, 0.27f, 0.55f, 0.17f);
            K.Rig.Tail.AddRange(Chain(g, 6, 0.13f, 0.05f, 0.17f, new Vector3(0, 0, -1)));
            K.Rig.Tail[0].localPosition = new Vector3(0, 0.24f, -0.48f);
            Leg(g, -0.2f, 0.22f, 0.25f, 0.28f, 0.07f, 0.6f); Leg(g, 0.2f, 0.22f, 0.25f, 0.28f, 0.07f, -0.6f);
            Leg(g, -0.2f, 0.22f, -0.25f, 0.28f, 0.07f, 0.6f); Leg(g, 0.2f, 0.22f, -0.25f, 0.28f, 0.07f, -0.6f);
        }

        static void Serpent()
        {
            var g = K.Rig.Root;
            K.Rig.Style = "strike";
            Transform last = null;
            for (int i = 0; i < 16; i++)
            {
                float t = i / 15f, a = t * Mathf.PI * 3.2f, r = 0.55f - t * 0.15f;
                var s = Group(g, Mathf.Cos(a) * r, 0.25f + t * 1.3f, Mathf.Sin(a) * r);
                Rock(s, 0.2f - t * 0.07f, 1, 1, 1.2f, 0.25f, K.Body, 0, 0, 0);
                if (i % 3 == 0) Place(ProceduralMesh.Torus(0.2f - t * 0.05f, 0.035f, 16, 5), K.Ice, s, 0, 0, 0, 1.57f, a, 0);
                K.Rig.Coil.Add(s);
                last = s;
            }
            Head(last, 0, 0.15f, 0.1f, 0.25f, 2);
            foreach (var s in new[] { -1f, 1f }) Rock(K.Rig.Head, 0.12f, 0.2f, 1.4f, 1, 0.2f, K.Ice, s * 0.2f, 0.15f, -0.1f, 0, 0, s * 0.6f);
            K.Rig.Float = true;
        }

        static void Whale()
        {
            var g = K.Rig.Root;
            K.Rig.Style = "dive";
            Rock(g, 0.6f, 1, 1, 1, 0.05f, K.Glow, 0, 1, 0.1f);
            var body = Rock(g, 0.75f, 1, 0.8f, 1.9f, 0.12f, K.Body, 0, 1, 0, detail: 2);
            for (int i = 0; i < 5; i++) Rock(g, 0.22f, 1.4f, 0.4f, 1, 0.3f, K.Ice, 0, 1.52f - Mathf.Abs(i - 2) * 0.05f, 0.8f - i * 0.38f, 0.2f);
            foreach (var s in new[] { -1f, 1f }) Rock(g, 0.2f, 2.4f, 0.25f, 1, 0.2f, K.Ice, s * 0.75f, 0.8f, 0.55f, 0, s * -0.4f, s * -0.4f);
            K.Rig.Tail.AddRange(Chain(g, 3, 0.32f, 0.16f, 0.38f, new Vector3(0, 0.05f, -1), K.Body, false));
            K.Rig.Tail[0].localPosition = new Vector3(0, 1.05f, -1.25f);
            foreach (var s in new[] { -1f, 1f }) Rock(K.Rig.Tail[2], 0.2f, 2.2f, 0.18f, 1, 0.2f, K.Ice, s * 0.3f, 0, -0.2f, 0, s * 0.4f, 0);
            K.Rig.Head = body;
            K.Rig.Jaw = Group(body);
            K.Rig.Mouth = Group(g, 0, 1f, 1.45f);
            K.Rig.Float = true;
        }

        static void Hawk()
        {
            var g = K.Rig.Root;
            K.Rig.Style = "dive";
            Rock(g, 0.18f, 1, 1, 1, 0.1f, K.Glow, 0, 1.2f, 0, detail: 0);
            Rock(g, 0.28f, 0.9f, 0.85f, 1.6f, 0.25f, K.Body, 0, 1.2f, 0);
            Head(g, 0, 1.38f, 0.45f, 0.2f);
            Cone(K.Rig.Head, 0.07f, 0.25f, K.Dark, 0, -0.05f, 0.32f, 1.57f);
            foreach (var s in new[] { -1f, 1f })
            {
                var w = Group(g, s * 0.22f, 1.3f, 0);
                for (int i = 0; i < 6; i++)
                    Rock(w, 0.15f, 3.4f, 0.08f, 0.7f, 0.15f, i % 2 == 1 ? K.Body : K.Dark, s * (0.28f + i * 0.17f), i * 0.035f, -i * 0.07f, 0, s * (0.15f + i * 0.08f), s * 0.1f);
                K.Rig.Wings.Add(w);
            }
            K.Rig.Tail.AddRange(Chain(g, 2, 0.12f, 0.09f, 0.2f, new Vector3(0, -0.05f, -1)));
            K.Rig.Tail[0].localPosition = new Vector3(0, 1.15f, -0.45f);
            foreach (var s in new[] { -1f, 0f, 1f }) Rock(K.Rig.Tail[1], 0.09f, 1, 0.12f, 3, 0.1f, K.Dark, s * 0.08f, 0, -0.25f, 0, s * 0.3f, 0);
            K.Rig.Float = true;
        }

        static void Fox()
        {
            var g = K.Rig.Root;
            K.Rig.Style = "leap";
            Body(g, 0.7f, 0.2f, 0.5f);
            var neck = Chain(g, 1, 0.13f, 0.13f, 0, Vector3.zero);
            neck[0].localPosition = new Vector3(0, 0.68f, 0.42f);
            Head(neck[0], 0, 0.08f, 0.2f, 0.18f);
            foreach (var s in new[] { -1f, 1f }) Cone(K.Rig.Head, 0.06f, 0.22f, K.Dark, s * 0.1f, 0.2f, -0.05f, 0, 0, s * -0.25f);
            K.Rig.Tail.AddRange(Chain(g, 4, 0.12f, 0.2f, 0.2f, new Vector3(0, 0.35f, -0.9f)));
            K.Rig.Tail[0].localPosition = new Vector3(0, 0.55f, -0.42f);
            Leg(g, -0.14f, 0.42f, 0.25f, 0.45f, 0.06f, 0.08f); Leg(g, 0.14f, 0.42f, 0.25f, 0.45f, 0.06f, -0.08f);
            Leg(g, -0.14f, 0.42f, -0.25f, 0.45f, 0.06f, 0.08f); Leg(g, 0.14f, 0.42f, -0.25f, 0.45f, 0.06f, -0.08f);
        }

        static void Turtle()
        {
            var g = K.Rig.Root;
            K.Rig.Style = "spin";
            Rock(g, 0.45f, 1, 0.45f, 1.15f, 0.1f, K.Dark, 0, 0.25f, 0);
            for (int ring = 0; ring < 3; ring++)
            {
                int n = ring == 0 ? 1 : ring * 6;
                for (int i = 0; i < n; i++)
                {
                    float a = i / (float)n * Mathf.PI * 2, r = ring * 0.2f;
                    Prism(g, 0.12f, 0.25f - ring * 0.04f, K.Body, Mathf.Cos(a) * r, 0.45f - ring * 0.07f, Mathf.Sin(a) * r * 1.1f,
                        Mathf.Sin(a) * ring * 0.35f, 0, -Mathf.Cos(a) * ring * 0.35f);
                }
            }
            Rock(g, 0.3f, 1, 1, 1, 0.05f, K.Glow, 0, 0.32f, 0, detail: 0);
            Head(g, 0, 0.25f, 0.6f, 0.14f);
            Leg(g, -0.32f, 0.2f, 0.3f, 0.2f, 0.07f, 0.5f); Leg(g, 0.32f, 0.2f, 0.3f, 0.2f, 0.07f, -0.5f);
            Leg(g, -0.32f, 0.2f, -0.3f, 0.2f, 0.07f, 0.5f); Leg(g, 0.32f, 0.2f, -0.3f, 0.2f, 0.07f, -0.5f);
        }

        static void Rhino()
        {
            var g = K.Rig.Root;
            K.Rig.Style = "charge";
            Body(g, 1.15f, 0.42f, 0.72f);
            Head(g, 0, 0.66f, 0.95f, 0.3f);
            Prism(K.Rig.Head, 0.1f, 0.6f, K.Glow, 0, 0.18f, 0.38f, 0.6f);
            Prism(K.Rig.Head, 0.06f, 0.3f, K.Glow, 0, 0.25f, 0.1f, 0.4f);
            for (int i = 0; i < 4; i++)
                foreach (var s in new[] { -1f, 1f }) Prism(g, 0.09f, 0.35f, K.Body, s * 0.3f, 1.1f, 0.4f - i * 0.28f, 0, 0, s * -0.5f);
            Leg(g, -0.3f, 0.55f, 0.4f, 0.6f, 0.15f, 0.05f); Leg(g, 0.3f, 0.55f, 0.4f, 0.6f, 0.15f, -0.05f);
            Leg(g, -0.3f, 0.55f, -0.4f, 0.6f, 0.16f, 0.05f); Leg(g, 0.3f, 0.55f, -0.4f, 0.6f, 0.16f, -0.05f);
            K.Rig.Tail.AddRange(Chain(g, 2, 0.07f, 0.05f, 0.12f, new Vector3(0, -0.3f, -1)));
            K.Rig.Tail[0].localPosition = new Vector3(0, 0.8f, -0.72f);
        }

        static void Gorilla()
        {
            var g = K.Rig.Root;
            K.Rig.Style = "slam";
            Rock(g, 0.42f, 1, 1, 1, 0.05f, K.Glow, 0, 1.15f, 0, detail: 0);
            Rock(g, 0.55f, 1.15f, 1, 0.85f, 0.3f, K.Body, 0, 1.2f, 0);
            Rock(g, 0.42f, 1, 0.8f, 0.9f, 0.3f, K.Body, 0, 0.8f, -0.1f);
            Head(g, 0, 1.62f, 0.32f, 0.22f);
            for (int i = 0; i < 7; i++)
                Prism(g, 0.08f + R01() * 0.05f, 0.3f + R01() * 0.35f, K.Glow, (R01() - 0.5f) * 0.6f, 1.55f, -0.25f - R01() * 0.15f, -0.5f + R01() * 0.3f, 0, (R01() - 0.5f) * 0.8f);
            foreach (var s in new[] { -1f, 1f })
            {
                var sh = Group(g, s * 0.62f, 1.4f, 0.05f);
                Rock(sh, 0.2f, 1, 1.6f, 1, 0.3f, K.Body, 0, -0.25f, 0);
                Rock(sh, 0.18f, 1, 1.7f, 1, 0.3f, K.Body, 0, -0.7f, 0.12f);
                Rock(sh, 0.22f, 1.2f, 0.9f, 1.2f, 0.25f, K.Dark, 0, -1.05f, 0.2f);
                sh.localRotation = Rot(0, 0, s * -0.15f);
                K.Rig.Arms.Add(sh);
            }
            Leg(g, -0.25f, 0.6f, -0.15f, 0.55f, 0.15f, 0.1f);
            Leg(g, 0.25f, 0.6f, -0.15f, 0.55f, 0.15f, -0.1f);
        }

        static void Jelly()
        {
            var g = K.Rig.Root;
            K.Rig.Style = "dive";
            var bell = Materials.MeshObject("Bell", ProceduralMesh.SmoothSphere(2, -0.15f), K.Body, g, new Vector3(0, 1.5f, 0), Vector3.zero, new Vector3(0.6f, 0.6f, 0.6f)).transform;
            Rock(g, 0.25f, 1, 1, 1, 0.1f, K.Glow, 0, 1.55f, 0, detail: 0);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2;
                var t = Group(g, Mathf.Cos(a) * 0.42f, 1.3f, Mathf.Sin(a) * 0.42f);
                var lr = t.gameObject.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.positionCount = 14;
                for (int k = 0; k < 14; k++) lr.SetPosition(k, new Vector3(0, -k * 0.09f, 0));
                lr.sharedMaterial = FactionVisuals.Additive;
                lr.startColor = lr.endColor = K.Glow.color;
                K.Rig.Tentacles.Add(lr);
            }
            Ring(g, 0.95f, 1.35f, 1.4f, 0);
            K.Rig.Head = bell;
            K.Rig.Jaw = Group(bell);
            K.Rig.Mouth = Group(g, 0, 1.3f, 0.5f);
            K.Rig.Float = true;
        }

        static void Bear()
        {
            var g = K.Rig.Root;
            K.Rig.Style = "rear";
            Body(g, 1.1f, 0.55f, 0.95f);
            Rock(g, 0.5f, 1, 0.8f, 1, 0.3f, K.Body, 0, 1.15f, 0.3f);
            Head(g, 0, 1.18f, 0.95f, 0.32f);
            foreach (var s in new[] { -1f, 1f }) Rock(K.Rig.Head, 0.09f, 1, 1, 0.6f, 0.2f, K.Dark, s * 0.24f, 0.28f, -0.1f);
            Leg(g, -0.38f, 0.72f, 0.4f, 0.75f, 0.18f, 0.05f); Leg(g, 0.38f, 0.72f, 0.4f, 0.75f, 0.18f, -0.05f);
            Leg(g, -0.38f, 0.72f, -0.4f, 0.75f, 0.19f, 0.05f); Leg(g, 0.38f, 0.72f, -0.4f, 0.75f, 0.19f, -0.05f);
            Ring(g, 1.25f, 1f, 1.3f, 0.3f);
            Ring(g, 1.45f, 1f, 0.5f, 1.1f);
            Ring(g, 1.1f, 1f, 1.9f, -0.6f);
        }
    }
}
