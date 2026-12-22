// QRDamage.cs - what an earthquake does to the inside of the school (used by the builders of Act 1 and Act 2):
// heaps of broken concrete (the scanned heap from Quixel Megascans plus loose pieces and steel bars),
// holes in the ceiling with hanging panels, bent rails and loose cables, a broken water pipe that drips,
// cracks and fallen plaster on the walls, dust, puddles.
// Nothing here has a collider unless it is asked for: it never blocks the way out.
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using B = QuakeReadyBuilder;

namespace QuakeReady
{
    public static class QRDamage
    {
        static QRScans scans;
        static Material concrete, tile, rail, crackA, crackB, peelA, peelB, hole, stain, dust, puddle, cableDark, cableRed, cableYellow, pipe, rust, rubble;
        static Material grime, streaks, peelC, peelD, floorDirt, brick;
        static System.Random rnd;
        static int meshes;

        static float R() { return (float)rnd.NextDouble(); }
        static float R(float a, float b) { return a + (b - a) * (float)rnd.NextDouble(); }

        // Makes the materials and an empty object that will hold the damage.
        public static Transform Begin(Transform parent, QRScans s, string name, int seed)
        {
            scans = s;
            rnd = new System.Random(seed);
            concrete = B.Mat("Dmg_Concrete", new Color(0.8f, 0.79f, 0.77f), 0.04f);
            if (s != null && s.concrete != null)
            {
                B.Textured(concrete, s.concrete, 1.2f);
                Relief(concrete, s.concreteN);
            }
            tile = B.Mat("Dmg_Ceiling_Tile", new Color(0.9f, 0.9f, 0.88f), 0.03f);
            if (s != null && s.ceilingTile != null) B.Textured(tile, s.ceilingTile, 0.6f);
            rail = B.Mat("Dmg_Ceiling_Rail", new Color(0.82f, 0.83f, 0.84f), 0.5f);
            crackA = s != null ? Cutout("Dmg_Crack_A", s.crackA, Color.white) : null;
            crackB = s != null ? Cutout("Dmg_Crack_B", s.crackB, Color.white) : null;
            peelA = s != null ? Cutout("Dmg_Peel_A", s.peelA, Color.white) : null;
            peelB = s != null ? Cutout("Dmg_Peel_B", s.peelB, Color.white) : null;
            hole = s != null ? Cutout("Dmg_Ceiling_Hole", s.peelB, new Color(0.3f, 0.3f, 0.33f)) : null;
            stain = s != null ? Blend("Dmg_Stain", s.stain, new Color(1f, 1f, 1f, 0.5f), 0.05f) : null;
            dust = s != null ? Blend("Dmg_Dust", s.dust, new Color(1f, 1f, 1f, 0.85f), 0.02f) : null;
            puddle = s != null ? Blend("Dmg_Puddle", s.stain, new Color(0.25f, 0.3f, 0.32f, 0.8f), 0.97f) : null;
            grime = s != null ? Blend("Dmg_Grime", s.grime, new Color(1f, 1f, 1f, 0.9f), 0.02f) : null;
            streaks = s != null ? Blend("Dmg_Streaks", s.streaks, new Color(1f, 1f, 1f, 0.85f), 0.02f) : null;
            floorDirt = s != null ? Blend("Dmg_Floor_Dirt", s.floorDirt, new Color(1f, 1f, 1f, 0.9f), 0.02f) : null;
            peelC = s != null ? Cutout("Dmg_Peel_C", s.peelC, Color.white) : null;
            peelD = s != null ? Cutout("Dmg_Peel_D", s.peelD, Color.white) : null;
            brick = B.Mat("Dmg_Brick", new Color(0.46f, 0.27f, 0.21f), 0.03f);
            cableDark = B.Mat("Dmg_Cable_Black", new Color(0.05f, 0.05f, 0.06f), 0.3f);
            cableRed = B.Mat("Dmg_Cable_Red", new Color(0.55f, 0.08f, 0.06f), 0.3f);
            cableYellow = B.Mat("Dmg_Cable_Yellow", new Color(0.75f, 0.6f, 0.1f), 0.3f);
            pipe = B.Mat("Dmg_Pipe", new Color(0.42f, 0.47f, 0.45f), 0.45f);
            rust = B.Mat("Dmg_Rust", new Color(0.32f, 0.17f, 0.1f), 0.15f);
            rubble = B.Mat("Dmg_Rubble_Scan", Color.white, 0.05f);
            if (s != null && s.rubbleTex != null)
            {
                rubble.mainTexture = s.rubbleTex;
                Relief(rubble, s.rubbleNormal);
                EditorUtility.SetDirty(rubble);
            }
            return B.Group(name, parent).transform;
        }

        static void Relief(Material m, Texture2D normal)
        {
            if (normal == null || !m.HasProperty("_BumpMap")) return;
            m.SetTexture("_BumpMap", normal);
            m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
        }

        // a lit material whose clear parts are cut away (cracks, fallen plaster)
        static Material Cutout(string name, Texture2D tex, Color tint)
        {
            if (tex == null) return null;
            Material m = B.Mat(name, tint, 0.02f);
            m.mainTexture = tex;
            m.mainTextureScale = Vector2.one;
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.3f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            EditorUtility.SetDirty(m);
            return m;
        }

        // a lit material with soft clear parts (stains, dust, water)
        static Material Blend(string name, Texture2D tex, Color tint, float smooth)
        {
            if (tex == null) return null;
            Material m = B.Mat(name, tint, smooth);
            m.mainTexture = tex;
            m.mainTextureScale = Vector2.one;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- flat pictures on walls, floors, ceilings
        static GameObject Quad(Transform root, string name, Vector3 pos, Quaternion rot, float w, float h, Material m)
        {
            if (m == null) return null;
            GameObject g = B.Prim(PrimitiveType.Quad, name, root, pos, rot, new Vector3(w, h, 1f), m, false);
            var r = g.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            return g;
        }

        // on a wall: 'normal' looks from the wall into the room
        static GameObject OnWall(Transform root, string name, Vector3 at, Vector3 normal, float w, float h, float roll, Material m)
        {
            // (a slightly different distance every time, so two pictures on the same place do not flicker)
            return Quad(root, name, at + normal * (0.014f + R() * 0.004f), Quaternion.LookRotation(-normal, Vector3.up) * Quaternion.Euler(0f, 0f, roll), w, h, m);
        }

        static GameObject OnFloor(Transform root, string name, Vector3 at, float w, float h, float turn, Material m)
        {
            return Quad(root, name, at + Vector3.up * 0.007f, Quaternion.Euler(90f, turn, 0f), w, h, m);
        }

        static GameObject OnCeiling(Transform root, string name, Vector3 at, float w, float h, float turn, Material m)
        {
            return Quad(root, name, at - Vector3.up * 0.012f, Quaternion.Euler(-90f, turn, 0f), w, h, m);
        }

        // a crack in a wall (and sometimes a dirty streak under it)
        public static void Crack(Transform root, Vector3 at, Vector3 normal, float size)
        {
            OnWall(root, "Crack", at, normal, size, size, R(0f, 360f), R() < 0.5f ? crackA : crackB);
            if (R() < 0.45f) OnWall(root, "Streak", at - Vector3.up * size * 0.35f + normal * 0.004f, normal, size * 0.5f, size * 0.9f, 0f, stain);
        }

        public static void FloorCrack(Transform root, Vector3 at, float size)
        {
            OnFloor(root, "Floor_Crack", at, size, size, R(0f, 360f), R() < 0.5f ? crackA : crackB);
        }

        public static void CeilingCrack(Transform root, Vector3 at, float size)
        {
            OnCeiling(root, "Ceiling_Crack", at, size, size, R(0f, 360f), R() < 0.5f ? crackA : crackB);
        }

        // plaster that fell off a wall (the bricks show), with a few pieces on the floor under it
        public static void Peel(Transform root, Vector3 at, Vector3 normal, float size, float floorY)
        {
            OnWall(root, "Fallen_Plaster", at, normal, size, size, R(-25f, 25f), R() < 0.5f ? peelA : peelB);
            if (floorY > -900f)
            {
                Vector3 foot = new Vector3(at.x, floorY, at.z) + normal * 0.3f;
                OnFloor(root, "Dust", foot, size * 1.1f, size * 0.8f, R(0f, 360f), dust);
                Chunks(root, foot, size * 0.4f, 4, 0.05f, 0.13f);
            }
        }

        // A big place where the plaster came down (the bricks show): 'w' x 'h' metres, pieces of plaster and brick under it.
        public static void BigPeel(Transform root, Vector3 at, Vector3 normal, float w, float h, float floorY)
        {
            Transform g = B.Group("Fallen_Plaster", root).transform;
            OnWall(g, "Bare_Wall", at, normal, w, h, R(-8f, 8f), R() < 0.5f ? peelC : peelD);
            if (floorY < -900f) return;
            Vector3 foot = new Vector3(at.x, floorY, at.z) + normal * 0.35f;
            OnFloor(g, "Dust", foot, w * 1.1f, 1.3f, Mathf.Atan2(normal.x, normal.z) * Mathf.Rad2Deg, dust);
            Chunks(g, foot, w * 0.35f, 9, 0.05f, 0.16f);
            for (int i = 0; i < 6; i++)
                B.Box("Brick", g, foot + new Vector3(R(-0.4f, 0.4f) * w, 0.035f, R(-0.3f, 0.3f)), new Vector3(0.2f, 0.06f, 0.095f), brick, false, Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f)));
        }

        // The painted lower part of a wall from a to b (two points on the floor, on the face of the wall); 'normal' looks into the room.
        // This is not damage: it is there from the start. A rail on top, a dark board at the floor.
        public static void Dado(Transform parent, Vector3 a, Vector3 b, Vector3 normal)
        {
            const float height = 1.2f;
            Material band = B.Mat("Wall_Dado", new Color(1.08f, 1.08f, 1.08f), 0.3f);
            Material railM = B.Mat("Wall_Dado_Rail", new Color(0.24f, 0.36f, 0.32f), 0.35f);
            Material baseM = B.Mat("Baseboard", new Color(0.3f, 0.28f, 0.27f), 0.3f);
            float len = (b - a).magnitude;
            if (len < 0.05f) return;
            Vector3 mid = (a + b) * 0.5f;
            bool alongZ = Mathf.Abs(b.z - a.z) > Mathf.Abs(b.x - a.x);
            B.Box("Dado", parent, mid + normal * 0.008f + Vector3.up * (height * 0.5f), alongZ ? new Vector3(0.016f, height, len) : new Vector3(len, height, 0.016f), band, false);
            B.Box("Dado_Rail", parent, mid + normal * 0.014f + Vector3.up * (height + 0.02f), alongZ ? new Vector3(0.028f, 0.04f, len) : new Vector3(len, 0.04f, 0.028f), railM, false);
            B.Box("Baseboard", parent, mid + normal * 0.014f + Vector3.up * 0.05f, alongZ ? new Vector3(0.028f, 0.1f, len) : new Vector3(len, 0.1f, 0.028f), baseM, false);
        }

        // Dirt along the foot of a wall from a to b, and here and there brown streaks of water that ran down from the ceiling.
        public static void Grime(Transform root, Vector3 a, Vector3 b, Vector3 normal, float ceilY, float streakChance)
        {
            float len = (b - a).magnitude;
            if (len < 0.3f || grime == null) return;
            Transform g = B.Group("Wall_Dirt", root).transform;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 2.2f));
            float w = len / n;
            Vector3 dir = (b - a) / len;
            Quaternion rot = Quaternion.LookRotation(-normal, Vector3.up);
            for (int i = 0; i < n; i++)
            {
                Vector3 foot = a + dir * (w * (i + 0.5f));
                Quad(g, "Foot_Dirt", foot + Vector3.up * 0.3f + normal * 0.031f, rot, w, 0.6f, grime);
                if (R() >= streakChance) continue;
                float h = R(1.1f, 2f);
                Quad(g, "Water_Streaks", new Vector3(foot.x, ceilY - h * 0.5f, foot.z) + normal * (0.0185f + R() * 0.002f), rot, w, h, streaks);
            }
        }

        // dust and grit over a whole floor (x0..x1, z0..z1)
        public static void FloorDirt(Transform root, float x0, float x1, float z0, float z1, float y)
        {
            if (floorDirt == null) return;
            Transform g = B.Group("Floor_Dirt", root).transform;
            int nx = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 3f)), nz = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / 3f));
            float wx = (x1 - x0) / nx, wz = (z1 - z0) / nz;
            for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                    Quad(g, "Dirt", new Vector3(x0 + wx * (ix + 0.5f), y + 0.004f, z0 + wz * (iz + 0.5f)), Quaternion.Euler(90f, ((ix + iz) % 4) * 90f, 0f), ((ix + iz) % 2 == 0) ? wx : wz, ((ix + iz) % 2 == 0) ? wz : wx, floorDirt);
        }

        public static void Puddle(Transform root, Vector3 at, float size)
        {
            OnFloor(root, "Puddle", at, size, size * R(0.7f, 1f), R(0f, 360f), puddle);
        }

        public static void Stain(Transform root, Vector3 at, float size)
        {
            OnFloor(root, "Dirt", at, size, size, R(0f, 360f), stain);
        }

        // ---------------------------------------------------------------- loose pieces
        static void Chunks(Transform root, Vector3 at, float spread, int count, float min, float max)
        {
            for (int i = 0; i < count; i++)
            {
                float s = R(min, max);
                var size = new Vector3(s * R(0.8f, 1.6f), s * R(0.4f, 0.9f), s * R(0.7f, 1.3f));
                Vector3 p = at + new Vector3(R(-spread, spread), size.y * 0.4f, R(-spread, spread));
                B.Box("Chunk", root, p, size, concrete, false, Quaternion.Euler(R(-25f, 25f), R(0f, 360f), R(-25f, 25f)));
            }
        }

        static GameObject Tube(Transform root, string name, List<Vector3> pts, float radius, Material m, int sides)
        {
            var b = new QRNature.Buf();
            var rr = new List<float>();
            for (int i = 0; i < pts.Count; i++) rr.Add(radius);
            QRNature.Tube(b, pts, rr, sides, 1f, Color.white);
            Mesh mesh = b.ToMesh("Dmg_Tube_" + meshes++);
            mesh.RecalculateTangents();
            var g = new GameObject(name);
            g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            if (radius < 0.02f) r.shadowCastingMode = ShadowCastingMode.Off;
            return g;
        }

        // a curve from a to b that hangs down by 'sag' in the middle
        static List<Vector3> Hang(Vector3 a, Vector3 b, float sag, int n)
        {
            var pts = new List<Vector3>();
            Vector3 mid = (a + b) * 0.5f - Vector3.up * sag * 2f + new Vector3(R(-0.1f, 0.1f), 0f, R(-0.1f, 0.1f));
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                pts.Add((1f - t) * (1f - t) * a + 2f * t * (1f - t) * mid + t * t * b);
            }
            return pts;
        }

        static Material Cable() { float k = R(); return k < 0.6f ? cableDark : (k < 0.8f ? cableRed : cableYellow); }

        // A heap of broken concrete on the floor at 'at'. 'size' = how long it is (metres). solid = you cannot walk through it.
        public static void Heap(Transform root, Vector3 at, float size, float turn, bool solid)
        {
            Transform g = B.Group("Rubble_Heap", root).transform;
            g.localPosition = at;
            g.localRotation = Quaternion.Euler(0f, turn, 0f);
            OnFloor(g, "Dust", Vector3.zero, size * 1.9f, size * 1.5f, R(0f, 360f), dust);
            if (scans != null && scans.Has(QRScans.Rubble))
            {
                // the scanned heap, two times across each other so it is higher in the middle
                for (int k = 0; k < 2; k++)
                {
                    Mesh mesh = scans.rubble[k % scans.rubble.Length];
                    Bounds mb = mesh.bounds;
                    float s = size / Mathf.Max(mb.size.x, mb.size.z) * (k == 0 ? 1f : 0.72f);
                    var heap = new GameObject("Scanned_Rubble");
                    heap.transform.SetParent(g, false);
                    Quaternion rot = Quaternion.Euler(0f, k * 78f + R(-15f, 15f), 0f);
                    heap.transform.localRotation = rot;
                    heap.transform.localScale = new Vector3(s, s * (k == 0 ? 1.7f : 2.3f), s);
                    heap.transform.localPosition = -(rot * new Vector3(mb.center.x * s, mb.min.y * s, mb.center.z * s)) + new Vector3(0f, -0.01f, 0f);
                    heap.AddComponent<MeshFilter>().sharedMesh = mesh;
                    heap.AddComponent<MeshRenderer>().sharedMaterial = rubble;
                }
            }
            // big pieces of the slab, small pieces around them
            int big = Mathf.RoundToInt(3f + size * 2f);
            for (int i = 0; i < big; i++)
            {
                var sz = new Vector3(R(0.18f, 0.5f), R(0.07f, 0.16f), R(0.16f, 0.42f)) * Mathf.Min(1.3f, 0.6f + size * 0.3f);
                Vector3 p = new Vector3(R(-0.34f, 0.34f) * size, R(0.05f, 0.1f + size * 0.12f), R(-0.22f, 0.22f) * size);
                B.Box("Slab_Piece", g, p, sz, concrete, false, Quaternion.Euler(R(-38f, 38f), R(0f, 360f), R(-30f, 30f)));
            }
            Chunks(g, Vector3.zero, size * 0.6f, Mathf.RoundToInt(6f + size * 5f), 0.04f, 0.12f);
            // steel bars that stick out, broken ceiling panels on top
            for (int i = 0; i < 2 + (int)size; i++)
            {
                Vector3 foot = new Vector3(R(-0.3f, 0.3f) * size, 0.05f, R(-0.2f, 0.2f) * size);
                Vector3 tip = foot + new Vector3(R(-0.5f, 0.5f), R(0.25f, 0.7f), R(-0.5f, 0.5f));
                Tube(g, "Steel_Bar", new List<Vector3> { foot, Vector3.Lerp(foot, tip, 0.55f) + new Vector3(R(-0.06f, 0.06f), 0.03f, R(-0.06f, 0.06f)), tip }, 0.008f, rust, 5);
            }
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = new Vector3(R(-0.3f, 0.3f) * size, R(0.1f, 0.2f) + size * 0.06f, R(-0.2f, 0.2f) * size);
                B.Box("Broken_Panel", g, p, new Vector3(R(0.3f, 0.6f), 0.02f, R(0.25f, 0.6f)), tile, false, Quaternion.Euler(R(-24f, 24f), R(0f, 360f), R(-24f, 24f)));
            }
            if (solid)
            {
                var bc = g.gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.2f, 0f);
                bc.size = new Vector3(size * 0.9f, 0.4f, size * 0.55f);
            }
        }

        // a slab of the floor above that came down and leans on the heap / the wall
        public static void FallenSlab(Transform root, Vector3 at, Vector3 size, Quaternion rot)
        {
            GameObject slab = B.Box("Fallen_Slab", root, at, size, concrete, true, rot);
            for (int i = 0; i < 4; i++)
            {
                Vector3 foot = at + rot * new Vector3(size.x * 0.5f, R(-0.3f, 0.3f) * size.y, R(-0.4f, 0.4f) * size.z);
                Vector3 tip = foot + rot * new Vector3(R(0.2f, 0.5f), R(-0.1f, 0.25f), R(-0.12f, 0.12f));
                Tube(root, "Steel_Bar", new List<Vector3> { foot, (foot + tip) * 0.5f + Vector3.up * 0.03f, tip }, 0.009f, rust, 5);
            }
            slab.name = "Fallen_Slab";
        }

        // A hole in the ceiling at 'at' (a point on the underside of the ceiling), sx by sz metres:
        // the dark space above, bent rails, panels that hang down, loose cables, and the fallen panels on the floor.
        // floorY = the height of the floor under it; below -900 = nothing on the floor (a room with furniture).
        public static void CeilingHole(Transform root, Vector3 at, float sx, float sz, float floorY, bool waterPipe)
        {
            Transform g = B.Group("Ceiling_Hole", root).transform;
            g.localPosition = at;
            float turn = R(0f, 360f);
            OnCeiling(g, "Hole", Vector3.zero, sx * 1.45f, sz * 1.45f, turn, hole);

            // rails of the ceiling grid: two still across the hole, two bent down
            for (int i = 0; i < 2; i++)
            {
                bool alongX = i == 0;
                float off = R(-0.25f, 0.25f) * (alongX ? sz : sx);
                B.Box("Rail", g, new Vector3(alongX ? 0f : off, -0.02f, alongX ? off : 0f), new Vector3(alongX ? sx * 1.1f : 0.028f, 0.03f, alongX ? 0.028f : sz * 1.1f), rail, false);
            }
            for (int i = 0; i < 2; i++)
            {
                float yaw = R(0f, 360f), droop = R(25f, 65f), len = R(0.7f, 1.3f);
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, -droop);
                Vector3 from = new Vector3(R(-0.35f, 0.35f) * sx, -0.02f, R(-0.35f, 0.35f) * sz);
                B.Box("Bent_Rail", g, from + rot * new Vector3(len * 0.5f, 0f, 0f), new Vector3(len, 0.03f, 0.028f), rail, false, rot);
            }
            // panels that still hang on one edge
            int hanging = 2 + (sx * sz > 1.6f ? 1 : 0);
            for (int i = 0; i < hanging; i++)
            {
                float a = (i + R(0f, 0.6f)) / hanging * Mathf.PI * 2f;
                var edge = new Vector3(Mathf.Cos(a) * sx * 0.5f, -0.015f, Mathf.Sin(a) * sz * 0.5f);
                float yaw = Mathf.Atan2(edge.z, -edge.x) * Mathf.Rad2Deg + R(-25f, 25f);     // it hangs toward the middle of the hole
                float droop = R(38f, 86f);
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(R(-14f, 14f), 0f, -droop);
                bool half = R() < 0.35f;
                var size = new Vector3(half ? 0.34f : 0.6f, 0.02f, 0.6f);
                B.Box("Hanging_Panel", g, edge + rot * new Vector3(size.x * 0.5f, 0f, 0f), size, tile, false, rot);
            }
            // loose cables: some hang straight down, one hangs in a bow
            int cables = 3 + (int)(sx * sz);
            for (int i = 0; i < cables; i++)
            {
                Vector3 top = new Vector3(R(-0.4f, 0.4f) * sx, 0.01f, R(-0.4f, 0.4f) * sz);
                float len = R(0.5f, 1.45f);
                Vector3 end = top + new Vector3(R(-0.3f, 0.3f), -len, R(-0.3f, 0.3f));
                var pts = new List<Vector3>();
                Vector3 bow = (top + end) * 0.5f + new Vector3(R(-0.22f, 0.22f), 0f, R(-0.22f, 0.22f));
                for (int k = 0; k <= 7; k++)
                {
                    float t = k / 7f;
                    pts.Add((1f - t) * (1f - t) * top + 2f * t * (1f - t) * bow + t * t * end);
                }
                Tube(g, "Loose_Cable", pts, R(0.006f, 0.013f), Cable(), 5);
            }
            Vector3 c0 = new Vector3(-sx * 0.42f, 0f, R(-0.3f, 0.3f) * sz), c1 = new Vector3(sx * 0.42f, 0f, R(-0.3f, 0.3f) * sz);
            Tube(g, "Cable_Bow", Hang(c0, c1, R(0.25f, 0.55f), 9), 0.011f, cableDark, 5);

            if (waterPipe)
            {
                // a water pipe broke: one half still hangs from its clamp, water runs out
                Vector3 p0 = new Vector3(-sx * 0.75f, 0.03f, sz * 0.2f), p1 = new Vector3(-sx * 0.1f, -0.02f, sz * 0.2f), p2 = new Vector3(sx * 0.4f, -0.75f, sz * 0.1f);
                Tube(g, "Water_Pipe", new List<Vector3> { p0, p1, Vector3.Lerp(p1, p2, 0.5f) + Vector3.up * 0.05f, p2 }, 0.045f, pipe, 8);
                Tube(g, "Water_Pipe_End", new List<Vector3> { new Vector3(sx * 0.55f, 0.02f, sz * 0.2f), new Vector3(sx * 0.9f, 0.03f, sz * 0.2f) }, 0.045f, pipe, 8);
                Tube(g, "Pipe_Clamp", new List<Vector3> { p1 + Vector3.up * 0.08f, p1 - Vector3.up * 0.005f }, 0.012f, rust, 5);
                ParticleSystem drip = B.Particles("Drip", g, p2, new Vector3(0.05f, 0.02f, 0.05f), new Color(0.75f, 0.85f, 0.95f, 0.8f), 14f, 0.66f, 0.035f, 0.2f, 1.2f, true);
                var main = drip.main;
                main.maxParticles = 40;
                if (floorY > -900f) Puddle(root, new Vector3(at.x + p2.x, floorY, at.z + p2.z), 1.5f);
            }

            if (floorY < -900f) return;
            // what fell down
            var floor = new Vector3(at.x, floorY, at.z);
            OnFloor(root, "Dust", floor, sx * 2.1f, sz * 2.1f, R(0f, 360f), dust);
            for (int i = 0; i < 3; i++)
            {
                bool half = R() < 0.5f;
                Vector3 p = floor + new Vector3(R(-0.5f, 0.5f) * sx, R(0.02f, 0.07f), R(-0.5f, 0.5f) * sz);
                B.Box("Fallen_Panel", root, p, new Vector3(half ? 0.3f : 0.6f, 0.02f, 0.6f), tile, false, Quaternion.Euler(R(-9f, 9f), R(0f, 360f), R(-9f, 9f)));
            }
            Chunks(root, floor, Mathf.Max(sx, sz) * 0.55f, 7, 0.03f, 0.1f);
        }

        // a cable that came loose from the wall / ceiling and hangs between two points
        public static void LooseCable(Transform root, Vector3 a, Vector3 b, float sag)
        {
            Tube(root, "Loose_Cable", Hang(a, b, sag, 10), 0.012f, cableDark, 5);
        }
    }
}
#endif
