using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuakeReady
{
    // Act 3 world, made completely in code (no model files):
    // a meadow of grass cells that can burn, freeze and bloom, trees, block buildings that can be blown apart,
    // far hills and clouds, and the particle systems every spell shares.
    public class IsekaiWorld : MonoBehaviour
    {
        public const int N = 36;               // grass cells per side
        public const float Cell = 1.5f;        // metres per cell
        public const float Half = N * Cell * 0.5f;
        public const byte Grass = 0, Bloom = 1, Burning = 2, Burnt = 3, Frozen = 4, Bare = 5;

        public static IsekaiWorld Instance { get; private set; }

        public ParticleSystem flames, smoke, sparks, snow, petals, blaze, motes;
        public QRScans scans;                  // scanned ground and plants (optional)
        public GameObject gatePortal;          // the glowing door inside the Gate of Trials
        public Vector3 gatePos = new Vector3(0f, 0f, 24f);
        public float fireSpread = 0.02f;       // chance per neighbour every 0.2 s

        class TreeInfo
        {
            public Vector3 pos;
            public GameObject[] leaves;
            public Vector3[] leafScale;
            public Material[] leafMat;
            public Renderer trunk;
            public bool alive, pine;
            public float burnT, grow = 1f;
            public QRFlame[] fire;
        }

        readonly QRFlame[] cellFire = new QRFlame[N * N];     // the flames with a body that stand on a burning cell (QRMagic.Flames)
        readonly byte[] state = new byte[N * N];
        readonly float[] timer = new float[N * N];
        readonly float[] height = new float[N * N];
        readonly float[] heightTo = new float[N * N];
        readonly float[] yaw = new float[N * N];
        readonly Transform[] cellT = new Transform[N * N];
        readonly MeshRenderer[] cellR = new MeshRenderer[N * N];
        readonly GameObject[] flowers = new GameObject[N * N];
        readonly GameObject[] wild = new GameObject[N * N];      // wild flowers that are there from the start
        readonly MeshRenderer[] cellPlant = new MeshRenderer[N * N];     // a scanned clump of grass in this cell
        readonly byte[] cellPlantKind = new byte[N * N];
        readonly List<int> toIgnite = new List<int>();
        readonly List<TreeInfo> trees = new List<TreeInfo>();
        readonly List<Rigidbody> blocks = new List<Rigidbody>();

        readonly Light[] fireLights = new Light[3];
        readonly Vector3[] fireAt = new Vector3[3];
        readonly float[] fireNear = new float[3];
        readonly List<Light> lanterns = new List<Light>();
        readonly List<float> lanternPower = new List<float>();
        readonly List<Transform> chimneys = new List<Transform>();
        Transform eye;
        float chimneyT;

        Material[] grassMats, flowerMats;
        Material burntMat, frozenMat, trunkMat, trunkBurntMat, leafFireMat, pineFireMat;
        QRNature.Palette greens;
        bool grassShader;
        Mesh[] grassMeshes, outerMeshes, flowerMeshes;
        Texture2D groundTex;
        bool groundDirty;
        float tick;
        Transform cloudRoot, grassRoot, blockRoot;

        static readonly Color[] GroundColors =
        {
            new Color(0.22f, 0.47f, 0.15f),   // grass
            new Color(0.25f, 0.52f, 0.17f),   // bloom
            new Color(0.25f, 0.18f, 0.08f),   // burning
            new Color(0.11f, 0.09f, 0.07f),   // burnt
            new Color(0.78f, 0.90f, 0.98f),   // frozen
            new Color(0.66f, 0.50f, 0.32f),   // bare (path)
        };
        static readonly Color[] FlowerColors =
        {
            new Color(0.95f, 0.14f, 0.12f), new Color(0.3f, 0.42f, 1f), new Color(1f, 0.52f, 0.78f), new Color(1f, 0.86f, 0.25f), new Color(1f, 1f, 1f),
        };
        static readonly Color FireA = new Color(1f, 0.45f, 0.1f, 1f), FireB = new Color(1f, 0.85f, 0.3f, 1f);
        static readonly Color SmokeCol = new Color(0.2f, 0.2f, 0.22f, 0.5f);

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        // ================================================================== build
        public void Build()
        {
            // particles shared by every effect
            // flames are pointed tongues, smoke is puffy, petals are small leaves, snow sparkles;
            // 'blaze' is burning smoke (the ball of an explosion), 'motes' are points of light that float up
            // (with the painted sheets: licking flames with their own colours, and four different puffs of smoke)
            bool fireSheet = scans != null && scans.fireSheet != null;
            Texture flameTex = fireSheet ? (Texture)scans.fireSheet : QRFx.FlameTex;
            Texture smokeTex = scans != null && scans.smokeSheet != null ? (Texture)scans.smokeSheet : QRFx.SmokeTex;
            bool smokeSheet = smokeTex != QRFx.SmokeTex;
            flames = QRFx.MakeParticles("FX_Flames", transform, QRFx.Additive(flameTex, Color.white), 6000, -0.05f, 0.35f, 0f);
            smoke = QRFx.MakeParticles("FX_Smoke", transform, QRFx.Alpha(smokeTex, Color.white), 2500, -0.02f, 2.4f, 0.2f);
            sparks = QRFx.MakeParticles("FX_Sparks", transform, QRFx.Additive(QRFx.DotTex, Color.white), 3500, 0.6f, 0.2f, 0f);
            snow = QRFx.MakeParticles("FX_Snow", transform, QRFx.Additive(QRFx.SparkTex, Color.white), 2000, 0.15f, 0.4f, 0f);
            petals = QRFx.MakeParticles("FX_Petals", transform, QRFx.Alpha(QRFx.LeafTex, Color.white), 2000, -0.03f, 0.6f, 0.15f);
            blaze = QRFx.MakeParticles("FX_Blaze", transform, QRFx.Additive(smokeTex, Color.white), 1500, -0.03f, 1.9f, 0.08f);
            motes = QRFx.MakeParticles("FX_Motes", transform, QRFx.Additive(QRFx.SparkTex, Color.white), 2000, -0.04f, 0.3f, 0.2f);
            ParticleSystem body = QRFx.MakeParticles("FX_Flame_Body", transform, QRFx.Alpha(flameTex, Color.white), 6000, -0.05f, 0.35f, 0f);
            body.GetComponent<ParticleSystemRenderer>().sortingOrder = -1;
            QRFx.flameGlow = flames;
            QRFx.flameBody = body;
            QRFx.flameSheet = fireSheet;
            if (fireSheet)
            {
                QRFx.FlameLook(flames);
                QRFx.FlameLook(body);
            }
            if (smokeSheet)
            {
                QRFx.UseSheet(smoke, 2, false);
                QRFx.UseSheet(blaze, 2, false);
            }
            QRFx.Turbulence(smoke, 0.5f, 0.35f);
            QRFx.Turbulence(motes, 0.5f, 0.6f);

            // light from the fires: a few lamps that jump to the burning places closest to the player
            for (int i = 0; i < fireLights.Length; i++)
            {
                var fl = new GameObject("Fire_Light").AddComponent<Light>();
                fl.transform.SetParent(transform, false);
                fl.type = LightType.Point;
                fl.color = new Color(1f, 0.5f, 0.18f);
                fl.range = 9f;
                fl.intensity = 0f;
                fl.shadows = LightShadows.None;
                fl.enabled = false;
                fireLights[i] = fl;
            }
            foreach (ParticleSystem turning in new[] { smoke, petals, blaze })
            {
                var main = turning.main;
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var rot = turning.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            }

            // the meadow shader (wind, colour from the mesh, sun shadows). When it is missing: plain Lit / Unlit materials.
            // (a little darker and less yellow than pure grass green: closer to a real meadow, and it fits the timber houses)
            Material g0 = QRFx.Grass(new Color(0.8f, 0.86f, 0.74f), 0.17f);
            grassShader = g0 != null;
            if (grassShader)
            {
                grassMats = new[] { g0, QRFx.Grass(new Color(0.72f, 0.85f, 0.66f), 0.17f), QRFx.Grass(new Color(0.88f, 0.86f, 0.64f), 0.17f) };
                burntMat = QRFx.Grass(Color.white, 0.02f);
                burntMat.SetColor("_Override", new Color(0.1f, 0.085f, 0.07f, 1f));
                frozenMat = QRFx.Grass(Color.white, 0.02f);
                frozenMat.SetColor("_Override", new Color(0.84f, 0.94f, 1f, 0.92f));
                Material bloom = QRFx.Grass(new Color(1.15f, 1.15f, 1.15f), 0.17f);     // the colours are in the flower meshes
                flowerMats = new[] { bloom, bloom, bloom, bloom, bloom };
            }
            else
            {
                grassMats = new[] { QRFx.Lit(new Color(0.36f, 0.70f, 0.22f)), QRFx.Lit(new Color(0.30f, 0.64f, 0.20f)), QRFx.Lit(new Color(0.42f, 0.74f, 0.26f)) };
                burntMat = QRFx.Lit(new Color(0.09f, 0.08f, 0.07f));
                frozenMat = QRFx.Lit(new Color(0.82f, 0.93f, 1f));
                flowerMats = new[]
                {
                    QRFx.Unlit(new Color(0.95f, 0.25f, 0.25f)), QRFx.Unlit(new Color(0.35f, 0.45f, 1f)), QRFx.Unlit(new Color(1f, 0.6f, 0.85f)),
                    QRFx.Unlit(new Color(1f, 0.95f, 0.5f)), QRFx.Unlit(new Color(1f, 1f, 1f)),
                };
            }
            // trees: bark, three greens for the crown, two for the pines; burning leaves glow orange
            greens = QRNature.DefaultPalette();
            trunkMat = greens.bark;
            leafFireMat = QRNature.LeafCards(new Color(1f, 0.5f, 0.12f), 0.05f, 0.1f, QRNature.LeafCardTex);
            pineFireMat = QRNature.LeafCards(new Color(1f, 0.5f, 0.12f), 0.03f, 0.06f, QRNature.PineCardTex);
            foreach (Material fm in new[] { leafFireMat, pineFireMat })
            {
                if (!fm.HasProperty("_Override")) continue;
                fm.SetColor("_Override", new Color(1f, 0.42f, 0.08f, 0.92f));
                fm.SetFloat("_Glow", 0.55f);
            }
            trunkBurntMat = QRFx.Lit(new Color(0.1f, 0.08f, 0.07f));
            grassMeshes = new Mesh[4];
            for (int i = 0; i < grassMeshes.Length; i++) grassMeshes[i] = QRNature.GrassPatch(11 + i * 7, 190, Cell, 1f, !grassShader);
            outerMeshes = new Mesh[3];
            for (int i = 0; i < outerMeshes.Length; i++) outerMeshes[i] = QRNature.GrassPatch(51 + i * 5, 200, 3f, 1f, !grassShader);
            // flowers: red poppies, blue, pink, yellow, white (two patches of every colour)
            flowerMeshes = new Mesh[FlowerColors.Length * 2];
            for (int i = 0; i < flowerMeshes.Length; i++) flowerMeshes[i] = QRNature.FlowerPatch(5 + i * 3, 13, Cell, FlowerColors[i / 2], !grassShader);

            BuildGround();
            BuildGrass();
            BuildTrees();
            BuildStructures();
            BuildScenery();
        }

        void BuildGround()
        {
            // one solid floor for the whole world (top at y = 0)
            var floor = new GameObject("Ground_Collider");
            floor.transform.SetParent(transform, false);
            var bc = floor.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, -0.5f, 0f);
            bc.size = new Vector3(500f, 1f, 500f);

            Material farM = scans != null ? scans.Ground(3.2f, 140f, new Color(0.8f, 0.95f, 0.72f), false) : null;
            QRFx.Decal("Far_Ground", new Vector3(0f, -0.03f, 0f), 140f, farM != null ? farM : QRFx.Lit(new Color(0.24f, 0.48f, 0.16f))).transform.SetParent(transform, true);

            // the meadow floor: one pixel per grass cell, so scorch marks and ice are soft blobs
            groundTex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            groundTex.wrapMode = TextureWrapMode.Clamp;
            groundTex.filterMode = FilterMode.Bilinear;
            Material meadowM = QRFx.LitTextured(groundTex);
            if (scans != null && scans.groundDetail != null && meadowM.HasProperty("_DetailAlbedoMap"))
            {
                // the colours of the meadow (grass, burnt, ice, path) with the scanned ground over them
                meadowM.SetTexture("_DetailAlbedoMap", scans.groundDetail);
                meadowM.SetTextureScale("_DetailAlbedoMap", new Vector2(17f, 17f));
                if (meadowM.HasProperty("_DetailAlbedoMapScale")) meadowM.SetFloat("_DetailAlbedoMapScale", 1f);
                meadowM.EnableKeyword("_DETAIL_MULX2");
            }
            GameObject meadow = QRFx.Decal("Meadow_Ground", new Vector3(0f, 0.01f, 0f), N * Cell, meadowM);
            meadow.transform.SetParent(transform, true);
            meadow.GetComponent<MeshRenderer>().receiveShadows = true;
        }

        void BuildGrass()
        {
            grassRoot = new GameObject("Grass").transform;
            grassRoot.SetParent(transform, false);
            var rnd = new System.Random(42);
            for (int z = 0; z < N; z++)
            {
                for (int x = 0; x < N; x++)
                {
                    int i = z * N + x;
                    // a dirt path winds from the start (south) to the Gate of Trials (north)
                    float cx = -Half + (x + 0.5f) * Cell, cz = -Half + (z + 0.5f) * Cell;
                    float pathX = Mathf.Sin(cz * 0.16f) * 2.2f;
                    bool path = Mathf.Abs(cx - pathX) < 1.3f || QRVillage.Covers(cx, cz);
                    height[i] = 1f;
                    heightTo[i] = 1f;
                    if (path)
                    {
                        state[i] = Bare;
                        groundTex.SetPixel(x, z, GroundColors[Bare]);
                        continue;
                    }
                    state[i] = Grass;
                    groundTex.SetPixel(x, z, GroundColors[Grass]);
                    var g = new GameObject("Cell");
                    g.transform.SetParent(grassRoot, false);
                    g.transform.localPosition = new Vector3(cx, 0f, cz);
                    yaw[i] = rnd.Next(4) * 90f;
                    g.transform.localRotation = Quaternion.Euler(0f, yaw[i], 0f);
                    g.AddComponent<MeshFilter>().sharedMesh = grassMeshes[rnd.Next(grassMeshes.Length)];
                    var r = g.AddComponent<MeshRenderer>();
                    r.sharedMaterial = grassMats[rnd.Next(grassMats.Length)];
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    cellT[i] = g.transform;
                    cellR[i] = r;
                    if (scans != null && scans.HasGrass && rnd.NextDouble() < 0.8)
                    {
                        int plantKind = scans.Has(QRScans.Tundra) && (!scans.Has(QRScans.Clump) || rnd.NextDouble() < 0.35) ? QRScans.Tundra : QRScans.Clump;
                        var at = new Vector3(((float)rnd.NextDouble() - 0.5f) * 0.9f, 0f, ((float)rnd.NextDouble() - 0.5f) * 0.9f);
                        cellPlant[i] = scans.Place(g.transform, plantKind, at, 0.5f + (float)rnd.NextDouble() * 0.4f, (float)rnd.NextDouble() * 360f, rnd.Next(1000));
                        cellPlantKind[i] = (byte)plantKind;
                    }

                    // wild flowers: fields of red and blue, and single flowers everywhere
                    float field = Mathf.PerlinNoise(cx * 0.11f + 31.7f, cz * 0.11f + 12.3f);
                    double pick = rnd.NextDouble();
                    int kind = -1;
                    if (field > 0.63f && pick < 0.85) kind = 0;
                    else if (field < 0.3f && pick < 0.7) kind = 1;
                    else if (pick < 0.18) kind = 2 + rnd.Next(3);
                    if (kind >= 0)
                    {
                        var w = new GameObject("Wild_Flowers");
                        w.transform.SetParent(g.transform, false);
                        w.AddComponent<MeshFilter>().sharedMesh = flowerMeshes[kind * 2 + rnd.Next(2)];
                        var wr = w.AddComponent<MeshRenderer>();
                        wr.sharedMaterial = flowerMats[kind];
                        wr.shadowCastingMode = ShadowCastingMode.Off;
                        wild[i] = w;
                    }
                }
            }
            groundTex.Apply();

            // thinner grass around the meadow, so that it does not end in a hard line
            for (int oz = -16; oz < 16; oz++)
            {
                for (int ox = -16; ox < 16; ox++)
                {
                    float px = (ox + 0.5f) * 3f, pz = (oz + 0.5f) * 3f;
                    if (Mathf.Abs(px) < Half && Mathf.Abs(pz) < Half) continue;
                    var og = new GameObject("Outer_Grass");
                    og.transform.SetParent(grassRoot, false);
                    og.transform.localPosition = new Vector3(px, GroundHeight(px, pz), pz);
                    og.transform.localRotation = Quaternion.Euler(0f, rnd.Next(4) * 90f, 0f);
                    og.AddComponent<MeshFilter>().sharedMesh = outerMeshes[rnd.Next(outerMeshes.Length)];
                    var outer = og.AddComponent<MeshRenderer>();
                    outer.sharedMaterial = grassMats[rnd.Next(grassMats.Length)];
                    outer.shadowCastingMode = ShadowCastingMode.Off;
                    if (scans != null && scans.HasGrass && rnd.NextDouble() < 0.7)
                        scans.Place(og.transform, scans.Has(QRScans.Tundra) && rnd.NextDouble() < 0.5 ? QRScans.Tundra : QRScans.Clump,
                            new Vector3(((float)rnd.NextDouble() - 0.5f) * 2f, 0f, ((float)rnd.NextDouble() - 0.5f) * 2f), 0.5f + (float)rnd.NextDouble() * 0.5f, (float)rnd.NextDouble() * 360f, rnd.Next(1000));
                }
            }
        }

        void BuildTrees()
        {
            var root = new GameObject("Trees").transform;
            root.SetParent(transform, false);
            // x, z, leaves (1) or dead (0), pine (1)
            float[] inside =
            {
                -20f, -19f, 1f, 0f,   -8f, -13f, 1f, 0f,   9f, -17f, 1f, 1f,   22f, -21f, 1f, 0f,   -22f, 9f, 1f, 1f,   -6f, 14f, 1f, 0f,
                8f, 17f, 1f, 0f,   22f, 19f, 1f, 1f,   21f, 1f, 1f, 0f,   -19f, 21f, 1f, 0f,   6f, -6f, 0f, 0f,   -10f, 19f, 0f, 0f,
                -23f, -6f, 1f, 1f,   15f, -24f, 1f, 0f,   -14f, -23f, 1f, 1f,   24f, 11f, 1f, 0f,
            };
            var rnd = new System.Random(9);
            for (int i = 0; i < inside.Length; i += 4)
                AddTree(root, new Vector3(inside[i], 0f, inside[i + 1]), 0.95f + (float)rnd.NextDouble() * 0.25f, inside[i + 2] > 0.5f, inside[i + 3] > 0.5f, true, i == 12 || i == 36);
            // a forest around the meadow, on the hills: leafy trees and pines, some of them in small groups
            for (int i = 0; i < 110; i++)
            {
                float ang = i / 110f * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.25f;
                float dist = 31f + (float)rnd.NextDouble() * (i % 3 == 0 ? 20f : 78f);
                float x = Mathf.Cos(ang) * dist, z = Mathf.Sin(ang) * dist;
                bool pine = Mathf.PerlinNoise(x * 0.03f + 9f, z * 0.03f + 4f) > 0.5f ? rnd.NextDouble() < 0.8 : rnd.NextDouble() < 0.2;
                AddTree(root, new Vector3(x, GroundHeight(x, z) - 0.15f, z), 1f + (float)rnd.NextDouble() * 0.7f, true, pine, dist < 52f, !pine && i % 9 == 4);
            }
        }

        // a leafy tree (branches, a crown of leaf clusters) or a pine (layers of needles). 'near' trees are richer and throw shadows.
        void AddTree(Transform root, Vector3 pos, float size, bool leafy, bool pine, bool near, bool blossom)
        {
            var g = new GameObject(pine ? "Pine" : "Tree");
            g.transform.SetParent(root, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0f, (trees.Count * 67) % 360, 0f);
            g.transform.localScale = Vector3.one * size;
            float far2 = pos.x * pos.x + pos.z * pos.z;
            bool rich = near && far2 < 34f * 34f;                 // every twig for the trees you can walk up to
            QRNature.Built built = QRNature.Build(g.transform, trees.Count % 5, pine, rich, near && far2 < 44f * 44f, blossom ? QRNature.BlossomPalette() : greens);
            var tree = new TreeInfo();
            tree.pos = pos;
            tree.pine = pine;
            tree.trunk = built.trunk;
            tree.leaves = built.leaves;
            tree.leafScale = built.leafScale;
            tree.leafMat = built.leafMat;
            for (int i = 0; i < tree.leaves.Length; i++) tree.leaves[i].SetActive(leafy);
            tree.alive = leafy;
            if (!leafy) tree.trunk.sharedMaterial = trunkBurntMat;
            trees.Add(tree);
        }

        // a block that stands still until a spell wakes it up
        public Rigidbody AddBlock(Vector3 pos, Vector3 size, Material mat, bool kinematic)
        {
            if (blockRoot == null)
            {
                blockRoot = new GameObject("Blocks").transform;
                blockRoot.SetParent(transform, false);
            }
            GameObject g = QRFx.Box("Block", blockRoot, pos, size, mat, true);
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = Mathf.Max(10f, size.x * size.y * size.z * 300f);
            rb.isKinematic = kinematic;
            blocks.Add(rb);
            return rb;
        }

        // adopt a body made somewhere else (pieces of the Titan) so the spells can throw it around
        public void AddBody(Rigidbody rb) { if (rb != null) blocks.Add(rb); }

        static readonly Texture2D[] blockTex = new Texture2D[4];

        // a lit material with a pattern on every block: 0 = stones with mortar, 1 = plaster, 2 = wood grain, 3 = roof tiles
        static Material Patterned(Color c, int kind)
        {
            if (blockTex[kind] == null)
            {
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        float u = x / (float)n, v = y / (float)n, k;
                        if (kind == 0)
                        {
                            int row = (int)(v * 4f);
                            float bu = u * 2f + (row % 2) * 0.5f, bv = v * 4f;
                            float fu = bu - Mathf.Floor(bu), fv = bv - Mathf.Floor(bv);
                            float edge = Mathf.Min(Mathf.Min(fu, 1f - fu) * 2f, Mathf.Min(fv, 1f - fv));
                            float tone = 0.82f + 0.18f * Mathf.PerlinNoise(Mathf.Floor(bu) * 7.3f + row * 3.1f, row * 5.7f);
                            k = (edge < 0.07f ? 0.55f : tone) * (0.92f + 0.08f * Mathf.PerlinNoise(u * 30f, v * 30f));
                        }
                        else if (kind == 1) k = 0.9f + 0.1f * Mathf.PerlinNoise(u * 9f, v * 9f) - 0.05f * Mathf.PerlinNoise(u * 40f, v * 40f);
                        else if (kind == 2) k = 0.72f + 0.28f * Mathf.PerlinNoise(u * 3f, v * 46f) - (Mathf.Abs(u - 0.5f) > 0.47f ? 0.2f : 0f);
                        else
                        {
                            float bv = v * 5f, row = Mathf.Floor(bv), fv = bv - row;
                            float bu = u * 6f + (row % 2f) * 0.5f, fu = bu - Mathf.Floor(bu);
                            float round = Mathf.Sqrt(Mathf.Clamp01(1f - (fu - 0.5f) * (fu - 0.5f) * 4f));
                            k = (0.62f + 0.38f * fv) * (0.75f + 0.25f * round) * (fu < 0.05f ? 0.7f : 1f);
                        }
                        px[y * n + x] = new Color(k, k, k, 1f);
                    }
                }
                tex.SetPixels(px);
                tex.Apply(true);
                blockTex[kind] = tex;
            }
            Material m = QRFx.LitTextured(blockTex[kind]);
            QRFx.SetColor(m, c);
            return m;
        }

        void BuildStructures()
        {
            // the hamlet: timber houses, a well, lanterns, fences (every part can be blown away)
            QRVillage.Kit kit = QRVillage.MakeKit(scans);
            QRVillage.Build(this, transform, scans, lanterns, chimneys);
            for (int i = 0; i < lanterns.Count; i++) lanternPower.Add(lanterns[i].intensity);

            Material stone = kit.stone;
            Material dark = scans != null && scans.masonry != null ? QRScans.Surface(scans.masonry, scans.masonryN, 2f, new Color(0.62f, 0.64f, 0.7f), 0.05f) : Patterned(new Color(0.52f, 0.53f, 0.58f), 0);
            Material sand = scans != null && scans.masonry != null ? QRScans.Surface(scans.masonry, scans.masonryN, 2f, new Color(1.12f, 1.02f, 0.84f), 0.05f) : Patterned(new Color(0.88f, 0.8f, 0.62f), 0);
            if (scans == null || scans.masonry == null) stone = Patterned(new Color(0.7f, 0.7f, 0.68f), 0);
            var old = new GameObject("Old_Stones").transform;
            old.SetParent(transform, false);
            int n = 0;

            // old ruins (east): a row of pillars with stones across the top, broken stone around their feet
            Vector3 r = new Vector3(8f, 0f, 9f);
            int[] tall = { 4, 4, 3, 4, 2, 4 };
            for (int p = 0; p < 6; p++)
            {
                for (int k = 0; k < tall[p]; k++)
                    QRVillage.Block(this, old, r + new Vector3(p * 2.2f, 0.5f + k, 0f), new Vector3(0.9f, 1f, 0.9f), sand, n++);
                if (p < 5 && tall[p] == 4 && tall[p + 1] == 4)
                    QRVillage.Block(this, old, r + new Vector3(p * 2.2f + 1.1f, 4.3f, 0f), new Vector3(3.1f, 0.6f, 0.9f), sand, n++);
            }
            if (scans != null)
            {
                var rnd = new System.Random(31);
                for (int i = 0; i < 9; i++)
                {
                    var at = r + new Vector3(-0.8f + i * 1.5f + (float)rnd.NextDouble(), 0f, ((float)rnd.NextDouble() - 0.5f) * 3.2f);
                    if (Mathf.Abs(at.z - r.z) < 0.7f) at.z += 1.1f;
                    if (i % 3 == 0 && scans.Has(QRScans.Rock)) scans.Place(old, QRScans.Rock, at, 0.3f + (float)rnd.NextDouble() * 0.25f, (float)rnd.NextDouble() * 360f, i);
                    else if (scans.Has(QRScans.Rubble)) scans.Place(old, QRScans.Rubble, at, 0.2f + (float)rnd.NextDouble() * 0.16f, (float)rnd.NextDouble() * 360f, i);
                }
            }

            // watchtower (south-east)
            Vector3 t = new Vector3(15f, 0f, -9f);
            for (int layer = 0; layer < 6; layer++)
                for (int ix = 0; ix < 3; ix++)
                    for (int iz = 0; iz < 3; iz++)
                    {
                        if (ix == 1 && iz == 1) continue;
                        if (layer == 5 && (ix + iz) % 2 == 1) continue;                  // battlements
                        QRVillage.Block(this, old, t + new Vector3(ix - 1f, 0.5f + layer, iz - 1f), Vector3.one, (ix + iz + layer) % 3 == 0 ? dark : stone, n++);
                    }

            // Gate of Trials (north): it cannot be destroyed
            var gate = new GameObject("Gate_of_Trials").transform;
            gate.SetParent(transform, false);
            gate.localPosition = gatePos;
            QRVillage.Fixed(gate, "Pillar_L", new Vector3(-2.1f, 2.6f, 0f), new Vector3(1.1f, 5.2f, 1.1f), dark, 1);
            QRVillage.Fixed(gate, "Pillar_R", new Vector3(2.1f, 2.6f, 0f), new Vector3(1.1f, 5.2f, 1.1f), dark, 6);
            QRVillage.Fixed(gate, "Lintel", new Vector3(0f, 5.6f, 0f), new Vector3(6.2f, 0.9f, 1.3f), dark, 11);
            QRVillage.Fixed(gate, "Step", new Vector3(0f, 0.1f, 0f), new Vector3(4.2f, 0.2f, 2.2f), stone, 3);
            gatePortal = QRFx.Decal("Gate_Portal", gatePos + new Vector3(0f, 2.7f, 0f), 4.4f, QRFx.Additive(QRFx.CircleTex, new Color(0.5f, 0.8f, 1f, 1f)));
            gatePortal.transform.SetParent(gate, true);
            gatePortal.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            gatePortal.AddComponent<QRFxAnim>().destroyAtEnd = false;
            gatePortal.GetComponent<QRFxAnim>().life = 0f;
            gatePortal.GetComponent<QRFxAnim>().spin = new Vector3(0f, 40f, 0f);
            gatePortal.SetActive(false);
        }

        // the land outside the meadow: flat near the meadow, then soft hills
        public static float GroundHeight(float x, float z) { return QRNature.Height(x, z, 40f, 125f); }

        void BuildScenery()
        {
            var rnd = new System.Random(4);

            // hills: a wide ring of land around the meadow (the far mountains are painted by the sky)
            QRNature.Hills(transform, 37f, 40f, 125f);

            // rocks at the edge of the meadow and on the hills: scanned boulders (grey balls when there are no scans)
            Material rock = QRFx.Lit(new Color(0.5f, 0.5f, 0.52f));
            Material rockDark = QRFx.Lit(new Color(0.4f, 0.41f, 0.45f));
            var rocks = new GameObject("Rocks").transform;
            rocks.SetParent(transform, false);
            bool scanned = scans != null && scans.Has(QRScans.Rock);
            for (int i = 0; i < 30; i++)
            {
                float ang = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float dist = 29f + (float)rnd.NextDouble() * 60f;
                float x = Mathf.Cos(ang) * dist, z = Mathf.Sin(ang) * dist;
                float sz = 0.7f + (float)rnd.NextDouble() * 2.2f;
                float turn = (float)rnd.NextDouble() * 360f;
                if (scanned)
                {
                    MeshRenderer mr = scans.Place(rocks, QRScans.Rock, new Vector3(x, GroundHeight(x, z) - 0.06f * sz, z), 0.45f + sz * 0.5f, turn, i);
                    if (mr != null && dist < 45f) mr.gameObject.AddComponent<BoxCollider>();
                    continue;
                }
                GameObject rk = QRFx.Prim(PrimitiveType.Sphere, "Rock", rocks, new Vector3(x, GroundHeight(x, z) + sz * 0.12f, z),
                    new Vector3(sz * (1f + (float)rnd.NextDouble() * 0.6f), sz * (0.55f + (float)rnd.NextDouble() * 0.3f), sz), i % 2 == 0 ? rock : rockDark, dist < 45f);
                rk.transform.localRotation = Quaternion.Euler((float)rnd.NextDouble() * 20f, turn, (float)rnd.NextDouble() * 20f);
            }
            // small stones in the meadow: next to the path, near the houses, under the trees
            if (scanned)
            {
                for (int i = 0; i < 22; i++)
                {
                    float z = -25f + (float)rnd.NextDouble() * 50f;
                    float x = i % 2 == 0 ? QRVillage.PathX(z) + (rnd.NextDouble() < 0.5 ? -1.7f : 1.7f) - 0.4f + (float)rnd.NextDouble() * 0.8f : -24f + (float)rnd.NextDouble() * 48f;
                    if (QRVillage.Inside(new Vector3(x, 0f, z), 1.2f)) continue;
                    scans.Place(rocks, QRScans.Rock, new Vector3(x, -0.03f, z), 0.16f + (float)rnd.NextDouble() * 0.3f, (float)rnd.NextDouble() * 360f, i + 40);
                }
            }

            // scanned bushes at the edge of the meadow and next to the buildings
            if (scans != null && scans.HasBushes)
            {
                var bushRoot = new GameObject("Bushes").transform;
                bushRoot.SetParent(transform, false);
                for (int i = 0; i < 44; i++)
                {
                    float ang = (float)rnd.NextDouble() * Mathf.PI * 2f;
                    float dist = i < 34 ? 27.5f + (float)rnd.NextDouble() * 9f : 6f + (float)rnd.NextDouble() * 16f;
                    float x = Mathf.Cos(ang) * dist, z = Mathf.Sin(ang) * dist;
                    if (i >= 34 && (Mathf.Abs(x - Mathf.Sin(z * 0.16f) * 2.2f) < 3f || QRVillage.Covers(x, z))) continue;       // not on the path, not in a yard
                    scans.Place(bushRoot, QRScans.Bush, new Vector3(x, GroundHeight(x, z) - 0.05f, z), 0.9f + (float)rnd.NextDouble() * 0.9f, (float)rnd.NextDouble() * 360f, i);
                }
            }

            // the QuakeReady/Sky shader paints its own clouds
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Cover")) return;
            cloudRoot = new GameObject("Clouds").transform;
            cloudRoot.SetParent(transform, false);
            Material cm = QRFx.Unlit(new Color(1f, 1f, 1f));
            for (int i = 0; i < 9; i++)
            {
                float ang = i / 9f * Mathf.PI * 2f + (float)rnd.NextDouble();
                float dist = 60f + (float)rnd.NextDouble() * 90f;
                Vector3 p = new Vector3(Mathf.Cos(ang) * dist, 48f + (float)rnd.NextDouble() * 22f, Mathf.Sin(ang) * dist);
                for (int k = 0; k < 3; k++)
                    QRFx.Prim(PrimitiveType.Sphere, "Cloud", cloudRoot, p + new Vector3(k * 7f - 7f, (k == 1 ? 2f : 0f), (float)rnd.NextDouble() * 4f),
                        new Vector3(14f, 5f, 9f), cm);
            }
        }

        // ================================================================== grid helpers
        public Vector3 Center(int i)
        {
            return new Vector3(-Half + (i % N + 0.5f) * Cell, 0f, -Half + (i / N + 0.5f) * Cell);
        }

        int IndexAt(Vector3 p)
        {
            int x = Mathf.FloorToInt((p.x + Half) / Cell), z = Mathf.FloorToInt((p.z + Half) / Cell);
            if (x < 0 || z < 0 || x >= N || z >= N) return -1;
            return z * N + x;
        }

        public bool IsBurning(Vector3 p)
        {
            int i = IndexAt(p);
            return i >= 0 && state[i] == Burning;
        }

        // keep a point inside the meadow
        public Vector3 Clamp(Vector3 p)
        {
            float lim = Half - 1f;
            p.x = Mathf.Clamp(p.x, -lim, lim);
            p.z = Mathf.Clamp(p.z, -lim, lim);
            return p;
        }

        void SetState(int i, byte s)
        {
            if (state[i] == Bare) return;
            state[i] = s;
            groundTex.SetPixel(i % N, i / N, GroundColors[s]);
            groundDirty = true;
            MeshRenderer r = cellR[i];
            if (r != null)
            {
                if (s == Burnt) r.sharedMaterial = burntMat;
                else if (s == Frozen) r.sharedMaterial = frozenMat;
                else if (s == Grass || s == Bloom) r.sharedMaterial = grassMats[i % grassMats.Length];
            }
            if (cellPlant[i] != null && scans != null)
                cellPlant[i].sharedMaterial = s == Burnt ? scans.Burnt(cellPlantKind[i]) : (s == Frozen ? scans.Frozen(cellPlantKind[i]) : scans.Mat(cellPlantKind[i]));
            heightTo[i] = s == Burnt ? 0.3f : (s == Bloom ? 1.15f : 1f);
            if (s == Bloom && flowers[i] == null && cellT[i] != null)
            {
                var f = new GameObject("Flowers");
                f.transform.SetParent(cellT[i], false);
                int bloomKind = (i * 7 + i / N) % flowerMats.Length;
                f.AddComponent<MeshFilter>().sharedMesh = flowerMeshes[bloomKind * 2 + i % 2];
                var fr = f.AddComponent<MeshRenderer>();
                fr.sharedMaterial = flowerMats[bloomKind];
                fr.shadowCastingMode = ShadowCastingMode.Off;
                flowers[i] = f;
            }
            if (flowers[i] != null) flowers[i].SetActive(s == Bloom);
            if (wild[i] != null) wild[i].SetActive(s == Grass || s == Bloom);
            if (s == Burning)
            {
                if (cellFire[i] == null) cellFire[i] = QRMagic.Flames(Center(i), Random.Range(1.5f, 2.5f), Random.Range(0.95f, 1.2f), 0f);
            }
            else if (cellFire[i] != null)
            {
                cellFire[i].Stop();
                cellFire[i] = null;
            }
        }

        delegate void CellAction(int i, float dist);

        void ForCells(Vector3 p, float r, CellAction act)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt((p.x - r + Half) / Cell)), x1 = Mathf.Min(N - 1, Mathf.FloorToInt((p.x + r + Half) / Cell));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((p.z - r + Half) / Cell)), z1 = Mathf.Min(N - 1, Mathf.FloorToInt((p.z + r + Half) / Cell));
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    int i = z * N + x;
                    Vector3 c = Center(i);
                    float d = Mathf.Sqrt((c.x - p.x) * (c.x - p.x) + (c.z - p.z) * (c.z - p.z));
                    if (d <= r) act(i, d);
                }
        }

        // ================================================================== what the spells do to the land
        public void Ignite(Vector3 p, float r, float chance)
        {
            ForCells(p, r, (i, d) =>
            {
                if ((state[i] == Grass || state[i] == Bloom) && Random.value <= chance)
                {
                    timer[i] = Random.Range(4.5f, 8f);
                    SetState(i, Burning);
                }
            });
            for (int k = 0; k < trees.Count; k++)
            {
                TreeInfo t = trees[k];
                if (t.alive && t.burnT <= 0f && Flat(t.pos, p) <= r + 1.5f && Random.value <= chance) BurnTree(t);
            }
        }

        public void Freeze(Vector3 p, float r)
        {
            ForCells(p, r, (i, d) =>
            {
                if (state[i] == Burnt) return;
                timer[i] = Random.Range(12f, 16f);
                SetState(i, Frozen);
            });
            for (int k = 0; k < trees.Count; k++)
                if (trees[k].burnT > 0f && Flat(trees[k].pos, p) <= r + 1.5f) EndTreeFire(trees[k], true);
        }

        public void Grow(Vector3 p, float r)
        {
            ForCells(p, r, (i, d) =>
            {
                if (state[i] == Burning) return;
                if (state[i] == Grass) SetState(i, Bloom);
                else if (state[i] != Bloom) SetState(i, Grass);
            });
            for (int k = 0; k < trees.Count; k++)
            {
                TreeInfo t = trees[k];
                if (!t.alive && t.burnT <= 0f && Flat(t.pos, p) <= r + 1.5f)
                {
                    t.alive = true;
                    t.grow = 0.05f;
                    t.trunk.sharedMaterial = trunkMat;
                    for (int j = 0; j < t.leaves.Length; j++)
                    {
                        t.leaves[j].GetComponent<Renderer>().sharedMaterial = t.leafMat[j];
                        t.leaves[j].transform.localScale = t.leafScale[j] * 0.05f;
                        t.leaves[j].SetActive(true);
                    }
                }
            }
        }

        // burnt at once, with no fire (explosion crater, lightning mark, torn-up earth)
        public void Scorch(Vector3 p, float r)
        {
            ForCells(p, r, (i, d) => { SetState(i, Burnt); });
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        void BurnTree(TreeInfo t)
        {
            t.burnT = 6f;
            // flames with a body in its crown and at its foot
            if (t.fire == null) t.fire = new QRFlame[4];
            for (int j = 0; j < t.fire.Length; j++)
            {
                if (t.fire[j] != null) continue;
                Vector3 at = j == 0 ? t.pos + Vector3.up * 0.1f
                    : t.pos + new Vector3(Random.Range(-1.3f, 1.3f), (t.pine ? 1.6f : 2.6f) + j * (t.pine ? 1.1f : 0.7f), Random.Range(-1.3f, 1.3f));
                t.fire[j] = QRMagic.Flames(at, j == 0 ? 2.4f : Random.Range(2.2f, 3.2f), j == 0 ? 0.9f : 1.5f, 0f);
            }
            for (int j = 0; j < t.leaves.Length; j++) t.leaves[j].GetComponent<Renderer>().sharedMaterial = t.pine ? pineFireMat : leafFireMat;
        }

        void EndTreeFire(TreeInfo t, bool saved)
        {
            t.burnT = 0f;
            if (t.fire != null)
            {
                for (int j = 0; j < t.fire.Length; j++)
                {
                    if (t.fire[j] != null) t.fire[j].Stop();
                    t.fire[j] = null;
                }
            }
            if (saved)
            {
                for (int j = 0; j < t.leaves.Length; j++) t.leaves[j].GetComponent<Renderer>().sharedMaterial = t.leafMat[j];
                return;
            }
            t.alive = false;
            t.trunk.sharedMaterial = trunkBurntMat;
            for (int j = 0; j < t.leaves.Length; j++) t.leaves[j].SetActive(false);
        }

        // ================================================================== physics for the block buildings
        // throw everything away from a point; 'speed' is the speed given to a block right at the centre
        public void Blast(Vector3 p, float radius, float speed)
        {
            for (int i = 0; i < blocks.Count; i++)
            {
                Rigidbody rb = blocks[i];
                if (rb == null || !rb.gameObject.activeSelf) continue;
                if ((rb.position - p).sqrMagnitude > radius * radius) continue;
                rb.isKinematic = false;
                rb.AddExplosionForce(speed, p, radius, 0.6f, ForceMode.VelocityChange);
            }
        }

        // black hole: wake blocks inside wakeRadius, drag loose blocks inside radius, swallow what reaches the centre
        public void Pull(Vector3 centre, float wakeRadius, float radius, float strength)
        {
            for (int i = 0; i < blocks.Count; i++)
            {
                Rigidbody rb = blocks[i];
                if (rb == null || !rb.gameObject.activeSelf) continue;
                Vector3 to = centre - rb.position;
                float d = to.magnitude;
                if (d > radius) continue;
                if (rb.isKinematic)
                {
                    if (d > wakeRadius) continue;
                    rb.isKinematic = false;
                }
                if (d < 1.4f)
                {
                    rb.gameObject.SetActive(false);
                    QRFx.Burst(sparks, centre, 4, 0.3f, 3f, 0f, 0.15f, 0.3f, 0.3f, 0.6f, new Color(0.7f, 0.4f, 1f), Color.white);
                    continue;
                }
                Vector3 dir = to / d;
                Vector3 swirl = Vector3.Cross(Vector3.up, dir);
                rb.AddForce(dir * strength + swirl * (strength * 0.45f), ForceMode.Acceleration);
            }
        }

        // tornado: spin loose blocks around the funnel and lift them
        public void Whirl(Vector3 foot, float radius, float strength)
        {
            for (int i = 0; i < blocks.Count; i++)
            {
                Rigidbody rb = blocks[i];
                if (rb == null || !rb.gameObject.activeSelf) continue;
                Vector3 to = foot - rb.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d > radius || rb.position.y > 16f) continue;
                if (rb.isKinematic)
                {
                    if (d > radius * 0.55f) continue;
                    rb.isKinematic = false;
                }
                Vector3 dir = d > 0.01f ? to / d : Vector3.forward;
                Vector3 swirl = Vector3.Cross(Vector3.up, dir);
                rb.AddForce(dir * (strength * 0.5f) + swirl * strength + Vector3.up * (strength * 0.9f), ForceMode.Acceleration);
            }
        }

        // small loose pieces (a broken shard, a dead slime ...)
        public void Debris(Vector3 p, int count, Material mat, float size, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                Rigidbody rb = AddBlock(p + Random.insideUnitSphere * 0.5f + Vector3.up * 0.6f, Vector3.one * Random.Range(size * 0.5f, size), mat, false);
                rb.transform.rotation = Random.rotation;
                rb.AddForce(new Vector3(Random.Range(-1f, 1f), Random.Range(0.6f, 1.4f), Random.Range(-1f, 1f)) * speed, ForceMode.VelocityChange);
            }
        }

        // ================================================================== every frame
        void Update()
        {
            float dt = Time.deltaTime;
            if (cloudRoot != null) cloudRoot.Rotate(0f, dt * 0.5f, 0f);

            tick += dt;
            if (tick >= 0.2f)
            {
                tick -= 0.2f;
                FireTick();
            }

            // wind + growing / shrinking blades
            float time = Time.time;
            for (int i = 0; i < cellT.Length; i++)
            {
                Transform tr = cellT[i];
                if (tr == null) continue;
                float h = height[i];
                if (h != heightTo[i])
                {
                    h = Mathf.MoveTowards(h, heightTo[i], dt * 1.6f);
                    height[i] = h;
                    tr.localScale = new Vector3(1f, h, 1f);
                }
                byte s = state[i];
                if (s == Grass || s == Bloom || s == Burning)
                {
                    int x = i % N, z = i / N;
                    float a = Mathf.Sin(time * 1.7f + x * 0.45f + z * 0.3f) * 5f;
                    float b = Mathf.Cos(time * 1.3f + x * 0.3f - z * 0.4f) * 4f;
                    tr.localRotation = Quaternion.Euler(a, yaw[i], b);
                }
            }

            // trees: burning, growing back
            for (int k = 0; k < trees.Count; k++)
            {
                TreeInfo t = trees[k];
                if (t.burnT > 0f)
                {
                    t.burnT -= dt;
                    if ((t.fire == null || t.fire[0] == null) && Random.value < dt * 14f)
                        QRFx.Emit(flames, t.pos + new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(2.2f, 5f), Random.Range(-1.5f, 1.5f)),
                            new Vector3(0f, Random.Range(1.5f, 3f), 0f), Random.Range(1.6f, 3.2f), Random.Range(0.5f, 0.9f), Color.Lerp(FireA, FireB, Random.value));
                    if (t.burnT <= 0f) EndTreeFire(t, false);
                }
                if (t.alive && t.grow < 1f)
                {
                    t.grow = Mathf.MoveTowards(t.grow, 1f, dt * 0.7f);
                    for (int j = 0; j < t.leaves.Length; j++) t.leaves[j].transform.localScale = t.leafScale[j] * t.grow;
                }
            }

            if (groundDirty)
            {
                groundDirty = false;
                groundTex.Apply();
            }

            // lanterns and hearths flicker; smoke comes out of the chimneys that still stand
            for (int i = 0; i < lanterns.Count; i++)
                if (lanterns[i] != null) lanterns[i].intensity = lanternPower[i] * (0.82f + 0.36f * Mathf.PerlinNoise(time * 6f, i * 3.7f));
            chimneyT -= dt;
            if (chimneyT <= 0f)
            {
                chimneyT = 0.28f;
                for (int i = 0; i < chimneys.Count; i++)
                {
                    Transform ch = chimneys[i];
                    if (ch == null || !ch.gameObject.activeInHierarchy) continue;
                    var chBody = ch.GetComponent<Rigidbody>();
                    if (chBody != null && !chBody.isKinematic) continue;
                    Bounds cb = ch.GetComponent<Renderer>().bounds;
                    QRFx.Emit(smoke, new Vector3(cb.center.x, cb.max.y + 0.25f, cb.center.z), new Vector3(Random.Range(0.15f, 0.5f), Random.Range(0.7f, 1.2f), Random.Range(-0.15f, 0.15f)),
                        Random.Range(0.5f, 0.85f), Random.Range(3f, 4.5f), new Color(0.62f, 0.62f, 0.64f, 0.34f));
                }
            }
            // the light of the fires jumps and trembles
            for (int i = 0; i < fireLights.Length; i++)
            {
                Light fl = fireLights[i];
                bool on = fireNear[i] < 1e8f;
                float want = on ? 2.6f * (0.7f + 0.6f * Mathf.PerlinNoise(time * 9f, i * 5.3f)) : 0f;
                fl.intensity = Mathf.MoveTowards(fl.intensity, want, dt * 14f);
                fl.enabled = fl.intensity > 0.02f;
                if (on) fl.transform.position = Vector3.Lerp(fl.transform.position, fireAt[i] + Vector3.up * 0.9f, dt * 6f);
            }
        }

        // true where nothing may appear: inside a house or the well
        public bool Blocked(Vector3 p) { return QRVillage.Inside(p, 0.8f); }

        // fire: flames, smoke, spreading, burning out; ice melts
        void FireTick()
        {
            toIgnite.Clear();
            if (eye == null && Camera.main != null) eye = Camera.main.transform;
            Vector3 eyeAt = eye != null ? eye.position : Vector3.zero;
            for (int slot = 0; slot < 3; slot++) fireNear[slot] = float.MaxValue;
            for (int i = 0; i < state.Length; i++)
            {
                byte s = state[i];
                if (s == Burning)
                {
                    timer[i] -= 0.2f;
                    Vector3 c = Center(i);
                    // a bed of low flames with a few high tongues, and a glow that joins them to one fire
                    // (with the Tongue shader the flames have a body of their own: QRMagic.Flames, see SetState)
                    for (int k = 0; k < 3 && cellFire[i] == null; k++)
                    {
                        bool high = k == 0;
                        QRFx.Emit(flames, c + new Vector3(Random.Range(-0.75f, 0.75f), Random.Range(-0.05f, 0.2f), Random.Range(-0.75f, 0.75f)),
                            new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.5f, 1.6f) + (high ? 1f : 0f), Random.Range(-0.25f, 0.25f)),
                            high ? Random.Range(1.7f, 2.6f) : Random.Range(0.8f, 1.6f), Random.Range(0.5f, 0.95f), Color.Lerp(FireA, FireB, Random.value));
                    }
                    if (Random.value < 0.6f) QRFx.Emit(blaze, c + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.25f, 0.6f), Random.Range(-0.4f, 0.4f)),
                        new Vector3(0f, Random.Range(0.4f, 1f), 0f), Random.Range(1.3f, 2f), Random.Range(0.35f, 0.6f), new Color(1f, 0.42f, 0.1f, 0.3f));
                    if (Random.value < 0.34f)
                        QRFx.Emit(smoke, c + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(1.3f, 2f), Random.Range(-0.4f, 0.4f)),
                            new Vector3(Random.Range(0.1f, 0.6f), Random.Range(1.3f, 2.3f), Random.Range(-0.2f, 0.2f)),
                            Random.Range(1.4f, 2.6f), Random.Range(2.4f, 3.8f), SmokeCol);
                    if (Random.value < 0.5f)
                        QRFx.Emit(motes, c + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.3f, 1f), Random.Range(-0.6f, 0.6f)),
                            new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(1.6f, 3.6f), Random.Range(-0.7f, 0.7f)),
                            Random.Range(0.05f, 0.13f), Random.Range(0.9f, 2.2f), new Color(1f, Random.Range(0.4f, 0.7f), 0.12f, 1f));
                    // remember the three burning places closest to the player (for the light)
                    float near = (c - eyeAt).sqrMagnitude;
                    int same = -1;
                    for (int slot = 0; slot < 3; slot++)
                        if (fireNear[slot] < float.MaxValue && (fireAt[slot] - c).sqrMagnitude < 25f) same = slot;       // one lamp per 5 metres
                    if (same >= 0)
                    {
                        if (near < fireNear[same])
                        {
                            fireNear[same] = near;
                            fireAt[same] = c;
                        }
                    }
                    else
                    {
                        for (int slot = 0; slot < 3; slot++)
                        {
                            if (near >= fireNear[slot]) continue;
                            for (int m = 2; m > slot; m--)
                            {
                                fireNear[m] = fireNear[m - 1];
                                fireAt[m] = fireAt[m - 1];
                            }
                            fireNear[slot] = near;
                            fireAt[slot] = c;
                            break;
                        }
                    }
                    int x = i % N, z = i / N;
                    Spread(x + 1, z);
                    Spread(x - 1, z);
                    Spread(x, z + 1);
                    Spread(x, z - 1);
                    if (timer[i] <= 0f) SetState(i, Burnt);
                }
                else if (s == Frozen)
                {
                    timer[i] -= 0.2f;
                    if (timer[i] <= 0f) SetState(i, Grass);
                }
            }
            for (int k = 0; k < toIgnite.Count; k++)
            {
                int j = toIgnite[k];
                if (state[j] != Grass && state[j] != Bloom) continue;
                timer[j] = Random.Range(4.5f, 8f);
                SetState(j, Burning);
            }
            // a tree standing in burning grass catches fire
            for (int k = 0; k < trees.Count; k++)
            {
                TreeInfo t = trees[k];
                if (t.alive && t.burnT <= 0f && IsBurning(t.pos) && Random.value < 0.08f) BurnTree(t);
            }
        }

        void Spread(int x, int z)
        {
            if (x < 0 || z < 0 || x >= N || z >= N) return;
            int j = z * N + x;
            if ((state[j] == Grass || state[j] == Bloom) && Random.value < fireSpread) toIgnite.Add(j);
        }
    }
}
