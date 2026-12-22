using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuakeReady
{
    // The look of the spells of Act 3: rune circles, flames with a body, the billows of an explosion, the stream from the staff,
    // lightning, and what a great spell does to the whole picture. Everything is drawn by shaders (folder Shaders, QRMagic.hlsl).
    // The techniques follow the open-source web game "Small Magic" by @blendi (MIT licence, https://patch.gg/play/blendi/small-magic),
    // rewritten here for Unity. A piece whose shader is missing is simply left out.
    public static class QRMagic
    {
        public static Material sigilBase, billowBase, fireballBase, tongueBase, discBase, lensBase, streamBase, funnelBase, lidBase, strikeBase, screenBase;
        public static bool picture;         // true: the camera keeps a copy of its picture (the black hole can bend it)

        static readonly int TwistId = Shader.PropertyToID("_QRTwist"), HoleId = Shader.PropertyToID("_QRHole");

        // the white-hot colours of fire and of light (brighter than white: the bloom effect makes them glow)
        public static readonly Vector4 White = new Vector4(3.4f, 3f, 2.5f, 1f);

        public static bool Has(Material m)
        {
            return m != null && m.shader != null && m.shader.isSupported && m.shader.name.StartsWith("QuakeReady/");
        }

        public static Vector4 Hdr(Color c, float bright) { return new Vector4(c.r * bright, c.g * bright, c.b * bright, 1f); }

        public static void Reset()
        {
            Shader.SetGlobalVector(TwistId, Vector4.zero);
            Shader.SetGlobalVector(HoleId, Vector4.zero);
            tongueMat = null;
        }

        // every fire leans toward a whirlwind / a black hole (strength 0 = none)
        public static void SetTwist(Vector3 foot, float radius, float strength) { Shader.SetGlobalVector(TwistId, new Vector4(foot.x, foot.z, radius, strength)); }
        public static void SetHole(Vector3 centre, float strength) { Shader.SetGlobalVector(HoleId, new Vector4(centre.x, centre.y, centre.z, strength)); }

        // ask the render pipeline to keep a copy of the picture. Done by name, so nothing breaks in a project without URP.
        public static void WantPicture()
        {
            picture = false;
            try
            {
                RenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline;
                if (asset == null) return;
                System.Type t = asset.GetType();
                System.Reflection.PropertyInfo p = t.GetProperty("supportsCameraOpaqueTexture");
                if (p == null) return;
                if (p.CanWrite) p.SetValue(asset, true, null);
                picture = (bool)p.GetValue(asset, null);
                System.Reflection.PropertyInfo d = t.GetProperty("opaqueDownsampling");
                if (d != null && d.CanWrite) d.SetValue(asset, System.Enum.ToObject(d.PropertyType, 0), null);
            }
            catch (System.Exception) { picture = false; }
        }

        // ------------------------------------------------------------------ meshes
        static Mesh quad, card, full, ribbon, billowBig, billowSmall;
        static Mesh[] tongues;

        // a flat square of 1 x 1 m with one side (UV 0-1)
        public static Mesh Quad
        {
            get
            {
                if (quad != null) return quad;
                quad = new Mesh();
                quad.name = "QR_Magic_Quad";
                quad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
                quad.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
                quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                quad.bounds = new Bounds(Vector3.zero, new Vector3(13f, 13f, 13f));
                return quad;
            }
        }

        // a card that the shader stands up in front of the eye (x -1..1, y 0..1)
        public static Mesh Card
        {
            get
            {
                if (card != null) return card;
                card = new Mesh();
                card.name = "QR_Magic_Card";
                card.vertices = new[] { new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f) };
                card.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                card.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
                return card;
            }
        }

        // a sheet over the whole screen (x and y -1..1)
        public static Mesh Full
        {
            get
            {
                if (full != null) return full;
                full = new Mesh();
                full.name = "QR_Magic_Full";
                full.vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f) };
                full.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                full.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
                return full;
            }
        }

        // a ribbon of 32 pieces (x 0..1 along it, y -1 / 1 across it)
        public static Mesh Ribbon
        {
            get
            {
                if (ribbon != null) return ribbon;
                const int seg = 32;
                var v = new Vector3[(seg + 1) * 2];
                var t = new int[seg * 6];
                for (int i = 0; i <= seg; i++)
                {
                    v[i * 2] = new Vector3(i / (float)seg, -1f, 0f);
                    v[i * 2 + 1] = new Vector3(i / (float)seg, 1f, 0f);
                }
                for (int i = 0; i < seg; i++)
                {
                    int a = i * 2;
                    t[i * 6] = a; t[i * 6 + 1] = a + 1; t[i * 6 + 2] = a + 2;
                    t[i * 6 + 3] = a + 1; t[i * 6 + 4] = a + 3; t[i * 6 + 5] = a + 2;
                }
                ribbon = new Mesh();
                ribbon.name = "QR_Magic_Ribbon";
                ribbon.vertices = v;
                ribbon.triangles = t;
                ribbon.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
                return ribbon;
            }
        }

        // a ball made of triangles of the same size
        static void Icosphere(int level, List<Vector3> v, List<int> t)
        {
            float f = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var start = new[]
            {
                new Vector3(-1f, f, 0f), new Vector3(1f, f, 0f), new Vector3(-1f, -f, 0f), new Vector3(1f, -f, 0f),
                new Vector3(0f, -1f, f), new Vector3(0f, 1f, f), new Vector3(0f, -1f, -f), new Vector3(0f, 1f, -f),
                new Vector3(f, 0f, -1f), new Vector3(f, 0f, 1f), new Vector3(-f, 0f, -1f), new Vector3(-f, 0f, 1f),
            };
            for (int i = 0; i < start.Length; i++) v.Add(start[i].normalized);
            t.AddRange(new[] { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                               3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 });
            var middle = new Dictionary<long, int>();
            for (int l = 0; l < level; l++)
            {
                var next = new List<int>(t.Count * 4);
                for (int i = 0; i < t.Count; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2];
                    int ab = Middle(a, b, v, middle), bc = Middle(b, c, v, middle), ca = Middle(c, a, v, middle);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                t.Clear();
                t.AddRange(next);
            }
        }

        static int Middle(int a, int b, List<Vector3> v, Dictionary<long, int> middle)
        {
            long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
            int at;
            if (middle.TryGetValue(key, out at)) return at;
            v.Add(((v[a] + v[b]) * 0.5f).normalized);
            middle[key] = v.Count - 1;
            return v.Count - 1;
        }

        // all the billows of one explosion in one mesh: a cluster about its top (the cap), a column under it (the stem),
        // a ring along the ground (the skirt). Each ball carries its own numbers in the two UV sets.
        static Mesh BillowMesh(int cap, int stem, int skirt, int level)
        {
            var ball = new List<Vector3>();
            var tris = new List<int>();
            Icosphere(level, ball, tris);
            int n = cap + stem + skirt;
            var v = new List<Vector3>(n * ball.Count);
            var a = new List<Vector4>(n * ball.Count);
            var b = new List<Vector4>(n * ball.Count);
            var t = new List<int>(n * tris.Count);
            for (int i = 0; i < n; i++)
            {
                int kind = i < cap ? 0 : (i < cap + stem ? 1 : 2);
                float ang = Random.value * Mathf.PI * 2f;
                Vector4 A, B;
                if (kind == 0)
                {
                    float y = -0.3f + 1.3f * Random.value, h = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Min(1f, y) * Mathf.Min(1f, y)));
                    A = new Vector4(Mathf.Cos(ang) * h, y, Mathf.Sin(ang) * h, 0f);
                    B = new Vector4(0.26f + 0.17f * Random.value, 0.34f * Random.value, Random.value, Random.value);
                }
                else if (kind == 1)
                {
                    A = new Vector4(Random.value * 2f - 1f, 0f, Random.value * 2f - 1f, 1f);
                    B = new Vector4(0.15f + 0.09f * Random.value, 0.05f + 0.25f * Random.value, Random.value, 0.06f + 0.78f * ((i - cap) / (float)stem));
                }
                else
                {
                    A = new Vector4(Mathf.Cos(ang), 0f, Mathf.Sin(ang), 2f);
                    B = new Vector4(0.11f + 0.1f * Random.value, 0.24f * Random.value, Random.value, Random.value);
                }
                int first = v.Count;
                for (int k = 0; k < ball.Count; k++)
                {
                    v.Add(ball[k]);
                    a.Add(A);
                    b.Add(B);
                }
                for (int k = 0; k < tris.Count; k++) t.Add(first + tris[k]);
            }
            var m = new Mesh();
            m.name = "QR_Billows";
            m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetUVs(0, a);
            m.SetUVs(1, b);
            m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
            return m;
        }

        // a group of flames: each a tube of 14 rings that the shader shapes and moves
        static Mesh TongueMesh(int count)
        {
            const int rings = 14, sides = 10;
            var v = new List<Vector3>();
            var a = new List<Vector4>();
            var b = new List<Vector4>();
            var t = new List<int>();
            for (int j = 0; j < count; j++)
            {
                float h1 = Random.value, h2 = Random.value, h3 = Random.value;
                // the first one stands in the middle and is the tallest
                var A = new Vector4(h1 * 7.3f + h2 + j, j == 0 ? 1f : 0.5f + 0.5f * Random.value, 0.12f + 0.16f * h3 * h3 + (j == 0 ? 0.06f : 0f), 0f);
                var B = j == 0 ? new Vector4(0f, 0.08f, 0f, 0f) : new Vector4((h1 - 0.5f) * 1.5f, 0.05f + 0.1f * h3, (h2 - 0.5f) * 1.5f, 0f);
                int first = v.Count;
                for (int i = 0; i <= rings; i++)
                {
                    for (int s = 0; s < sides; s++)
                    {
                        float ang = s / (float)sides * Mathf.PI * 2f;
                        v.Add(new Vector3(Mathf.Cos(ang), i / (float)rings, Mathf.Sin(ang)));
                        a.Add(A);
                        b.Add(B);
                    }
                }
                for (int i = 0; i < rings; i++)
                {
                    for (int s = 0; s < sides; s++)
                    {
                        int p = first + i * sides + s, q = first + i * sides + (s + 1) % sides;
                        t.Add(p); t.Add(q); t.Add(q + sides);
                        t.Add(p); t.Add(q + sides); t.Add(p + sides);
                    }
                }
            }
            var m = new Mesh();
            m.name = "QR_Tongues";
            m.SetVertices(v);
            m.SetUVs(0, a);
            m.SetUVs(1, b);
            m.SetTriangles(t, 0);
            m.bounds = new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(5f, 2.2f, 5f));
            return m;
        }

        // ------------------------------------------------------------------ the runes
        static Texture2D runes;

        // 32 signs (8 x 4), each made of a few straight strokes; made up here, they mean nothing
        public static Texture2D Runes
        {
            get
            {
                if (runes != null) return runes;
                const int cell = 64, w = cell * 8, h = cell * 4;
                var px = new Color32[w * h];
                var rnd = new System.Random(11);
                var from = new List<Vector2>();
                var to = new List<Vector2>();
                for (int g = 0; g < 32; g++)
                {
                    from.Clear();
                    to.Clear();
                    if (rnd.NextDouble() < 0.8)
                    {
                        int ix = rnd.Next(3);
                        from.Add(Knot(ix, 0));
                        to.Add(Knot(ix, 4));
                    }
                    int strokes = 2 + rnd.Next(3);
                    for (int k = 0; k < strokes; k++)
                    {
                        int ax = rnd.Next(3), ay = rnd.Next(5), bx = rnd.Next(3), by = rnd.Next(5);
                        if (ax == bx && ay == by) continue;
                        if (ax == bx && Mathf.Abs(ay - by) > 2) continue;       // no second stem
                        from.Add(Knot(ax, ay));
                        to.Add(Knot(bx, by));
                    }
                    bool ring = rnd.NextDouble() < 0.3;
                    Vector2 ringAt = Knot(rnd.Next(3), 1 + rnd.Next(3));
                    int x0 = (g % 8) * cell, y0 = (g / 8) * cell;
                    for (int y = 0; y < cell; y++)
                    {
                        for (int x = 0; x < cell; x++)
                        {
                            var p = new Vector2((x + 0.5f) / cell, (y + 0.5f) / cell);
                            float d = 9f;
                            for (int k = 0; k < from.Count; k++) d = Mathf.Min(d, SegDist(p, from[k], to[k]));
                            float ink = 1f - Soft(0.03f, 0.055f, d);
                            if (ring) ink = Mathf.Max(ink, 1f - Soft(0.02f, 0.04f, Mathf.Abs((p - ringAt).magnitude - 0.085f)));
                            byte c = (byte)Mathf.RoundToInt(Mathf.Clamp01(ink) * 255f);
                            px[(y0 + y) * w + x0 + x] = new Color32(c, c, c, c);
                        }
                    }
                }
                runes = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                runes.name = "QR_Runes";
                runes.wrapMode = TextureWrapMode.Clamp;
                runes.filterMode = FilterMode.Bilinear;
                runes.SetPixels32(px);
                runes.Apply(false, false);
                return runes;
            }
        }

        // 0 below a, 1 above b, a soft step between them
        static float Soft(float a, float b, float x)
        {
            float u = Mathf.Clamp01((x - a) / (b - a));
            return u * u * (3f - 2f * u);
        }

        static Vector2 Knot(int ix, int iy) { return new Vector2(0.24f + ix * 0.26f, 0.14f + iy * 0.18f); }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }

        // ------------------------------------------------------------------ pieces
        // an object with one mesh and its own copy of a material (the caller destroys both)
        public static GameObject Piece(string name, Mesh mesh, Material baseMat, out Material mat)
        {
            mat = new Material(baseMat);
            var g = new GameObject(name);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return g;
        }

        // A circle of runes, flat on the ground or in the sky. radius in metres; 'turn' = how fast its parts turn (may be negative);
        // 'write' = seconds it takes to be written; 'life' = seconds until it goes out (0: until Close is called).
        public static QRSigil Sigil(Vector3 pos, float radius, Vector4 tint, float corners, float turn, float write, float life)
        {
            Material m;
            bool plain = !Has(sigilBase);
            GameObject g;
            if (plain)
            {
                m = QRFx.Additive(QRFx.RuneTex, new Color(Mathf.Min(1f, tint.x), Mathf.Min(1f, tint.y), Mathf.Min(1f, tint.z), 1f));
                g = QRFx.Decal("Sigil", pos, radius * 2f, m);
            }
            else
            {
                g = Piece("Sigil", Quad, sigilBase, out m);
                m.SetTexture("_Runes", Runes);
                g.transform.position = pos;
                g.transform.localScale = new Vector3(radius * 2f, 1f, radius * 2f);
            }
            var s = g.AddComponent<QRSigil>();
            s.mat = m;
            s.plain = plain;
            s.tint = tint;
            s.corners = corners;
            s.turn = turn;
            s.write = write;
            s.life = life;
            s.radius = radius;
            s.Apply(0f);
            return s;
        }

        static Material tongueMat;

        // flames with a body standing on a place. tall = their height in metres, wide = 1 for a patch of about 1.5 m.
        // life 0 = until Stop is called. Returns null without the shader.
        public static QRFlame Flames(Vector3 pos, float tall, float wide, float life)
        {
            if (!Has(tongueBase)) return null;
            if (tongues == null) tongues = new[] { TongueMesh(6), TongueMesh(7), TongueMesh(5), TongueMesh(8) };
            if (tongueMat == null)
            {
                tongueMat = new Material(tongueBase);
                tongueMat.SetFloat("_Glow", 0.66f);      // with the bloom of the camera: a yellow heart, orange and red around it
            }
            var g = new GameObject("Flames");
            g.transform.position = pos;
            g.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            g.AddComponent<MeshFilter>().sharedMesh = tongues[Random.Range(0, tongues.Length)];
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = tongueMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var f = g.AddComponent<QRFlame>();
            f.tall = tall;
            f.wide = wide;
            f.life = life;
            g.transform.localScale = new Vector3(wide, 0.01f, wide);
            return f;
        }

        // An explosion made of billows. size 1 = the great one (about 15 m wide); pace = how fast it ages (1 = 11 seconds).
        // ball: also the glowing ball of fire inside it (worked out along every line of sight; only for the great one).
        public static QRBlast Blast(Vector3 centre, float size, float pace, bool ball)
        {
            if (!Has(billowBase)) return null;
            bool big = size > 0.6f;
            if (big && billowBig == null) billowBig = BillowMesh(46, 14, 24, 3);
            if (!big && billowSmall == null) billowSmall = BillowMesh(15, 5, 9, 2);
            Material m;
            GameObject g = Piece("Blast", big ? billowBig : billowSmall, billowBase, out m);
            g.transform.position = centre;
            var b = g.AddComponent<QRBlast>();
            b.billows = m;
            b.centre = centre;
            b.size = size;
            b.pace = pace;
            if (ball && Has(fireballBase))
            {
                Material bm;
                GameObject bg = Piece("Fireball", Card, fireballBase, out bm);
                bg.transform.SetParent(g.transform, false);
                b.ball = bm;
            }
            var lg = new GameObject("Light");
            lg.transform.SetParent(g.transform, false);
            b.lamp = lg.AddComponent<Light>();
            b.lamp.type = LightType.Point;
            b.lamp.color = new Color(1f, 0.55f, 0.2f);
            b.lamp.range = 14f + 60f * size;
            b.lamp.intensity = 0f;
            b.lamp.shadows = LightShadows.None;
            b.Apply();
            return b;
        }

        // The stream that pours from the staff to a place (or between two places when 'staff' is null).
        // wide0 / wide1 = half its width at the start and at the end; lift = how high it arcs in the middle.
        public static QRStream Stream(IsekaiStaff staff, Vector3 from, Vector3 to, float wide0, float wide1, float lift, Vector4 col, Vector4 col2, float power, float life)
        {
            if (!Has(streamBase)) return null;
            Material m;
            GameObject g = Piece("Stream", Ribbon, streamBase, out m);
            var s = g.AddComponent<QRStream>();
            s.mat = m;
            s.staff = staff;
            s.from = from;
            s.to = to;
            s.wide0 = wide0;
            s.wide1 = wide1;
            s.lift = lift;
            s.col = col;
            s.col2 = col2;
            s.power = power;
            s.life = life;
            s.Apply(0f);
            return s;
        }

        // lightning that comes straight down to a place and flickers out
        public static void Strike(Vector3 foot, float tall, Vector4 tint, float life)
        {
            if (!Has(strikeBase)) return;
            Material m;
            GameObject g = Piece("Strike", Card, strikeBase, out m);
            g.transform.position = foot;
            var s = g.AddComponent<QRStrike>();
            s.mat = m;
            s.tint = tint;
            s.tall = tall;
            s.life = life;
            s.Apply();
        }

        // the instant an explosion lands: the picture is black and white (sign 1), then the other way round (-1); 0 = off
        public static void Ink(float sign, Vector3 place)
        {
            QRScreenFx fx = QRScreenFx.Get();
            if (fx != null) fx.SetInk(sign, place);
        }

        // the picture is drawn out toward a place (0 = off)
        public static void Draw(float strength, Vector3 place)
        {
            QRScreenFx fx = QRScreenFx.Get();
            if (fx != null) fx.SetPull(strength, place);
        }

        // both off (nothing is made for it: safe while a scene is being closed)
        public static void ScreenOff()
        {
            QRScreenFx.Off();
        }
    }

    // one circle of runes (made by QRMagic.Sigil)
    public class QRSigil : MonoBehaviour
    {
        public Material mat;
        public bool plain;              // true: the old painted circle (the Sigil shader is missing)
        public Vector4 tint;
        public float corners = 6f, turn = 0.5f, write = 0.8f, life, radius = 1f;
        public float power = 1f;        // how bright (the caster may change it while it stands)
        public float white;             // 0: its own colour ... 1: white-hot
        public float glow = 1f;         // the glow along its rim
        public float inner;             // 0-1: the middle of it is left out (a band)
        public float growTo;            // > 0: it widens to this radius while it goes out
        public Transform follow;
        public Vector3 followOffset;
        float age, closing = -1f, fade = 0.4f, radiusFrom;

        static readonly int ShapeId = Shader.PropertyToID("_Shape"), ExtraId = Shader.PropertyToID("_Extra"), TintId = Shader.PropertyToID("_Tint"), HotId = Shader.PropertyToID("_Hot");

        // it goes out and removes itself
        public void Close(float seconds)
        {
            if (closing >= 0f) return;
            closing = 0f;
            fade = Mathf.Max(0.01f, seconds);
            radiusFrom = radius;
        }

        public void Apply(float dt)
        {
            if (mat == null) return;
            age += dt;
            float k = 1f;
            if (closing >= 0f)
            {
                closing += dt;
                k = 1f - closing / fade;
                if (k <= 0f) { Destroy(gameObject); return; }
                if (growTo > 0f) radius = Mathf.Lerp(radiusFrom, growTo, 1f - k * k);
            }
            float written = write > 0f ? Mathf.Clamp01(age / write) : 1f;
            transform.localScale = new Vector3(radius * 2f, 1f, radius * 2f);
            if (follow != null) transform.position = follow.position + followOffset;
            if (plain)
            {
                QRFx.SetColor(mat, new Color(Mathf.Min(1f, tint.x), Mathf.Min(1f, tint.y), Mathf.Min(1f, tint.z), Mathf.Clamp01(power * k * written)));
                transform.Rotate(0f, turn * 60f * dt, 0f, Space.Self);
                return;
            }
            mat.SetVector(ShapeId, new Vector4(corners, turn, written, power * k));
            mat.SetVector(ExtraId, new Vector4(inner, glow, 0f, 0f));
            mat.SetVector(TintId, Vector4.Lerp(tint, QRMagic.White, white));
            mat.SetVector(HotId, Vector4.Lerp(new Vector4(1.6f, 1.3f, 0.9f, 1f) + tint * 0.2f, new Vector4(1.6f, 1.5f, 1.4f, 1f), white));
        }

        void Update()
        {
            if (life > 0f && age >= life) Close(fade);
            Apply(Time.deltaTime);
        }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }

    // a group of flames (made by QRMagic.Flames): it stands up, burns, and sinks when it is stopped
    public class QRFlame : MonoBehaviour
    {
        public float tall = 2f, wide = 1f, life;
        float age, stopping = -1f, shown;

        public void Stop()
        {
            if (stopping < 0f) stopping = 0f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            if (life > 0f && age >= life) Stop();
            float want = 1f;
            if (stopping >= 0f)
            {
                stopping += dt;
                want = 0f;
                if (shown <= 0.02f) { Destroy(gameObject); return; }
            }
            shown = Mathf.MoveTowards(shown, want, dt * (want > shown ? 3.5f : 2.2f));
            transform.localScale = new Vector3(wide, Mathf.Max(0.01f, tall * shown), wide);
        }
    }

    // an explosion of billows (made by QRMagic.Blast)
    public class QRBlast : MonoBehaviour
    {
        public Material billows, ball;
        public Light lamp;
        public Vector3 centre;
        public float size = 1f, pace = 1f;
        float age;

        static readonly int CId = Shader.PropertyToID("_C"), BallId = Shader.PropertyToID("_Ball");

        public void Apply()
        {
            // how wide its fire is and how high that has climbed
            float r = size * (2f + 12f * (1f - Mathf.Exp(-age * 3.5f)) + 0.9f * age);
            float h = r * 0.45f + size * 3.6f * Mathf.Pow(Mathf.Max(age - 0.35f, 0f), 1.15f);
            var c = new Vector4(centre.x, centre.y, centre.z, 0f);
            if (billows != null)
            {
                billows.SetVector(CId, c);
                billows.SetVector(BallId, new Vector4(r, h, age, size));
            }
            if (ball != null)
            {
                ball.SetVector(CId, c);
                ball.SetVector(BallId, new Vector4(r, h, age, 0.5f * (age < 6f ? 1f : Mathf.Max(0f, 1f - (age - 6f) / 4f))));
            }
            if (lamp != null)
            {
                lamp.transform.position = centre + Vector3.up * (h * 0.6f + 1f);
                lamp.intensity = (3f + 13f * size) * Mathf.Exp(-age * 0.55f);
                lamp.color = Color.Lerp(new Color(1f, 0.85f, 0.6f), new Color(1f, 0.4f, 0.12f), Mathf.Clamp01(age * 0.5f));
            }
        }

        void Update()
        {
            age += Time.deltaTime * pace;
            if (age > 11.5f) { Destroy(gameObject); return; }
            Apply();
        }

        void OnDestroy()
        {
            if (billows != null) Destroy(billows);
            if (ball != null) Destroy(ball);
        }
    }

    // the stream from the staff (made by QRMagic.Stream)
    public class QRStream : MonoBehaviour
    {
        public Material mat;
        public IsekaiStaff staff;       // when set, the stream starts at the crystal of the staff
        public Vector3 from, to;
        public float wide0 = 0.03f, wide1 = 0.5f, lift, power = 1f, life = 1f, fadeIn = 0.12f, fadeOut = 0.3f;
        public Vector4 col = Vector4.one, col2 = Vector4.one;
        float age;

        static readonly int AId = Shader.PropertyToID("_A"), BId = Shader.PropertyToID("_B"), WideId = Shader.PropertyToID("_Wide"), ColId = Shader.PropertyToID("_Col"), Col2Id = Shader.PropertyToID("_Col2");

        public void End()
        {
            if (age < life - fadeOut) life = age + fadeOut;
        }

        public void Apply(float dt)
        {
            if (mat == null) return;
            age += dt;
            if (age >= life) { Destroy(gameObject); return; }
            if (staff != null) from = staff.Tip;
            float k = Mathf.Clamp01(age / fadeIn) * Mathf.Clamp01((life - age) / fadeOut);
            mat.SetVector(AId, from);
            mat.SetVector(BId, to);
            mat.SetVector(WideId, new Vector4(wide0, wide1, lift, power * k));
            mat.SetVector(ColId, col);
            mat.SetVector(Col2Id, col2);
        }

        void LateUpdate() { Apply(Time.deltaTime); }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }

    // a stroke of lightning (made by QRMagic.Strike): it changes its path a few times while it fades
    public class QRStrike : MonoBehaviour
    {
        public Material mat;
        public Vector4 tint;
        public float tall = 30f, life = 0.3f;
        float age, seed, nextAt;

        static readonly int TintId = Shader.PropertyToID("_Tint"), StrikeId = Shader.PropertyToID("_Strike");

        public void Apply()
        {
            if (mat == null) return;
            if (age >= nextAt)
            {
                nextAt = age + 0.07f;
                seed = Random.Range(0f, 50f);
            }
            float k = 1f - Mathf.Clamp01(age / life);
            mat.SetVector(TintId, tint);
            mat.SetVector(StrikeId, new Vector4(k * k * (0.6f + 0.4f * Random.value), seed, tall, 9f * tall / 34f + 2f));
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= life) { Destroy(gameObject); return; }
            Apply();
        }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }

    // the sheet in front of the eye for the ink of an explosion and the pull of a black hole
    public class QRScreenFx : MonoBehaviour
    {
        static QRScreenFx one;
        Material mat;
        MeshRenderer rend;
        float ink, pull;
        Vector2 place = new Vector2(0.5f, 0.5f);

        static readonly int FxId = Shader.PropertyToID("_Fx");

        public static QRScreenFx Get()
        {
            if (one != null) return one;
            if (!QRMagic.picture || !QRMagic.Has(QRMagic.screenBase)) return null;
            Material m;
            GameObject g = QRMagic.Piece("QR_ScreenFx", QRMagic.Full, QRMagic.screenBase, out m);
            one = g.AddComponent<QRScreenFx>();
            one.mat = m;
            one.rend = g.GetComponent<MeshRenderer>();
            one.rend.enabled = false;
            return one;
        }

        public static void Off()
        {
            if (one == null) return;
            one.ink = 0f;
            one.pull = 0f;
        }

        void Where(Vector3 world)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 v = cam.WorldToViewportPoint(world);
            if (v.z < 0f) { v.x = 1f - v.x; v.y = 1f - v.y; }
            place = new Vector2(Mathf.Clamp(v.x, -0.5f, 1.5f), Mathf.Clamp(v.y, -0.5f, 1.5f));
        }

        public void SetInk(float sign, Vector3 world)
        {
            ink = sign;
            Where(world);
        }

        public void SetPull(float strength, Vector3 world)
        {
            pull = strength;
            Where(world);
        }

        void LateUpdate()
        {
            bool on = ink != 0f || pull > 0.002f;
            if (rend.enabled != on) rend.enabled = on;
            if (on) mat.SetVector(FxId, new Vector4(ink, pull, place.x, place.y));
        }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
            if (one == this) one = null;
        }
    }
}
