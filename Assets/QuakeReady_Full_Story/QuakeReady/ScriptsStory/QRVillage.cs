using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuakeReady
{
    // The hamlet in the meadow of Act 3, made in code: timber houses on stone footings with shingle roofs,
    // doors that stand open, windows with shutters, chimneys with smoke, lanterns, a well, fences, barrels and firewood.
    // Every panel of boards, every beam and every part of a roof is its own piece with a sleeping body:
    // a spell can blow a house apart.
    public static class QRVillage
    {
        // ------------------------------------------------------------------ where things stand
        // w = across the gable (x), l = along the ridge (z), h = height of the walls, pitch = slope of the roof in degrees,
        // door: 0 = in the gable end (+z), 1 = in the long side (+x)
        public struct Plot
        {
            public Vector3 pos;
            public float yaw, w, l, h, pitch;
            public int door;
            public bool porch;

            public Plot(float x, float z, float yaw, float w, float l, float h, float pitch, int door, bool porch)
            {
                pos = new Vector3(x, 0f, z);
                this.yaw = yaw;
                this.w = w;
                this.l = l;
                this.h = h;
                this.pitch = pitch;
                this.door = door;
                this.porch = porch;
            }
        }

        public static readonly Plot[] Plots =
        {
            new Plot(-13f, 3f, 0f, 5f, 7f, 2.5f, 46f, 1, false),         // the long house, its door looks at the path
            new Plot(-11.5f, -7.5f, 70f, 4f, 4.6f, 2.3f, 50f, 0, false),  // a small hut
            new Plot(-12.5f, 12.5f, 115f, 4.6f, 6f, 2.4f, 44f, 0, true),  // a house with a porch at its gable end
            new Plot(13f, 0.5f, 180f, 4.2f, 5f, 2.3f, 48f, 1, false),     // the store on the east side
        };
        public static readonly Vector3 WellPos = new Vector3(-6.3f, 0f, 5.2f);

        const float F = 0.36f;      // top of the stone footing = the floor of a house
        const float T = 0.14f;      // thickness of a wall

        // the dirt path through the meadow (x for a given z)
        public static float PathX(float z) { return Mathf.Sin(z * 0.16f) * 2.2f; }

        // the place in front of the door of a house (in the meadow), 'out' metres from the wall
        public static Vector3 DoorFront(Plot p, float outside)
        {
            Vector3 local = p.door == 1
                ? new Vector3(p.w * 0.5f + outside, 0f, p.l * 0.5f - 0.24f - (p.l - 0.48f) * DoorAt)
                : new Vector3(-p.w * 0.5f + 0.24f + (p.w - 0.48f) * DoorAt, 0f, p.l * 0.5f + outside);
            return p.pos + Quaternion.Euler(0f, p.yaw, 0f) * local;
        }

        const float DoorAt = 0.4f;   // where the door is along its wall (0..1)

        // true where no grass grows: under a house, in its yard, around the well, on the small paths to the doors
        public static bool Covers(float x, float z)
        {
            var q = new Vector3(x, 0f, z);
            for (int i = 0; i < Plots.Length; i++)
            {
                Plot p = Plots[i];
                Vector3 local = Quaternion.Euler(0f, -p.yaw, 0f) * (q - p.pos);
                if (Mathf.Abs(local.x) < p.w * 0.5f + 0.9f && Mathf.Abs(local.z) < p.l * 0.5f + 0.9f) return true;
                Vector3 door = DoorFront(p, 0.6f);
                var onPath = new Vector3(PathX(door.z), 0f, door.z);
                if (SegDist(q, door, onPath) < 0.8f) return true;
            }
            return (q - WellPos).sqrMagnitude < 1.8f * 1.8f;
        }

        // inside the walls of a house (nothing may appear there)
        public static bool Inside(Vector3 q, float margin)
        {
            for (int i = 0; i < Plots.Length; i++)
            {
                Plot p = Plots[i];
                Vector3 local = Quaternion.Euler(0f, -p.yaw, 0f) * (q - p.pos);
                if (Mathf.Abs(local.x) < p.w * 0.5f + margin && Mathf.Abs(local.z) < p.l * 0.5f + margin) return true;
            }
            return (q - WellPos).sqrMagnitude < (1.2f + margin) * (1.2f + margin);
        }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }

        // ------------------------------------------------------------------ materials
        public class Kit
        {
            public Material planks, timber, shingles, stone, iron, glow, halo, water, cut, cloth, ember;
        }

        public static Kit MakeKit(QRScans s)
        {
            var k = new Kit();
            k.planks = s != null && s.planks != null ? QRScans.Surface(s.planks, s.planksN, 2f, new Color(1f, 0.97f, 0.92f), 0.1f) : QRFx.Lit(new Color(0.4f, 0.31f, 0.24f));
            k.timber = s != null && s.timber != null ? QRScans.Surface(s.timber, s.timberN, 1f, new Color(0.95f, 0.9f, 0.85f), 0.08f) : QRFx.Lit(new Color(0.24f, 0.18f, 0.14f));
            k.shingles = s != null && s.shingles != null ? QRScans.Surface(s.shingles, s.shinglesN, 2f, new Color(0.92f, 0.9f, 0.88f), 0.05f) : QRFx.Lit(new Color(0.36f, 0.3f, 0.26f));
            k.stone = s != null && s.masonry != null ? QRScans.Surface(s.masonry, s.masonryN, 2f, Color.white, 0.05f) : QRFx.Lit(new Color(0.5f, 0.49f, 0.46f));
            k.iron = QRFx.LitNew(new Color(0.1f, 0.1f, 0.11f), 0.35f);
            k.glow = QRFx.Unlit(new Color(1f, 0.8f, 0.46f));
            k.ember = QRFx.Unlit(new Color(1f, 0.42f, 0.1f));
            k.halo = QRFx.Additive(QRFx.DotTex, new Color(1f, 0.6f, 0.22f, 0.55f));
            k.water = QRFx.LitNew(new Color(0.04f, 0.08f, 0.09f), 0.95f);
            k.cut = QRFx.Lit(new Color(0.7f, 0.56f, 0.38f));
            k.cloth = QRFx.Lit(new Color(0.5f, 0.22f, 0.18f));
            return k;
        }

        // ------------------------------------------------------------------ meshes (texture coordinates in metres)
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        // A box. 'grain' = the axis (0 x, 1 y, 2 z) that runs "up" in the picture (along the boards, up the roof).
        // 'shift' moves the picture, so two boxes of the same size do not look the same.
        public static Mesh BoxMesh(Vector3 size, int grain, int shift)
        {
            shift = ((shift % 16) + 16) % 16;
            string key = "b" + Mathf.RoundToInt(size.x * 200f) + "_" + Mathf.RoundToInt(size.y * 200f) + "_" + Mathf.RoundToInt(size.z * 200f) + "_" + grain + "_" + shift;
            Mesh mesh;
            if (meshes.TryGetValue(key, out mesh) && mesh != null) return mesh;
            var b = new QRNature.Buf();
            Vector3 h = size * 0.5f;
            float su = (shift % 4) * 0.37f + 0.11f, sv = (shift / 4) * 0.29f + 0.07f;
            for (int axis = 0; axis < 3; axis++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int vAxis = grain != axis ? grain : (axis + 2) % 3;
                    int uAxis = 3 - axis - vAxis;
                    Vector3 n = Vector3.zero, U = Vector3.zero, V = Vector3.zero;
                    n[axis] = sign;
                    U[uAxis] = 1f;
                    V[vAxis] = 1f;
                    Vector3 c = n * h[axis], du = U * h[uAxis], dv = V * h[vAxis];
                    Vector3[] p = { c - du - dv, c + du - dv, c + du + dv, c - du + dv };
                    int first = b.v.Count;
                    for (int i = 0; i < 4; i++)
                        b.Add(p[i], n, Color.white, new Vector2(Vector3.Dot(p[i], U) + su + axis * 0.31f, Vector3.Dot(p[i], V) + sv));
                    if (Vector3.Dot(Vector3.Cross(U, V), n) > 0f)
                    {
                        b.Tri(first, first + 1, first + 2, false);
                        b.Tri(first, first + 2, first + 3, false);
                    }
                    else
                    {
                        b.Tri(first, first + 2, first + 1, false);
                        b.Tri(first, first + 3, first + 2, false);
                    }
                }
            }
            mesh = b.ToMesh("Box_" + key);
            mesh.RecalculateTangents();
            meshes[key] = mesh;
            return mesh;
        }

        // the triangle of a gable: 'w' wide, 'h' high, 't' thick; its foot is at y = 0
        public static Mesh GableMesh(float w, float h, float t)
        {
            string key = "g" + Mathf.RoundToInt(w * 100f) + "_" + Mathf.RoundToInt(h * 100f) + "_" + Mathf.RoundToInt(t * 100f);
            Mesh mesh;
            if (meshes.TryGetValue(key, out mesh) && mesh != null) return mesh;
            var b = new QRNature.Buf();
            float hw = w * 0.5f, ht = t * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                var n = new Vector3(0f, 0f, side);
                int a = b.Add(new Vector3(-hw, 0f, side * ht), n, Color.white, new Vector2(-hw + 0.4f, 0.2f));
                int c = b.Add(new Vector3(hw, 0f, side * ht), n, Color.white, new Vector2(hw + 0.4f, 0.2f));
                int d = b.Add(new Vector3(0f, h, side * ht), n, Color.white, new Vector2(0.4f, h + 0.2f));
                if (side > 0) b.Tri(a, c, d, false);
                else b.Tri(a, d, c, false);
            }
            // the two sloping edges
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 foot = new Vector3(side * hw, 0f, 0f), top = new Vector3(0f, h, 0f);
                Vector3 n = new Vector3(side * h, hw, 0f).normalized;
                float len = (top - foot).magnitude;
                int a = b.Add(foot - Vector3.forward * ht, n, Color.white, new Vector2(0f, 0f));
                int c = b.Add(foot + Vector3.forward * ht, n, Color.white, new Vector2(t, 0f));
                int d = b.Add(top + Vector3.forward * ht, n, Color.white, new Vector2(t, len));
                int e = b.Add(top - Vector3.forward * ht, n, Color.white, new Vector2(0f, len));
                b.Tri(a, c, d, true);
                b.Tri(a, d, e, true);
            }
            mesh = b.ToMesh("Gable_" + key);
            mesh.RecalculateTangents();
            meshes[key] = mesh;
            return mesh;
        }

        // a round log / barrel that stands up: radii at the given heights
        public static Mesh RoundMesh(float[] ys, float[] radii, int sides)
        {
            string key = "r" + sides;
            for (int i = 0; i < ys.Length; i++) key += "_" + Mathf.RoundToInt(ys[i] * 100f) + "_" + Mathf.RoundToInt(radii[i] * 100f);
            Mesh mesh;
            if (meshes.TryGetValue(key, out mesh) && mesh != null) return mesh;
            var b = new QRNature.Buf();
            var pts = new List<Vector3>();
            var rr = new List<float>();
            for (int i = 0; i < ys.Length; i++)
            {
                pts.Add(new Vector3(0f, ys[i], 0f));
                rr.Add(radii[i]);
            }
            QRNature.Tube(b, pts, rr, sides, 1f, Color.white);
            mesh = b.ToMesh("Round_" + key);
            mesh.RecalculateTangents();
            meshes[key] = mesh;
            return mesh;
        }

        // a flat round plate (it looks up)
        public static Mesh DiscMesh(float radius, int sides)
        {
            string key = "d" + Mathf.RoundToInt(radius * 100f) + "_" + sides;
            Mesh mesh;
            if (meshes.TryGetValue(key, out mesh) && mesh != null) return mesh;
            var b = new QRNature.Buf();
            int mid = b.Add(Vector3.zero, Vector3.up, Color.white, new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                b.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius), Vector3.up, Color.white, new Vector2(0.5f + Mathf.Cos(a) * radius, 0.5f + Mathf.Sin(a) * radius));
            }
            for (int i = 0; i < sides; i++) b.Tri(mid, mid + i + 2, mid + i + 1, true);
            mesh = b.ToMesh("Disc_" + key);
            mesh.RecalculateTangents();
            meshes[key] = mesh;
            return mesh;
        }

        // ------------------------------------------------------------------ pieces
        class Ctx
        {
            public IsekaiWorld world;
            public Transform root;
            public Kit kit;
            public System.Random rnd;
            public int n;
            public List<Light> lights;
            public List<Transform> chimneys;
        }

        const int Look = 0, Solid = 1, Loose = 2;

        // mode: Look = only to look at, Solid = you cannot walk through it, Loose = solid, and a spell can throw it
        static GameObject Piece(Ctx c, Transform parent, string name, Mesh mesh, Vector3 pos, Quaternion rot, Material mat, int mode)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = rot;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            Vector3 s = mesh.bounds.size;
            if (mode == Look && s.x * s.y + s.y * s.z + s.x * s.z < 0.05f) r.shadowCastingMode = ShadowCastingMode.Off;
            if (mode >= Solid) g.AddComponent<BoxCollider>();
            if (mode == Loose && c.world != null)
            {
                var rb = g.AddComponent<Rigidbody>();
                rb.mass = Mathf.Max(6f, s.x * s.y * s.z * 500f);
                rb.isKinematic = true;
                c.world.AddBody(rb);
            }
            return g;
        }

        static GameObject Box(Ctx c, Transform parent, string name, Vector3 size, int grain, Vector3 pos, Quaternion rot, Material mat, int mode)
        {
            return Piece(c, parent, name, BoxMesh(size, grain, c.n++), pos, rot, mat, mode);
        }

        static float R(Ctx c) { return (float)c.rnd.NextDouble(); }

        // a stone or wooden block for the old buildings of the meadow (ruins, the watchtower)
        public static Rigidbody Block(IsekaiWorld world, Transform parent, Vector3 pos, Vector3 size, Material mat, int shift)
        {
            var g = new GameObject("Block");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, 1, shift);
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            g.AddComponent<BoxCollider>();
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = Mathf.Max(10f, size.x * size.y * size.z * 300f);
            rb.isKinematic = true;
            world.AddBody(rb);
            return rb;
        }

        // a block that never moves (the Gate of Trials)
        public static GameObject Fixed(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, int shift)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, 1, shift);
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            g.AddComponent<BoxCollider>();
            return g;
        }

        // ------------------------------------------------------------------ the whole hamlet
        public static void Build(IsekaiWorld world, Transform parent, QRScans scans, List<Light> lights, List<Transform> chimneys)
        {
            var c = new Ctx();
            c.world = world;
            c.kit = MakeKit(scans);
            c.rnd = new System.Random(77);
            c.lights = lights;
            c.chimneys = chimneys;
            var village = new GameObject("Village").transform;
            village.SetParent(parent, false);
            c.root = village;

            for (int i = 0; i < Plots.Length; i++) House(c, village, Plots[i], i);
            Well(c, village, WellPos);

            // lanterns along the path
            float[] postZ = { -15f, -3.5f, 9f, 19f };
            for (int i = 0; i < postZ.Length; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                LanternPost(c, village, new Vector3(PathX(postZ[i]) + side * 1.9f, 0f, postZ[i]), side > 0f ? 180f : 0f);
            }

            // fences: both sides of the path where it enters the meadow, and around the yard of the long house
            var east = new List<Vector3>();
            var west = new List<Vector3>();
            for (float z = -26f; z <= -17.9f; z += 2f)
            {
                east.Add(new Vector3(PathX(z) + 2.3f, 0f, z));
                west.Add(new Vector3(PathX(z) - 2.3f, 0f, z));
            }
            Fence(c, village, east);
            Fence(c, village, west);
            Fence(c, village, new List<Vector3> { new Vector3(-9.2f, 0f, -1.6f), new Vector3(-9.2f, 0f, 0.6f) });
            Fence(c, village, new List<Vector3> { new Vector3(-9.2f, 0f, 7.4f), new Vector3(-9.2f, 0f, 9.2f), new Vector3(-11f, 0f, 9.2f) });
            Fence(c, village, new List<Vector3> { new Vector3(9.4f, 0f, -3.2f), new Vector3(9.4f, 0f, -1.4f) });

            // things that lie around
            Barrel(c, village, new Vector3(-9.9f, 0f, 0.3f), 1f);
            Barrel(c, village, new Vector3(-9.5f, 0f, -0.4f), 0.86f);
            Crate(c, village, new Vector3(-10.1f, 0f, 6.9f), 0.62f, 20f);
            Crate(c, village, new Vector3(-10f, 0.62f, 6.95f), 0.46f, -12f);
            WoodPile(c, village, new Vector3(-16.15f, 0f, 2.6f), 90f);
            Bench(c, village, new Vector3(-10f, 0f, 5.55f), 90f);
            Barrel(c, village, new Vector3(-8.6f, 0f, -9.2f), 0.95f);
            WoodPile(c, village, new Vector3(-13.6f, 0f, -10.6f), 70f);
            Crate(c, village, new Vector3(-8.3f, 0f, 14.6f), 0.58f, 40f);
            Barrel(c, village, new Vector3(-8.9f, 0f, 15.3f), 1f);
            Barrel(c, village, new Vector3(10.4f, 0f, 2.6f), 1f);
            Barrel(c, village, new Vector3(10.2f, 0f, 3.4f), 0.9f);
            Crate(c, village, new Vector3(10.3f, 0f, -2.1f), 0.66f, 8f);
            Crate(c, village, new Vector3(10.35f, 0.66f, -2.05f), 0.5f, 31f);
            WoodPile(c, village, new Vector3(15.75f, 0f, 0.6f), 90f);
        }

        // ------------------------------------------------------------------ one house
        static void House(Ctx c, Transform parent, Plot p, int index)
        {
            Kit k = c.kit;
            var root = new GameObject("House_" + index).transform;
            root.SetParent(parent, false);
            root.localPosition = p.pos;
            root.localRotation = Quaternion.Euler(0f, p.yaw, 0f);
            c.root = root;
            float W = p.w, L = p.l, H = p.h, hw = W * 0.5f, hl = L * 0.5f;
            float pitch = p.pitch * Mathf.Deg2Rad, rise = hw * Mathf.Tan(pitch);
            float top = F + H;

            // the stone footing and the floor boards
            Box(c, root, "Footing", new Vector3(W + 0.34f, F, L + 0.34f), 1, new Vector3(0f, F * 0.5f, 0f), Quaternion.identity, k.stone, Solid);
            Box(c, root, "Floor", new Vector3(W - 0.2f, 0.04f, L - 0.2f), 2, new Vector3(0f, F + 0.005f, 0f), Quaternion.identity, k.planks, Look);

            // four corner posts
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Box(c, root, "Post", new Vector3(0.24f, H, 0.24f), 1, new Vector3(sx * (hw - 0.12f), F + H * 0.5f, sz * (hl - 0.12f)), Quaternion.identity, k.timber, Loose);

            // four walls: 0 = gable end +z, 1 = long side +x, 2 = gable end -z, 3 = long side -x (outside is always +z of the wall)
            Vector3[] from = { new Vector3(-hw + 0.24f, 0f, hl - T * 0.5f), new Vector3(hw - T * 0.5f, 0f, hl - 0.24f), new Vector3(hw - 0.24f, 0f, -hl + T * 0.5f), new Vector3(-hw + T * 0.5f, 0f, -hl + 0.24f) };
            Vector3[] to = { new Vector3(hw - 0.24f, 0f, hl - T * 0.5f), new Vector3(hw - T * 0.5f, 0f, -hl + 0.24f), new Vector3(-hw + 0.24f, 0f, -hl + T * 0.5f), new Vector3(-hw + T * 0.5f, 0f, hl - 0.24f) };
            for (int w = 0; w < 4; w++)
            {
                Vector3 dir = to[w] - from[w];
                float len = dir.magnitude;
                dir /= len;
                var wall = new GameObject("Wall_" + w).transform;
                wall.SetParent(root, false);
                wall.localPosition = from[w];
                wall.localRotation = Quaternion.Euler(0f, Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg, 0f);

                // holes: x = middle along the wall, y = width, z = bottom, w = top
                var holes = new List<Vector4>();
                bool doorWall = w == p.door;
                float winLow = F + 0.95f, winHigh = F + 1.75f;
                if (doorWall)
                {
                    holes.Add(new Vector4(len * DoorAt, 1f, F, F + 2f));
                    if (len > 4.2f) holes.Add(new Vector4(len * 0.78f, 0.8f, winLow, winHigh));
                }
                else if (w == (p.door + 2) % 4)
                {
                    if (len > 5.5f)
                    {
                        holes.Add(new Vector4(len * 0.28f, 0.8f, winLow, winHigh));
                        holes.Add(new Vector4(len * 0.72f, 0.8f, winLow, winHigh));
                    }
                    else holes.Add(new Vector4(len * 0.5f, 0.8f, winLow, winHigh));
                }
                else if (w != 2 || p.door != 0) holes.Add(new Vector4(len * 0.5f, 0.8f, winLow, winHigh));

                // panels of upright boards between and around the holes
                var above = new Transform[holes.Count];
                float cursor = 0f;
                for (int hI = 0; hI <= holes.Count; hI++)
                {
                    float end = hI < holes.Count ? holes[hI].x - holes[hI].y * 0.5f : len;
                    int parts = Mathf.Max(1, Mathf.CeilToInt((end - cursor) / 1.05f));
                    float pw = (end - cursor) / parts;
                    for (int i = 0; i < parts && pw > 0.02f; i++)
                        Box(c, wall, "Boards", new Vector3(pw, H, T), 1, new Vector3(cursor + pw * (i + 0.5f), F + H * 0.5f, 0f), Quaternion.identity, k.planks, Loose);
                    if (hI == holes.Count) break;
                    Vector4 hole = holes[hI];
                    if (hole.z > F + 0.02f)
                        Box(c, wall, "Boards_Low", new Vector3(hole.y, hole.z - F, T), 1, new Vector3(hole.x, (F + hole.z) * 0.5f, 0f), Quaternion.identity, k.planks, Loose);
                    above[hI] = Box(c, wall, "Boards_High", new Vector3(hole.y, top - hole.w, T), 1, new Vector3(hole.x, (top + hole.w) * 0.5f, 0f), Quaternion.identity, k.planks, Loose).transform;
                    cursor = hole.x + hole.y * 0.5f;
                }

                // dark beams over the boards: at the floor (not in the door), at the top, and a rail under the windows
                float beamFrom = 0f;
                for (int hI = 0; hI <= holes.Count; hI++)
                {
                    bool isDoor = hI < holes.Count && holes[hI].z < F + 0.02f;
                    if (hI < holes.Count && !isDoor) continue;
                    float end = hI < holes.Count ? holes[hI].x - holes[hI].y * 0.5f : len;
                    if (end - beamFrom > 0.05f)
                    {
                        Box(c, wall, "Sill_Beam", new Vector3(end - beamFrom, 0.16f, T + 0.07f), 0, new Vector3((beamFrom + end) * 0.5f, F + 0.08f, 0f), Quaternion.identity, k.timber, Loose);
                        Box(c, wall, "Rail", new Vector3(end - beamFrom, 0.1f, T + 0.05f), 0, new Vector3((beamFrom + end) * 0.5f, winLow - 0.13f, 0f), Quaternion.identity, k.timber, Look);
                    }
                    if (hI < holes.Count) beamFrom = holes[hI].x + holes[hI].y * 0.5f;
                }
                Box(c, wall, "Top_Beam", new Vector3(len + 0.3f, 0.18f, T + 0.09f), 0, new Vector3(len * 0.5f, top - 0.09f, 0f), Quaternion.identity, k.timber, Loose);

                for (int hI = 0; hI < holes.Count; hI++)
                {
                    if (holes[hI].z < F + 0.02f) Door(c, wall, above[hI], holes[hI], p.porch);
                    else Window(c, wall, above[hI], holes[hI]);
                }

                // the gable: a triangle of boards with a tie beam, a king post and two braces
                if (w == 0 || w == 2)
                {
                    float mid = len * 0.5f;
                    GameObject gable = Piece(c, wall, "Gable", GableMesh(W, rise, T), new Vector3(mid, top, 0f), Quaternion.identity, k.planks, Loose);
                    float face = T * 0.5f + 0.02f;
                    Box(c, gable.transform, "King_Post", new Vector3(0.14f, rise - 0.25f, 0.05f), 1, new Vector3(0f, (rise - 0.25f) * 0.5f, face), Quaternion.identity, k.timber, Look);
                    Box(c, gable.transform, "Vent", new Vector3(0.32f, 0.4f, 0.03f), 1, new Vector3(hw * 0.38f, rise * 0.3f, face), Quaternion.identity, k.iron, Look);
                    for (int s = -1; s <= 1; s += 2)
                        Box(c, wall, "Brace", new Vector3(1.25f, 0.11f, 0.05f), 0, new Vector3(mid + s * (mid - 0.42f), F + 0.6f, face), Quaternion.Euler(0f, 0f, s * 52f), k.timber, Look);
                }
            }

            // the roof: two slopes of shingles in parts, bargeboards on the gables, a ridge beam
            const float eave = 0.5f, over = 0.38f, thick = 0.1f;
            float run = hw + eave, slope = run / Mathf.Cos(pitch), deg = p.pitch;
            float zLen = L + over * 2f;
            int parts2 = Mathf.Max(2, Mathf.CeilToInt(zLen / 1.9f));
            float pz = zLen / parts2;
            for (int side = -1; side <= 1; side += 2)
            {
                // the middle of this slope; the mesh's +x looks up the roof
                var mid = new Vector3(side * run * 0.5f, top + rise - run * 0.5f * Mathf.Tan(pitch) + thick * 0.75f, 0f);
                Quaternion rot = side < 0 ? Quaternion.Euler(0f, 0f, deg) : Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(0f, 0f, deg);
                for (int i = 0; i < parts2; i++)
                    Box(c, root, "Roof", new Vector3(slope, thick, pz), 0, mid + new Vector3(0f, 0f, -zLen * 0.5f + pz * (i + 0.5f)), rot, k.shingles, Loose);
                for (int g = -1; g <= 1; g += 2)
                    Box(c, root, "Bargeboard", new Vector3(slope, 0.2f, 0.05f), 0, mid + new Vector3(0f, -0.06f, g * (zLen * 0.5f + 0.02f)), rot, k.timber, Look);
                Box(c, root, "Eave_Board", new Vector3(0.05f, 0.16f, zLen), 2, new Vector3(side * (run - 0.02f), top + rise - run * Mathf.Tan(pitch) + thick * 0.55f, 0f), rot, k.timber, Look);
            }
            Box(c, root, "Ridge", new Vector3(0.2f, 0.14f, zLen + 0.08f), 2, new Vector3(0f, top + rise + thick * 1.1f, 0f), Quaternion.identity, k.timber, Loose);

            // the chimney (stone) with a hearth inside, and its smoke
            bool twoWindows = p.door == 1 && L - 0.48f > 5.5f;                 // then the chimney stands between them
            float chX = -(hw - 0.5f), chZ = twoWindows ? 0f : -hl * 0.55f;
            float chTop = top + rise - (Mathf.Abs(chX) * Mathf.Tan(pitch)) + 1.15f;
            Box(c, root, "Chimney_Low", new Vector3(0.7f, H * 0.6f, 0.9f), 1, new Vector3(chX, F + H * 0.3f, chZ), Quaternion.identity, k.stone, Loose);
            GameObject stack = Box(c, root, "Chimney", new Vector3(0.6f, chTop - (F + H * 0.6f), 0.6f), 1, new Vector3(chX, (chTop + F + H * 0.6f) * 0.5f, chZ), Quaternion.identity, k.stone, Loose);
            Box(c, stack.transform, "Chimney_Cap", new Vector3(0.76f, 0.1f, 0.76f), 1, new Vector3(0f, (chTop - (F + H * 0.6f)) * 0.5f + 0.05f, 0f), Quaternion.identity, k.stone, Look);
            if (c.chimneys != null) c.chimneys.Add(stack.transform);
            Box(c, root, "Hearth_Glow", new Vector3(0.04f, 0.36f, 0.5f), 1, new Vector3(chX + 0.36f, F + 0.3f, chZ), Quaternion.identity, k.ember, Look);
            var hearth = new GameObject("Hearth_Light").AddComponent<Light>();
            hearth.transform.SetParent(root, false);
            hearth.transform.localPosition = new Vector3(chX + 0.9f, F + 0.9f, chZ);
            hearth.type = LightType.Point;
            hearth.color = new Color(1f, 0.6f, 0.3f);
            hearth.intensity = 1.6f;
            hearth.range = 5f;
            hearth.shadows = LightShadows.None;
            if (c.lights != null) c.lights.Add(hearth);

            // inside: a table with two stools, a bed
            Vector3 table = new Vector3(hw * 0.25f, F, -hl * 0.45f);
            Box(c, root, "Table_Top", new Vector3(1.3f, 0.06f, 0.75f), 0, table + new Vector3(0f, 0.74f, 0f), Quaternion.identity, k.planks, Solid);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Box(c, root, "Table_Leg", new Vector3(0.07f, 0.72f, 0.07f), 1, table + new Vector3(sx * 0.56f, 0.36f, sz * 0.3f), Quaternion.identity, k.timber, Look);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(c, root, "Stool", new Vector3(0.34f, 0.05f, 0.34f), 0, table + new Vector3(s * 0.35f, 0.44f, 0.72f), Quaternion.Euler(0f, s * 14f, 0f), k.planks, Look);
                Box(c, root, "Stool_Leg", new Vector3(0.2f, 0.42f, 0.2f), 1, table + new Vector3(s * 0.35f, 0.21f, 0.72f), Quaternion.Euler(0f, s * 14f, 0f), k.timber, Look);
            }
            Vector3 bed = new Vector3((p.door == 0 ? 1f : -1f) * (hw - 0.75f), F, hl - 1.25f);
            Box(c, root, "Bed", new Vector3(0.95f, 0.34f, 1.95f), 2, bed + new Vector3(0f, 0.17f, 0f), Quaternion.identity, k.planks, Solid);
            Box(c, root, "Blanket", new Vector3(0.97f, 0.1f, 1.4f), 2, bed + new Vector3(0f, 0.39f, -0.26f), Quaternion.identity, k.cloth, Look);
            Box(c, root, "Pillow", new Vector3(0.6f, 0.1f, 0.36f), 2, bed + new Vector3(0f, 0.39f, 0.72f), Quaternion.identity, QRFx.Lit(new Color(0.82f, 0.78f, 0.7f)), Look);
        }

        // a window in a wall: a frame, bars, a warm pane, two shutters. It hangs on the boards above it.
        static void Window(Ctx c, Transform wall, Transform holder, Vector4 hole)
        {
            Kit k = c.kit;
            float cx = hole.x, wd = hole.y, y0 = hole.z, y1 = hole.w, h = y1 - y0, my = (y0 + y1) * 0.5f;
            var parts = new List<GameObject>();
            parts.Add(Box(c, wall, "Frame", new Vector3(wd + 0.14f, 0.07f, T + 0.08f), 0, new Vector3(cx, y1 - 0.035f, 0f), Quaternion.identity, k.timber, Look));
            parts.Add(Box(c, wall, "Frame", new Vector3(wd + 0.14f, 0.07f, T + 0.08f), 0, new Vector3(cx, y0 + 0.035f, 0f), Quaternion.identity, k.timber, Look));
            for (int s = -1; s <= 1; s += 2)
                parts.Add(Box(c, wall, "Frame", new Vector3(0.07f, h, T + 0.08f), 1, new Vector3(cx + s * (wd * 0.5f - 0.035f), my, 0f), Quaternion.identity, k.timber, Look));
            // the bars are in front of the pane and behind it: the window also looks right from inside the house
            parts.Add(Box(c, wall, "Bar", new Vector3(0.035f, h, 0.09f), 1, new Vector3(cx, my, 0f), Quaternion.identity, k.timber, Look));
            parts.Add(Box(c, wall, "Bar", new Vector3(wd, 0.035f, 0.09f), 0, new Vector3(cx, my, 0f), Quaternion.identity, k.timber, Look));
            parts.Add(Box(c, wall, "Bar", new Vector3(wd, 0.025f, 0.08f), 0, new Vector3(cx, my + h * 0.25f, 0f), Quaternion.identity, k.timber, Look));
            parts.Add(Box(c, wall, "Bar", new Vector3(wd, 0.025f, 0.08f), 0, new Vector3(cx, my - h * 0.25f, 0f), Quaternion.identity, k.timber, Look));
            parts.Add(Box(c, wall, "Pane", new Vector3(wd - 0.1f, h - 0.1f, 0.02f), 1, new Vector3(cx, my, 0f), Quaternion.identity, k.glow, Look));
            parts.Add(Box(c, wall, "Window_Sill", new Vector3(wd + 0.3f, 0.045f, 0.2f), 0, new Vector3(cx, y0 - 0.02f, T * 0.5f + 0.07f), Quaternion.identity, k.timber, Look));
            for (int s = -1; s <= 1; s += 2)
            {
                float open = 8f + R(c) * 22f;
                GameObject sh = Box(c, wall, "Shutter", new Vector3(wd * 0.5f, h, 0.035f), 1, new Vector3(cx + s * (wd * 0.75f + 0.03f), my, T * 0.5f + 0.05f), Quaternion.Euler(0f, s * open, 0f), k.planks, Look);
                Box(c, sh.transform, "Batten", new Vector3(wd * 0.5f - 0.04f, 0.06f, 0.02f), 0, new Vector3(0f, h * 0.3f, 0.027f), Quaternion.identity, k.timber, Look);
                Box(c, sh.transform, "Batten", new Vector3(wd * 0.5f - 0.04f, 0.06f, 0.02f), 0, new Vector3(0f, -h * 0.3f, 0.027f), Quaternion.identity, k.timber, Look);
                parts.Add(sh);
            }
            for (int i = 0; i < parts.Count; i++) parts[i].transform.SetParent(holder, true);
        }

        // a door that stands open, with its frame, a stone step and a lantern on a bracket (and a small roof when 'porch')
        static void Door(Ctx c, Transform wall, Transform holder, Vector4 hole, bool porch)
        {
            Kit k = c.kit;
            float cx = hole.x, y0 = hole.z, y1 = hole.w, h = y1 - y0;
            var parts = new List<GameObject>();
            for (int s = -1; s <= 1; s += 2)
                parts.Add(Box(c, wall, "Door_Post", new Vector3(0.1f, h, T + 0.1f), 1, new Vector3(cx + s * 0.45f, y0 + h * 0.5f, 0f), Quaternion.identity, k.timber, Look));
            parts.Add(Box(c, wall, "Door_Head", new Vector3(1.2f, 0.12f, T + 0.1f), 0, new Vector3(cx, y1 + 0.02f, 0f), Quaternion.identity, k.timber, Look));
            for (int i = 0; i < parts.Count; i++) parts[i].transform.SetParent(holder, true);

            // the door itself, on its hinges, open to the outside
            var hinge = new GameObject("Door_Hinge").transform;
            hinge.SetParent(wall, false);
            hinge.localPosition = new Vector3(cx - 0.4f, y0, T * 0.5f + 0.03f);
            hinge.localRotation = Quaternion.Euler(0f, -(62f + R(c) * 30f), 0f);
            GameObject leaf = Box(c, hinge, "Door", new Vector3(0.8f, h - 0.04f, 0.05f), 1, new Vector3(0.4f, h * 0.5f, 0f), Quaternion.identity, k.planks, Loose);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(c, leaf.transform, "Strap", new Vector3(0.66f, 0.06f, 0.012f), 0, new Vector3(-0.05f, s * h * 0.3f, 0.031f), Quaternion.identity, k.iron, Look);
                Box(c, leaf.transform, "Strap", new Vector3(0.66f, 0.06f, 0.012f), 0, new Vector3(-0.05f, s * h * 0.3f, -0.031f), Quaternion.identity, k.iron, Look);
            }
            Box(c, leaf.transform, "Handle", new Vector3(0.04f, 0.16f, 0.1f), 1, new Vector3(0.3f, 0f, 0f), Quaternion.identity, k.iron, Look);

            Box(c, wall, "Step", new Vector3(1.5f, 0.18f, 0.6f), 1, new Vector3(cx, 0.09f, T * 0.5f + 0.42f), Quaternion.identity, k.stone, Solid);

            // a lantern on a bracket next to the door
            GameObject arm = Box(c, wall, "Bracket", new Vector3(0.07f, 0.07f, 0.55f), 2, new Vector3(cx + 0.85f, y1 + 0.05f, T * 0.5f + 0.25f), Quaternion.identity, k.timber, Loose);
            Box(c, arm.transform, "Bracket_Brace", new Vector3(0.05f, 0.05f, 0.42f), 2, new Vector3(0f, -0.15f, -0.1f), Quaternion.Euler(-42f, 0f, 0f), k.timber, Look);
            Lantern(c, arm.transform, new Vector3(0f, -0.035f, 0.2f));

            if (!porch) return;
            // a small roof over the door on two posts
            float depth = 1.5f, width = 2.6f;
            for (int s = -1; s <= 1; s += 2)
                Box(c, wall, "Porch_Post", new Vector3(0.14f, y1 + 0.25f, 0.14f), 1, new Vector3(cx + s * (width * 0.5f - 0.1f), (y1 + 0.25f) * 0.5f, T * 0.5f + depth - 0.1f), Quaternion.identity, k.timber, Loose);
            Box(c, wall, "Porch_Beam", new Vector3(width, 0.12f, 0.12f), 0, new Vector3(cx, y1 + 0.3f, T * 0.5f + depth - 0.1f), Quaternion.identity, k.timber, Loose);
            Box(c, wall, "Porch_Roof", new Vector3(depth + 0.45f, 0.08f, width + 0.3f), 0, new Vector3(cx, y1 + 0.62f, T * 0.5f + depth * 0.5f + 0.1f),
                Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, 20f), k.shingles, Loose);
            Box(c, wall, "Porch_Floor", new Vector3(width, 0.1f, depth), 2, new Vector3(cx, 0.24f, T * 0.5f + depth * 0.5f + 0.2f), Quaternion.identity, k.planks, Solid);
        }

        // ------------------------------------------------------------------ lanterns
        // an iron lantern with a flame; it hangs from 'at' (in the space of 'parent') and gives light
        static void Lantern(Ctx c, Transform parent, Vector3 at)
        {
            Kit k = c.kit;
            var g = new GameObject("Lantern").transform;
            g.SetParent(parent, false);
            g.localPosition = at;
            Box(c, g, "Chain", new Vector3(0.012f, 0.16f, 0.012f), 1, new Vector3(0f, -0.08f, 0f), Quaternion.identity, k.iron, Look);
            Box(c, g, "Cap", new Vector3(0.17f, 0.03f, 0.17f), 1, new Vector3(0f, -0.175f, 0f), Quaternion.identity, k.iron, Look);
            Box(c, g, "Cap_Top", new Vector3(0.08f, 0.04f, 0.08f), 1, new Vector3(0f, -0.15f, 0f), Quaternion.identity, k.iron, Look);
            Box(c, g, "Base", new Vector3(0.15f, 0.025f, 0.15f), 1, new Vector3(0f, -0.43f, 0f), Quaternion.identity, k.iron, Look);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Box(c, g, "Bar", new Vector3(0.014f, 0.24f, 0.014f), 1, new Vector3(sx * 0.065f, -0.305f, sz * 0.065f), Quaternion.identity, k.iron, Look);
            Box(c, g, "Flame", new Vector3(0.06f, 0.13f, 0.06f), 1, new Vector3(0f, -0.33f, 0f), Quaternion.identity, k.glow, Look);
            for (int i = 0; i < 2; i++)
            {
                var halo = new GameObject("Halo");
                halo.transform.SetParent(g, false);
                halo.transform.localPosition = new Vector3(0f, -0.31f, 0f);
                halo.transform.localRotation = Quaternion.Euler(90f, i * 90f, 0f);
                halo.transform.localScale = new Vector3(0.85f, 1f, 0.85f);
                halo.AddComponent<MeshFilter>().sharedMesh = QRFx.FlatQuad;
                var hr = halo.AddComponent<MeshRenderer>();
                hr.sharedMaterial = k.halo;
                hr.shadowCastingMode = ShadowCastingMode.Off;
                hr.receiveShadows = false;
            }
            var l = new GameObject("Lantern_Light").AddComponent<Light>();
            l.transform.SetParent(g, false);
            l.transform.localPosition = new Vector3(0f, -0.33f, 0f);
            l.type = LightType.Point;
            l.color = new Color(1f, 0.68f, 0.36f);
            l.intensity = 1.5f;
            l.range = 5.5f;
            l.shadows = LightShadows.None;
            if (c.lights != null) c.lights.Add(l);
        }

        // a post next to the path with an arm and a lantern; 'yaw' turns the arm
        static void LanternPost(Ctx c, Transform parent, Vector3 pos, float yaw)
        {
            Kit k = c.kit;
            var root = new GameObject("Lantern_Post").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0f, yaw + (R(c) - 0.5f) * 20f, 0f);
            GameObject post = Box(c, root, "Post", new Vector3(0.15f, 2.8f, 0.15f), 1, new Vector3(0f, 1.4f, 0f), Quaternion.Euler(0f, 0f, (R(c) - 0.5f) * 3f), k.timber, Loose);
            Box(c, post.transform, "Arm", new Vector3(0.8f, 0.09f, 0.09f), 0, new Vector3(0.36f, 1.2f, 0f), Quaternion.identity, k.timber, Look);
            Box(c, post.transform, "Arm_Brace", new Vector3(0.55f, 0.06f, 0.06f), 0, new Vector3(0.24f, 0.98f, 0f), Quaternion.Euler(0f, 0f, 45f), k.timber, Look);
            Box(c, root, "Post_Stone", new Vector3(0.42f, 0.2f, 0.42f), 1, new Vector3(0f, 0.1f, 0f), Quaternion.Euler(0f, 20f, 0f), k.stone, Look);
            Lantern(c, post.transform, new Vector3(0.66f, 1.16f, 0f));
        }

        // ------------------------------------------------------------------ the well
        static void Well(Ctx c, Transform parent, Vector3 pos)
        {
            Kit k = c.kit;
            var root = new GameObject("Well").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0f, 30f, 0f);
            const int stones = 12;
            for (int ring = 0; ring < 2; ring++)
            {
                for (int i = 0; i < stones; i++)
                {
                    float a = (i + ring * 0.5f) / stones * Mathf.PI * 2f;
                    var at = new Vector3(Mathf.Cos(a) * 0.82f, 0.2f + ring * 0.4f, Mathf.Sin(a) * 0.82f);
                    Box(c, root, "Well_Stone", new Vector3(0.46f + R(c) * 0.04f, 0.4f, 0.27f), 1, at, Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f), k.stone, Loose);
                }
            }
            for (int i = 0; i < stones; i++)
            {
                float a = (i + 0.25f) / stones * Mathf.PI * 2f;
                Box(c, root, "Well_Rim", new Vector3(0.5f, 0.09f, 0.36f), 1, new Vector3(Mathf.Cos(a) * 0.82f, 0.845f, Mathf.Sin(a) * 0.82f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f), k.stone, Look);
            }
            GameObject water = Piece(c, root, "Water", DiscMesh(0.72f, 16), new Vector3(0f, 0.5f, 0f), Quaternion.identity, k.water, Look);
            water.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // two posts, the roller with the rope, a bucket, a small roof
            for (int s = -1; s <= 1; s += 2)
                Box(c, root, "Well_Post", new Vector3(0.15f, 2.3f, 0.15f), 1, new Vector3(s * 1.02f, 1.15f, 0f), Quaternion.identity, k.timber, Loose);
            Piece(c, root, "Roller", RoundMesh(new[] { -0.98f, 0.98f }, new[] { 0.085f, 0.085f }, 10), new Vector3(0f, 1.72f, 0f), Quaternion.Euler(0f, 0f, 90f), k.timber, Look);
            Piece(c, root, "Rope_Coil", RoundMesh(new[] { -0.16f, 0.16f }, new[] { 0.115f, 0.115f }, 10), new Vector3(0.1f, 1.72f, 0f), Quaternion.Euler(0f, 0f, 90f), k.cut, Look);
            Box(c, root, "Crank", new Vector3(0.03f, 0.3f, 0.03f), 1, new Vector3(1.14f, 1.6f, 0f), Quaternion.identity, k.iron, Look);
            Box(c, root, "Crank_Grip", new Vector3(0.2f, 0.035f, 0.035f), 0, new Vector3(1.24f, 1.46f, 0f), Quaternion.identity, k.iron, Look);
            Box(c, root, "Rope", new Vector3(0.022f, 0.62f, 0.022f), 1, new Vector3(0.1f, 1.33f, 0f), Quaternion.identity, k.cut, Look);
            Piece(c, root, "Bucket", RoundMesh(new[] { 0f, 0.27f }, new[] { 0.12f, 0.16f }, 12), new Vector3(0.1f, 0.76f, 0f), Quaternion.identity, k.planks, Look);
            Piece(c, root, "Bucket_Band", RoundMesh(new[] { 0.2f, 0.24f }, new[] { 0.156f, 0.162f }, 12), new Vector3(0.1f, 0.76f, 0f), Quaternion.identity, k.iron, Look);
            for (int side = -1; side <= 1; side += 2)
            {
                // the +x of the board looks up the roof, toward the ridge in the middle
                Quaternion rot = Quaternion.Euler(0f, side * 90f, 0f) * Quaternion.Euler(0f, 0f, 34f);
                Box(c, root, "Well_Roof", new Vector3(0.95f, 0.07f, 2.6f), 0, new Vector3(0f, 2.44f, side * 0.39f), rot, k.shingles, Loose);
            }
            Box(c, root, "Well_Ridge", new Vector3(2.66f, 0.1f, 0.12f), 0, new Vector3(0f, 2.7f, 0f), Quaternion.identity, k.timber, Look);
        }

        // ------------------------------------------------------------------ fences and things
        // posts with two rails along a line of points
        static void Fence(Ctx c, Transform parent, List<Vector3> pts)
        {
            Kit k = c.kit;
            var root = new GameObject("Fence").transform;
            root.SetParent(parent, false);
            var feet = new List<Vector3>();
            for (int i = 0; i < pts.Count; i++)
            {
                if (i > 0)
                {
                    // extra posts when two points are far apart
                    float d = (pts[i] - pts[i - 1]).magnitude;
                    int extra = Mathf.FloorToInt(d / 2.2f);
                    for (int e = 1; e <= extra; e++) feet.Add(Vector3.Lerp(pts[i - 1], pts[i], e / (float)(extra + 1)));
                }
                feet.Add(pts[i]);
            }
            for (int i = 0; i < feet.Count; i++)
            {
                float hgt = 1.05f + R(c) * 0.2f;
                Box(c, root, "Fence_Post", new Vector3(0.11f, hgt, 0.11f), 1, feet[i] + new Vector3(0f, hgt * 0.5f - 0.05f, 0f),
                    Quaternion.Euler((R(c) - 0.5f) * 7f, R(c) * 40f, (R(c) - 0.5f) * 7f), k.timber, Loose);
                if (i == 0) continue;
                Vector3 a = feet[i - 1], b = feet[i], dir = b - a;
                float len = dir.magnitude;
                dir /= len;
                float yawDeg = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
                for (int r = 0; r < 2; r++)
                {
                    float y = 0.42f + r * 0.4f + (R(c) - 0.5f) * 0.06f;
                    Box(c, root, "Fence_Rail", new Vector3(len + 0.16f, 0.085f, 0.04f), 0, (a + b) * 0.5f + new Vector3(0f, y, 0f) + Vector3.Cross(Vector3.up, dir) * 0.06f,
                        Quaternion.Euler(0f, yawDeg, 0f) * Quaternion.Euler(0f, 0f, (R(c) - 0.5f) * 3.5f), k.planks, Loose);
                }
            }
        }

        static void Barrel(Ctx c, Transform parent, Vector3 pos, float size)
        {
            Kit k = c.kit;
            Mesh body = RoundMesh(new[] { 0f, 0.2f, 0.43f, 0.66f, 0.86f }, new[] { 0.25f, 0.305f, 0.325f, 0.305f, 0.25f }, 14);
            GameObject g = Piece(c, parent, "Barrel", body, pos, Quaternion.Euler(0f, R(c) * 360f, 0f), k.planks, Loose);
            g.transform.localScale = Vector3.one * size;
            Piece(c, g.transform, "Barrel_Top", DiscMesh(0.24f, 14), new Vector3(0f, 0.83f, 0f), Quaternion.identity, k.planks, Look);
            Piece(c, g.transform, "Band", RoundMesh(new[] { 0.13f, 0.18f }, new[] { 0.292f, 0.304f }, 14), Vector3.zero, Quaternion.identity, k.iron, Look);
            Piece(c, g.transform, "Band", RoundMesh(new[] { 0.68f, 0.73f }, new[] { 0.304f, 0.292f }, 14), Vector3.zero, Quaternion.identity, k.iron, Look);
        }

        static void Crate(Ctx c, Transform parent, Vector3 pos, float size, float yaw)
        {
            Kit k = c.kit;
            GameObject g = Box(c, parent, "Crate", new Vector3(size, size, size), 1, pos + new Vector3(0f, size * 0.5f, 0f), Quaternion.Euler(0f, yaw, 0f), k.planks, Loose);
            float e = size * 0.5f - 0.03f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Box(c, g.transform, "Crate_Edge", new Vector3(0.075f, size + 0.02f, 0.075f), 1, new Vector3(sx * e, 0f, sz * e), Quaternion.identity, k.timber, Look);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(c, g.transform, "Crate_Edge", new Vector3(size + 0.02f, 0.075f, 0.075f), 0, new Vector3(0f, e, s * e), Quaternion.identity, k.timber, Look);
                Box(c, g.transform, "Crate_Edge", new Vector3(0.075f, 0.075f, size + 0.02f), 2, new Vector3(s * e, e, 0f), Quaternion.identity, k.timber, Look);
            }
        }

        // firewood: three rows of logs between two stakes; 'yaw' turns the pile
        static void WoodPile(Ctx c, Transform parent, Vector3 pos, float yaw)
        {
            Kit k = c.kit;
            var root = new GameObject("Wood_Pile").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            int[] count = { 6, 5, 4 };
            for (int row = 0; row < 3; row++)
            {
                for (int i = 0; i < count[row]; i++)
                {
                    float r = 0.09f + R(c) * 0.035f, len = 0.8f + R(c) * 0.18f;
                    var at = new Vector3((i - (count[row] - 1) * 0.5f) * 0.235f, 0.11f + row * 0.2f, (R(c) - 0.5f) * 0.08f);
                    GameObject log = Piece(c, root, "Log", RoundMesh(new[] { -len * 0.5f, len * 0.5f }, new[] { r, r }, 9), at, Quaternion.Euler(90f, 0f, R(c) * 90f), k.timber, Loose);
                    Piece(c, log.transform, "Log_End", DiscMesh(r, 9), new Vector3(0f, len * 0.5f + 0.002f, 0f), Quaternion.identity, k.cut, Look);
                    Piece(c, log.transform, "Log_End", DiscMesh(r, 9), new Vector3(0f, -len * 0.5f - 0.002f, 0f), Quaternion.Euler(180f, 0f, 0f), k.cut, Look);
                }
            }
            for (int s = -1; s <= 1; s += 2)
                Box(c, root, "Stake", new Vector3(0.08f, 0.85f, 0.08f), 1, new Vector3(s * 0.8f, 0.42f, 0f), Quaternion.Euler(0f, 0f, s * -4f), k.timber, Look);
        }

        static void Bench(Ctx c, Transform parent, Vector3 pos, float yaw)
        {
            Kit k = c.kit;
            GameObject seat = Box(c, parent, "Bench", new Vector3(1.5f, 0.07f, 0.34f), 0, pos + new Vector3(0f, 0.45f, 0f), Quaternion.Euler(0f, yaw, 0f), k.planks, Loose);
            for (int s = -1; s <= 1; s += 2)
                Box(c, seat.transform, "Bench_Leg", new Vector3(0.09f, 0.42f, 0.3f), 1, new Vector3(s * 0.58f, -0.24f, 0f), Quaternion.identity, k.timber, Look);
        }
    }
}
