using System.Collections.Generic;
using UnityEngine;

namespace QuakeReady
{
    // The mage's staff in first-person view (a child of the camera): one bent piece of wood that ends in a crook,
    // gold bands, a crystal that floats inside the crook, and a soft glow with a turning ring of runes.
    public class IsekaiStaff : MonoBehaviour
    {
        Transform crystal, ring, bubble, orbT;
        Material crystalMat, orbMat, runeMat, ringMat, bubbleMat;
        Light glow;
        float kick, bob;
        float circle, circleTo, circleUntil, corners = 3f;      // the circle a spell draws in front of the staff while it is cast
        Vector3 basePos;
        Quaternion baseRot;
        Color color = Color.white, colorTo = Color.white;
        static readonly Vector3 CrystalSize = new Vector3(0.05f, 0.105f, 0.05f);
        static readonly int ShapeId = Shader.PropertyToID("_Shape"), ExtraId = Shader.PropertyToID("_Extra"), TintId = Shader.PropertyToID("_Tint"), HotId = Shader.PropertyToID("_Hot");

        public Vector3 Tip { get { return crystal != null ? crystal.position : transform.position; } }

        void Awake()
        {
            basePos = new Vector3(0.33f, -0.43f, 0.68f);
            baseRot = Quaternion.Euler(-7f, -12f, -9f);
            transform.localPosition = basePos;
            transform.localRotation = baseRot;

            // the wood: a shaft with a soft S bend, then a spiral that curls around the crystal
            Vector3 centre = new Vector3(-0.1f, 0.44f, 0f);
            var pts = new List<Vector3>();
            var rad = new List<float>();
            for (int i = 0; i <= 12; i++)
            {
                float k = i / 12f;
                pts.Add(new Vector3(Mathf.Sin(k * 3.4f) * 0.022f + k * k * 0.02f, -0.8f + k * 1.1f, Mathf.Sin(k * 2.1f + 1f) * 0.012f));
                rad.Add(Mathf.Lerp(0.019f, 0.024f, Mathf.Sin(k * Mathf.PI)) + (i == 0 ? -0.006f : 0f));
            }
            const int turnSteps = 22;
            for (int i = 1; i <= turnSteps; i++)
            {
                float k = i / (float)turnSteps;
                float ang = (-52f + k * 318f) * Mathf.Deg2Rad;
                float r = Mathf.Lerp(0.155f, 0.1f, k);
                pts.Add(centre + new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, Mathf.Sin(k * 3f) * 0.012f));
                rad.Add(Mathf.Lerp(0.021f, 0.006f, Mathf.Pow(k, 1.3f)));
            }
            var wood = new QRNature.Buf();
            QRNature.Tube(wood, pts, rad, 10, 6f, Color.white);
            // two small twigs
            Twig(wood, new Vector3(0.012f, -0.02f, 0f), new Vector3(0.75f, 0.65f, -0.1f), 0.085f);
            Twig(wood, new Vector3(0.02f, 0.2f, 0f), new Vector3(-0.7f, 0.7f, 0.2f), 0.06f);
            Material woodMat = QRFx.LitTextured(QRNature.BarkTex);
            QRFx.SetColor(woodMat, new Color(0.95f, 0.78f, 0.62f));
            Part("Staff_Wood", wood.ToMesh("Staff_Wood"), woodMat);

            // gold bands
            var gold = new QRNature.Buf();
            Band(gold, -0.36f, 0.03f);
            Band(gold, -0.31f, 0.029f);
            Band(gold, 0.16f, 0.03f);
            Material goldMat = QRFx.LitNew(new Color(0.95f, 0.74f, 0.28f), 0.7f);
            if (goldMat.HasProperty("_Metallic")) goldMat.SetFloat("_Metallic", 0.8f);
            Part("Staff_Bands", gold.ToMesh("Staff_Bands"), goldMat);

            // the crystal: two pyramids, base to base
            crystalMat = QRNature.Leaves(Color.white, 0f, 0f);            // this shader shows the shade of every face
            if (crystalMat == null) crystalMat = new Material(QRFx.Unlit(Color.white));
            var cg = new GameObject("Crystal");
            cg.transform.SetParent(transform, false);
            cg.transform.localPosition = centre;
            cg.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);
            cg.transform.localScale = CrystalSize;
            cg.AddComponent<MeshFilter>().sharedMesh = CrystalMesh();
            var cr = cg.AddComponent<MeshRenderer>();
            cr.sharedMaterial = crystalMat;
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            crystal = cg.transform;

            // a soft glowing ball and a slowly turning ring of runes around the crystal
            orbMat = QRFx.Additive(QRFx.DotTex, Color.white);
            GameObject orb = QRFx.Decal("Orb", Vector3.zero, 0.3f, orbMat);
            orb.transform.SetParent(transform, false);
            orb.transform.localPosition = centre + new Vector3(0f, 0f, -0.005f);
            orb.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            orbT = orb.transform;
            if (QRMagic.Has(QRMagic.sigilBase))
            {
                // the circle of the spell: it grows in front of the crystal while a spell is cast, and is seen through the staff
                GameObject rg = QRMagic.Piece("Spell_Circle", QRMagic.Quad, QRMagic.sigilBase, out ringMat);
                ringMat.SetTexture("_Runes", QRMagic.Runes);
                ringMat.SetFloat("_ZTest", 8f);
                rg.transform.SetParent(transform, false);
                rg.transform.localPosition = centre + new Vector3(0f, 0f, -0.02f);
                ring = rg.transform;
            }
            else
            {
                runeMat = QRFx.Additive(QRFx.CircleTex, Color.white);
                GameObject rune = QRFx.Decal("Runes", Vector3.zero, 0.25f, runeMat);
                rune.transform.SetParent(transform, false);
                rune.transform.localPosition = centre + new Vector3(0f, 0f, -0.012f);
                rune.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var spin = rune.AddComponent<QRFxAnim>();
                spin.life = 0f;
                spin.destroyAtEnd = false;
                spin.spin = new Vector3(0f, 45f, 0f);
            }
            // a bubble of light around the crystal while a spell is gathered
            bubbleMat = QRFx.Rim(new Color(1f, 1f, 1f, 0f), 2.2f);
            if (bubbleMat != null)
            {
                GameObject bg = QRFx.Prim(PrimitiveType.Sphere, "Spell_Bubble", transform, centre, Vector3.one * 0.2f, bubbleMat);
                bubble = bg.transform;
            }
            glow = cg.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = 3f;
            glow.intensity = 1.2f;
            glow.shadows = LightShadows.None;
        }

        void Part(string name, Mesh mesh, Material mat)
        {
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Twig(QRNature.Buf b, Vector3 from, Vector3 dir, float len)
        {
            dir.Normalize();
            var pts = new List<Vector3> { from, from + dir * (len * 0.5f) + Vector3.up * (len * 0.08f), from + dir * len + Vector3.up * (len * 0.3f) };
            var rad = new List<float> { 0.009f, 0.006f, 0.002f };
            QRNature.Tube(b, pts, rad, 6, 6f, Color.white);
        }

        static void Band(QRNature.Buf b, float y, float radius)
        {
            var pts = new List<Vector3> { new Vector3(0f, y - 0.012f, 0f), new Vector3(0f, y - 0.008f, 0f), new Vector3(0f, y + 0.008f, 0f), new Vector3(0f, y + 0.012f, 0f) };
            var rad = new List<float> { radius - 0.006f, radius, radius, radius - 0.006f };
            QRNature.Tube(b, pts, rad, 12, 6f, Color.white);
        }

        static Mesh crystalMesh;

        public static Mesh CrystalMesh()
        {
            if (crystalMesh != null) return crystalMesh;
            var b = new QRNature.Buf();
            var top = new Vector3(0f, 0.5f, 0f);
            var bottom = new Vector3(0f, -0.5f, 0f);
            for (int i = 0; i < 6; i++)
            {
                float a0 = i / 6f * Mathf.PI * 2f, a1 = (i + 1) / 6f * Mathf.PI * 2f;
                var p0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0.08f, Mathf.Sin(a0) * 0.5f);
                var p1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0.08f, Mathf.Sin(a1) * 0.5f);
                // every face has its own shade, so the crystal shows its edges without any light on it
                float shade = 0.72f + 0.28f * ((i * 5) % 6) / 5f;
                var c = new Color(shade, shade, shade, 1f);
                Vector3 n = Vector3.Cross(p1 - top, p0 - top).normalized;
                b.Tri(b.Add(top, n, c, Vector2.zero), b.Add(p1, n, c, Vector2.zero), b.Add(p0, n, c, Vector2.zero), true);
                var c2 = new Color(shade * 0.8f, shade * 0.8f, shade * 0.8f, 1f);
                n = Vector3.Cross(p0 - bottom, p1 - bottom).normalized;
                b.Tri(b.Add(bottom, n, c2, Vector2.zero), b.Add(p0, n, c2, Vector2.zero), b.Add(p1, n, c2, Vector2.zero), true);
            }
            crystalMesh = b.ToMesh("Crystal");
            return crystalMesh;
        }

        public void SetColor(Color c) { colorTo = c; }

        // recoil when a spell is cast
        public void Kick() { kick = 1f; }

        // the spell circle at the crystal: how big (0-1), for how many seconds, and how many corners its figure has
        public void Circle(float level, float seconds, float figure)
        {
            circleTo = level;
            circleUntil = Time.time + seconds;
            corners = figure;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bob += dt;
            kick = Mathf.MoveTowards(kick, 0f, dt * 3.5f);
            color = Color.Lerp(color, colorTo, dt * 8f);
            QRFx.SetColor(crystalMat, color * 1.7f);          // brighter than white: it glows with the bloom effect
            if (Time.time > circleUntil) circleTo = 0f;
            circle = Mathf.Lerp(circle, circleTo, Mathf.Min(1f, dt * 10f));
            QRFx.SetColor(orbMat, color * (0.4f + kick * 0.8f + circle * 0.7f));
            if (orbT != null) orbT.localScale = new Vector3(0.3f + 0.12f * circle, 1f, 0.3f + 0.12f * circle);
            if (runeMat != null) QRFx.SetColor(runeMat, color * (0.75f + kick));
            if (ring != null)
            {
                Transform eye = transform.parent;
                if (eye != null) ring.rotation = eye.rotation * Quaternion.Euler(-90f, 0f, 0f);
                float size = 0.13f + 0.1f * circle;         // small: a thin ring of runes around the crystal
                ring.localScale = new Vector3(size, 1f, size);
                float bright = 0.2f + Mathf.Min(1f, circle * 2f) * 0.55f + kick * 0.3f;
                ringMat.SetVector(ShapeId, new Vector4(corners, 1.1f, 1f, bright));
                ringMat.SetVector(ExtraId, new Vector4(0f, 1f, 1f, 0f));
                ringMat.SetVector(TintId, new Vector4(color.r * 1.8f, color.g * 1.8f, color.b * 1.8f, 1f));
                ringMat.SetVector(HotId, new Vector4(1f, 1f, 1f, 1f));
            }
            if (bubble != null)
            {
                bubble.localScale = Vector3.one * (0.15f + 0.07f * circle + kick * 0.03f);
                QRFx.SetColor(bubbleMat, new Color(color.r, color.g, color.b, Mathf.Clamp01(circle * 0.7f + kick * 0.25f)));
            }
            if (glow != null)
            {
                glow.color = color;
                glow.intensity = 1.2f + kick * 3f;
            }
            float k = kick * kick;
            transform.localPosition = basePos + new Vector3(0f, Mathf.Sin(bob * 1.8f) * 0.008f + k * 0.03f, -k * 0.1f);
            transform.localRotation = baseRot * Quaternion.Euler(-k * 16f, 0f, 0f);
            if (crystal != null)
            {
                crystal.Rotate(0f, dt * 70f, 0f, Space.Self);
                crystal.localScale = CrystalSize * (1f + k * 0.6f);
            }
        }

        void OnDestroy()
        {
            if (crystalMat != null) Destroy(crystalMat);
            if (orbMat != null) Destroy(orbMat);
            if (runeMat != null) Destroy(runeMat);
            if (ringMat != null) Destroy(ringMat);
            if (bubbleMat != null) Destroy(bubbleMat);
        }
    }
}
