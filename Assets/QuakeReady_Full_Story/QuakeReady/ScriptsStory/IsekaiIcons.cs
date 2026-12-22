using UnityEngine;

namespace QuakeReady
{
    // The seven spell icons of Act 3, painted in code: a dark round badge with a coloured sign on it
    // (flame, snowflake, lightning, leaf, burst, black hole, tornado). Also the gold ring around the chosen spell.
    public static class IsekaiIcons
    {
        const int Size = 128;
        static readonly Sprite[] sprites = new Sprite[IsekaiSpells.Count];
        static Sprite ring;

        public static Sprite Get(int spell)
        {
            if (sprites[spell] == null) sprites[spell] = Paint((x, y) => Badge(spell, x, y));
            return sprites[spell];
        }

        // a thin gold ring (it sits around the chosen icon)
        public static Sprite Ring
        {
            get
            {
                if (ring == null) ring = Paint((x, y) =>
                {
                    float d = Mathf.Sqrt(x * x + y * y);
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.07f);
                    float glow = Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.1f) * 0.35f;
                    return new Color(1f, 0.86f, 0.45f, Mathf.Max(a, glow));
                });
                return ring;
            }
        }

        // x, y go from -1 to 1 (y up). Every pixel is the average of 3 x 3 samples, so the edges are smooth.
        static Sprite Paint(System.Func<float, float, Color> f)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[Size * Size];
            for (int j = 0; j < Size; j++)
            {
                for (int i = 0; i < Size; i++)
                {
                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    for (int sy = 0; sy < 3; sy++)
                    {
                        for (int sx = 0; sx < 3; sx++)
                        {
                            float x = (i + (sx + 0.5f) / 3f) / Size * 2f - 1f;
                            float y = (j + (sy + 0.5f) / 3f) / Size * 2f - 1f;
                            Color c = f(x, y);
                            r += c.r * c.a;
                            g += c.g * c.a;
                            b += c.b * c.a;
                            a += c.a;
                        }
                    }
                    px[j * Size + i] = a > 0.0001f ? new Color(r / a, g / a, b / a, a / 9f) : new Color(0f, 0f, 0f, 0f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Color Over(Color under, Color top)
        {
            float a = top.a + under.a * (1f - top.a);
            if (a <= 0.0001f) return new Color(0f, 0f, 0f, 0f);
            return new Color((top.r * top.a + under.r * under.a * (1f - top.a)) / a, (top.g * top.a + under.g * under.a * (1f - top.a)) / a,
                (top.b * top.a + under.b * under.a * (1f - top.a)) / a, a);
        }

        static Color Badge(int spell, float x, float y)
        {
            float d = Mathf.Sqrt(x * x + y * y);
            if (d > 0.97f) return new Color(0f, 0f, 0f, 0f);
            Color tint = IsekaiSpells.Colors[spell];
            // dark disc, a little lighter in the middle, with a rim in the colour of the spell
            float k = 1f - d;
            var c = new Color(0.07f + 0.1f * k + tint.r * 0.1f, 0.07f + 0.1f * k + tint.g * 0.1f, 0.1f + 0.12f * k + tint.b * 0.1f, 0.94f);
            if (d > 0.84f) c = Color.Lerp(c, new Color(tint.r * 0.75f, tint.g * 0.75f, tint.b * 0.75f, 1f), Mathf.Clamp01((d - 0.84f) / 0.04f) * 0.85f);
            Color sign;
            switch (spell)
            {
                case IsekaiSpells.Fire: sign = Flame(x, y); break;
                case IsekaiSpells.Frost: sign = Snow(x, y); break;
                case IsekaiSpells.Thunder: sign = Bolt(x, y); break;
                case IsekaiSpells.Growth: sign = Leaf(x, y); break;
                case IsekaiSpells.Boom: sign = Burst(x, y); break;
                case IsekaiSpells.Hole: sign = Hole(x, y); break;
                default: sign = Twister(x, y); break;
            }
            return Over(c, sign);
        }

        static float Seg(float px, float py, float ax, float ay, float bx, float by)
        {
            float abx = bx - ax, aby = by - ay;
            float t = Mathf.Clamp01(((px - ax) * abx + (py - ay) * aby) / (abx * abx + aby * aby));
            float dx = px - (ax + abx * t), dy = py - (ay + aby * t);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // a drop that is wide below and pointed on top; 0..1 = from the foot to the tip
        static bool Drop(float x, float y, float foot, float tip, float width, float lean)
        {
            float t = (y - foot) / (tip - foot);
            if (t <= 0f || t >= 1f) return false;
            float w = width * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.58f));
            return Mathf.Abs(x - lean * Mathf.Sin(t * 4.2f)) < w;
        }

        static Color Flame(float x, float y)
        {
            if (Drop(x, y, -0.5f, 0.3f, 0.2f, 0.03f)) return new Color(1f, 0.95f, 0.6f, 1f);
            if (Drop(x, y, -0.6f, 0.52f, 0.33f, 0.06f)) return new Color(1f, 0.72f, 0.2f, 1f);
            if (Drop(x, y, -0.66f, 0.72f, 0.46f, 0.09f)) return new Color(1f, 0.38f, 0.1f, 1f);
            return new Color(0f, 0f, 0f, 0f);
        }

        static Color Snow(float x, float y)
        {
            float best = 9f;
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f + Mathf.PI / 2f;
                float cx = Mathf.Cos(a), cy = Mathf.Sin(a);
                best = Mathf.Min(best, Seg(x, y, 0f, 0f, cx * 0.64f, cy * 0.64f));
                for (int s = -1; s <= 1; s += 2)
                {
                    float b = a + s * Mathf.PI / 3f;
                    best = Mathf.Min(best, Seg(x, y, cx * 0.4f, cy * 0.4f, cx * 0.4f + Mathf.Cos(b) * 0.19f, cy * 0.4f + Mathf.Sin(b) * 0.19f));
                }
            }
            if (best < 0.055f) return new Color(0.82f, 0.95f, 1f, 1f);
            if (Mathf.Sqrt(x * x + y * y) < 0.12f) return new Color(1f, 1f, 1f, 1f);
            return new Color(0f, 0f, 0f, 0f);
        }

        static readonly float[] BoltX = { 0.2f, -0.36f, -0.06f, -0.22f, 0.38f, 0.07f, 0.34f };
        static readonly float[] BoltY = { 0.7f, -0.02f, -0.02f, -0.7f, 0.14f, 0.14f, 0.7f };

        static Color Bolt(float x, float y)
        {
            // point inside the polygon?
            bool inside = false;
            int n = BoltX.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                if ((BoltY[i] > y) != (BoltY[j] > y) && x < (BoltX[j] - BoltX[i]) * (y - BoltY[i]) / (BoltY[j] - BoltY[i]) + BoltX[i]) inside = !inside;
            }
            return inside ? new Color(1f, 0.93f + y * 0.05f, 0.42f, 1f) : new Color(0f, 0f, 0f, 0f);
        }

        static Color Leaf(float x, float y)
        {
            // turn the picture so that the leaf points up and to the right
            float u = (x + y) * 0.7071f, v = (y - x) * 0.7071f;
            float d1 = Mathf.Sqrt(u * u + (v - 0.44f) * (v - 0.44f)), d2 = Mathf.Sqrt(u * u + (v + 0.44f) * (v + 0.44f));
            if (d1 > 0.78f || d2 > 0.78f)
            {
                // the stalk
                if (Seg(x, y, -0.62f, -0.62f, -0.42f, -0.42f) < 0.045f) return new Color(0.3f, 0.75f, 0.3f, 1f);
                return new Color(0f, 0f, 0f, 0f);
            }
            if (Mathf.Abs(v) < 0.028f) return new Color(0.16f, 0.55f, 0.22f, 1f);            // middle vein
            float side = Mathf.Abs(Mathf.Repeat(u * 3.2f + Mathf.Abs(v) * 2.4f, 1f) - 0.5f);
            if (side < 0.05f) return new Color(0.22f, 0.66f, 0.26f, 1f);                     // side veins
            return new Color(0.42f + v * 0.2f, 0.92f, 0.4f, 1f);
        }

        static Color Burst(float x, float y)
        {
            float d = Mathf.Sqrt(x * x + y * y);
            float a = Mathf.Atan2(y, x);
            float spike = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 4f)), 2.2f);
            float small = Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 4f)), 6f);
            float edge = 0.3f + 0.4f * spike + 0.16f * small;
            if (d > edge) return new Color(0f, 0f, 0f, 0f);
            if (d < 0.17f) return new Color(1f, 0.97f, 0.75f, 1f);
            if (d < 0.3f) return new Color(1f, 0.75f, 0.25f, 1f);
            return new Color(1f, 0.3f, 0.14f, 1f);
        }

        static Color Hole(float x, float y)
        {
            float d = Mathf.Sqrt(x * x + y * y);
            // a tilted flat ring around a dark ball
            float u = x * 0.966f + y * 0.259f, v = (y * 0.966f - x * 0.259f) / 0.3f;
            float disc = Mathf.Sqrt(u * u + v * v);
            bool front = v < 0f;
            if (disc > 0.52f && disc < 0.74f && (front || d > 0.3f)) return new Color(0.8f, 0.55f, 1f, 1f);
            if (d < 0.2f) return new Color(0.02f, 0.01f, 0.05f, 1f);
            if (d < 0.3f) return new Color(0.72f, 0.42f, 1f, 1f);
            if (d < 0.36f) return new Color(0.45f, 0.25f, 0.8f, 0.6f);
            return new Color(0f, 0f, 0f, 0f);
        }

        static readonly float[] TwistY = { 0.5f, 0.27f, 0.04f, -0.19f, -0.42f, -0.62f };
        static readonly float[] TwistW = { 0.56f, 0.46f, 0.35f, 0.25f, 0.15f, 0.06f };
        static readonly float[] TwistX = { 0.05f, -0.06f, 0.05f, -0.04f, 0.04f, 0f };

        static Color Twister(float x, float y)
        {
            for (int k = 0; k < TwistY.Length; k++)
            {
                if (Seg(x, y, TwistX[k] - TwistW[k], TwistY[k], TwistX[k] + TwistW[k], TwistY[k]) < 0.075f)
                    return new Color(0.66f + k * 0.04f, 0.96f, 0.93f, 1f);
            }
            return new Color(0f, 0f, 0f, 0f);
        }
    }
}
