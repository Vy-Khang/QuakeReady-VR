using UnityEngine;
using UnityEngine.Rendering;

namespace QuakeReady
{
    // Scanned things from Quixel Megascans (Assets/QuakeReady/Megascans): ground, leaves, grass clumps, bushes.
    // The builder fills this in when the files are there. Everything still works without it (then all is made in code).
    public class QRScans : MonoBehaviour
    {
        public Texture2D groundAlbedo, groundDetail, groundNormal;
        public Texture2D twigLeaves, twigBlossom;
        public Texture2D clumpTex, tundraTex, bushTex;
        public Mesh[] clumps, tundra, bushes;
        public Texture2D rockTex, rockNormal, rubbleTex, rubbleNormal;
        public Mesh[] rocks, rubble;            // scanned boulders, and a heap of broken concrete

        [Header("Pictures painted for this game (Assets/QuakeReady/Textures)")]
        public Texture2D planks;
        public Texture2D planksN, timber, timberN, shingles, shinglesN, masonry, masonryN, concrete, concreteN;
        public Texture2D ceilingTile, crackA, crackB, peelA, peelB, stain, dust;
        public Texture2D wallPaint, wallPaintN, wallDado, wallDadoN, grime, streaks, peelC, peelD, floorDirt;   // old school walls
        public Texture2D fireSheet, smokeSheet;      // 4 x 4 pictures of one flame, 2 x 2 puffs of smoke

        public const int Clump = 0, Tundra = 1, Bush = 2, Rock = 3, Rubble = 4;

        readonly Material[] mats = new Material[5];
        readonly Material[] burnt = new Material[3];
        readonly Material[] frozen = new Material[3];

        public bool HasGrass { get { return (clumps != null && clumps.Length > 0 && clumpTex != null) || (tundra != null && tundra.Length > 0 && tundraTex != null); } }
        public bool HasBushes { get { return bushes != null && bushes.Length > 0 && bushTex != null; } }

        Mesh[] Meshes(int kind) { return kind == Clump ? clumps : (kind == Tundra ? tundra : (kind == Bush ? bushes : (kind == Rock ? rocks : rubble))); }
        Texture2D Picture(int kind) { return kind == Clump ? clumpTex : (kind == Tundra ? tundraTex : (kind == Bush ? bushTex : (kind == Rock ? rockTex : rubbleTex))); }
        public bool Has(int kind) { Mesh[] m = Meshes(kind); return m != null && m.Length > 0 && Picture(kind) != null; }

        // the material of a kind of plant: the scanned picture, cut out, moving in the wind
        public Material Mat(int kind)
        {
            if (mats[kind] == null && kind >= Rock)
            {
                // stone: the scanned colours with their relief
                Material m = QRFx.LitTextured(Picture(kind));
                QRFx.SetColor(m, Color.white);
                Texture2D relief = kind == Rock ? rockNormal : rubbleNormal;
                if (relief != null && m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", relief);
                    m.EnableKeyword("_NORMALMAP");
                }
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
                mats[kind] = m;
            }
            if (mats[kind] == null)
            {
                Color tint = kind == Bush ? new Color(1f, 1.04f, 0.98f) : new Color(1f, 1.05f, 0.92f);
                mats[kind] = QRNature.LeafCards(tint, kind == Bush ? 0.008f : 0.012f, kind == Bush ? 0.12f : 0.55f, Picture(kind));
            }
            return mats[kind];
        }

        // the same plant after a fire / under ice
        public Material Burnt(int kind)
        {
            if (burnt[kind] == null)
            {
                burnt[kind] = QRNature.LeafCards(new Color(0.16f, 0.14f, 0.12f), 0f, 0.05f, Picture(kind));
                if (burnt[kind].HasProperty("_Override")) burnt[kind].SetColor("_Override", new Color(0.1f, 0.085f, 0.07f, 0.9f));
            }
            return burnt[kind];
        }

        public Material Frozen(int kind)
        {
            if (frozen[kind] == null)
            {
                frozen[kind] = QRNature.LeafCards(new Color(0.8f, 0.92f, 1f), 0f, 0.02f, Picture(kind));
                if (frozen[kind].HasProperty("_Override")) frozen[kind].SetColor("_Override", new Color(0.84f, 0.94f, 1f, 0.85f));
            }
            return frozen[kind];
        }

        // Puts one plant under 'parent': its foot at 'localPos', about 'height' metres high (at most 3.4 times its
        // real size, so low wide clumps stay low), turned by 'yaw'.
        public MeshRenderer Place(Transform parent, int kind, Vector3 localPos, float height, float yaw, int pick)
        {
            Mesh[] list = Meshes(kind);
            if (list == null || list.Length == 0) return null;
            Mesh mesh = null;
            for (int tries = 0; tries < list.Length && mesh == null; tries++)
            {
                Mesh m = list[(Mathf.Abs(pick) + tries) % list.Length];
                if (m != null && m.vertexCount >= 50) mesh = m;         // a flat card with a picture of a plant is not used
            }
            if (mesh == null) return null;
            Bounds b = mesh.bounds;
            float s = Mathf.Min(height / Mathf.Max(0.001f, b.size.y), kind >= Rock ? 8f : 3.4f);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            var foot = new Vector3(b.center.x, b.min.y, b.center.z);
            var g = new GameObject(kind == Bush ? "Bush" : (kind == Rock ? "Rock" : (kind == Rubble ? "Rubble" : "Grass_Clump")));
            g.transform.SetParent(parent, false);
            g.transform.localRotation = rot;
            g.transform.localScale = Vector3.one * s;
            g.transform.localPosition = localPos - rot * (foot * s);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat(kind);
            r.shadowCastingMode = kind >= Bush ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return r;
        }

        // A NEW lit material for walls, roofs and beams: the picture repeats every 'metres' (the meshes have their
        // texture coordinates in metres), with its relief when there is one.
        public static Material Surface(Texture2D picture, Texture2D relief, float metres, Color tint, float smooth)
        {
            Material m = QRFx.LitTextured(picture);
            QRFx.SetColor(m, tint);
            var scale = new Vector2(1f / metres, 1f / metres);
            m.mainTextureScale = scale;
            if (relief != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", relief);
                m.SetTextureScale("_BumpMap", scale);
                m.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        // a ground material that shows the scanned grass (repeated every 'metres')
        public Material Ground(float metres, float size, Color tint, bool relief)
        {
            if (groundAlbedo == null) return null;
            Material m = QRFx.LitTextured(groundAlbedo);
            QRFx.SetColor(m, tint);
            m.mainTextureScale = new Vector2(size / metres, size / metres);
            // relief needs a mesh with tangents (the flat quads of QRFx have none)
            if (relief && groundNormal != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", groundNormal);
                m.SetTextureScale("_BumpMap", new Vector2(size / metres, size / metres));
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }
    }
}
