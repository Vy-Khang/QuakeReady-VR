using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuakeReady
{
    // Trees made in code (no model files), in the style of the tech demo:
    //   a trunk that bends, with real branches,
    //   a crown made of leaf clusters (a dark core with more than a hundred small leaves around it),
    //   pines with layers of hanging needles.
    // Used by Act 3 (IsekaiWorld) and by the trees around the school (QRTree).
    public static class QRNature
    {
        public static Material leavesBase;     // material with the QuakeReady/Leaves shader (optional)
        public static QRScans scans;           // scanned leaves and ground (optional): set by the scene before it builds trees
        public static float groundY;           // height of the ground in this scene (the wind is stronger higher up)

        // ------------------------------------------------------------------ mesh buffer
        public class Buf
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Color> c = new List<Color>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Vector2> uv2 = new List<Vector2>();      // x = the rhythm of this leaf in the wind
            public readonly List<int> t = new List<int>();

            public int Add(Vector3 pos, Vector3 normal, Color color, Vector2 tex)
            {
                return Add(pos, normal, color, tex, 0f);
            }

            public int Add(Vector3 pos, Vector3 normal, Color color, Vector2 tex, float rhythm)
            {
                v.Add(pos);
                n.Add(normal);
                c.Add(color);
                uv.Add(tex);
                uv2.Add(new Vector2(rhythm, 0f));
                return v.Count - 1;
            }

            public void Tri(int a, int b, int d, bool both)
            {
                t.Add(a); t.Add(b); t.Add(d);
                if (both) { t.Add(a); t.Add(d); t.Add(b); }
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh();
                m.name = name;
                if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetColors(c);
                m.SetUVs(0, uv);
                m.SetUVs(1, uv2);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static float R(System.Random rnd) { return (float)rnd.NextDouble(); }
        static float R2(System.Random rnd) { return (float)rnd.NextDouble() * 2f - 1f; }

        static Vector3 Dir(System.Random rnd)
        {
            float y = R2(rnd);
            float a = R(rnd) * Mathf.PI * 2f;
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        }

        // ------------------------------------------------------------------ tubes (trunks, branches, the staff)
        // A round tube along a line of points. The texture runs around the tube (u) and along it (v, in metres * vScale).
        public static void Tube(Buf b, IList<Vector3> pts, IList<float> radii, int sides, float vScale, Color col)
        {
            int start = b.v.Count;
            Vector3 right = Vector3.right;
            float length = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 dir = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                // keep the ring from twisting: carry the last 'right' over to the new direction
                right = right - dir * Vector3.Dot(right, dir);
                if (right.sqrMagnitude < 0.0001f) right = Vector3.Cross(dir, Vector3.forward);
                if (right.sqrMagnitude < 0.0001f) right = Vector3.Cross(dir, Vector3.up);
                right.Normalize();
                Vector3 fwd = Vector3.Cross(dir, right);
                if (i > 0) length += (pts[i] - pts[i - 1]).magnitude;
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    Vector3 nrm = right * Mathf.Cos(a) + fwd * Mathf.Sin(a);
                    b.Add(pts[i] + nrm * radii[i], nrm, col, new Vector2(s / (float)sides * 2f, length * vScale));
                }
            }
            int ring = sides + 1;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = start + i * ring + s, a1 = a + 1, c = a + ring, c1 = c + 1;
                    b.Tri(a, a1, c, false);
                    b.Tri(a1, c1, c, false);
                }
            }
        }

        static Vector3 Sample(IList<Vector3> pts, float k)
        {
            float f = Mathf.Clamp01(k) * (pts.Count - 1);
            int i = Mathf.Min((int)f, pts.Count - 2);
            return Vector3.Lerp(pts[i], pts[i + 1], f - i);
        }

        // one branch: it starts in 'dir' and bends up toward the light. Returns the tip; 'path' gets the points.
        static Vector3 Branch(Buf b, System.Random rnd, Vector3 from, Vector3 dir, float len, float r0, float r1, float upPull, List<Vector3> path)
        {
            const int n = 5;
            var pts = new List<Vector3>(n + 1);
            var rad = new List<float>(n + 1);
            Vector3 p = from, d = dir;
            pts.Add(p);
            rad.Add(r0);
            for (int i = 1; i <= n; i++)
            {
                d = (d + Vector3.up * (upPull / n) + new Vector3(R2(rnd), R2(rnd) * 0.5f, R2(rnd)) * 0.13f).normalized;
                p += d * (len / n);
                pts.Add(p);
                rad.Add(Mathf.Lerp(r0, r1, i / (float)n));
            }
            Tube(b, pts, rad, 6, 0.5f, Color.white);
            if (path != null) path.AddRange(pts);
            return p;
        }

        // ------------------------------------------------------------------ tree shapes
        public class TreeShape
        {
            public Mesh wood;                                              // trunk + branches
            public readonly List<Vector3> tufts = new List<Vector3>();     // where the leaf clusters (or pine tiers) sit
            public readonly List<float> tuftSize = new List<float>();
            public float height;
        }

        static readonly Dictionary<int, TreeShape> shapes = new Dictionary<int, TreeShape>();
        static readonly Dictionary<int, Mesh> clusters = new Dictionary<int, Mesh>();
        static readonly Dictionary<int, Mesh> tiers = new Dictionary<int, Mesh>();
        static Texture2D barkTex;

        // a leafy tree about 6.5 m high. 'rich' = four big branches with side branches (a tree you stand next to)
        public static TreeShape Broadleaf(int variant, bool rich)
        {
            int key = variant * 4 + (rich ? 1 : 0);
            TreeShape shape;
            if (shapes.TryGetValue(key, out shape) && shape.wood != null) return shape;
            var rnd = new System.Random(1000 + key * 17);
            var b = new Buf();
            shape = new TreeShape();

            // the trunk: a wide foot, a few soft bends
            float h = 2.5f + R(rnd) * 0.7f;
            Vector3 lean = new Vector3(R2(rnd) * 0.4f, 0f, R2(rnd) * 0.4f);
            var pts = new List<Vector3>();
            var rad = new List<float>();
            const int n = 7;
            for (int i = 0; i <= n; i++)
            {
                float k = i / (float)n;
                pts.Add(new Vector3(lean.x * k * k + Mathf.Sin(k * 5f + key) * 0.06f, h * k, lean.z * k * k + Mathf.Cos(k * 4f + key) * 0.06f));
                rad.Add(Mathf.Lerp(0.36f, 0.21f, k) + 0.26f * Mathf.Pow(1f - k, 5f));
            }
            Tube(b, pts, rad, 10, 0.5f, Color.white);
            Vector3 top = pts[n];

            // the trunk goes on, thinner, into the middle of the crown
            Vector3 leaderDir = (Vector3.up + lean * 0.5f + new Vector3(R2(rnd), 0f, R2(rnd)) * 0.22f).normalized;
            Vector3 leaderTip = Branch(b, rnd, top, leaderDir, 1.8f + R(rnd) * 0.5f, 0.2f, 0.045f, 0.2f, null);
            shape.tufts.Add(leaderTip + Vector3.up * 0.25f);
            shape.tuftSize.Add(1.45f);

            int mains = rich ? 4 : 3;
            float a0 = R(rnd) * Mathf.PI * 2f;
            for (int m = 0; m < mains; m++)
            {
                float ang = a0 + m * Mathf.PI * 2f / mains + R2(rnd) * 0.3f;
                Vector3 from = Sample(pts, 0.66f + R(rnd) * 0.32f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0.5f + R(rnd) * 0.35f, Mathf.Sin(ang)).normalized;
                var path = new List<Vector3>();
                Vector3 tip = Branch(b, rnd, from, dir, 1.8f + R(rnd) * 0.8f, 0.16f, 0.045f, 0.55f, path);
                shape.tufts.Add(tip);
                shape.tuftSize.Add(1.2f + R(rnd) * 0.3f);
                shape.tufts.Add(Vector3.Lerp(path[3], top + Vector3.up * 1.2f, 0.45f));      // between the branch and the middle
                shape.tuftSize.Add(1f + R(rnd) * 0.25f);
                shape.tufts.Add(Sample(path, 0.62f) + new Vector3(R2(rnd) * 0.3f, 0.35f + R(rnd) * 0.3f, R2(rnd) * 0.3f));     // on the branch itself
                shape.tuftSize.Add(0.72f + R(rnd) * 0.2f);
                if (rich)
                {
                    shape.tufts.Add(tip + new Vector3(R2(rnd) * 0.8f, 0.55f + R(rnd) * 0.5f, R2(rnd) * 0.8f));                 // a smaller one above the end
                    shape.tuftSize.Add(0.7f + R(rnd) * 0.25f);
                }
                if (!rich) continue;
                for (int s = 0; s < 2; s++)
                {
                    float ang2 = ang + (s == 0 ? 1f : -1f) * (0.75f + R(rnd) * 0.5f);
                    Vector3 d2 = new Vector3(Mathf.Cos(ang2), 0.3f + R(rnd) * 0.5f, Mathf.Sin(ang2)).normalized;
                    Vector3 tip2 = Branch(b, rnd, path[2 + s], d2, 1.05f + R(rnd) * 0.5f, 0.075f, 0.025f, 0.4f, null);
                    shape.tufts.Add(tip2);
                    shape.tuftSize.Add(0.95f + R(rnd) * 0.3f);
                }
            }
            shape.height = leaderTip.y + 1.6f;
            shape.wood = b.ToMesh("Tree_Wood_" + key);
            shape.wood.RecalculateTangents();
            shapes[key] = shape;
            return shape;
        }

        // a pine about 8.5 m high: a straight thin trunk; the tufts are the layers of needles (y, radius)
        public static TreeShape Pine(int variant)
        {
            int key = 2000 + variant;
            TreeShape shape;
            if (shapes.TryGetValue(key, out shape) && shape.wood != null) return shape;
            var rnd = new System.Random(key * 13);
            var b = new Buf();
            shape = new TreeShape();
            float h = 7.8f + R(rnd) * 1.4f;
            var pts = new List<Vector3>();
            var rad = new List<float>();
            for (int i = 0; i <= 6; i++)
            {
                float k = i / 6f;
                pts.Add(new Vector3(Mathf.Sin(k * 3f + key) * 0.05f, h * k, Mathf.Cos(k * 2.5f + key) * 0.05f));
                rad.Add(Mathf.Lerp(0.23f, 0.03f, k) + 0.12f * Mathf.Pow(1f - k, 6f));
            }
            Tube(b, pts, rad, 8, 0.5f, Color.white);
            int layers = 8 + variant % 2;
            for (int i = 0; i < layers; i++)
            {
                float k = i / (float)(layers - 1);
                shape.tufts.Add(new Vector3(0f, Mathf.Lerp(1.9f, h - 0.6f, k), 0f));
                shape.tuftSize.Add(Mathf.Lerp(2.25f, 0.55f, Mathf.Pow(k, 0.85f)) * (0.92f + R(rnd) * 0.16f));
            }
            shape.height = h + 0.4f;
            shape.wood = b.ToMesh("Pine_Wood_" + key);
            shape.wood.RecalculateTangents();
            shapes[key] = shape;
            return shape;
        }

        // ------------------------------------------------------------------ leaves
        // the corner of the leaf pictures that is completely filled (for the parts that have no picture)
        static readonly Vector2 Solid = new Vector2(0.012f, 0.012f);

        // One twig on two crossed cards: it starts at 'foot' and grows along 'along'. 'len' long, 'wide' wide.
        static void Twig(Buf b, Vector3 foot, Vector3 along, Vector3 side, float len, float wide, Vector3 puff, Color col, float rhythm, bool bothSides)
        {
            Vector3 other = Vector3.Cross(along, side).normalized;
            Color root = col;
            root.a = 0.1f;
            for (int k = 0; k < 2; k++)
            {
                Vector3 w = (k == 0 ? side : other) * (wide * 0.5f);
                Vector3 sag = (k == 0 ? other : side) * (len * 0.06f);       // a little bend, so the card is not perfectly flat
                int a = b.Add(foot - w, puff, root, new Vector2(0f, 0f), rhythm);
                int a1 = b.Add(foot + w, puff, root, new Vector2(1f, 0f), rhythm);
                int c = b.Add(foot + along * len - w + sag, puff, col, new Vector2(0f, 1f), rhythm);
                int c1 = b.Add(foot + along * len + w + sag, puff, col, new Vector2(1f, 1f), rhythm);
                b.Tri(a, c, a1, bothSides);
                b.Tri(a1, c, c1, bothSides);
            }
        }

        // thin wood inside a crown: it uses the filled corner of the leaf picture, darkened to brown
        static void Stick(Buf b, Vector3 from, Vector3 to, float r0, float r1)
        {
            int first = b.v.Count;
            Vector3 mid = Vector3.Lerp(from, to, 0.5f) + Vector3.up * ((to - from).magnitude * 0.06f);
            Tube(b, new List<Vector3> { from, mid, to }, new List<float> { r0, (r0 + r1) * 0.5f, r1 }, 4, 1f, new Color(0.3f, 0.2f, 0.16f, 0.25f));
            for (int i = first; i < b.v.Count; i++) b.uv[i] = Solid;
        }

        // A part of a crown with radius about 1: thin branches, and many small twigs with leaves all through it
        // (not only on the outside), so you can look into the tree and see sky between the leaves.
        // Vertex colour = shade (the material gives the green), alpha = how much it moves in the wind.
        // 'light' = for trees far away: fewer twigs, a little larger.
        public static Mesh LeafCluster(int variant, bool bothSides, bool light = false)
        {
            int key = variant * 4 + (bothSides ? 1 : 0) + (light ? 2 : 0);
            Mesh mesh;
            if (clusters.TryGetValue(key, out mesh) && mesh != null) return mesh;
            var rnd = new System.Random(300 + variant * 31);
            var b = new Buf();

            // branches: from the middle outward, each one forks once
            int limbs = light ? 3 : 7;
            var tips = new List<Vector3>();
            for (int i = 0; i < limbs; i++)
            {
                Vector3 d = Dir(rnd);
                d.y = Mathf.Abs(d.y) * 0.8f + 0.15f;
                d.Normalize();
                Vector3 end = d * (0.6f + R(rnd) * 0.3f);
                Stick(b, Vector3.zero, end, 0.03f, 0.014f);
                tips.Add(end);
                for (int f = 0; f < 2; f++)
                {
                    Vector3 d2 = (d + Dir(rnd) * 0.8f).normalized;
                    Vector3 end2 = end * 0.6f + d2 * (0.35f + R(rnd) * 0.25f);
                    Stick(b, end * 0.6f, end2, 0.014f, 0.006f);
                    tips.Add(end2);
                }
            }

            // twigs with leaves: around the ends of the branches and scattered through the crown
            int twigs = light ? 64 : 150;
            float grow = light ? 1.6f : 1f;
            for (int i = 0; i < twigs; i++)
            {
                Vector3 foot;
                Vector3 dir;
                if (i < twigs * 2 / 3)
                {
                    Vector3 tip = tips[i % tips.Count];
                    dir = (tip.normalized + Dir(rnd) * 0.9f).normalized;
                    foot = tip + Dir(rnd) * (0.05f + R(rnd) * 0.22f);
                }
                else
                {
                    dir = Dir(rnd);
                    if (dir.y < -0.2f && rnd.NextDouble() < 0.7) dir.y = -dir.y;
                    foot = dir * (0.25f + R(rnd) * 0.6f);
                    foot.y *= 0.86f;
                }
                Vector3 along = (dir + Vector3.up * 0.2f + Dir(rnd) * 0.5f).normalized;
                Vector3 side = Vector3.Cross(along, Dir(rnd)).normalized;
                float len = (0.25f + R(rnd) * 0.23f) * grow;
                float sun = Mathf.Clamp01(foot.y * 0.6f + 0.5f);
                float deep = Mathf.Clamp01(foot.magnitude);                    // leaves inside the crown get less light
                float bright = (0.6f + 0.4f * deep) * (0.8f + R(rnd) * 0.3f) + sun * 0.16f;
                var col = new Color(bright * (0.9f + sun * 0.2f), bright, bright * (1.02f - sun * 0.3f), 1f);
                Vector3 puff = (foot.normalized * 0.75f + along * 0.5f).normalized;
                Twig(b, foot, along, side, len, len * 0.8f, puff, col, R(rnd), bothSides);
            }
            mesh = b.ToMesh("Leaf_Cluster_" + key);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 3.4f);
            clusters[key] = mesh;
            return mesh;
        }

        // One layer of a pine (radius 1): boughs with needles in three rings around the trunk; they hang down a little.
        public static Mesh PineTier(int variant, bool bothSides)
        {
            int key = variant * 2 + (bothSides ? 1 : 0);
            Mesh mesh;
            if (tiers.TryGetValue(key, out mesh) && mesh != null) return mesh;
            var rnd = new System.Random(700 + variant * 19);
            var b = new Buf();
            int[] count = { 16, 12, 8 };
            float[] reach = { 1.05f, 0.78f, 0.5f };
            float[] lift = { 0.05f, 0.34f, 0.6f };
            for (int ring = 0; ring < 3; ring++)
            {
                for (int k = 0; k < count[ring]; k++)
                {
                    float a = (k + R(rnd) * 0.7f + ring * 0.37f) / count[ring] * Mathf.PI * 2f;
                    var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float droop = -0.32f + ring * 0.2f - R(rnd) * 0.14f;
                    Vector3 along = (outward + Vector3.up * droop).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, outward);
                    float len = reach[ring] * (0.86f + R(rnd) * 0.28f);
                    var foot = outward * 0.05f + Vector3.up * lift[ring];
                    Stick(b, foot, foot + along * (len * 0.7f), 0.022f, 0.006f);
                    float shade = 0.74f + R(rnd) * 0.3f + ring * 0.1f;
                    Vector3 puff = (outward * 0.8f + Vector3.up * 0.6f).normalized;
                    Twig(b, foot, along, side, len, len * 0.5f, puff, new Color(shade, shade, shade * 0.96f, 1f), R(rnd), bothSides);
                }
            }
            mesh = b.ToMesh("Pine_Tier_" + key);
            mesh.bounds = new Bounds(new Vector3(0f, 0.2f, 0f), new Vector3(2.8f, 2f, 2.8f));
            tiers[key] = mesh;
            return mesh;
        }

        static Texture2D leafCardTex, pineCardTex, barkNormal;

        static float SegDist(float px, float py, float ax, float ay, float bx, float by)
        {
            float abx = bx - ax, aby = by - ay;
            float t = Mathf.Clamp01(((px - ax) * abx + (py - ay) * aby) / (abx * abx + aby * aby));
            float dx = px - (ax + abx * t), dy = py - (ay + aby * t);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        static Texture2D CardTexture(string name, Color[] px, int size)
        {
            // the filled corner (see 'Solid')
            for (int y = 0; y < 6; y++)
                for (int x = 0; x < 6; x++) px[y * size + x] = Color.white;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // The picture on a leaf card: a twig with about twenty leaves (clear between the leaves).
        // It is grey-green: the material gives the real green.
        public static Texture2D LeafCardTex
        {
            get
            {
                if (leafCardTex != null) return leafCardTex;
                const int size = 256, leaves = 21;
                var rnd = new System.Random(5);
                // every leaf: where it starts on the twig, its direction, length, width and brightness
                var lx = new float[leaves]; var ly = new float[leaves]; var dx = new float[leaves]; var dy = new float[leaves];
                var len = new float[leaves]; var wid = new float[leaves]; var lum = new float[leaves];
                for (int i = 0; i < leaves; i++)
                {
                    float t = i == leaves - 1 ? 0.8f : 0.06f + i / (float)(leaves - 1) * 0.76f;
                    float sideSign = i % 2 == 0 ? 1f : -1f;
                    float ang = i == leaves - 1 ? 90f : 90f - sideSign * (38f + R(rnd) * 34f);
                    lx[i] = 0.5f + Mathf.Sin(t * 5f) * 0.02f;
                    ly[i] = t;
                    dx[i] = Mathf.Cos(ang * Mathf.Deg2Rad);
                    dy[i] = Mathf.Sin(ang * Mathf.Deg2Rad);
                    len[i] = (0.27f + R(rnd) * 0.12f) * (1f - t * 0.35f);
                    wid[i] = len[i] * (0.36f + R(rnd) * 0.1f);
                    lum[i] = 0.7f + R(rnd) * 0.3f;
                }
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                        var c = new Color(0.55f, 0.6f, 0.5f, 0f);
                        // the twig itself
                        if (v < 0.82f && Mathf.Abs(u - (0.5f + Mathf.Sin(v * 5f) * 0.02f)) < 0.011f - v * 0.006f) c = new Color(0.5f, 0.42f, 0.3f, 1f);
                        for (int i = 0; i < leaves; i++)
                        {
                            float rx = u - lx[i], ry = v - ly[i];
                            float al = (rx * dx[i] + ry * dy[i]) / len[i];           // 0 at the stalk, 1 at the tip
                            if (al <= 0f || al >= 1f) continue;
                            float ac = (rx * -dy[i] + ry * dx[i]) / wid[i];          // across the leaf
                            float half = Mathf.Sin(Mathf.PI * Mathf.Pow(al, 0.75f)) * 0.5f;
                            float inside = half - Mathf.Abs(ac);
                            if (inside <= 0f) continue;
                            float shade = lum[i] * (0.82f + 0.18f * Mathf.Clamp01(Mathf.Abs(ac) / Mathf.Max(half, 0.001f)));
                            if (Mathf.Abs(ac) < 0.035f) shade *= 0.78f;                                  // the vein in the middle
                            if (Mathf.Abs(Mathf.Repeat(al * 5f + Mathf.Abs(ac) * 1.4f, 1f) - 0.5f) < 0.06f) shade *= 0.9f;   // side veins
                            c = new Color(shade * 0.96f, shade, shade * 0.9f, 1f);
                        }
                        px[y * size + x] = c;
                    }
                }
                leafCardTex = CardTexture("Leaf_Card", px, size);
                return leafCardTex;
            }
        }

        // The picture on a pine card: a bough with many thin needles.
        public static Texture2D PineCardTex
        {
            get
            {
                if (pineCardTex != null) return pineCardTex;
                const int size = 256, needles = 74;
                var rnd = new System.Random(8);
                var ax = new float[needles]; var ay = new float[needles]; var bx = new float[needles]; var by = new float[needles]; var lum = new float[needles];
                for (int i = 0; i < needles; i++)
                {
                    float t = 0.03f + i / (float)(needles - 1) * 0.9f;
                    float sideSign = i % 2 == 0 ? 1f : -1f;
                    float ang = (90f - sideSign * (40f + R(rnd) * 28f)) * Mathf.Deg2Rad;
                    float l = (0.2f + R(rnd) * 0.1f) * (1f - t * 0.45f);
                    ax[i] = 0.5f;
                    ay[i] = t;
                    bx[i] = 0.5f + Mathf.Cos(ang) * l;
                    by[i] = t + Mathf.Sin(ang) * l;
                    lum[i] = 0.68f + R(rnd) * 0.32f;
                }
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                        var c = new Color(0.5f, 0.56f, 0.5f, 0f);
                        if (v < 0.95f && Mathf.Abs(u - 0.5f) < 0.012f - v * 0.008f) c = new Color(0.5f, 0.4f, 0.3f, 1f);
                        for (int i = 0; i < needles; i++)
                        {
                            if (Mathf.Abs(v - ay[i]) > 0.34f) continue;
                            float d = SegDist(u, v, ax[i], ay[i], bx[i], by[i]);
                            if (d < 0.0085f) c = new Color(lum[i] * 0.95f, lum[i], lum[i] * 0.93f, 1f);
                        }
                        px[y * size + x] = c;
                    }
                }
                pineCardTex = CardTexture("Pine_Card", px, size);
                return pineCardTex;
            }
        }

        // ------------------------------------------------------------------ land around a scene
        // flat up to 'flatTo' metres from the middle, then soft hills (full height from 'fullAt' on)
        public static float Height(float x, float z, float flatTo, float fullAt)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(flatTo, fullAt, r));
            if (k <= 0f) return 0f;
            float n = Mathf.PerlinNoise(x * 0.013f + 40f, z * 0.013f + 17f) * 0.72f + Mathf.PerlinNoise(x * 0.043f + 3f, z * 0.043f + 91f) * 0.28f;
            return k * (1.5f + n * 24f);
        }

        // A wide ring of green hills (a child of 'parent', around its origin). The far mountains are painted by the sky shader.
        // The inner edge lies a little below the ground, so it hides under the flat floor of the scene.
        public static GameObject Hills(Transform parent, float inner, float flatTo, float fullAt)
        {
            var b = new Buf();
            const int rings = 30, segs = 110;
            var lowGreen = new Color(0.27f, 0.5f, 0.19f);
            var highGreen = new Color(0.37f, 0.6f, 0.24f);
            var forest = new Color(0.18f, 0.39f, 0.2f);
            for (int j = 0; j <= rings; j++)
            {
                float r = inner * Mathf.Pow(300f / inner, j / (float)rings);
                for (int i = 0; i <= segs; i++)
                {
                    float a = i / (float)segs * Mathf.PI * 2f;
                    float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                    float sink = 0.35f * (1f - Mathf.Clamp01((r - inner) / Mathf.Max(1f, flatTo + 9f - inner)));
                    float patch = Mathf.PerlinNoise(x * 0.021f + 70f, z * 0.021f + 30f);
                    Color c = Color.Lerp(lowGreen, highGreen, Mathf.PerlinNoise(x * 0.05f + 11f, z * 0.05f + 23f));
                    c = Color.Lerp(c, forest, Mathf.Clamp01((patch - 0.55f) * 4f) * 0.7f);
                    c.a = 0f;
                    b.Add(new Vector3(x, Height(x, z, flatTo, fullAt) - sink, z), Vector3.up, c, new Vector2(x, z) * 0.16f);
                }
            }
            for (int j = 0; j < rings; j++)
            {
                for (int i = 0; i < segs; i++)
                {
                    int p = j * (segs + 1) + i, p1 = p + 1, q = p + segs + 1, q1 = q + 1;
                    b.Tri(p, p1, q, false);
                    b.Tri(p1, q1, q, false);
                }
            }
            Mesh mesh = b.ToMesh("Hills");
            mesh.RecalculateNormals();
            var hills = new GameObject("Hills");
            hills.transform.SetParent(parent, false);
            hills.AddComponent<MeshFilter>().sharedMesh = mesh;
            var hr = hills.AddComponent<MeshRenderer>();
            Material hillMat = Leaves(Color.white, 0f, 0f);
            if (hillMat != null && scans != null && scans.groundDetail != null)
            {
                // the scanned grass (as light and dark only) over the greens of the hills
                hillMat.SetTexture("_MainTex", scans.groundDetail);
                hillMat.SetColor("_BaseColor", new Color(2f, 2f, 2f));
                hillMat.SetFloat("_Cutoff", 0f);
            }
            hr.sharedMaterial = hillMat != null ? hillMat : QRFx.Lit(new Color(0.31f, 0.55f, 0.22f));
            hr.shadowCastingMode = ShadowCastingMode.Off;
            return hills;
        }

        // A square patch of meadow (for the QuakeReady/Grass shader: colour in the mesh, alpha = wind weight):
        // bent blades of different greens, some dry ones, and here and there a tall stalk with a seed head.
        public static Mesh GrassPatch(int seed, int blades, float cell, float tall, bool bothSides)
        {
            var rnd = new System.Random(seed);
            var b = new Buf();
            for (int i = 0; i < blades; i++)
            {
                float x = R2(rnd) * 0.5f * cell, z = R2(rnd) * 0.5f * cell;
                var p = new Vector3(x, 0f, z);
                float ang = R(rnd) * Mathf.PI;
                if (i % 24 == 5)
                {
                    // a stalk: thin and high, pale, with a small seed head on top
                    float sh = (0.75f + R(rnd) * 0.45f) * tall;
                    Vector3 sw = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 0.006f;
                    Vector3 lean2 = new Vector3(R2(rnd), 0f, R2(rnd)) * (0.16f * sh);
                    Vector3 top2 = p + lean2 + Vector3.up * sh;
                    var pale = new Color(0.52f, 0.62f, 0.26f, 0f);
                    var paleTop = new Color(0.72f, 0.74f, 0.4f, 1f);
                    int s0 = b.Add(p - sw, Vector3.up, pale, Vector2.zero);
                    int s1 = b.Add(p + sw, Vector3.up, pale, Vector2.zero);
                    int s2 = b.Add(top2, Vector3.up, paleTop, Vector2.zero);
                    b.Tri(s0, s1, s2, bothSides);
                    var seedCol = new Color(0.66f, 0.62f, 0.34f, 1f);
                    Vector3 hw = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 0.011f;
                    int h0 = b.Add(top2 - Vector3.up * 0.04f, Vector3.up, seedCol, Vector2.zero);
                    int h1 = b.Add(top2 + Vector3.up * 0.01f - hw, Vector3.up, seedCol, Vector2.zero);
                    int h2 = b.Add(top2 + Vector3.up * 0.065f, Vector3.up, seedCol, Vector2.zero);
                    int h3 = b.Add(top2 + Vector3.up * 0.01f + hw, Vector3.up, seedCol, Vector2.zero);
                    b.Tri(h0, h1, h2, bothSides);
                    b.Tri(h0, h2, h3, bothSides);
                    continue;
                }
                float big = R(rnd);
                float h = (0.3f + big * big * 0.22f + R(rnd) * 0.4f) * tall;
                float w = 0.016f + R(rnd) * 0.02f;
                Vector3 side = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * w;
                Vector3 lean = new Vector3(R2(rnd), 0f, R2(rnd)) * (0.3f * h);
                Vector3 low = p + lean * 0.12f + Vector3.up * (h * 0.34f);
                Vector3 mid = p + lean * 0.42f + Vector3.up * (h * 0.68f);
                Vector3 tip = p + lean + Vector3.up * h;
                float warm = R(rnd);
                bool dry = i % 17 == 3;
                var root = new Color(0.06f, 0.24f, 0.06f, 0f);
                var top = dry ? new Color(0.62f, 0.66f, 0.3f, 1f) : new Color(0.3f + warm * 0.2f, 0.66f + warm * 0.14f, 0.12f + warm * 0.1f, 1f);
                Color c1 = Color.Lerp(root, top, 0.4f);
                c1.a = 0.18f;
                Color c2 = Color.Lerp(root, top, 0.75f);
                c2.a = 0.55f;
                int k0 = b.Add(p - side, Vector3.up, root, Vector2.zero);
                int k1 = b.Add(p + side, Vector3.up, root, Vector2.zero);
                int k2 = b.Add(low - side * 0.9f, Vector3.up, c1, Vector2.zero);
                int k3 = b.Add(low + side * 0.9f, Vector3.up, c1, Vector2.zero);
                int k4 = b.Add(mid - side * 0.6f, Vector3.up, c2, Vector2.zero);
                int k5 = b.Add(mid + side * 0.6f, Vector3.up, c2, Vector2.zero);
                int k6 = b.Add(tip, Vector3.up, top, Vector2.zero);
                b.Tri(k0, k1, k3, bothSides);
                b.Tri(k0, k3, k2, bothSides);
                b.Tri(k2, k3, k5, bothSides);
                b.Tri(k2, k5, k4, bothSides);
                b.Tri(k4, k5, k6, bothSides);
            }
            Mesh m = b.ToMesh("Grass_Patch_" + seed);
            m.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(cell + 1.5f, 2.6f, cell + 1.5f));
            return m;
        }

        // Flowers for one patch of meadow: a thin stem, five to seven petals in the given colour, a yellow heart.
        // (Same shader as the grass; the colours are in the mesh.)
        public static Mesh FlowerPatch(int seed, int count, float cell, Color petal, bool bothSides)
        {
            var rnd = new System.Random(seed);
            var b = new Buf();
            var stemLow = new Color(0.1f, 0.3f, 0.08f, 0f);
            var stemHigh = new Color(0.28f, 0.55f, 0.16f, 0.9f);
            var heart = new Color(1f, 0.82f, 0.2f, 1f);
            for (int f = 0; f < count; f++)
            {
                var p = new Vector3(R2(rnd) * 0.5f * cell, 0f, R2(rnd) * 0.5f * cell);
                float h = 0.4f + R(rnd) * 0.36f;
                Vector3 lean = new Vector3(R2(rnd), 0f, R2(rnd)) * 0.08f;
                Vector3 head = p + lean + Vector3.up * h;
                float ang = R(rnd) * Mathf.PI;
                Vector3 sw = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 0.007f;
                int s0 = b.Add(p - sw, Vector3.up, stemLow, Vector2.zero);
                int s1 = b.Add(p + sw, Vector3.up, stemLow, Vector2.zero);
                int s2 = b.Add(head, Vector3.up, stemHigh, Vector2.zero);
                b.Tri(s0, s1, s2, bothSides);
                // a small leaf on the stem
                Vector3 leafAt = p + lean * 0.4f + Vector3.up * (h * 0.4f);
                Vector3 leafDir = new Vector3(Mathf.Cos(ang + 1.3f), 0.5f, Mathf.Sin(ang + 1.3f)).normalized * 0.07f;
                int l0 = b.Add(leafAt, Vector3.up, stemHigh, Vector2.zero);
                int l1 = b.Add(leafAt + leafDir * 0.5f + sw * 2.5f, Vector3.up, stemHigh, Vector2.zero);
                int l2 = b.Add(leafAt + leafDir, Vector3.up, stemHigh, Vector2.zero);
                b.Tri(l0, l1, l2, bothSides);

                // the flower looks up and a little to one side
                Vector3 up = (Vector3.up + new Vector3(R2(rnd), 0f, R2(rnd)) * 0.45f).normalized;
                Vector3 ax = Vector3.Cross(up, Vector3.forward).normalized;
                Vector3 az = Vector3.Cross(ax, up);
                int petals = 5 + rnd.Next(3);
                float size = 0.04f + R(rnd) * 0.028f;
                float shade = 0.85f + R(rnd) * 0.25f;
                var pc = new Color(petal.r * shade, petal.g * shade, petal.b * shade, 1f);
                var pcIn = new Color(pc.r * 0.78f, pc.g * 0.78f, pc.b * 0.78f, 1f);
                float turn = R(rnd) * Mathf.PI * 2f;
                for (int k = 0; k < petals; k++)
                {
                    float a = turn + k * Mathf.PI * 2f / petals, wide = Mathf.PI / petals * 0.92f;
                    Vector3 d = ax * Mathf.Cos(a) + az * Mathf.Sin(a);
                    Vector3 dl = ax * Mathf.Cos(a - wide) + az * Mathf.Sin(a - wide);
                    Vector3 dr = ax * Mathf.Cos(a + wide) + az * Mathf.Sin(a + wide);
                    int p0 = b.Add(head, up, pcIn, Vector2.zero);
                    int p1 = b.Add(head + dl * (size * 0.62f) + up * (size * 0.22f), up, pc, Vector2.zero);
                    int p2 = b.Add(head + d * size + up * (size * 0.3f), up, pc, Vector2.zero);
                    int p3 = b.Add(head + dr * (size * 0.62f) + up * (size * 0.22f), up, pc, Vector2.zero);
                    b.Tri(p0, p1, p2, true);
                    b.Tri(p0, p2, p3, true);
                }
                // the heart
                int c0 = b.Add(head + up * (size * 0.2f), up, heart, Vector2.zero);
                for (int k = 0; k < 6; k++)
                {
                    float a = k * Mathf.PI / 3f, a1 = (k + 1) * Mathf.PI / 3f;
                    int q0 = b.Add(head + (ax * Mathf.Cos(a) + az * Mathf.Sin(a)) * (size * 0.3f) + up * (size * 0.12f), up, heart, Vector2.zero);
                    int q1 = b.Add(head + (ax * Mathf.Cos(a1) + az * Mathf.Sin(a1)) * (size * 0.3f) + up * (size * 0.12f), up, heart, Vector2.zero);
                    b.Tri(c0, q0, q1, true);
                }
            }
            Mesh m = b.ToMesh("Flowers_" + seed);
            m.bounds = new Bounds(new Vector3(0f, 0.6f, 0f), new Vector3(cell + 1.5f, 2.5f, cell + 1.5f));
            return m;
        }

        // ------------------------------------------------------------------ materials
        public static bool LeafShader
        {
            get
            {
                Shader s = leavesBase != null ? leavesBase.shader : Shader.Find("QuakeReady/Leaves");
                return QRFx.ShaderOk(s) && GraphicsSettings.currentRenderPipeline != null;
            }
        }

        // a NEW leaf material (shader QuakeReady/Leaves): colour from the mesh * tint, soft light, wind.
        // Returns null when that shader cannot be used; then the caller takes Lit instead.
        public static Material Leaves(Color tint, float flutter, float sway)
        {
            if (!LeafShader) return null;
            var m = new Material(leavesBase != null ? leavesBase.shader : Shader.Find("QuakeReady/Leaves"));
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Flutter", flutter);
            m.SetFloat("_Sway", sway);
            m.SetFloat("_Ground", groundY);
            return m;
        }

        // a leaf material with a picture of a twig on it (the clear parts of the picture are cut away)
        public static Material LeafCards(Color tint, float flutter, float sway, Texture2D picture)
        {
            Material m = Leaves(tint, flutter, sway);
            if (m != null)
            {
                m.SetTexture("_MainTex", picture);
                return m;
            }
            // without the leaf shader: the normal Lit material, cut out, drawn from both sides
            m = QRFx.LitTextured(picture);
            QRFx.SetColor(m, tint);
            m.EnableKeyword("_ALPHATEST_ON");
            if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 1f);
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.4f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.renderQueue = 2450;
            return m;
        }

        // bark: long dark cracks and lighter ridges (it repeats around the trunk without a seam)
        public static Texture2D BarkTex
        {
            get
            {
                if (barkTex != null) return barkTex;
                const int w = 64, h = 256;
                barkTex = new Texture2D(w, h, TextureFormat.RGBA32, true);
                barkTex.wrapMode = TextureWrapMode.Repeat;
                var px = new Color[w * h];
                var dark = new Color(0.2f, 0.14f, 0.1f);
                var light = new Color(0.56f, 0.43f, 0.3f);
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float u = x / (float)w, v = y / (float)h;
                        float k = Mathf.Lerp(BarkAt(u, v), BarkAt(u - 1f, v), u);
                        px[y * w + x] = Color.Lerp(dark, light, k);
                    }
                }
                barkTex.SetPixels(px);
                barkTex.Apply(true);
                return barkTex;
            }
        }

        // the same bark as a normal map (ridges and cracks catch the light).
        // Packed the way Unity reads normal maps on a PC: x in alpha, y in green.
        public static Texture2D BarkNormal
        {
            get
            {
                if (barkNormal != null) return barkNormal;
                const int w = 64, h = 256;
                barkNormal = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
                barkNormal.wrapMode = TextureWrapMode.Repeat;
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float u = x / (float)w, v = y / (float)h;
                        float du = 1f / w, dv = 1f / h;
                        float sx = (BarkHeight(u + du, v) - BarkHeight(u - du, v)) * 2.2f;
                        float sy = (BarkHeight(u, v + dv) - BarkHeight(u, v - dv)) * 2.2f;
                        var n = new Vector3(-sx, -sy, 1f).normalized;
                        px[y * w + x] = new Color(1f, n.y * 0.5f + 0.5f, 1f, n.x * 0.5f + 0.5f);
                    }
                }
                barkNormal.SetPixels(px);
                barkNormal.Apply(true);
                return barkNormal;
            }
        }

        static float BarkHeight(float u, float v)
        {
            u = Mathf.Repeat(u, 1f);
            return Mathf.Lerp(BarkAt(u, v), BarkAt(u - 1f, v), u);
        }

        static float BarkAt(float u, float v)
        {
            float streak = Mathf.PerlinNoise(u * 9f + 20f, v * 2.4f + 5f);
            float fine = Mathf.PerlinNoise(u * 30f + 7f, v * 11f + 3f);
            float crack = Mathf.Clamp01(Mathf.Abs(Mathf.PerlinNoise(u * 13f + 43f, v * 3.2f + 11f) - 0.5f) * 5f);
            return Mathf.Clamp01((0.25f + streak * 0.5f + fine * 0.3f) * Mathf.Lerp(0.35f, 1f, crack));
        }

        // ------------------------------------------------------------------ a whole tree
        public class Palette
        {
            public Material bark, dark, mid, light, pineA, pineB;
            public bool shader;            // true: the leaf shader is used (leaves are drawn from both sides by the shader)
        }

        static Palette shared, sharedBlossom;
        static Texture sharedTwig;
        static float sharedGround = float.MinValue;

        // the usual greens. Made once; the trees of one scene share these materials.
        // With scanned leaves (QRScans) the crowns show real leaves; without, the twigs painted in code.
        public static Palette DefaultPalette()
        {
            Texture2D twig = scans != null && scans.twigLeaves != null ? scans.twigLeaves : null;
            if (shared != null && shared.bark != null && sharedTwig == twig && sharedGround == groundY) return shared;
            sharedTwig = twig;
            sharedGround = groundY;
            sharedBlossom = null;
            shared = new Palette();
            shared.shader = LeafShader;
            shared.bark = QRFx.LitTextured(BarkTex);
            if (shared.bark.HasProperty("_BumpMap"))
            {
                shared.bark.SetTexture("_BumpMap", BarkNormal);
                shared.bark.EnableKeyword("_NORMALMAP");
                if (shared.bark.HasProperty("_BumpScale")) shared.bark.SetFloat("_BumpScale", 1.3f);
            }
            if (twig != null)
            {
                shared.dark = LeafCards(new Color(0.72f, 0.8f, 0.74f), 0.03f, 0.1f, twig);
                shared.mid = LeafCards(new Color(1.02f, 1.06f, 0.96f), 0.03f, 0.1f, twig);
                shared.light = LeafCards(new Color(1.2f, 1.26f, 1.02f), 0.03f, 0.1f, twig);
            }
            else
            {
                shared.dark = LeafCards(new Color(0.2f, 0.46f, 0.19f), 0.03f, 0.1f, LeafCardTex);
                shared.mid = LeafCards(new Color(0.35f, 0.64f, 0.2f), 0.03f, 0.1f, LeafCardTex);
                shared.light = LeafCards(new Color(0.58f, 0.82f, 0.24f), 0.03f, 0.1f, LeafCardTex);
            }
            shared.pineA = LeafCards(new Color(0.13f, 0.37f, 0.3f), 0.012f, 0.06f, PineCardTex);
            shared.pineB = LeafCards(new Color(0.2f, 0.47f, 0.36f), 0.012f, 0.06f, PineCardTex);
            return shared;
        }

        // a tree in blossom (pink); the same as the green palette when there are no scanned flowers
        public static Palette BlossomPalette()
        {
            Palette green = DefaultPalette();
            if (sharedBlossom != null && sharedBlossom.bark != null) return sharedBlossom;
            sharedBlossom = new Palette();
            sharedBlossom.shader = green.shader;
            sharedBlossom.bark = green.bark;
            sharedBlossom.pineA = green.pineA;
            sharedBlossom.pineB = green.pineB;
            if (scans != null && scans.twigBlossom != null)
            {
                sharedBlossom.dark = LeafCards(new Color(0.86f, 0.74f, 0.8f), 0.03f, 0.1f, scans.twigBlossom);
                sharedBlossom.mid = LeafCards(new Color(1.02f, 0.94f, 0.98f), 0.03f, 0.1f, scans.twigBlossom);
                sharedBlossom.light = LeafCards(new Color(1.16f, 1.1f, 1.12f), 0.03f, 0.1f, scans.twigBlossom);
            }
            else
            {
                sharedBlossom.dark = LeafCards(new Color(0.8f, 0.45f, 0.6f), 0.03f, 0.1f, LeafCardTex);
                sharedBlossom.mid = LeafCards(new Color(1f, 0.62f, 0.76f), 0.03f, 0.1f, LeafCardTex);
                sharedBlossom.light = LeafCards(new Color(1.1f, 0.82f, 0.9f), 0.03f, 0.1f, LeafCardTex);
            }
            return sharedBlossom;
        }

        public class Built
        {
            public Renderer trunk;
            public GameObject[] leaves;        // leaf clusters or pine tiers
            public Vector3[] leafScale;
            public Material[] leafMat;
        }

        // Builds one tree under 'g' (its local origin is the foot of the trunk).
        public static Built Build(Transform g, int variant, bool pine, bool rich, bool shadows, Palette pal)
        {
            var built = new Built();
            TreeShape shape = pine ? Pine(variant) : Broadleaf(variant, rich);
            var trunk = new GameObject("Trunk");
            trunk.transform.SetParent(g, false);
            trunk.AddComponent<MeshFilter>().sharedMesh = shape.wood;
            var tr = trunk.AddComponent<MeshRenderer>();
            tr.sharedMaterial = pal.bark;
            tr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            var col = trunk.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.6f, 0f);
            col.radius = pine ? 0.25f : 0.38f;
            col.height = 3.2f;
            built.trunk = tr;

            int count = shape.tufts.Count;
            built.leaves = new GameObject[count];
            built.leafScale = new Vector3[count];
            built.leafMat = new Material[count];
            float lowest = float.MaxValue, highest = float.MinValue;
            for (int i = 0; i < count; i++)
            {
                lowest = Mathf.Min(lowest, shape.tufts[i].y);
                highest = Mathf.Max(highest, shape.tufts[i].y);
            }
            for (int i = 0; i < count; i++)
            {
                var leaf = new GameObject(pine ? "Needles" : "Leaves");
                leaf.transform.SetParent(g, false);
                leaf.transform.localPosition = shape.tufts[i];
                leaf.transform.localRotation = Quaternion.Euler(0f, (i * 97 + variant * 41) % 360, 0f);
                float s = shape.tuftSize[i];
                if (pine)
                {
                    built.leafScale[i] = new Vector3(s, s * 0.62f + 0.55f, s);
                    built.leafMat[i] = i % 2 == 0 ? pal.pineA : pal.pineB;
                    leaf.AddComponent<MeshFilter>().sharedMesh = PineTier((variant + i) % 3, false);
                }
                else
                {
                    float wide = 0.8f + ((i * 37 + variant * 11) % 10) * 0.05f, deep = 0.8f + ((i * 53 + variant * 7) % 10) * 0.05f;
                    built.leafScale[i] = new Vector3(s * wide, s * (0.66f + ((i * 29 + variant) % 7) * 0.05f), s * deep) * 0.86f;
                    float k = highest > lowest ? (shape.tufts[i].y - lowest) / (highest - lowest) : 1f;
                    built.leafMat[i] = k > 0.7f ? pal.light : (k > 0.3f ? pal.mid : pal.dark);
                    leaf.AddComponent<MeshFilter>().sharedMesh = LeafCluster((variant + i) % 5, false, !rich);
                }
                leaf.transform.localScale = built.leafScale[i];
                var r = leaf.AddComponent<MeshRenderer>();
                r.sharedMaterial = built.leafMat[i];
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                built.leaves[i] = leaf;
            }
            return built;
        }
    }
}
