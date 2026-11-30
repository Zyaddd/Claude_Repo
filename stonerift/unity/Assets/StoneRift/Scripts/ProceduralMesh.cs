using System.Collections.Generic;
using UnityEngine;

namespace StoneRift.App
{
    /// <summary>
    /// Meshes made in code for the creatures and effects: lumpy rocks, crystal prisms, cones, rings
    /// and a wire sphere for shields. Rocks are flat-shaded so every facet catches the light.
    /// </summary>
    public static class ProceduralMesh
    {
        /// <summary>A unit icosphere with shared vertices (so deforming it keeps it closed).</summary>
        static void Icosphere(int subdivisions, out List<Vector3> verts, out List<int> tris)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            verts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            tris = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            var cache = new Dictionary<long, int>();
            for (int s = 0; s < subdivisions; s++)
            {
                var next = new List<int>();
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = Mid(tris[i], tris[i + 1], verts, cache);
                    int b = Mid(tris[i + 1], tris[i + 2], verts, cache);
                    int c = Mid(tris[i + 2], tris[i], verts, cache);
                    next.AddRange(new[] { tris[i], a, c, tris[i + 1], b, a, tris[i + 2], c, b, a, b, c });
                }
                tris = next;
            }
        }

        static int Mid(int a, int b, List<Vector3> verts, Dictionary<long, int> cache)
        {
            long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
            if (cache.TryGetValue(key, out int i)) return i;
            verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
            cache[key] = verts.Count - 1;
            return verts.Count - 1;
        }

        /// <summary>Gives every triangle its own vertices so the mesh renders with hard facets.</summary>
        static Mesh Faceted(List<Vector3> verts, List<int> tris, string name)
        {
            // Every shape here is roughly convex, so each face should point away from the middle;
            // flip any that don't, whatever order the corners were listed in.
            var centre = Vector3.zero;
            foreach (var p in verts) centre += p;
            centre /= Mathf.Max(1, verts.Count);
            var v = new Vector3[tris.Count];
            var idx = new int[tris.Count];
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                bool outward = Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - centre) >= 0f;
                v[i] = a;
                v[i + 1] = outward ? b : c;
                v[i + 2] = outward ? c : b;
                idx[i] = i; idx[i + 1] = i + 1; idx[i + 2] = i + 2;
            }
            var m = new Mesh { name = name, vertices = v, triangles = idx };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// A lumpy chunk of rock, ice or crystal. The surface is pushed in and out by a smooth function of
        /// direction, seeded per chunk, so no two chunks look the same.
        /// </summary>
        public static Mesh Rock(float radius, Vector3 stretch, float jag, System.Random rng, int detail = 1)
        {
            Icosphere(detail, out var verts, out var tris);
            float a = (float)rng.NextDouble() * 9f, b = (float)rng.NextDouble() * 9f, c = (float)rng.NextDouble() * 9f;
            for (int i = 0; i < verts.Count; i++)
            {
                var u = verts[i];
                float n = 1f + jag * (Mathf.Sin(u.x * 4.1f + a) * Mathf.Sin(u.y * 3.7f + b) * Mathf.Sin(u.z * 4.3f + c)
                                      + 0.35f * Mathf.Sin(u.x * 9f + u.y * 7f + c));
                verts[i] = Vector3.Scale(u * (radius * n), stretch);
            }
            return Faceted(verts, tris, "Rock");
        }

        /// <summary>Six-sided crystal: wider at the base, narrower at the top, centred on its middle.</summary>
        public static Mesh Prism(float radius, float height, int sides = 6, float topScale = 0.55f)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                verts.Add(new Vector3(Mathf.Cos(a) * radius, -height / 2, Mathf.Sin(a) * radius));
                verts.Add(new Vector3(Mathf.Cos(a) * radius * topScale, height / 2, Mathf.Sin(a) * radius * topScale));
            }
            int top = verts.Count; verts.Add(new Vector3(0, height / 2 + radius * 0.35f, 0));
            int bottom = verts.Count; verts.Add(new Vector3(0, -height / 2, 0));
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                int b0 = i * 2, t0 = i * 2 + 1, b1 = j * 2, t1 = j * 2 + 1;
                tris.AddRange(new[] { b0, t0, t1, b0, t1, b1, t0, top, t1, b0, b1, bottom });
            }
            return Faceted(verts, tris, "Prism");
        }

        public static Mesh Cone(float radius, float height, int sides = 6)
        {
            var verts = new List<Vector3> { new Vector3(0, height / 2, 0), new Vector3(0, -height / 2, 0) };
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                verts.Add(new Vector3(Mathf.Cos(a) * radius, -height / 2, Mathf.Sin(a) * radius));
            }
            var tris = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                int a = 2 + i, b = 2 + (i + 1) % sides;
                tris.AddRange(new[] { 0, b, a, 1, a, b });
            }
            return Faceted(verts, tris, "Cone");
        }

        /// <summary>A tube (open cylinder) from y=0 to y=1, for beams and flame cones; scale y to set its length.</summary>
        public static Mesh Tube(float radiusStart, float radiusEnd, int sides = 16)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                verts.Add(new Vector3(Mathf.Cos(a) * radiusStart, 0, Mathf.Sin(a) * radiusStart));
                verts.Add(new Vector3(Mathf.Cos(a) * radiusEnd, 1, Mathf.Sin(a) * radiusEnd));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                tris.AddRange(new[] { a, b, d, a, d, c, a, d, b, a, c, d });
            }
            var m = new Mesh { name = "Tube", vertices = verts.ToArray(), triangles = tris.ToArray() };
            m.RecalculateNormals();
            return m;
        }

        public static Mesh Torus(float radius, float thickness, int segments = 48, int sides = 6)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float u = i * Mathf.PI * 2 / segments;
                var centre = new Vector3(Mathf.Cos(u) * radius, 0, Mathf.Sin(u) * radius);
                for (int j = 0; j <= sides; j++)
                {
                    float v = j * Mathf.PI * 2 / sides;
                    verts.Add(centre + (centre.normalized * Mathf.Cos(v) + Vector3.up * Mathf.Sin(v)) * thickness);
                }
            }
            for (int i = 0; i < segments; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * (sides + 1) + j, b = a + sides + 1;
                    tris.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1, a, a + 1, b, b, a + 1, b + 1 });
                }
            var m = new Mesh { name = "Torus", vertices = verts.ToArray(), triangles = tris.ToArray() };
            m.RecalculateNormals();
            return m;
        }

        /// <summary>A flat ring on the XZ plane, inner/outer radius as a fraction, for shockwaves.</summary>
        public static Mesh FlatRing(float inner = 0.9f, int segments = 64)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                verts.Add(d * inner);
                verts.Add(d);
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                tris.AddRange(new[] { a, a + 1, a + 3, a, a + 3, a + 2, a, a + 3, a + 1, a, a + 2, a + 3 });
            }
            return new Mesh { name = "Ring", vertices = verts.ToArray(), triangles = tris.ToArray() };
        }

        /// <summary>The edges of an icosphere as a line mesh: a hexagon-like cage for shields.</summary>
        public static Mesh WireSphere(int subdivisions = 2)
        {
            Icosphere(subdivisions, out var verts, out var tris);
            var edges = new HashSet<long>();
            var lines = new List<int>();
            for (int i = 0; i < tris.Count; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = tris[i + k], b = tris[i + (k + 1) % 3];
                    long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
                    if (!edges.Add(key)) continue;
                    lines.Add(a);
                    lines.Add(b);
                }
            var m = new Mesh { name = "WireSphere" };
            m.SetVertices(verts);
            m.SetIndices(lines.ToArray(), MeshTopology.Lines, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A smooth unit sphere (shared normals) for soft shapes like the jellyfish bell or shields.</summary>
        public static Mesh SmoothSphere(int subdivisions = 2, float cutBelowY = -2f)
        {
            Icosphere(subdivisions, out var verts, out var tris);
            if (cutBelowY > -1.5f)
            {
                var kept = new List<int>();
                for (int i = 0; i < tris.Count; i += 3)
                    if (verts[tris[i]].y >= cutBelowY && verts[tris[i + 1]].y >= cutBelowY && verts[tris[i + 2]].y >= cutBelowY)
                        kept.AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
                tris = kept;
            }
            int n = tris.Count;
            for (int i = 0; i < n; i += 3) tris.AddRange(new[] { tris[i], tris[i + 2], tris[i + 1] }); // Both sides.
            var m = new Mesh { name = "Sphere" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.SetNormals(verts);
            m.RecalculateBounds();
            return m;
        }
    }
}
