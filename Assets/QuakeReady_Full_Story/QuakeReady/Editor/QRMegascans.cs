// QRMegascans.cs - optional: scanned ground, leaves, plants and rocks from Quixel Megascans (free on fab.com),
// and the pictures painted for this game (wood, roofs, stone walls, cracks, fire).
// The files are in  Assets/QuakeReady/Megascans  (pictures prepared for Unity + a few .fbx / .obj models)
// and in  Assets/QuakeReady/Textures.
// The builders call Make(): it sets the import settings and puts a QRScans object in the scene.
// Without that folder nothing happens and everything is made in code as before.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace QuakeReady
{
    public static class QRMegascans
    {
        public const string Dir = "Assets/QuakeReady/Megascans";

        public const string PaintDir = "Assets/QuakeReady/Textures";

        public static QRScans Make(Transform parent)
        {
            bool scanned = AssetDatabase.IsValidFolder(Dir), painted = AssetDatabase.IsValidFolder(PaintDir);
            if (!scanned && !painted) return null;
            var s = new GameObject("Megascans").AddComponent<QRScans>();
            if (parent != null) s.transform.SetParent(parent, false);
            s.clumps = new Mesh[0];
            s.tundra = new Mesh[0];
            s.bushes = new Mesh[0];
            s.rocks = new Mesh[0];
            s.rubble = new Mesh[0];
            if (scanned)
            {
                s.groundAlbedo = Tex(Dir, "Ground_Albedo.jpg", Plain, true);
                s.groundDetail = Tex(Dir, "Ground_Detail.jpg", Plain, true);
                s.groundNormal = Tex(Dir, "Ground_Normal.jpg", Relief, true);
                s.twigLeaves = Tex(Dir, "Twig_Leaves.png", Cut, false);
                s.twigBlossom = Tex(Dir, "Twig_Blossom.png", Cut, false);
                s.clumpTex = Tex(Dir, "GrassClumps.png", Cut, false);
                s.tundraTex = Tex(Dir, "TundraGrass.png", Cut, false);
                s.bushTex = Tex(Dir, "Boxwood.png", Cut, false);
                s.clumps = Models("GrassClump_");
                s.tundra = Models("TundraGrass_");
                s.bushes = Models("Boxwood_");
                s.rockTex = Tex(Dir, "Rocks_Albedo.jpg", Plain, false);
                s.rockNormal = Tex(Dir, "Rocks_Normal.jpg", Relief, false);
                s.rubbleTex = Tex(Dir, "Rubble_Albedo.jpg", Plain, false);
                s.rubbleNormal = Tex(Dir, "Rubble_Normal.jpg", Relief, false);
                s.rocks = Models("Rocks");
                s.rubble = Models("Rubble");
            }
            if (painted)
            {
                s.planks = Tex(PaintDir, "Planks_Albedo.jpg", Plain, true);
                s.planksN = Tex(PaintDir, "Planks_Normal.jpg", Relief, true);
                s.timber = Tex(PaintDir, "Timber_Albedo.jpg", Plain, true);
                s.timberN = Tex(PaintDir, "Timber_Normal.jpg", Relief, true);
                s.shingles = Tex(PaintDir, "Shingles_Albedo.jpg", Plain, true);
                s.shinglesN = Tex(PaintDir, "Shingles_Normal.jpg", Relief, true);
                s.masonry = Tex(PaintDir, "Masonry_Albedo.jpg", Plain, true);
                s.masonryN = Tex(PaintDir, "Masonry_Normal.jpg", Relief, true);
                s.concrete = Tex(PaintDir, "Concrete_Albedo.jpg", Plain, true);
                s.concreteN = Tex(PaintDir, "Concrete_Normal.jpg", Relief, true);
                s.ceilingTile = Tex(PaintDir, "CeilingTile.jpg", Plain, false);
                s.crackA = Tex(PaintDir, "Crack_A.png", Cut, false);
                s.crackB = Tex(PaintDir, "Crack_B.png", Cut, false);
                s.peelA = Tex(PaintDir, "Peel_A.png", Cut, false);
                s.peelB = Tex(PaintDir, "Peel_B.png", Cut, false);
                s.stain = Tex(PaintDir, "Stain.png", Soft, false);
                s.dust = Tex(PaintDir, "Dust.png", Soft, false);
                s.wallPaint = Tex(PaintDir, "Wall_Paint_Albedo.jpg", Plain, true);
                s.wallPaintN = Tex(PaintDir, "Wall_Paint_Normal.jpg", Relief, true);
                s.wallDado = Tex(PaintDir, "Wall_Dado_Albedo.jpg", Plain, true);
                s.wallDadoN = Tex(PaintDir, "Wall_Dado_Normal.jpg", Relief, true);
                s.grime = Tex(PaintDir, "Grime.png", Soft, false);
                s.streaks = Tex(PaintDir, "Streaks.png", Soft, false);
                s.peelC = Tex(PaintDir, "Peel_C.png", Cut, false);
                s.peelD = Tex(PaintDir, "Peel_D.png", Cut, false);
                s.floorDirt = Tex(PaintDir, "Floor_Dirt.png", Soft, true);
                s.fireSheet = Tex(PaintDir, "Fire_Sheet.png", Soft, false);
                s.smokeSheet = Tex(PaintDir, "Smoke_Sheet.png", Soft, false);
            }
            Debug.Log("[QuakeReady] Megascans: ground " + (s.groundAlbedo != null) + ", leaves " + (s.twigLeaves != null) + ", grass clumps " + s.clumps.Length +
                      ", tundra grass " + s.tundra.Length + ", bushes " + s.bushes.Length + ", rocks " + s.rocks.Length + ", rubble " + s.rubble.Length +
                      ", painted wood " + (s.planks != null) + ", roof " + (s.shingles != null) + ", stone " + (s.masonry != null) + ", fire " + (s.fireSheet != null) +
                      ", cracks " + (s.crackA != null));
            return s;
        }

        // one of the painted pictures with its import settings (for the materials of the builders); null when it is not there
        public static Texture2D Painted(string file, bool relief)
        {
            return AssetDatabase.IsValidFolder(PaintDir) ? Tex(PaintDir, file, relief ? Relief : Plain, true) : null;
        }

        // kinds of picture: plain colours, a normal map, clear parts cut away (leaves, cracks), soft clear parts (smoke, stains)
        const int Plain = 0, Relief = 1, Cut = 2, Soft = 3;

        // a picture with the right import settings. repeat = it tiles
        static Texture2D Tex(string dir, string file, int kind, bool repeat)
        {
            string path = dir + "/" + file;
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return null;
            TextureImporterType type = kind == Relief ? TextureImporterType.NormalMap : TextureImporterType.Default;
            TextureWrapMode wrap = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            bool clear = kind >= Cut, cut = kind == Cut;
            if (ti.textureType != type || ti.wrapMode != wrap || ti.alphaIsTransparency != clear || ti.mipMapsPreserveCoverage != cut || ti.anisoLevel != 4 || ti.maxTextureSize != 2048)
            {
                ti.textureType = type;
                ti.wrapMode = wrap;
                ti.alphaIsTransparency = clear;
                ti.mipMapsPreserveCoverage = cut;
                if (cut) ti.alphaTestReferenceValue = 0.38f;
                ti.anisoLevel = 4;
                ti.maxTextureSize = 2048;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // the meshes of all .fbx files whose name starts with 'prefix' (of every file the mesh with the most corners)
        static Mesh[] Models(string prefix)
        {
            var list = new List<Mesh>();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Dir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!Path.GetFileName(path).StartsWith(prefix) || path.EndsWith(".jpg") || path.EndsWith(".png")) continue;
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                bool obj = path.EndsWith(".obj");                                   // the rock scans: only corners and triangles, no normals
                if (mi != null && (!mi.bakeAxisConversion || mi.materialImportMode != ModelImporterMaterialImportMode.None || mi.importAnimation ||
                                   (obj && mi.importNormals != ModelImporterNormals.Calculate)))
                {
                    mi.bakeAxisConversion = true;                                   // the plant stands up, also when only its mesh is used
                    mi.materialImportMode = ModelImporterMaterialImportMode.None;   // the game gives it its own material
                    mi.importAnimation = false;
                    if (obj)
                    {
                        mi.importNormals = ModelImporterNormals.Calculate;
                        mi.normalSmoothingAngle = 70f;
                        mi.importTangents = ModelImporterTangents.CalculateMikk;
                    }
                    mi.SaveAndReimport();
                }
                Mesh best = null;
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    var m = o as Mesh;
                    if (m != null && (best == null || m.vertexCount > best.vertexCount)) best = m;
                }
                if (best != null)
                {
                    list.Add(best);
                    Debug.Log("[QuakeReady] Megascans model " + Path.GetFileName(path) + ": " + best.vertexCount + " corners, size " + best.bounds.size);
                }
            }
            return list.ToArray();
        }
    }
}
#endif
