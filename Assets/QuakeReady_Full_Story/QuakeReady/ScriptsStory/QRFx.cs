using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuakeReady
{
    // Helpers to build things in code (no model or texture files): materials, shapes, textures, particles, flashes.
    public static class QRFx
    {
        // set by the scene (so the shaders are also inside a build); found by name when empty
        public static Material litBase, unlitBase, addBase, alphaBase;
        public static Material grassBase;      // material with the QuakeReady/Grass shader (optional)
        public static Material rimBase;        // material with the QuakeReady/Rim shader (optional: shells of light)
        static Shader rimShader;
        static bool rimLooked;
        static Texture2D crackTex;

        // A NEW material for a shell of light: clear in the middle, glowing at the edge. Null when the shader cannot be used.
        public static Material Rim(Color tint, float edge)
        {
            if (!rimLooked)
            {
                rimLooked = true;
                Shader s = rimBase != null ? rimBase.shader : Shader.Find("QuakeReady/Rim");
                rimShader = ShaderOk(s) && Srp ? s : null;
            }
            if (rimShader == null) return null;
            var m = new Material(rimShader);
            SetColor(m, tint);
            m.SetFloat("_Power", edge);
            return m;
        }

        // A shell of light that grows from 'from' to 'to' metres across and fades away (a shock wave, a dome of frost).
        public static void Dome(Vector3 pos, float from, float to, Color c, float life, float edge)
        {
            Material m = Rim(c, edge);
            if (m == null) return;
            GameObject g = Prim(PrimitiveType.Sphere, "FX_Dome", null, pos, Vector3.one * from, m);
            var a = g.AddComponent<QRFxAnim>();
            a.life = life;
            a.mat = m;
            a.useScale = true;
            a.scaleFrom = Vector3.one * from;
            a.scaleTo = Vector3.one * to;
            a.useColor = true;
            a.colFrom = c;
            a.colTo = new Color(c.r, c.g, c.b, 0f);
        }

        // cracks that run out from the middle (white, the shape is in the alpha): the glowing scar a spell leaves on the ground
        public static Texture2D CrackTex
        {
            get
            {
                if (crackTex != null) return crackTex;
                const int n = 256;
                var a = new float[n * n];
                var rnd = new System.Random(4);
                for (int line = 0; line < 11; line++)
                {
                    float ang = line / 11f * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.4f;
                    float x = n * 0.5f, y = n * 0.5f, wide = 3.2f;
                    int steps = 60 + rnd.Next(26);
                    for (int step = 0; step < steps && x > 6 && y > 6 && x < n - 6 && y < n - 6; step++)
                    {
                        ang += ((float)rnd.NextDouble() - 0.5f) * 0.7f;
                        x += Mathf.Cos(ang) * 1.7f;
                        y += Mathf.Sin(ang) * 1.7f;
                        wide = Mathf.Max(0.8f, wide - 0.035f);
                        for (int j = -3; j <= 3; j++)
                            for (int i = -3; i <= 3; i++)
                            {
                                float d = Mathf.Sqrt(i * i + j * j);
                                int k = ((int)y + j) * n + (int)x + i;
                                a[k] = Mathf.Max(a[k], Mathf.Clamp01(wide - d));
                            }
                    }
                }
                crackTex = new Texture2D(n, n, TextureFormat.RGBA32, true);
                crackTex.wrapMode = TextureWrapMode.Clamp;
                var px = new Color32[n * n];
                for (int i = 0; i < px.Length; i++)
                {
                    // a soft glow around every crack, and the middle of the scar glows too
                    float dx = (i % n) / (float)n - 0.5f, dy = (i / n) / (float)n - 0.5f;
                    float mid = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 5f) * 0.6f;
                    px[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a[i] + mid) * 255f));
                }
                crackTex.SetPixels32(px);
                crackTex.Apply(true);
                return crackTex;
            }
        }

        static readonly Dictionary<int, Material> litCache = new Dictionary<int, Material>();
        static readonly Dictionary<int, Material> unlitCache = new Dictionary<int, Material>();
        static readonly Dictionary<int, Mesh> primMeshes = new Dictionary<int, Mesh>();
        static Texture2D dotTex, ringTex, circleTex, beamTex, flameTex, smokeTex, leafTex, sparkTex, runeTex, swirlTex, discTex;
        static Mesh flatQuad, coneMesh;

        public static void SetBases(Material lit, Material unlit, Material add, Material alpha)
        {
            litBase = lit;
            unlitBase = unlit;
            addBase = add;
            alphaBase = alpha;
            litCache.Clear();
            unlitCache.Clear();
        }

        // ------------------------------------------------------------------ materials
        static Shader FindShader(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                Shader s = Shader.Find(names[i]);
                if (s != null) return s;
            }
            return Shader.Find("Sprites/Default");
        }

        static bool Srp { get { return GraphicsSettings.currentRenderPipeline != null; } }

        // true when a (custom) shader exists and compiled without errors
        public static bool ShaderOk(Shader s)
        {
            if (s == null || !s.isSupported) return false;
#if UNITY_EDITOR
            if (UnityEditor.ShaderUtil.ShaderHasError(s)) return false;
#endif
            return true;
        }

        // a NEW material for the meadow: wind, colour from the mesh, sun shadows (shader QuakeReady/Grass).
        // Returns null when that shader cannot be used; then the caller takes Lit or Unlit instead.
        public static Material Grass(Color tint, float wind)
        {
            Shader s = grassBase != null ? grassBase.shader : Shader.Find("QuakeReady/Grass");
            if (!ShaderOk(s) || !Srp) return null;
            var m = new Material(s);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Wind", wind);
            return m;
        }

        static Material NewLit()
        {
            if (litBase != null) return new Material(litBase);
            return new Material(Srp ? FindShader("Universal Render Pipeline/Lit", "Standard") : FindShader("Standard", "Universal Render Pipeline/Lit"));
        }

        static Material NewUnlit()
        {
            if (unlitBase != null) return new Material(unlitBase);
            return new Material(Srp ? FindShader("Universal Render Pipeline/Unlit", "Unlit/Color") : FindShader("Unlit/Color"));
        }

        static int Key(Color c)
        {
            Color32 k = c;
            return (k.r << 24) | (k.g << 16) | (k.b << 8) | k.a;
        }

        // works for URP (_BaseColor), built-in (_Color) and the particle shaders (_TintColor)
        public static void SetColor(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, c.a * 0.5f));
        }

        // shared lit material of one colour
        public static Material Lit(Color c)
        {
            int key = Key(c);
            Material m;
            if (litCache.TryGetValue(key, out m) && m != null) return m;
            m = NewLit();
            SetColor(m, c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.1f);
            litCache[key] = m;
            return m;
        }

        // shared flat (glowing) material of one colour
        public static Material Unlit(Color c)
        {
            int key = Key(c);
            Material m;
            if (unlitCache.TryGetValue(key, out m) && m != null) return m;
            m = NewUnlit();
            SetColor(m, c);
            unlitCache[key] = m;
            return m;
        }

        // a NEW lit material of one colour (the caller owns it and may change its colour)
        public static Material LitNew(Color c, float smooth)
        {
            Material m = NewLit();
            SetColor(m, c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            return m;
        }

        // a NEW lit material with a texture (the caller owns it)
        public static Material LitTextured(Texture tex)
        {
            Material m = NewLit();
            SetColor(m, Color.white);
            m.mainTexture = tex;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0f);
            return m;
        }

        // a NEW additive (glow) material
        public static Material Additive(Texture tex, Color tint)
        {
            Material m = addBase != null
                ? new Material(addBase)
                : new Material(FindShader("QuakeReady/Additive", "Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive"));
            if (tex != null) m.mainTexture = tex;
            SetColor(m, tint);
            return m;
        }

        // a NEW alpha-blended material
        public static Material Alpha(Texture tex, Color tint)
        {
            Material m = alphaBase != null ? new Material(alphaBase) : new Material(FindShader("Sprites/Default"));
            if (tex != null) m.mainTexture = tex;
            SetColor(m, tint);
            return m;
        }

        // ------------------------------------------------------------------ shapes
        static Mesh PrimMesh(PrimitiveType type)
        {
            Mesh mesh;
            if (primMeshes.TryGetValue((int)type, out mesh) && mesh != null) return mesh;
            GameObject tmp = GameObject.CreatePrimitive(type);
            mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            tmp.SetActive(false);
            if (Application.isPlaying) Object.Destroy(tmp);
            else Object.DestroyImmediate(tmp);
            primMeshes[(int)type] = mesh;
            return mesh;
        }

        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool collider = false)
        {
            var g = new GameObject(name);
            if (parent != null) g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = PrimMesh(type);
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (collider)
            {
                if (type == PrimitiveType.Cube)
                {
                    var bc = g.AddComponent<BoxCollider>();
                    bc.center = Vector3.zero;
                    bc.size = Vector3.one;
                }
                else if (type == PrimitiveType.Sphere)
                {
                    var sc = g.AddComponent<SphereCollider>();
                    sc.center = Vector3.zero;
                    sc.radius = 0.5f;
                }
                else if (type == PrimitiveType.Capsule || type == PrimitiveType.Cylinder)
                {
                    var cc = g.AddComponent<CapsuleCollider>();
                    cc.center = Vector3.zero;
                    cc.radius = 0.5f;
                    cc.height = 2f;
                    cc.direction = 1;
                }
                else
                {
                    g.AddComponent<MeshCollider>().sharedMesh = PrimMesh(type);
                }
            }
            return g;
        }

        public static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat, bool collider = false)
        {
            return Prim(PrimitiveType.Cube, name, parent, localPos, size, mat, collider);
        }

        // cone: base circle (radius 0.5) at y = 0, tip at y = 1
        public static Mesh ConeMesh
        {
            get
            {
                if (coneMesh != null) return coneMesh;
                const int sides = 12;
                var v = new Vector3[sides * 3];
                var n = new Vector3[sides * 3];
                var t = new int[sides * 3];
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f, am = (a0 + a1) * 0.5f;
                    int k = i * 3;
                    v[k] = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
                    v[k + 1] = new Vector3(0f, 1f, 0f);
                    v[k + 2] = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
                    n[k] = new Vector3(Mathf.Cos(a0), 0.5f, Mathf.Sin(a0)).normalized;
                    n[k + 1] = new Vector3(Mathf.Cos(am), 0.5f, Mathf.Sin(am)).normalized;
                    n[k + 2] = new Vector3(Mathf.Cos(a1), 0.5f, Mathf.Sin(a1)).normalized;
                    t[k] = k; t[k + 1] = k + 1; t[k + 2] = k + 2;
                }
                var m = new Mesh();
                m.name = "QR_Cone";
                m.vertices = v;
                m.normals = n;
                m.triangles = t;
                m.RecalculateBounds();
                coneMesh = m;
                return m;
            }
        }

        public static GameObject Cone(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var g = new GameObject(name);
            if (parent != null) g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = ConeMesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }

        // 1 x 1 quad lying on the ground (XZ plane), visible from both sides
        public static Mesh FlatQuad
        {
            get
            {
                if (flatQuad != null) return flatQuad;
                var m = new Mesh();
                m.name = "QR_FlatQuad";
                m.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
                m.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
                m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                m.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
                m.RecalculateBounds();
                flatQuad = m;
                return m;
            }
        }

        // a flat textured quad in the world (magic circle, shockwave ring, marker)
        public static GameObject Decal(string name, Vector3 pos, float size, Material mat)
        {
            var g = new GameObject(name);
            g.transform.position = pos;
            g.transform.localScale = new Vector3(size, 1f, size);
            g.AddComponent<MeshFilter>().sharedMesh = FlatQuad;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g;
        }

        // expanding ring on the ground (shockwave): fades out and destroys itself
        public static QRFxAnim Ring(Vector3 pos, Color color, float fromSize, float toSize, float life)
        {
            Material m = Additive(RingTex, color);
            GameObject g = Decal("FX_Ring", pos, fromSize, m);
            var a = g.AddComponent<QRFxAnim>();
            a.life = life;
            a.mat = m;
            a.useColor = true;
            a.colFrom = color;
            a.colTo = new Color(color.r, color.g, color.b, 0f);
            a.useScale = true;
            a.scaleFrom = new Vector3(fromSize, 1f, fromSize);
            a.scaleTo = new Vector3(toSize, 1f, toSize);
            return a;
        }

        // short flash of light
        public static void Flash(Vector3 pos, Color color, float intensity, float range, float life)
        {
            var g = new GameObject("FX_Flash");
            g.transform.position = pos;
            var l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            var a = g.AddComponent<QRFxAnim>();
            a.life = life;
            a.lt = l;
            a.lightFrom = intensity;
        }

        public static LineRenderer Line(string name, Transform parent, Material mat, float width, int points)
        {
            var g = new GameObject(name);
            if (parent != null) g.transform.SetParent(parent, false);
            var lr = g.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.useWorldSpace = true;
            lr.positionCount = points;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.numCapVertices = 2;
            lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        // ------------------------------------------------------------------ textures (white, the shape is in the alpha)
        static Texture2D MakeTex(int n, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[n * n];
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    float x = (i + 0.5f) / n * 2f - 1f;
                    float y = (j + 0.5f) / n * 2f - 1f;
                    byte a = (byte)(Mathf.Clamp01(alpha(x, y)) * 255f);
                    px[j * n + i] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static float Band(float d, float r, float w) { return Mathf.Clamp01(1f - Mathf.Abs(d - r) / w); }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Vector2.Dot(ab, ab));
            return (p - (a + ab * t)).magnitude;
        }

        // soft round dot (particles)
        public static Texture2D DotTex
        {
            get
            {
                if (dotTex == null) dotTex = MakeTex(64, (x, y) =>
                {
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
                    return a * a;
                });
                return dotTex;
            }
        }

        // soft line: bright in the middle of its width (lightning, beams, tornado bands)
        public static Texture2D BeamTex
        {
            get
            {
                if (beamTex == null) beamTex = MakeTex(32, (x, y) =>
                {
                    float a = Mathf.Clamp01(1f - Mathf.Abs(y));
                    return a * a;
                });
                return beamTex;
            }
        }

        // ring (shockwaves, markers)
        public static Texture2D RingTex
        {
            get
            {
                if (ringTex == null) ringTex = MakeTex(256, (x, y) =>
                {
                    float d = Mathf.Sqrt(x * x + y * y);
                    float a = Band(d, 0.86f, 0.1f);
                    return a * a + 0.12f * Mathf.Clamp01(1f - d);
                });
                return ringTex;
            }
        }

        // magic circle: rings, tick marks, a six-pointed star and six small circles
        public static Texture2D CircleTex
        {
            get
            {
                if (circleTex != null) return circleTex;
                var pts = new Vector2[6];
                for (int k = 0; k < 6; k++)
                {
                    float ang = (30f + 60f * k) * Mathf.Deg2Rad;
                    pts[k] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                }
                circleTex = MakeTex(512, (x, y) =>
                {
                    var p = new Vector2(x, y);
                    float d = p.magnitude;
                    if (d > 1f) return 0f;
                    float a = Band(d, 0.95f, 0.02f);
                    a = Mathf.Max(a, Band(d, 0.84f, 0.012f));
                    a = Mathf.Max(a, Band(d, 0.5f, 0.014f));
                    a = Mathf.Max(a, Band(d, 0.2f, 0.012f));
                    if (d > 0.855f && d < 0.935f)
                    {
                        float turn = Mathf.Atan2(y, x) / (2f * Mathf.PI) * 24f;
                        if (Mathf.Abs(Mathf.Repeat(turn, 1f) - 0.5f) < 0.09f) a = Mathf.Max(a, 0.9f);
                    }
                    for (int k = 0; k < 6; k++)
                    {
                        // two triangles: every second point is joined
                        float sd = SegDist(p, pts[k] * 0.82f, pts[(k + 2) % 6] * 0.82f);
                        a = Mathf.Max(a, Mathf.Clamp01(1f - sd / 0.012f));
                        a = Mathf.Max(a, Band((p - pts[k] * 0.67f).magnitude, 0.07f, 0.01f));
                    }
                    return a + 0.06f * Mathf.Clamp01(1f - d);
                });
                return circleTex;
            }
        }

        // a drop that is wide below and pointed on top (-1..1 in x and y): how far inside (1 = middle, 0 = edge)
        static float Drop(float x, float y, float foot, float tip, float width, float lean)
        {
            float t = (y - foot) / (tip - foot);
            if (t <= 0f || t >= 1f) return 0f;
            float w = width * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.55f));
            if (w <= 0.0001f) return 0f;
            return Mathf.Clamp01(1f - Mathf.Abs(x - lean * Mathf.Sin(t * 4.5f)) / w);
        }

        // a flame like in a drawing: a pointed tongue with a bright heart
        public static Texture2D FlameTex
        {
            get
            {
                if (flameTex == null) flameTex = MakeTex(128, (x, y) =>
                {
                    float outer = Mathf.Clamp01(Drop(x, y, -0.92f, 0.96f, 0.62f, 0.1f) * 3.5f);
                    float inner = Mathf.Clamp01(Drop(x, y, -0.86f, 0.4f, 0.36f, 0.05f) * 3f);
                    return outer * 0.62f + inner * 0.38f;
                });
                return flameTex;
            }
        }

        // a puff of smoke: several soft balls that melt together
        public static Texture2D SmokeTex
        {
            get
            {
                if (smokeTex == null) smokeTex = MakeTex(128, (x, y) =>
                {
                    float a = 0f;
                    for (int k = 0; k < 7; k++)
                    {
                        float ang = k * 0.9f + 0.4f;
                        float cx = k == 0 ? 0f : Mathf.Cos(ang) * 0.42f, cy = k == 0 ? 0f : Mathf.Sin(ang) * 0.38f;
                        float r = k == 0 ? 0.6f : 0.4f + (k % 3) * 0.05f;
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                        a = Mathf.Max(a, Mathf.Clamp01(1f - d / r));
                    }
                    float grain = 0.8f + 0.2f * Mathf.PerlinNoise(x * 4f + 9f, y * 4f + 3f);
                    return Mathf.Clamp01(a * 1.6f) * Mathf.Clamp01(a * 1.6f) * grain;
                });
                return smokeTex;
            }
        }

        // a small leaf or petal
        public static Texture2D LeafTex
        {
            get
            {
                if (leafTex == null) leafTex = MakeTex(64, (x, y) =>
                {
                    float d1 = Mathf.Sqrt((x - 0.5f) * (x - 0.5f) + y * y), d2 = Mathf.Sqrt((x + 0.5f) * (x + 0.5f) + y * y);
                    float inside = Mathf.Min(0.98f - d1, 0.98f - d2);
                    return Mathf.Clamp01(inside * 12f) * (Mathf.Abs(x) < 0.03f ? 0.75f : 1f);
                });
                return leafTex;
            }
        }

        // a sparkle: a bright point with four thin rays
        public static Texture2D SparkTex
        {
            get
            {
                if (sparkTex == null) sparkTex = MakeTex(64, (x, y) =>
                {
                    float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
                    float rays = Mathf.Clamp01(1f - (Mathf.Sqrt(ax) + Mathf.Sqrt(ay)) / 1.05f);
                    float core = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) / 0.35f);
                    return Mathf.Clamp01(rays * 2.2f + core * core);
                });
                return sparkTex;
            }
        }

        // big magic circle: double rim, a band of runes, a seven-pointed star, an inner wheel with marks
        public static Texture2D RuneTex
        {
            get
            {
                if (runeTex != null) return runeTex;
                var star = new Vector2[7];
                for (int k = 0; k < 7; k++)
                {
                    float ang = (90f + 360f / 7f * k) * Mathf.Deg2Rad;
                    star[k] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 0.7f;
                }
                // every rune is made of a few strokes inside its own little box
                const int runes = 28;
                var rnd = new System.Random(77);
                var strokes = new float[runes * 12];
                for (int i = 0; i < strokes.Length; i++) strokes[i] = (float)rnd.NextDouble();
                runeTex = MakeTex(512, (x, y) =>
                {
                    var p = new Vector2(x, y);
                    float d = p.magnitude;
                    if (d > 1f) return 0f;
                    float a = Band(d, 0.975f, 0.012f);
                    a = Mathf.Max(a, Band(d, 0.94f, 0.007f));
                    a = Mathf.Max(a, Band(d, 0.76f, 0.01f));
                    a = Mathf.Max(a, Band(d, 0.72f, 0.006f));
                    a = Mathf.Max(a, Band(d, 0.36f, 0.01f));
                    a = Mathf.Max(a, Band(d, 0.14f, 0.008f));
                    float turn = Mathf.Atan2(y, x) / (2f * Mathf.PI) + 0.5f;
                    if (d > 0.78f && d < 0.92f)
                    {
                        // which rune, and where inside its box (u across, v from the inner to the outer ring)
                        float f = turn * runes;
                        int id = Mathf.Min(runes - 1, (int)f);
                        float u = (f - id) * 2f - 1f, v = (d - 0.85f) / 0.07f;
                        if (Mathf.Abs(u) < 0.72f)
                        {
                            var q = new Vector2(u, v);
                            for (int sk = 0; sk < 3; sk++)
                            {
                                int o = id * 12 + sk * 4;
                                var s0 = new Vector2(strokes[o] * 1.2f - 0.6f, strokes[o + 1] * 1.6f - 0.8f);
                                var s1 = new Vector2(strokes[o + 2] * 1.2f - 0.6f, strokes[o + 3] * 1.6f - 0.8f);
                                a = Mathf.Max(a, Mathf.Clamp01(1f - SegDist(q, s0, s1) / 0.13f));
                            }
                        }
                    }
                    if (d > 0.36f && d < 0.46f && Mathf.Abs(Mathf.Repeat(turn * 36f, 1f) - 0.5f) < 0.12f) a = Mathf.Max(a, 0.85f);
                    for (int k = 0; k < 7; k++)
                    {
                        a = Mathf.Max(a, Mathf.Clamp01(1f - SegDist(p, star[k], star[(k + 3) % 7]) / 0.009f));
                        a = Mathf.Max(a, Band((p - star[k] * 0.79f).magnitude, 0.045f, 0.008f));
                    }
                    return a + 0.05f * Mathf.Clamp01(1f - d);
                });
                return runeTex;
            }
        }

        // long streaks for the wall of a tornado (it repeats around the funnel; soft at the foot and at the top)
        public static Texture2D SwirlTex
        {
            get
            {
                if (swirlTex != null) return swirlTex;
                swirlTex = MakeTex(256, (x, y) =>
                {
                    float u = x * 0.5f + 0.5f, v = y * 0.5f + 0.5f;
                    float n = Mathf.Lerp(SwirlAt(u, v), SwirlAt(u - 1f, v), u);
                    float soft = Mathf.Clamp01(v / 0.12f) * Mathf.Clamp01((1f - v) / 0.3f);
                    return Mathf.Clamp01((n - 0.32f) * 2.6f) * soft;
                });
                swirlTex.wrapMode = TextureWrapMode.Repeat;
                return swirlTex;
            }
        }

        static float SwirlAt(float u, float v)
        {
            // the streaks climb while they go around
            return Mathf.PerlinNoise(u * 3.2f + 11f, (v - u * 0.5f) * 15f + 7f) * 0.72f + Mathf.PerlinNoise(u * 9f + 3f, (v - u * 0.5f) * 38f + 21f) * 0.28f;
        }

        // the glowing disc around a black hole: bright near the hole, with spiral streaks
        public static Texture2D DiscTex
        {
            get
            {
                if (discTex == null) discTex = MakeTex(256, (x, y) =>
                {
                    float d = Mathf.Sqrt(x * x + y * y);
                    if (d > 1f || d < 0.2f) return 0f;
                    float ang = Mathf.Atan2(y, x) + d * 5.5f;
                    float streak = Mathf.PerlinNoise(Mathf.Cos(ang) * 1.6f + d * 7f + 5f, Mathf.Sin(ang) * 1.6f + 5f);
                    float body = Mathf.Clamp01((d - 0.2f) / 0.08f) * Mathf.Pow(Mathf.Clamp01(1f - (d - 0.28f) / 0.72f), 1.6f);
                    return Mathf.Clamp01(body * (0.35f + 1.3f * streak) + Band(d, 0.3f, 0.04f) * 0.8f);
                });
                return discTex;
            }
        }

        // ------------------------------------------------------------------ particles
        // A particle system that only shows what Emit / Burst give it.
        // sizeEnd: size at the end of the life (1 = same size).  fadeIn: 0 = starts visible, else part of the life used to fade in.
        public static ParticleSystem MakeParticles(string name, Transform parent, Material mat, int max, float gravity, float sizeEnd, float fadeIn)
        {
            var g = new GameObject(name);
            if (parent != null) g.transform.SetParent(parent, false);
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = 1f;
            main.startSpeed = 0f;
            main.startSize = 1f;
            main.gravityModifier = gravity;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var sh = ps.shape;
            sh.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            GradientAlphaKey[] ak = fadeIn > 0f
                ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(0f, 1f) }
                : new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) };
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, ak);
            col.color = grad;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, sizeEnd));
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        // set by the world: every flame is drawn twice, a solid orange tongue (body) under the glow
        public static ParticleSystem flameGlow, flameBody;
        public static bool flameSheet;          // true: the flames are pictures of real-looking fire with their own colours

        // The particles show the pictures of a sheet of 'tiles' x 'tiles' pictures.
        // play = run through the pictures during the life (fire that licks); else one picture per particle (puffs of smoke).
        public static void UseSheet(ParticleSystem ps, int tiles, bool play)
        {
            var ts = ps.textureSheetAnimation;
            ts.enabled = true;
            ts.numTilesX = tiles;
            ts.numTilesY = tiles;
            ts.animation = ParticleSystemAnimationType.WholeSheet;
            ts.cycleCount = 1;
            // a value between the two curves is picked for every particle, so they do not all show the same picture
            ts.frameOverTime = play
                ? new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.5f), AnimationCurve.Linear(0f, 0.49f, 1f, 0.999f))
                : new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 0f), AnimationCurve.Constant(0f, 1f, 0.999f));
        }

        // fire: tongues that grow, lick upward and die away, pushed around a little by the air
        public static void FlameLook(ParticleSystem ps)
        {
            UseSheet(ps, 4, true);
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.75f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.85f, 0.7f), 0.6f), new GradientColorKey(new Color(0.85f, 0.35f, 0.18f), 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            Turbulence(ps, 0.45f, 0.9f);
            ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.VerticalBillboard;
        }

        // the air pushes the particles around
        public static void Turbulence(ParticleSystem ps, float strength, float frequency)
        {
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = strength;
            noise.frequency = frequency;
            noise.scrollSpeed = 0.6f;
            noise.quality = ParticleSystemNoiseQuality.Low;
        }

        public static void Emit(ParticleSystem ps, Vector3 pos, Vector3 vel, float size, float life, Color color)
        {
            if (ps == null) return;
            var e = new ParticleSystem.EmitParams();
            e.position = pos;
            e.velocity = vel;
            e.startSize = size;
            e.startLifetime = life;
            e.startColor = color;
            if (ps == flameGlow && flameSheet)
            {
                // the pictures have their own colours and their foot at the lower edge: lift them, add only a soft glow
                e.position = pos + Vector3.up * (size * 0.36f);
                e.startColor = new Color(1f, 0.93f, 0.84f, 0.7f * color.a);
                ps.Emit(e, 1);
                if (flameBody != null)
                {
                    e.startColor = new Color(1f, 1f, 1f, 0.92f * color.a);
                    flameBody.Emit(e, 1);
                }
                return;
            }
            ps.Emit(e, 1);
            if (ps == flameGlow && flameBody != null)
            {
                e.startSize = size * 1.15f;
                e.startColor = new Color(1f, 0.26f + color.g * 0.3f, 0.04f, 0.9f);
                flameBody.Emit(e, 1);
            }
        }

        // many particles flying out from one point
        public static void Burst(ParticleSystem ps, Vector3 pos, int count, float radius, float speed, float up,
                                 float sizeMin, float sizeMax, float lifeMin, float lifeMax, Color a, Color b)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 d = Random.onUnitSphere;
                Vector3 p = pos + d * Random.Range(0f, radius);
                Vector3 v = d * Random.Range(speed * 0.3f, speed) + Vector3.up * Random.Range(0f, up);
                Emit(ps, p, v, Random.Range(sizeMin, sizeMax), Random.Range(lifeMin, lifeMax), Color.Lerp(a, b, Random.value));
            }
        }
    }
}
