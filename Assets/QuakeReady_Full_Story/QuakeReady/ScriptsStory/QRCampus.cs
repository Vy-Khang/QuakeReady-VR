using UnityEngine;
using UnityEngine.Rendering;

namespace QuakeReady
{
    // The land around the school, made in code when the scene starts (no model files):
    // real trees (QRNature), a lawn of grass blades, far trees and soft hills up to the horizon.
    // The builder puts this object in the middle of the sports field and fills in the lists.
    public class QRCampus : MonoBehaviour
    {
        [Header("Shaders (set by the builder, so they are also inside a build)")]
        public Material leavesBase;
        public Material grassBase;
        public QRScans scans;                   // scanned ground, leaves and plants (optional)

        [Header("Trees: x, z (from this object), size, 0 = leafy / 1 = pine / 2 = in blossom")]
        public Vector4[] trees;

        [Header("Hedges: lines of bushes (x, z -> x, z)")]
        public Vector4[] hedges;

        [Header("Lawn")]
        public Vector2 lawnMin = new Vector2(-36f, -30f);
        public Vector2 lawnMax = new Vector2(39f, 33f);
        public Rect[] keepClear;                // no grass here (x, z, width, depth)
        public float grassHeight = 0.5f;

        [Header("Far away")]
        public int farTrees = 70;
        public float flatTo = 78f, hillsFullAt = 160f;

        void Awake()
        {
            if (leavesBase != null) QRNature.leavesBase = leavesBase;
            if (grassBase != null) QRFx.grassBase = grassBase;
            QRNature.scans = scans;
            QRNature.groundY = transform.position.y;
            QRNature.Palette pal = QRNature.DefaultPalette();
            QRNature.Palette pink = QRNature.BlossomPalette();
            var rnd = new System.Random(21);

            // the trees of the school yard
            Transform treeRoot = new GameObject("Trees").transform;
            treeRoot.SetParent(transform, false);
            int count = 0;
            if (trees != null)
            {
                for (int i = 0; i < trees.Length; i++)
                    AddTree(treeRoot, new Vector3(trees[i].x, 0f, trees[i].y), trees[i].z, trees[i].w > 0.5f && trees[i].w < 1.5f, true, count++, trees[i].w > 1.5f ? pink : pal);
            }
            // trees further away, also on the hills
            for (int i = 0; i < farTrees; i++)
            {
                float ang = i / (float)farTrees * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.3f;
                float dist = 40f + (float)rnd.NextDouble() * (i % 3 == 0 ? 25f : 85f);
                float x = Mathf.Cos(ang) * dist, z = Mathf.Sin(ang) * dist;
                if (Blocked(x, z, 4f)) continue;
                bool pine = Mathf.PerlinNoise(x * 0.03f + 9f, z * 0.03f + 4f) > 0.5f ? rnd.NextDouble() < 0.75 : rnd.NextDouble() < 0.2;
                AddTree(treeRoot, new Vector3(x, QRNature.Height(x, z, flatTo, hillsFullAt) - 0.15f, z), 1f + (float)rnd.NextDouble() * 0.6f, pine, dist < 60f, count++, !pine && i % 8 == 3 ? pink : pal);
            }

            // the lawn
            Material g0 = QRFx.Grass(Color.white, 0.1f);
            if (g0 != null)
            {
                Material[] mats = { g0, QRFx.Grass(new Color(0.9f, 1f, 0.88f), 0.1f), QRFx.Grass(new Color(1.05f, 1f, 0.82f), 0.1f) };
                var meshes = new Mesh[4];
                for (int i = 0; i < meshes.Length; i++) meshes[i] = QRNature.GrassPatch(90 + i * 7, 230, 3f, grassHeight, false);
                Transform lawn = new GameObject("Lawn").transform;
                lawn.SetParent(transform, false);
                for (float z = lawnMin.y + 1.5f; z < lawnMax.y; z += 3f)
                {
                    for (float x = lawnMin.x + 1.5f; x < lawnMax.x; x += 3f)
                    {
                        if (Blocked(x, z, 1.5f)) continue;
                        var cell = new GameObject("Grass");
                        cell.transform.SetParent(lawn, false);
                        cell.transform.localPosition = new Vector3(x, 0f, z);
                        cell.transform.localRotation = Quaternion.Euler(0f, rnd.Next(4) * 90f, 0f);
                        cell.AddComponent<MeshFilter>().sharedMesh = meshes[rnd.Next(meshes.Length)];
                        var r = cell.AddComponent<MeshRenderer>();
                        r.sharedMaterial = mats[rnd.Next(mats.Length)];
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        if (scans != null && scans.HasGrass && rnd.NextDouble() < 0.65)
                            scans.Place(cell.transform, scans.Has(QRScans.Tundra) && rnd.NextDouble() < 0.3 ? QRScans.Tundra : QRScans.Clump,
                                new Vector3(((float)rnd.NextDouble() - 0.5f) * 2f, 0f, ((float)rnd.NextDouble() - 0.5f) * 2f), 0.35f + (float)rnd.NextDouble() * 0.3f, (float)rnd.NextDouble() * 360f, rnd.Next(1000));
                    }
                }
            }

            // hedges: scanned bushes in a row
            if (scans != null && scans.HasBushes && hedges != null)
            {
                Transform hedgeRoot = new GameObject("Hedges").transform;
                hedgeRoot.SetParent(transform, false);
                for (int i = 0; i < hedges.Length; i++)
                {
                    var from = new Vector3(hedges[i].x, 0f, hedges[i].y);
                    var to = new Vector3(hedges[i].z, 0f, hedges[i].w);
                    int n = Mathf.Max(1, Mathf.RoundToInt((to - from).magnitude / 1.1f));
                    for (int k = 0; k <= n; k++)
                        scans.Place(hedgeRoot, QRScans.Bush, Vector3.Lerp(from, to, k / (float)n) + new Vector3((float)rnd.NextDouble() * 0.2f, -0.03f, (float)rnd.NextDouble() * 0.2f),
                            1f + (float)rnd.NextDouble() * 0.35f, (float)rnd.NextDouble() * 360f, k + i * 7);
                }
            }

            // scanned rocks: small ones at the foot of some trees, boulders on the land around the school
            if (scans != null && scans.Has(QRScans.Rock))
            {
                Transform rockRoot = new GameObject("Rocks").transform;
                rockRoot.SetParent(transform, false);
                if (trees != null)
                {
                    for (int i = 0; i < trees.Length; i += 2)
                    {
                        float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = 0.9f + (float)rnd.NextDouble() * 0.7f;
                        float x = trees[i].x + Mathf.Cos(a) * d, z = trees[i].y + Mathf.Sin(a) * d;
                        if (Blocked(x, z, 0.6f)) continue;
                        scans.Place(rockRoot, QRScans.Rock, new Vector3(x, -0.04f, z), 0.2f + (float)rnd.NextDouble() * 0.28f, (float)rnd.NextDouble() * 360f, i);
                    }
                }
                for (int i = 0; i < 14; i++)
                {
                    float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = 48f + (float)rnd.NextDouble() * 50f;
                    float x = Mathf.Cos(a) * d, z = Mathf.Sin(a) * d;
                    if (Blocked(x, z, 5f)) continue;
                    scans.Place(rockRoot, QRScans.Rock, new Vector3(x, QRNature.Height(x, z, flatTo, hillsFullAt) - 0.1f, z), 0.7f + (float)rnd.NextDouble() * 1.2f, (float)rnd.NextDouble() * 360f, i + 30);
                }
            }

            QRNature.Hills(transform, flatTo - 8f, flatTo, hillsFullAt);
        }

        // inside one of the "keep clear" rectangles (made wider by 'margin')?
        bool Blocked(float x, float z, float margin)
        {
            if (keepClear == null) return false;
            for (int i = 0; i < keepClear.Length; i++)
            {
                Rect k = keepClear[i];
                if (x > k.xMin - margin && x < k.xMax + margin && z > k.yMin - margin && z < k.yMax + margin) return true;
            }
            return false;
        }

        static void AddTree(Transform root, Vector3 pos, float size, bool pine, bool near, int index, QRNature.Palette pal)
        {
            var g = new GameObject(pine ? "Pine" : "Tree");
            g.transform.SetParent(root, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0f, (index * 67) % 360, 0f);
            g.transform.localScale = Vector3.one * size;
            QRNature.Build(g.transform, index % 5, pine, near, near, pal);
        }
    }
}
