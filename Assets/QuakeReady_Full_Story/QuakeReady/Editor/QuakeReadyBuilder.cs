// QuakeReadyBuilder.cs - builds the QuakeReady game scene in one click.
// Tools > QuakeReady > Build Game Scene   then   Tools > QuakeReady > Play
// Scene: Assets/QuakeReady/Scenes/QuakeReady.unity
//   Classroom (tutorial + earthquake) -> corridor (flashlight, smoke, broken glass, Amy, elevator)
//   -> stairs (aftershock) -> sports field (assembly point, result board)
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using QuakeReady;

public static class QuakeReadyBuilder
{
    internal const string Root = "Assets/QuakeReady";
    internal const string ScenePath = Root + "/Scenes/QuakeReady.unity";
    internal const string MatDir = Root + "/Materials";
    internal const string ArtDir = Root + "/Art";

    internal static bool urp;
    internal static bool quiet;        // no dialogs (the automatic self test builds the scenes without anybody clicking)
    internal static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();
    internal static Font font;
    static readonly HashSet<Material> tiled = new HashSet<Material>();                  // materials with a repeating texture
    static readonly Dictionary<string, Mesh> tiledMeshes = new Dictionary<string, Mesh>();

    // shared set-up for every QuakeReady builder (materials, font, folders)
    internal static void Init()
    {
        urp = GraphicsSettings.currentRenderPipeline != null;
        matCache.Clear();
        tiled.Clear();
        tiledMeshes.Clear();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        foreach (var d in new[] { Root + "/Scenes", MatDir, ArtDir }) EnsureFolder(d);
        // Unity normally draws a thing light blue until its shader is ready. With this off it waits a moment
        // and draws it right the first time (no blue squares where the cracks and the dust are).
        EditorSettings.asyncShaderCompilation = false;
    }

    [MenuItem("Tools/QuakeReady/Act 1 - Build Escape Scene", false, 1)]
    public static void BuildScene()
    {
        if (EditorApplication.isPlaying) { if (!quiet) EditorUtility.DisplayDialog("QuakeReady", "Stop Play mode first.", "OK"); return; }
        if (quiet) EditorSceneManager.SaveOpenScenes();
        else if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Init();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, ScenePath);

        try
        {
            EditorUtility.DisplayProgressBar("QuakeReady", "Building the school ...", 0.2f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.47f, 0.49f, 0.54f);

            // the morning sun shines through the classroom windows (they look north-east)
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(36f, 208f, 0f);
            sun.intensity = 1.35f;
            sun.color = new Color(1f, 0.95f, 0.85f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            RenderSettings.sun = sun;

            // a real sky (clouds, far mountains) and a little haze, so the hills fade into it
            Material sky = ShaderMaterial("School_Sky", "QuakeReady/Sky");
            if (sky != null && urp)
            {
                sky.SetVector("_SunDir", -sun.transform.forward);
                sky.SetFloat("_Cover", 0.42f);
                RenderSettings.skybox = sky;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.7f, 0.81f, 0.94f);
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 260f;

            Transform world = new GameObject("World").transform;
            var normalLights = new List<Light>();
            var emergency = new List<Light>();
            var npcs = new List<QRNPC>();

            // ---------------- materials
            Material wallM = Mat("Wall_Cream", new Color(0.88f, 0.86f, 0.80f));
            Material floorM = Mat("Floor_Wood", new Color(0.62f, 0.45f, 0.30f), 0.3f);
            Material ceilM = Mat("Ceiling_White", new Color(0.93f, 0.93f, 0.93f));
            Material corrFloorM = Mat("Corridor_Floor", new Color(0.55f, 0.56f, 0.58f), 0.4f);
            Material corrWallM = Mat("Corridor_Wall", new Color(0.80f, 0.82f, 0.84f));
            Material concreteM = Mat("Concrete", new Color(0.62f, 0.62f, 0.64f));
            Material groundM = Mat("Grass", new Color(0.23f, 0.46f, 0.17f));
            Material deskTopM = Mat("Desk_Top", new Color(0.78f, 0.58f, 0.38f), 0.35f);
            Material metalM = Mat("Metal", new Color(0.38f, 0.40f, 0.43f), 0.5f);
            Material boardM = Mat("Blackboard", new Color(0.13f, 0.28f, 0.19f));
            Material doorM = Mat("Door_Wood", new Color(0.48f, 0.32f, 0.20f));
            Material steelM = Mat("Elevator_Steel", new Color(0.66f, 0.69f, 0.72f), 0.7f);
            Material redM = Mat("Red", new Color(0.80f, 0.14f, 0.12f));
            Material yellowM = Mat("Yellow", new Color(0.96f, 0.80f, 0.20f));
            Material greenSignM = Mat("Exit_Green", new Color(0.15f, 0.75f, 0.35f), 0.3f, new Color(0.1f, 0.9f, 0.3f));
            Material windowM = Mat("Window_Sky", new Color(0.62f, 0.82f, 0.95f), 0.9f, new Color(0.35f, 0.5f, 0.6f));
            Material glassM = Mat("Broken_Glass", new Color(0.72f, 0.90f, 1.0f), 0.95f);
            Material panelM = Mat("Ceiling_Panel", new Color(0.82f, 0.82f, 0.80f));
            Material lampM = Mat("Lamp", new Color(1f, 0.97f, 0.85f), 0.3f, new Color(1f, 0.95f, 0.75f));
            Material whiteLineM = Mat("White_Line", Color.white);
            Material frameM = Mat("Window_Frame", new Color(0.86f, 0.87f, 0.88f), 0.45f);
            Material glass = ShaderMaterial("Window_Glass", "Sprites/Default");
            if (glass != null) glass.color = new Color(0.78f, 0.9f, 1f, 0.1f);
            Material wainscotM = Mat("Wall_Green", new Color(0.66f, 0.8f, 0.72f), 0.25f);
            Material railM = Mat("Wall_Rail", new Color(0.36f, 0.5f, 0.42f), 0.3f);
            Material baseM = Mat("Baseboard", new Color(0.3f, 0.28f, 0.27f), 0.3f);
            Material cabinetM = Mat("Cabinet", new Color(0.82f, 0.7f, 0.52f), 0.3f);
            Material corkM = Mat("Cork", new Color(0.66f, 0.5f, 0.34f));
            Material chairM = Mat("Chair_Wood", new Color(0.7f, 0.5f, 0.32f), 0.35f);
            Material roofM = Mat("Roof", new Color(0.52f, 0.5f, 0.5f));
            Material brickM = Mat("Brick_Red", new Color(0.62f, 0.3f, 0.24f));

            // ---------------- ground + building base
            Transform env = Group("Environment", world).transform;
            QRScans scans = QRMegascans.Make(env);          // scanned ground, leaves and plants (when Assets/QuakeReady/Megascans is there)
            if (scans != null && scans.groundAlbedo != null)
            {
                groundM.color = new Color(0.84f, 0.95f, 0.76f);
                if (groundM.HasProperty("_BaseColor")) groundM.SetColor("_BaseColor", new Color(0.84f, 0.95f, 0.76f));
                Textured(groundM, scans.groundAlbedo, 3.2f);
                if (scans.groundNormal != null && groundM.HasProperty("_BumpMap"))
                {
                    groundM.SetTexture("_BumpMap", scans.groundNormal);
                    groundM.EnableKeyword("_NORMALMAP");
                }
                EditorUtility.SetDirty(groundM);
            }
            // Everything outside the building (the ground, the sports field, the campus) is built 3 m under the classroom floor
            // as before, and at the end the whole group is lowered by eight more floors: the classroom is on the 10th floor.
            Transform outside = Group("Outside", env).transform;
            Box("Ground", outside, new Vector3(20f, -3.125f, 4f), new Vector3(150f, 0.2f, 150f), groundM);       // a little under the floor of the stairs

            // ---------------- classroom (x 0..10, z 0..8)
            Transform room = Group("Classroom", env).transform;
            Box("Floor", room, new Vector3(5f, -0.02f, 4f), new Vector3(10f, 0.04f, 8f), floorM);
            Box("Wall_West", room, new Vector3(-0.1f, 1.6f, 4f), new Vector3(0.2f, 3.2f, 8.4f), wallM);
            WindowWall(room, "Wall_North", -0.2f, 10.2f, 8.1f, new[] { 2f, 5f, 8f }, 2f, 1.15f, 2.45f, wallM, frameM, glass);
            Box("Wall_East", room, new Vector3(10.1f, 1.6f, 4f), new Vector3(0.2f, 3.2f, 8.4f), wallM);
            Box("Wall_South_A", room, new Vector3(3.5f, 1.6f, -0.1f), new Vector3(7f, 3.2f, 0.2f), wallM);
            Box("Wall_South_B", room, new Vector3(9.2f, 1.6f, -0.1f), new Vector3(1.6f, 3.2f, 0.2f), wallM);
            Box("Wall_South_Lintel", room, new Vector3(7.7f, 2.75f, -0.1f), new Vector3(1.4f, 0.9f, 0.2f), wallM);
            Box("Ceiling", room, new Vector3(5f, 3.3f, 4f), new Vector3(10.4f, 0.2f, 8.4f), ceilM);
            GameObject classDoor = Box("Classroom_Door", room, new Vector3(7.7f, 1.15f, -0.1f), new Vector3(1.4f, 2.3f, 0.12f), doorM);
            Prim(PrimitiveType.Sphere, "Knob", classDoor.transform, new Vector3(0.4f, -0.05f, 0.9f), Quaternion.identity, new Vector3(0.05f, 0.03f, 0.6f), metalM, false);
            Box("Door_Window", classDoor.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.3f, 0.3f, 1.06f), frameM, false);
            Box("Blackboard", room, new Vector3(0.03f, 1.7f, 4f), new Vector3(0.05f, 1.2f, 4f), boardM, false);
            // frame, chalk tray and a clock
            Box("Board_Frame_Top", room, new Vector3(0.04f, 2.33f, 4f), new Vector3(0.07f, 0.06f, 4.12f), frameM, false);
            Box("Board_Frame_Bottom", room, new Vector3(0.04f, 1.07f, 4f), new Vector3(0.07f, 0.06f, 4.12f), frameM, false);
            Box("Board_Frame_L", room, new Vector3(0.04f, 1.7f, 1.97f), new Vector3(0.07f, 1.32f, 0.06f), frameM, false);
            Box("Board_Frame_R", room, new Vector3(0.04f, 1.7f, 6.03f), new Vector3(0.07f, 1.32f, 0.06f), frameM, false);
            Box("Chalk_Tray", room, new Vector3(0.09f, 1.03f, 4f), new Vector3(0.12f, 0.025f, 3.6f), frameM, false);
            Box("Chalk_A", room, new Vector3(0.1f, 1.05f, 3.2f), new Vector3(0.015f, 0.015f, 0.08f), whiteLineM, false);
            Box("Chalk_B", room, new Vector3(0.1f, 1.05f, 4.4f), new Vector3(0.015f, 0.015f, 0.08f), yellowM, false);
            Box("Eraser", room, new Vector3(0.1f, 1.06f, 5.1f), new Vector3(0.05f, 0.035f, 0.13f), Mat("Eraser", new Color(0.25f, 0.3f, 0.5f)), false);
            Prim(PrimitiveType.Cylinder, "Clock", room, new Vector3(0.03f, 2.75f, 4f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.36f, 0.02f, 0.36f), whiteLineM, false);
            Prim(PrimitiveType.Cylinder, "Clock_Rim", room, new Vector3(0.025f, 2.75f, 4f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.4f, 0.015f, 0.4f), baseM, false);
            Box("Clock_Hand_A", room, new Vector3(0.055f, 2.79f, 4f), new Vector3(0.01f, 0.11f, 0.014f), baseM, false);
            Box("Clock_Hand_B", room, new Vector3(0.055f, 2.75f, 4.05f), new Vector3(0.01f, 0.012f, 0.13f), baseM, false);

            // lower part of the walls: green paint with a rail, like a classroom in Taiwan; dark baseboards
            Wainscot(room, 0f, 10f, 0f, 8f, new[] { 7f, 8.4f }, wainscotM, railM, baseM);

            // the back wall: low cabinets with things on top, a notice board with papers
            Box("Cabinets", room, new Vector3(9.78f, 0.45f, 4f), new Vector3(0.42f, 0.9f, 6.4f), cabinetM);
            Box("Cabinet_Top", room, new Vector3(9.77f, 0.915f, 4f), new Vector3(0.46f, 0.03f, 6.46f), deskTopM, false);
            for (int i = 0; i <= 8; i++)
                Box("Cabinet_Gap_" + i, room, new Vector3(9.566f, 0.45f, 0.8f + i * 0.8f), new Vector3(0.006f, 0.86f, 0.012f), baseM, false);
            for (int i = 0; i < 8; i++)
                Box("Cabinet_Handle_" + i, room, new Vector3(9.56f, 0.55f, 1.12f + i * 0.8f), new Vector3(0.02f, 0.1f, 0.02f), metalM, false);
            Prim(PrimitiveType.Sphere, "Globe", room, new Vector3(9.78f, 1.13f, 1.6f), Quaternion.Euler(20f, 0f, 0f), Vector3.one * 0.3f, Mat("Globe", new Color(0.25f, 0.5f, 0.75f), 0.5f), false);
            Prim(PrimitiveType.Cylinder, "Globe_Stand", room, new Vector3(9.78f, 0.96f, 1.6f), Quaternion.identity, new Vector3(0.14f, 0.03f, 0.14f), baseM, false);
            Color[] stackColors = { new Color(0.8f, 0.2f, 0.2f), new Color(0.2f, 0.4f, 0.8f), new Color(0.2f, 0.6f, 0.3f), new Color(0.9f, 0.7f, 0.2f) };
            for (int i = 0; i < 5; i++)
                Box("Stack_Book_" + i, room, new Vector3(9.78f, 0.945f + i * 0.035f, 3.1f), new Vector3(0.2f, 0.033f, 0.28f),
                    Mat("Book_" + (i % 4), stackColors[i % 4]), false, Quaternion.Euler(0f, i * 7f - 12f, 0f));
            Prim(PrimitiveType.Cylinder, "Plant_Pot", room, new Vector3(9.78f, 1.02f, 6.3f), Quaternion.identity, new Vector3(0.2f, 0.09f, 0.2f), brickM, false);
            for (int i = 0; i < 5; i++)
                Prim(PrimitiveType.Sphere, "Plant_Leaf_" + i, room, new Vector3(9.78f + Mathf.Cos(i * 1.3f) * 0.07f, 1.2f + (i % 3) * 0.06f, 6.3f + Mathf.Sin(i * 1.3f) * 0.07f),
                    Quaternion.Euler(i * 31f, i * 67f, 0f), new Vector3(0.16f, 0.07f, 0.1f), Mat("Plant_Green", new Color(0.25f, 0.55f, 0.25f)), false);
            Box("Notice_Board", room, new Vector3(9.975f, 1.9f, 4f), new Vector3(0.03f, 1.1f, 4.2f), corkM, false);
            Box("Notice_Frame_Top", room, new Vector3(9.97f, 2.47f, 4f), new Vector3(0.05f, 0.05f, 4.3f), chairM, false);
            Box("Notice_Frame_Bottom", room, new Vector3(9.97f, 1.33f, 4f), new Vector3(0.05f, 0.05f, 4.3f), chairM, false);
            Color[] paper = { new Color(1f, 1f, 0.96f), new Color(1f, 0.9f, 0.55f), new Color(0.75f, 0.9f, 1f), new Color(1f, 0.78f, 0.8f), new Color(0.8f, 1f, 0.8f) };
            for (int i = 0; i < 11; i++)
                Box("Paper_" + i, room, new Vector3(9.955f, 1.62f + (i % 3) * 0.3f + (i % 2) * 0.04f, 2.2f + i * 0.36f), new Vector3(0.006f, 0.26f, 0.2f),
                    Mat("Paper_" + (i % 5), paper[i % 5]), false, Quaternion.Euler(i * 3f - 15f, 0f, 0f));
            WorldText(room, "NOTICE BOARD  公佈欄", new Vector3(9.93f, 2.62f, 4f), Quaternion.Euler(0f, 90f, 0f), 0.03f, new Color(0.2f, 0.25f, 0.3f));

            // door frame and two ceiling fans
            Box("Door_Frame_L", room, new Vector3(6.97f, 1.17f, -0.1f), new Vector3(0.07f, 2.34f, 0.26f), chairM, false);
            Box("Door_Frame_R", room, new Vector3(8.43f, 1.17f, -0.1f), new Vector3(0.07f, 2.34f, 0.26f), chairM, false);
            Box("Door_Frame_Top", room, new Vector3(7.7f, 2.33f, -0.1f), new Vector3(1.53f, 0.07f, 0.26f), chairM, false);
            foreach (float fz in new[] { 1.5f, 6.5f })
            {
                Transform fan = Group("Ceiling_Fan", room).transform;
                fan.localPosition = new Vector3(4.6f, 3.2f, fz);
                Prim(PrimitiveType.Cylinder, "Rod", fan, new Vector3(0f, -0.12f, 0f), Quaternion.identity, new Vector3(0.03f, 0.12f, 0.03f), metalM, false);
                Prim(PrimitiveType.Cylinder, "Hub", fan, new Vector3(0f, -0.26f, 0f), Quaternion.identity, new Vector3(0.2f, 0.04f, 0.2f), frameM, false);
                for (int k = 0; k < 3; k++)
                    Box("Blade_" + k, fan, new Vector3(Mathf.Cos(k * 2.094f) * 0.38f, -0.27f, Mathf.Sin(k * 2.094f) * 0.38f), new Vector3(0.62f, 0.012f, 0.13f), frameM, false,
                        Quaternion.Euler(0f, -k * 120f, 6f));
            }
            WorldText(room, "Earthquake safety:\nDrop · Cover · Hold On", new Vector3(0.08f, 1.75f, 4f), Quaternion.Euler(0f, -90f, 0f), 0.05f, Color.white);     // readable from inside the room
            Box("Exit_Sign_Class", room, new Vector3(7.7f, 2.6f, 0.03f), new Vector3(0.6f, 0.2f, 0.04f), greenSignM, false);

            // desks (cover zones under each one) + teacher desk
            float[] colX = { 2.8f, 5.0f, 7.2f };
            float[] rowZ = { 1.6f, 3.2f, 4.8f, 6.4f };
            foreach (float x in colX) foreach (float z in rowZ) Desk(room, new Vector3(x, 0f, z), 1.2f, deskTopM, metalM, 1, chairM);
            Desk(room, new Vector3(1.4f, 0f, 4f), 1.8f, deskTopM, metalM, -1, chairM);

            // flashlight on the teacher's desk (picked up after the earthquake)
            var flash = Prim(PrimitiveType.Cylinder, "Flashlight", room, new Vector3(1.4f, 1.02f, 3.4f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.08f, 0.13f, 0.08f), yellowM, false);
            flash.AddComponent<QRFlashlight>().range = 2.2f;
            WorldText(flash.transform.parent, "Flashlight", new Vector3(1.4f, 1.35f, 3.4f), Quaternion.identity, 0.03f, new Color(1f, 0.9f, 0.4f), true);

            // bookshelf with books that fall
            Box("Shelf", room, new Vector3(5f, 1.06f, 7.8f), new Vector3(6f, 0.05f, 0.34f), deskTopM);
            Box("Shelf_Side_L", room, new Vector3(2.02f, 0.53f, 7.8f), new Vector3(0.04f, 1.06f, 0.34f), deskTopM, false);
            Box("Shelf_Side_R", room, new Vector3(7.98f, 0.53f, 7.8f), new Vector3(0.04f, 1.06f, 0.34f), deskTopM, false);
            Box("Shelf_Middle", room, new Vector3(5f, 0.55f, 7.8f), new Vector3(6f, 0.04f, 0.34f), deskTopM, false);
            var bookColors = new[] { new Color(0.8f, 0.2f, 0.2f), new Color(0.2f, 0.4f, 0.8f), new Color(0.2f, 0.6f, 0.3f), new Color(0.9f, 0.7f, 0.2f) };
            for (int i = 0; i < 14; i++)
            {
                var b = Box("Book_" + i, room, new Vector3(2.3f + i * 0.4f, 1.215f, 7.8f), new Vector3(0.08f, 0.26f, 0.2f), Mat("Book_" + (i % 4), bookColors[i % 4]));
                Falling(b, 0.6f, 3f + (i * 2.1f) % 28f, "A book hit you!");
            }
            // ceiling panels that fall into the aisles (the player must be under a desk)
            Vector3[] panels = { new Vector3(3.9f, 3.16f, 2.4f), new Vector3(3.9f, 3.16f, 5.6f), new Vector3(6.1f, 3.16f, 4.0f), new Vector3(8.4f, 3.16f, 4.0f),
                                 new Vector3(8.4f, 3.16f, 2.0f), new Vector3(8.4f, 3.16f, 6.0f), new Vector3(6.1f, 3.16f, 1.6f), new Vector3(6.1f, 3.16f, 6.6f) };
            float[] panelT = { 6f, 9f, 12f, 15f, 19f, 23f, 28f, 33f };
            for (int i = 0; i < panels.Length; i++)
            {
                var p = Box("Ceiling_Panel_" + i, room, panels[i], new Vector3(0.6f, 0.03f, 0.6f), panelM);
                Falling(p, 2f, panelT[i], "A ceiling panel fell on you!");
            }
            // swinging lamps (normal lights)
            Vector3[] lampPos = { new Vector3(3.9f, 3.2f, 4f), new Vector3(6.6f, 3.2f, 2.4f), new Vector3(6.6f, 3.2f, 5.6f) };
            for (int i = 0; i < lampPos.Length; i++)
            {
                var pivot = Group("Lamp_" + i, room);
                pivot.transform.localPosition = lampPos[i];
                pivot.AddComponent<QRLampSwing>().phase = i * 1.7f;
                Prim(PrimitiveType.Cylinder, "Cord", pivot.transform, new Vector3(0f, -0.25f, 0f), Quaternion.identity, new Vector3(0.02f, 0.25f, 0.02f), metalM, false);
                Box("Shade", pivot.transform, new Vector3(0f, -0.55f, 0f), new Vector3(1.2f, 0.08f, 0.25f), lampM, false);
                normalLights.Add(PointLight("Lamp_Light_" + i, pivot.transform, new Vector3(0f, -0.7f, 0f), new Color(1f, 0.96f, 0.86f), 1.6f, 8f));
            }
            emergency.Add(PointLight("Emergency_Class", room, new Vector3(5f, 2.9f, 4f), new Color(1f, 0.5f, 0.38f), 0.55f, 9f));
            var dust = Particles("Dust", room, new Vector3(5f, 3.0f, 4f), new Vector3(9f, 0.1f, 7f), new Color(0.75f, 0.7f, 0.62f, 0.8f), 60f, 3f, 0.08f, 0.2f, 0.25f, false);

            // ---------------- people in the classroom
            var spawn = new GameObject("Spawn_Point").transform;
            spawn.SetParent(world, false);
            spawn.position = new Vector3(8.8f, 0.05f, 4f);
            spawn.rotation = Quaternion.Euler(0f, -90f, 0f);

            var teacher = Person("Mr_Lin", world, new Vector3(1.3f, 0f, 5.3f), 90f, new Color(0.17f, 0.23f, 0.33f), new Color(0.2f, 0.2f, 0.22f), new Color(0.15f, 0.15f, 0.15f), "Mr. Lin", true, true);
            var tn = teacher.AddComponent<QRNPC>();
            tn.role = QRNPC.Role.Teacher; tn.coverPos = new Vector3(1.4f, 0f, 4.6f); tn.fieldPos = new Vector3(23.5f, -3f, 3.5f); tn.fieldLook = new Vector3(27.5f, -3f, 9.5f);
            tn.label = teacher.GetComponentInChildren<TextMesh>();
            npcs.Add(tn);
            Vector3[] seats = { new Vector3(2.8f, 0f, 1.6f), new Vector3(2.8f, 0f, 4.8f), new Vector3(5.0f, 0f, 3.2f), new Vector3(5.0f, 0f, 6.4f), new Vector3(7.2f, 0f, 1.6f), new Vector3(7.2f, 0f, 6.4f) };
            Color[] shirts = { new Color(0.2f, 0.45f, 0.8f), new Color(0.85f, 0.85f, 0.85f), new Color(0.3f, 0.6f, 0.35f), new Color(0.75f, 0.3f, 0.5f), new Color(0.9f, 0.6f, 0.2f), new Color(0.45f, 0.35f, 0.7f) };
            string[] names = { "Wei", "Mei", "Jun", "Lin", "Hao", "Yu" };
            for (int i = 0; i < seats.Length; i++)
            {
                var c = Person("Classmate_" + names[i], world, seats[i] + new Vector3(0.8f, 0f, 0f), -90f, shirts[i], new Color(0.2f, 0.22f, 0.3f), new Color(0.12f, 0.1f, 0.08f), names[i], true, false, i % 2 == 1);
                var n = c.AddComponent<QRNPC>();
                n.role = QRNPC.Role.Classmate; n.coverPos = seats[i];
                n.fieldPos = new Vector3(23f + (i % 3) * 1.1f, -3f, 5.5f + (i / 3) * 1.2f); n.fieldLook = new Vector3(27.5f, -3f, 9.5f);
                npcs.Add(n);
            }

            // ---------------- corridor (x 0..16, z -3..0)
            Transform corr = Group("Corridor", env).transform;
            Box("Floor", corr, new Vector3(8f, -0.02f, -1.5f), new Vector3(16f, 0.04f, 3f), corrFloorM);
            WindowWall(corr, "Wall_South", -0.2f, 16.2f, -3.1f, new[] { 2f, 5.4f, 8.8f, 12.2f }, 1.8f, 1.2f, 2.35f, corrWallM, frameM, glass);
            Box("Wall_West", corr, new Vector3(-0.1f, 1.6f, -1.5f), new Vector3(0.2f, 3.2f, 3f), corrWallM);
            Box("Wall_East", corr, new Vector3(16.1f, 1.6f, -1.5f), new Vector3(0.2f, 3.2f, 3.4f), corrWallM);
            Box("Ceiling", corr, new Vector3(8f, 3.3f, -1.5f), new Vector3(16.4f, 0.2f, 3.4f), ceilM);
            Box("Elevator_Wall", corr, new Vector3(11.1f, 1.6f, -0.1f), new Vector3(1.8f, 3.2f, 0.2f), corrWallM);
            for (int i = 0; i < 3; i++)
            {
                normalLights.Add(PointLight("Corridor_Light_" + i, corr, new Vector3(2.5f + i * 5.5f, 2.9f, -1.5f), new Color(1f, 0.97f, 0.9f), 1.3f, 7f));
                emergency.Add(PointLight("Corridor_Emergency_" + i, corr, new Vector3(2.5f + i * 5.5f, 2.9f, -1.5f), new Color(1f, 0.5f, 0.38f), 0.42f, 6f));
            }
            // elevator: closed doors, warning sign, call button
            Box("Elevator_Door_L", corr, new Vector3(10.75f, 1.1f, -0.23f), new Vector3(0.68f, 2.2f, 0.04f), steelM, false);
            Box("Elevator_Door_R", corr, new Vector3(11.45f, 1.1f, -0.23f), new Vector3(0.68f, 2.2f, 0.04f), steelM, false);
            Box("Elevator_X1", corr, new Vector3(11.1f, 1.1f, -0.26f), new Vector3(0.08f, 2.2f, 0.02f), redM, false, Quaternion.Euler(0f, 0f, 32f));
            Box("Elevator_X2", corr, new Vector3(11.1f, 1.1f, -0.26f), new Vector3(0.08f, 2.2f, 0.02f), redM, false, Quaternion.Euler(0f, 0f, -32f));
            Box("Elevator_Sign", corr, new Vector3(11.1f, 2.5f, -0.24f), new Vector3(1.7f, 0.42f, 0.03f), redM, false);
            WorldText(corr, "DO NOT USE THE ELEVATOR\nIN AN EARTHQUAKE", new Vector3(11.1f, 2.5f, -0.27f), Quaternion.identity, 0.028f, Color.white);
            var button = Box("Elevator_Button", corr, new Vector3(11.95f, 1.2f, -0.23f), new Vector3(0.1f, 0.16f, 0.04f), yellowM, false);
            button.AddComponent<QRElevator>().range = 1.8f;
            // broken glass, fallen panels, smoke
            var glassRoot = Group("Broken_Glass", corr).transform;
            var rnd = new System.Random(17);
            for (int i = 0; i < 26; i++)
            {
                var g = Box("Shard_" + i, glassRoot, new Vector3(9f + (float)rnd.NextDouble() * 1.5f, 0.02f, -1.6f + (float)rnd.NextDouble() * 1.5f),
                    new Vector3(0.12f, 0.01f, 0.07f), glassM, false, Quaternion.Euler(0f, (float)rnd.NextDouble() * 180f, 0f));
            }
            Zone("Glass_Zone", corr, new Vector3(9.75f, 0.6f, -0.85f), new Vector3(1.6f, 1.2f, 1.6f), QRZone.Kind.Glass, "Broken glass! Walk around it.");
            Box("Fallen_Panel_A", corr, new Vector3(6.2f, 0.05f, -2.4f), new Vector3(0.6f, 0.06f, 0.6f), panelM, true, Quaternion.Euler(0f, 30f, 6f));
            Box("Fallen_Panel_B", corr, new Vector3(13.2f, 0.05f, -2.6f), new Vector3(0.6f, 0.06f, 0.6f), panelM, true, Quaternion.Euler(0f, -20f, 4f));
            Particles("Smoke", corr, new Vector3(10.5f, 2.6f, -1.5f), new Vector3(6f, 0.4f, 2.6f), new Color(0.55f, 0.56f, 0.58f, 0.55f), 22f, 6f, 1.2f, 0.15f, -0.02f, true);
            Zone("Goal_Corridor", corr, new Vector3(7.7f, 1f, -1.5f), new Vector3(1.6f, 2f, 2.8f), QRZone.Kind.Goal, "Go east to the stairs. Help anyone who is hurt.");

            // Amy (hurt classmate)
            var amyRoot = new GameObject("Amy");
            amyRoot.transform.SetParent(world, false);
            amyRoot.transform.position = new Vector3(13.6f, 0f, -2.3f);
            amyRoot.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            var amyCC = amyRoot.AddComponent<CharacterController>();
            amyCC.height = 1.7f; amyCC.radius = 0.25f; amyCC.center = new Vector3(0f, 0.85f, 0f);
            var amyBody = Person("Body", amyRoot.transform, Vector3.zero, 0f, new Color(0.91f, 0.47f, 0.18f), new Color(0.2f, 0.22f, 0.3f), new Color(0.35f, 0.22f, 0.15f), null, false, false, true);
            amyBody.transform.localRotation = Quaternion.identity;
            amyBody.transform.localScale = new Vector3(1f, 0.55f, 1f);
            var amy = amyRoot.AddComponent<QRAmy>();
            amy.body = amyBody.transform;
            amy.range = 2f;
            amy.label = WorldText(amyRoot.transform, "Amy: Help me!", new Vector3(0f, 1.4f, 0f), Quaternion.identity, 0.035f, new Color(1f, 0.85f, 0.4f), true);

            // ---------------- stairs: the east shaft (x 12..16, z 0..8). This flight goes from the 10th floor down to the 9th;
            // the floors under it, the west stairs and everything in the way are built by QRLowerFloors.
            var lf = new QuakeReady.QRLowerFloors.Mats
            {
                step = concreteM, wall = corrWallM, ceil = ceilM, floor = corrFloorM, frame = frameM, glass = glass, steel = steelM, red = redM, yellow = yellowM,
                green = greenSignM, panel = panelM, shards = glassM, wood = deskTopM, door = doorM, tongue = ShaderMaterial("QR_Base_Tongue", "QuakeReady/Tongue"),
            };
            Transform st = QuakeReady.QRLowerFloors.Flight(env, "Stairs", 12f, 0f, true, -1, 0, true, false, true, lf, normalLights, emergency);
            Zone("Goal_Stairs", st, new Vector3(14f, 1f, 0.8f), new Vector3(3.8f, 2f, 1.4f), QRZone.Kind.Goal, "10th floor: walk down the stairs and hold the handrail. Nine more floors to go.");
            Zone("Aftershock", st, new Vector3(14f, -1.6f, 4.2f), new Vector3(4f, 2.6f, 1.2f), QRZone.Kind.Aftershock);
            QuakeReady.QRLowerFloors.Build(env, lf, scans, normalLights, emergency);

            // ---------------- sports field + assembly point
            Transform field = Group("Sports_Field", outside).transform;
            Zone("Goal_Outside", field, new Vector3(17.6f, -2f, 7.25f), new Vector3(1.6f, 2f, 2.5f), QRZone.Kind.Goal, "Go to the assembly point (yellow area by the flag)");
            Box("Assembly_Area", field, new Vector3(26f, -2.985f, 7f), new Vector3(6f, 0.02f, 6f), yellowM, false);
            Zone("Assembly_Zone", field, new Vector3(26f, -2f, 7f), new Vector3(6f, 3f, 6f), QRZone.Kind.Assembly);
            Prim(PrimitiveType.Cylinder, "Flag_Pole", field, new Vector3(29.5f, -0.5f, 7f), Quaternion.identity, new Vector3(0.1f, 2.5f, 0.1f), metalM, true);
            Box("Flag", field, new Vector3(29.5f, 1.55f, 7.5f), new Vector3(0.04f, 0.6f, 0.9f), greenSignM, false);
            Box("Sign_Board", field, new Vector3(26f, -1.6f, 10.2f), new Vector3(3f, 1f, 0.1f), Mat("Sign_Board", new Color(0.15f, 0.45f, 0.25f)));
            WorldText(field, "YZU 元智大學   ASSEMBLY POINT  集合點", new Vector3(26f, -1.6f, 10.13f), Quaternion.identity, 0.044f, Color.white);                 // readable from the field
            for (int i = 0; i < 6; i++)
            {
                Box("Track_Line_" + i, field, new Vector3(30f, -2.99f, -6f + i * 0.9f), new Vector3(24f, 0.01f, 0.06f), whiteLineM, false);
            }
            // the school from outside: three more floors above the classroom, a roof, a band of red tiles, the name
            Material facadeM = FacadeMat("Facade_Tile", new Color(0.84f, 0.8f, 0.72f), new Color(0.94f, 0.93f, 0.9f), new Color(0.2f, 0.3f, 0.38f));
            Box("Upper_Floors", env, new Vector3(8f, 8.5f, 2.5f), new Vector3(16.6f, 10.2f, 11.6f), facadeM, false);
            Box("Roof", env, new Vector3(8f, 13.75f, 2.5f), new Vector3(17.4f, 0.3f, 12.4f), roofM, false);
            // the floors under the classroom from outside: the same tiles and bands of windows (not over the door of the stairs,
            // and not where a corridor has its own windows: north on the odd floors, south on the even ones)
            float fd = QuakeReady.QRLowerFloors.Drop;
            Box("Facade_East", env, new Vector3(16.33f, -(fd + 0.8f) * 0.5f, 2.5f), new Vector3(0.06f, fd + 0.8f, 11.6f), facadeM, false);
            Box("Facade_East_Low", env, new Vector3(16.33f, -(fd + 1.9f), 1.55f), new Vector3(0.06f, 2.2f, 9.7f), facadeM, false);
            Box("Facade_West", env, new Vector3(-4.33f, -(fd + 3f) * 0.5f, 2.5f), new Vector3(0.06f, fd + 3f, 11.6f), facadeM, false);
            int lowFloors = Mathf.RoundToInt(fd / 3f) + 1;                     // 9: the floors 9 .. 1
            for (int n = 1; n <= lowFloors; n++)
            {
                float fy = -3f * (lowFloors + 1 - n) + 1.5f;
                if (n % 2 == 0 || n == 1) Box("Facade_North", env, new Vector3(6f, fy, 8.33f), new Vector3(20.6f, 3f, 0.06f), facadeM, false);
                if (n % 2 == 1) Box("Facade_South", env, new Vector3(6f, fy, -3.33f), new Vector3(20.6f, 3f, 0.06f), facadeM, false);
            }
            Box("Roof_Edge_N", env, new Vector3(8f, 14.2f, 8.6f), new Vector3(17.4f, 0.7f, 0.2f), wallM, false);
            Box("Roof_Edge_S", env, new Vector3(8f, 14.2f, -3.6f), new Vector3(17.4f, 0.7f, 0.2f), wallM, false);
            Box("Roof_Edge_E", env, new Vector3(16.6f, 14.2f, 2.5f), new Vector3(0.2f, 0.7f, 12.4f), wallM, false);
            Box("Roof_Edge_W", env, new Vector3(-0.6f, 14.2f, 2.5f), new Vector3(0.2f, 0.7f, 12.4f), wallM, false);
            Box("Roof_Stair_House", env, new Vector3(13.5f, 15.4f, 4f), new Vector3(4.4f, 3f, 5f), wallM, false);
            Prim(PrimitiveType.Cylinder, "Water_Tank", env, new Vector3(3f, 15.1f, 0f), Quaternion.identity, new Vector3(2.2f, 1.2f, 2.2f), steelM, false);
            Box("Ledge_North", env, new Vector3(8f, 3.42f, 8.5f), new Vector3(17f, 0.16f, 0.5f), wallM, false);
            Box("Ledge_South", env, new Vector3(8f, 3.42f, -3.5f), new Vector3(17f, 0.16f, 0.5f), wallM, false);
            Box("Ledge_East", env, new Vector3(16.5f, 3.42f, 2.5f), new Vector3(0.5f, 0.16f, 12.4f), wallM, false);
            Box("Tile_Band_East", outside, new Vector3(16.22f, -2.5f, 1.65f), new Vector3(0.05f, 1f, 9.5f), brickM, false);        // (not across the door of the stairs)
            Box("Tile_Band_North", outside, new Vector3(8f, -2.5f, 8.22f), new Vector3(16.4f, 1f, 0.05f), brickM, false);
            Box("Name_Board", env, new Vector3(16.36f, 5.3f, 2.5f), new Vector3(0.08f, 1.3f, 9f), Mat("Sign_Board", new Color(0.15f, 0.45f, 0.25f)), false);
            FarText(env, "元智大學  YUAN ZE UNIVERSITY", new Vector3(16.42f, 5.3f, 2.5f), -90f, 0.085f, Color.white);
            // a paved path from the exit to the assembly point
            Box("Path", field, new Vector3(20.5f, -2.99f, 7.25f), new Vector3(7f, 0.02f, 2.6f), concreteM, false);

            // real trees, a lawn of grass blades and hills around the school (built when the game starts, see QRCampus)
            var campus = new GameObject("Campus").AddComponent<QRCampus>();
            campus.transform.SetParent(outside, false);
            campus.transform.localPosition = new Vector3(20f, -3f, 4f);
            campus.leavesBase = ShaderMaterial("QR_Base_Leaves", "QuakeReady/Leaves");
            campus.grassBase = ShaderMaterial("QR_Base_Grass", "QuakeReady/Grass");
            // x, z (from the middle of the field), size, pine (1) or leafy (0)
            campus.trees = new[]
            {
                new Vector4(0f, 10.5f, 1.15f, 0f), new Vector4(13f, 9.5f, 1.05f, 0f), new Vector4(17f, -2f, 1.2f, 0f), new Vector4(1f, -12.5f, 1.1f, 0f),
                new Vector4(8f, 14f, 1.25f, 1f), new Vector4(20f, 7f, 1.1f, 1f), new Vector4(-3f, 16f, 1f, 0f), new Vector4(24f, -9f, 1.2f, 0f),
                new Vector4(12f, -14f, 1.15f, 1f), new Vector4(-9f, 13f, 1.2f, 0f), new Vector4(-14f, -15f, 1.1f, 0f), new Vector4(-27f, 2f, 1.25f, 1f),
                new Vector4(-25f, 12f, 1.1f, 0f), new Vector4(-8f, -14f, 1.2f, 1f), new Vector4(27f, 15f, 1.15f, 0f), new Vector4(5f, 21f, 1.2f, 0f),
                new Vector4(-17f, 12f, 1.05f, 0f), new Vector4(-30f, -8f, 1.2f, 0f), new Vector4(-1f, -2.5f, 0.85f, 2f), new Vector4(11f, 8.5f, 0.85f, 2f),
            };
            campus.scans = scans;
            // bushes in rows: along the school and beside the path
            campus.hedges = new[]
            {
                new Vector4(-20.5f, 5.4f, -5f, 5.4f), new Vector4(-20.5f, -8.5f, -4f, -8.5f), new Vector4(-2.8f, 1.4f, 2.6f, 1.4f), new Vector4(-2.8f, 5.1f, 2.6f, 5.1f),
            };
            // no grass and no far trees: the school, the path and the assembly point, the running track ... (more are added by YzuCampus)
            var clear = new List<Rect>
            {
                new Rect(-21.5f, -8.5f, 19.5f, 14.5f), new Rect(-3.5f, -0.3f, 13f, 7f), new Rect(-2.5f, -10.8f, 25f, 6.6f),
            };
            var moreTrees = new List<Vector4>(campus.trees);
            YzuCampus(outside, clear, moreTrees, concreteM, wallM, metalM, yellowM, whiteLineM, brickM, roofM, lampM);
            campus.trees = moreTrees.ToArray();
            campus.keepClear = clear.ToArray();
            var officer = Person("Safety_Officer", outside, new Vector3(27.5f, -3f, 9.5f), -135f, new Color(0.95f, 0.5f, 0.15f), new Color(0.2f, 0.2f, 0.25f), new Color(0.1f, 0.1f, 0.1f), "Safety officer", true, false);
            Prim(PrimitiveType.Sphere, "Helmet", officer.transform, new Vector3(0f, 1.72f, 0f), Quaternion.identity, new Vector3(0.36f, 0.2f, 0.36f), yellowM, false);
            var on = officer.AddComponent<QRNPC>();
            on.role = QRNPC.Role.Officer;
            on.label = officer.GetComponentInChildren<TextMesh>();
            npcs.Add(on);

            // ---------------- player
            EditorUtility.DisplayProgressBar("QuakeReady", "Player and HUD ...", 0.7f);
            var player = new GameObject("Player");
            player.tag = "Player";
            player.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.3f; cc.center = new Vector3(0f, 0.9f, 0f); cc.stepOffset = 0.35f; cc.slopeLimit = 50f;
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            var cam = camGo.GetComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            QuakeDamage(env, scans);

            cam.fieldOfView = 70f;
            var qp = player.AddComponent<QRPlayer>();
            qp.cam = camGo.transform;
            player.AddComponent<QRInteractor>();

            // ---------------- HUD + game manager
            var hud = BuildHud();
            var gm = new GameObject("GameManager").AddComponent<QRGame>();
            gm.spawnPoint = spawn;
            gm.classroomDoor = classDoor;
            gm.normalLights = normalLights.ToArray();
            gm.emergencyLights = emergency.ToArray();
            outside.localPosition = new Vector3(0f, -QuakeReady.QRLowerFloors.Drop, 0f);
            foreach (QRNPC n in npcs)
            {
                n.fieldPos.y -= QuakeReady.QRLowerFloors.Drop;
                n.fieldLook.y -= QuakeReady.QRLowerFloors.Drop;
            }
            gm.npcs = npcs.ToArray();
            gm.dust = dust;
            foreach (var l in emergency) l.enabled = false;

            QuakeReady.QuakeReadyModels.ApplyToOpenScene(false);     // Mixamo characters, when Assets/QuakeReady/Models has some
            AddToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = player;
            var sv = SceneView.lastActiveSceneView;
            if (sv != null) sv.LookAt(new Vector3(9f, 0f, 3f), Quaternion.Euler(55f, 30f, 0f), 22f);
            Debug.Log("[QuakeReady] Scene ready: " + ScenePath + ". Press Play (or Tools > QuakeReady > Act 1 - Play Escape). " +
                      "Controls: W A S D or hold LEFT mouse = walk, mouse look, Shift run, C or scroll down = crouch, E, RIGHT mouse or a click on the thing = use, Esc pause.");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    // What the earthquake breaks in the classroom, the corridor and the stairs. Nothing of it is there at the start:
    // QRQuakeDebris shows it piece by piece when the shaking starts (first the cracks, then the ceiling, then the heaps).
    static void QuakeDamage(Transform env, QRScans scans)
    {
        Transform d = QRDamage.Begin(env, scans, "Quake_Damage", 5);
        Vector3 px = Vector3.right, nx = Vector3.left, pz = Vector3.forward, nz = Vector3.back;

        // the corridor and the stairs have a painted lower wall like every school here (it is there from the start)
        Transform paint = Group("Wall_Paint", env).transform;
        QRDamage.Dado(paint, new Vector3(0f, 0f, -3f), new Vector3(16f, 0f, -3f), pz);
        QRDamage.Dado(paint, new Vector3(0f, 0f, -0.2f), new Vector3(6.93f, 0f, -0.2f), nz);
        QRDamage.Dado(paint, new Vector3(8.47f, 0f, -0.2f), new Vector3(10.38f, 0f, -0.2f), nz);
        QRDamage.Dado(paint, new Vector3(11.82f, 0f, -0.2f), new Vector3(12f, 0f, -0.2f), nz);
        QRDamage.Dado(paint, new Vector3(0f, 0f, -3f), new Vector3(0f, 0f, -0.2f), px);
        QRDamage.Dado(paint, new Vector3(16f, 0f, -3f), new Vector3(16f, 0f, 0f), nx);

        // cracks: classroom walls (west with the blackboard, north with the windows, south with the door, east)
        QRDamage.Crack(d, new Vector3(0f, 2.7f, 1.1f), px, 1.3f);
        QRDamage.Crack(d, new Vector3(0f, 2.0f, 7.0f), px, 1.5f);
        QRDamage.Crack(d, new Vector3(3.5f, 1.9f, 8f), nz, 1.2f);
        QRDamage.Crack(d, new Vector3(6.5f, 2.3f, 8f), nz, 1.1f);
        QRDamage.Crack(d, new Vector3(2.2f, 2.1f, 0f), pz, 1.8f);
        QRDamage.Crack(d, new Vector3(5.4f, 2.4f, 0f), pz, 1.4f);
        QRDamage.Crack(d, new Vector3(10f, 2.85f, 0.9f), nx, 1.0f);
        QRDamage.Crack(d, new Vector3(10f, 2.8f, 7.3f), nx, 1.2f);
        // corridor: the window wall, the classroom wall, the west end
        QRDamage.Crack(d, new Vector3(3.7f, 1.9f, -3f), pz, 1.5f);
        QRDamage.Crack(d, new Vector3(7.1f, 2.5f, -3f), pz, 1.4f);
        QRDamage.Crack(d, new Vector3(10.5f, 1.8f, -3f), pz, 1.5f);
        QRDamage.Crack(d, new Vector3(14.5f, 2.2f, -3f), pz, 1.7f);
        QRDamage.Crack(d, new Vector3(1.6f, 2.0f, -0.2f), nz, 1.8f);
        QRDamage.Crack(d, new Vector3(4.6f, 1.8f, -0.2f), nz, 1.5f);
        QRDamage.Crack(d, new Vector3(9.2f, 2.5f, -0.2f), nz, 1.2f);
        QRDamage.Crack(d, new Vector3(0f, 1.9f, -1.5f), px, 2.1f);
        // stairs
        QRDamage.Crack(d, new Vector3(12f, 0.7f, 4.5f), px, 1.7f);
        QRDamage.Crack(d, new Vector3(14f, -0.2f, 8f), nz, 1.9f);
        QRDamage.CeilingCrack(d, new Vector3(5f, 3.2f, 4f), 2.6f);
        QRDamage.CeilingCrack(d, new Vector3(7.6f, 3.2f, 6.2f), 1.8f);
        QRDamage.CeilingCrack(d, new Vector3(8.6f, 3.2f, -1.4f), 2.2f);
        QRDamage.FloorCrack(d, new Vector3(4.3f, 0f, 0.8f), 1.6f);
        QRDamage.FloorCrack(d, new Vector3(8.1f, 0f, -1.5f), 2.2f);

        // dust and dirt on the floors, dirt at the foot of the walls, brown water from the broken ceiling
        QRDamage.FloorDirt(d, 0f, 16f, -3f, 0f, 0f);
        QRDamage.FloorDirt(d, 0f, 10f, 0f, 8f, 0f);
        QRDamage.Grime(d, new Vector3(0f, 0f, -3f), new Vector3(16f, 0f, -3f), pz, 3.2f, 0.2f);
        QRDamage.Grime(d, new Vector3(0f, 0f, -0.2f), new Vector3(6.93f, 0f, -0.2f), nz, 3.2f, 0.7f);
        QRDamage.Grime(d, new Vector3(8.47f, 0f, -0.2f), new Vector3(10.38f, 0f, -0.2f), nz, 3.2f, 0.6f);
        QRDamage.Grime(d, new Vector3(0f, 0f, -3f), new Vector3(0f, 0f, -0.2f), px, 3.2f, 1f);
        QRDamage.Grime(d, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 8f), px, 3.2f, 0.25f);
        QRDamage.Grime(d, new Vector3(0f, 0f, 0f), new Vector3(6.93f, 0f, 0f), pz, 3.2f, 0.5f);

        // plaster that fell off: two big places in the corridor, smaller ones elsewhere
        QRDamage.BigPeel(d, new Vector3(3.3f, 1.55f, -0.2f), nz, 2.6f, 2.1f, 0f);
        QRDamage.BigPeel(d, new Vector3(13.9f, 1.3f, -3f), pz, 2.2f, 1.9f, 0f);
        QRDamage.BigPeel(d, new Vector3(1.2f, 1.6f, 0f), pz, 1.9f, 1.7f, 0f);
        QRDamage.Peel(d, new Vector3(3.9f, 2.6f, 0f), pz, 1.0f, 0f);
        QRDamage.Peel(d, new Vector3(6.0f, 2.45f, -0.2f), nz, 1.1f, 0f);
        QRDamage.Peel(d, new Vector3(15.3f, 2.3f, -3f), pz, 1.0f, 0f);
        QRDamage.Peel(d, new Vector3(0f, 2.4f, -2.4f), px, 1.0f, 0f);

        // the ceiling comes down: two places in the classroom, three in the corridor (the big one with a water pipe), one over the stairs
        QRDamage.CeilingHole(d, new Vector3(1.3f, 3.2f, 6.9f), 1.2f, 1.0f, 0f, false);
        QRDamage.CeilingHole(d, new Vector3(9.0f, 3.2f, 1.2f), 1.0f, 1.0f, 0f, false);
        QRDamage.CeilingHole(d, new Vector3(5.3f, 3.2f, -1.7f), 1.2f, 1.1f, 0f, false);
        QRDamage.CeilingHole(d, new Vector3(11.3f, 3.2f, -2.1f), 1.1f, 1.0f, 0f, false);
        QRDamage.CeilingHole(d, new Vector3(14.2f, 3.2f, 5.2f), 1.2f, 1.0f, -999f, false);
        QRDamage.CeilingHole(d, new Vector3(1.7f, 3.2f, -1.5f), 2.4f, 2.2f, 0f, true);

        // heaps: the corners of the classroom, along the corridor walls, and the west end of the corridor is buried
        QRDamage.Heap(d, new Vector3(0.75f, 0f, 7.25f), 1.2f, 45f, false);
        QRDamage.Heap(d, new Vector3(0.7f, 0f, 0.7f), 1.1f, -30f, false);
        QRDamage.Heap(d, new Vector3(6.7f, 0f, -2.6f), 1.0f, 5f, false);
        QRDamage.Heap(d, new Vector3(15.3f, 0f, -2.6f), 0.85f, -10f, false);
        QRDamage.Heap(d, new Vector3(2.5f, 0f, -2.35f), 1.7f, 20f, false);
        QRDamage.Heap(d, new Vector3(2.4f, 0f, -0.75f), 1.5f, -25f, false);
        QRDamage.Heap(d, new Vector3(1.3f, 0f, -1.5f), 2.6f, 90f, true);
        QRDamage.FallenSlab(d, new Vector3(1.25f, 0.8f, -1.6f), new Vector3(1.7f, 0.14f, 1.3f), Quaternion.Euler(0f, 10f, 32f));

        var control = new GameObject("Quake_Damage_Control").AddComponent<QRQuakeDebris>();
        control.transform.SetParent(env, false);
        control.hidden = d.gameObject;
    }

    [MenuItem("Tools/QuakeReady/Act 1 - Play Escape", false, 2)]
    public static void Play()
    {
        if (EditorApplication.isPlaying) return;
        if (!File.Exists(Path.Combine(Path.GetDirectoryName(Application.dataPath), ScenePath))) { BuildScene(); }
        if (SceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
        }
        QRGame.skipTutorial = false;
        EditorApplication.EnterPlaymode();
    }

    // ================================================================ HUD
    internal static QRHud BuildHud()
    {
        var canvasGo = new GameObject("HUD_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        Transform c = canvasGo.transform;
        var hud = canvasGo.AddComponent<QRHud>();
        Color panel = new Color(0f, 0f, 0f, 0.5f);

        // red flash (full screen, under everything else)
        var flashRt = UI("Red_Flash", c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        flashRt.anchorMin = Vector2.zero; flashRt.anchorMax = Vector2.one;
        hud.redFlash = flashRt.gameObject.AddComponent<Image>();
        hud.redFlash.color = new Color(0.85f, 0.05f, 0.05f, 0f);
        hud.redFlash.raycastTarget = false;
        hud.redFlash.enabled = false;

        // hearts (top left)
        var hp = Panel("Hearts", c, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -30f), new Vector2(250f, 80f), panel);
        Sprite heart = HeartSprite();
        hud.hearts = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            var h = UI("Heart" + (i + 1), hp, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f + i * 78f, 0f), new Vector2(66f, 66f));
            var img = h.gameObject.AddComponent<Image>();
            img.sprite = heart; img.preserveAspect = true; img.raycastTarget = false;
            hud.hearts[i] = img;
        }
        // timer (top centre)
        var tp = Panel("Timer", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(220f, 80f), panel);
        hud.timer = Txt(tp, "10:00", 48, Color.white, TextAnchor.MiddleCenter, true);
        // goal (top right)
        var gp = Panel("Goal", c, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(640f, 80f), panel);
        hud.goal = Txt(gp, "Goal:", 26, Color.white, TextAnchor.MiddleCenter, false);
        // hint (bottom)
        var hip = Panel("Hint", c, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 80f), panel);
        hud.hint = Txt(hip, "", 28, Color.white, TextAnchor.MiddleCenter, false);
        hud.hintRoot = hip.gameObject;
        // prompt (above the hint)
        var pp = Panel("Prompt", c, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(640f, 64f), new Color(0f, 0f, 0f, 0.65f));
        hud.prompt = Txt(pp, "", 28, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleCenter, true);
        hud.promptRoot = pp.gameObject;
        pp.gameObject.SetActive(false);
        // red earthquake banner
        var bp = Panel("Banner", c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(1000f, 110f), new Color(0.78f, 0.12f, 0.1f, 0.92f));
        hud.banner = Txt(bp, "", 44, Color.white, TextAnchor.MiddleCenter, true);
        hud.bannerRoot = bp.gameObject;
        bp.gameObject.SetActive(false);
        // toast message
        var to = Panel("Toast", c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(1200f, 70f), new Color(0f, 0f, 0f, 0.6f));
        hud.toast = Txt(to, "", 30, Color.white, TextAnchor.MiddleCenter, true);
        hud.toastRoot = to.gameObject;
        to.gameObject.SetActive(false);
        // crosshair
        var ch = UI("Crosshair", c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f));
        var chImg = ch.gameObject.AddComponent<Image>();
        chImg.color = new Color(1f, 1f, 1f, 0.8f); chImg.raycastTarget = false;
        // result board
        var rp = Panel("Result", c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(820f, 660f), new Color(0.08f, 0.09f, 0.1f, 0.9f));
        hud.resultText = Txt(rp, "", 32, Color.white, TextAnchor.MiddleCenter, false);
        hud.resultRoot = rp.gameObject;
        rp.gameObject.SetActive(false);
        // pause
        var pz = Panel("Pause", c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 220f), new Color(0f, 0f, 0f, 0.8f));
        Txt(pz, "PAUSED\nPress Esc to continue", 40, Color.white, TextAnchor.MiddleCenter, true);
        hud.pauseRoot = pz.gameObject;
        pz.gameObject.SetActive(false);
        return hud;
    }

    internal static RectTransform UI(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var g = new GameObject(name, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        var rt = (RectTransform)g.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    internal static RectTransform Panel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
    {
        var rt = UI(name, parent, anchor, pivot, pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    internal static Text Txt(Transform parent, string s, int size, Color color, TextAnchor align, bool bold)
    {
        var rt = UI("Text", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(16f, 6f); rt.offsetMax = new Vector2(-16f, -6f);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.text = s;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    internal static Sprite HeartSprite()
    {
        string path = ArtDir + "/heart.png";
        string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), path);
        if (!File.Exists(full))
        {
            const int N = 128, SS = 4;
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int inside = 0;
                    for (int sy = 0; sy < SS; sy++)
                        for (int sx = 0; sx < SS; sx++)
                        {
                            float u = ((x + (sx + 0.5f) / SS) / N) * 2.7f - 1.35f;
                            float v = ((y + (sy + 0.5f) / SS) / N) * 2.7f - 1.2f;
                            float a = u * u + v * v - 1f;
                            if (a * a * a - u * u * v * v * v <= 0f) inside++;
                        }
                    float cu = ((x + 0.5f) / N) * 2.7f - 1.35f, cv = ((y + 0.5f) / N) * 2.7f - 1.2f;
                    Color col = Color.Lerp(new Color(0.55f, 0.03f, 0.07f), new Color(0.98f, 0.18f, 0.22f), Mathf.Clamp01(0.55f + cv * 0.35f - cu * 0.12f));
                    float d = Vector2.Distance(new Vector2(cu, cv), new Vector2(-0.48f, 0.55f));
                    if (d < 0.26f) col = Color.Lerp(col, new Color(1f, 0.8f, 0.82f), (1f - d / 0.26f) * 0.75f);
                    col.a = inside / (float)(SS * SS);
                    px[y * N + x] = col;
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(full, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null && ti.textureType != TextureImporterType.Sprite)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    internal static Texture2D SoftDot()
    {
        string path = ArtDir + "/soft_dot.png";
        string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), path);
        if (!File.Exists(full))
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
                }
            tex.Apply();
            File.WriteAllBytes(full, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null) { ti.alphaIsTransparency = true; ti.SaveAndReimport(); }
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ================================================================ world helpers
    internal static Material Mat(string name, Color c, float smooth = 0.2f, Color? emission = null)
    {
        Material cached;
        if (matCache.TryGetValue(name, out cached)) return cached;
        string path = MatDir + "/" + name + ".mat";
        Shader sh = urp ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Standard");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        else m.shader = sh;
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        m.SetFloat(urp ? "_Smoothness" : "_Glossiness", smooth);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        StandardTexture(name, m);
        EditorUtility.SetDirty(m);
        matCache[name] = m;
        return m;
    }

    // floors and ceilings are not flat colours: tiles, wooden boards, ceiling panels (made in code, saved in Art)
    static void StandardTexture(string name, Material m)
    {
        // inside walls: old painted plaster with relief; the lower part of a wall: paint that is chipped and dirty near the floor
        if (name == "Wall_Cream" || name == "Corridor_Wall" || name == "Shelter_Wall")
        {
            Texture2D paint = QRMegascans.Painted("Wall_Paint_Albedo.jpg", false);
            if (paint == null) return;
            Textured(m, paint, 2.4f);
            Bump(m, QRMegascans.Painted("Wall_Paint_Normal.jpg", true));
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.6f);
            return;
        }
        if (name == "Wall_Green" || name == "Wall_Dado")
        {
            Texture2D dado = QRMegascans.Painted("Wall_Dado_Albedo.jpg", false);
            if (dado == null) return;
            Textured(m, dado, 2.4f);
            m.mainTextureScale = new Vector2(1f / 2.4f, name == "Wall_Green" ? 1f : 1f / 1.2f);       // one picture from the floor to the rail
            Color tint = name == "Wall_Green" ? new Color(1.35f, 1.3f, 1.28f) : new Color(1.08f, 1.08f, 1.08f);
            m.color = tint;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            Bump(m, QRMegascans.Painted("Wall_Dado_Normal.jpg", true));
            return;
        }
        if (name == "Corridor_Floor")
            Textured(m, Pattern("Tex_Floor_Tiles", 256, (u, v) =>
            {
                float tu = u * 2f, tv = v * 2f;
                float fu = tu - Mathf.Floor(tu), fv = tv - Mathf.Floor(tv);
                float edge = Mathf.Min(Mathf.Min(fu, 1f - fu), Mathf.Min(fv, 1f - fv));
                int id = (int)Mathf.Floor(tu) + 2 * (int)Mathf.Floor(tv);
                float tile = 0.9f + 0.06f * (id % 3) / 2f + (Mathf.PerlinNoise(u * 22f, v * 22f) - 0.5f) * 0.06f;
                return Mathf.Lerp(0.6f, tile, Mathf.SmoothStep(0f, 1f, edge / 0.022f));
            }), 1.2f);
        else if (name == "Floor_Wood")
            Textured(m, Pattern("Tex_Wood_Boards", 256, (u, v) =>
            {
                float pv = v * 4f;
                int board = (int)Mathf.Floor(pv);
                float fv = pv - board;
                float uu = u + board * 0.37f;
                float fu = uu - Mathf.Floor(uu);
                float seam = Mathf.SmoothStep(0f, 1f, Mathf.Min(fv, 1f - fv) / 0.035f) * Mathf.SmoothStep(0f, 1f, Mathf.Min(fu, 1f - fu) / 0.008f);
                float tone = 0.86f + 0.08f * ((board * 53) % 5) / 4f;
                float grain = Mathf.PerlinNoise(board * 7.3f, pv * 14f) * 0.1f + Mathf.Sin((u * 3f + board * 0.31f) * Mathf.PI * 2f) * 0.02f;
                return Mathf.Lerp(0.58f, tone - grain, seam);
            }), 0.8f);
        else if (name == "Ceiling_White")
            Textured(m, Pattern("Tex_Ceiling_Panels", 256, (u, v) =>
            {
                float tu = u * 2f, tv = v * 2f;
                float fu = tu - Mathf.Floor(tu), fv = tv - Mathf.Floor(tv);
                float edge = Mathf.Min(Mathf.Min(fu, 1f - fu), Mathf.Min(fv, 1f - fv));
                float speck = Mathf.PerlinNoise(u * 90f, v * 90f) > 0.72f ? 0.93f : 1f;
                return Mathf.Lerp(0.72f, speck, Mathf.SmoothStep(0f, 1f, edge / 0.018f));
            }), 1.2f);
    }

    // grey texture (the material colour tints it); shade(u, v) gives the brightness 0..1 and must repeat at the edges
    internal static Texture2D Pattern(string name, int size, System.Func<float, float, float> shade)
    {
        string path = ArtDir + "/" + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (old != null) return old;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                byte b = (byte)(Mathf.Clamp01(shade((x + 0.5f) / size, (y + 0.5f) / size)) * 255f);
                px[y * size + x] = new Color32(b, b, b, 255);
            }
        }
        tex.SetPixels32(px);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 8;
        tex.Apply(true, false);
        AssetDatabase.CreateAsset(tex, path);
        return tex;
    }

    // gives a material a repeating texture; 'metres' = size of one repeat in the world
    internal static void Bump(Material m, Texture2D normal)
    {
        if (m == null || normal == null || !m.HasProperty("_BumpMap")) return;
        m.SetTexture("_BumpMap", normal);
        m.EnableKeyword("_NORMALMAP");
    }

    internal static Material Textured(Material m, Texture2D tex, float metres)
    {
        if (m == null || tex == null) return m;
        m.mainTexture = tex;
        m.mainTextureScale = new Vector2(1f / metres, 1f / metres);
        tiled.Add(m);
        return m;
    }

    // a unit cube whose UVs are in metres (for a box of this size), so textures keep their real size on every wall and floor
    internal static Mesh TiledBox(Vector3 size)
    {
        string key = size.x.ToString("0.000") + "_" + size.y.ToString("0.000") + "_" + size.z.ToString("0.000");
        Mesh m;
        if (tiledMeshes.TryGetValue(key, out m) && m != null) return m;
        var v = new Vector3[24];
        var n = new Vector3[24];
        var uv = new Vector2[24];
        var t = new int[36];
        Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        for (int f = 0; f < 6; f++)
        {
            Vector3 nf = normals[f];
            Vector3 a, b;       // the two directions along the face
            float sa, sb;       // their lengths in metres
            if (f < 2) { a = Vector3.forward; b = Vector3.up; sa = size.z; sb = size.y; }
            else if (f < 4) { a = Vector3.right; b = Vector3.forward; sa = size.x; sb = size.z; }
            else { a = Vector3.right; b = Vector3.up; sa = size.x; sb = size.y; }
            int k = f * 4;
            v[k] = nf * 0.5f - a * 0.5f - b * 0.5f;
            v[k + 1] = nf * 0.5f - a * 0.5f + b * 0.5f;
            v[k + 2] = nf * 0.5f + a * 0.5f + b * 0.5f;
            v[k + 3] = nf * 0.5f + a * 0.5f - b * 0.5f;
            uv[k] = new Vector2(0f, 0f);
            uv[k + 1] = new Vector2(0f, sb);
            uv[k + 2] = new Vector2(sa, sb);
            uv[k + 3] = new Vector2(sa, 0f);
            for (int j = 0; j < 4; j++) n[k + j] = nf;
            // the order of the corners decides which side is visible: it must be the outside
            bool flip = Vector3.Dot(Vector3.Cross(b, a), nf) < 0f;
            int q = f * 6;
            if (!flip) { t[q] = k; t[q + 1] = k + 1; t[q + 2] = k + 2; t[q + 3] = k; t[q + 4] = k + 2; t[q + 5] = k + 3; }
            else { t[q] = k; t[q + 1] = k + 2; t[q + 2] = k + 1; t[q + 3] = k; t[q + 4] = k + 3; t[q + 5] = k + 2; }
        }
        m = new Mesh();
        m.name = "QR_Box_" + key;
        m.vertices = v;
        m.normals = n;
        m.uv = uv;
        m.triangles = t;
        m.RecalculateBounds();
        m.RecalculateTangents();
        tiledMeshes[key] = m;
        return m;
    }

    internal static GameObject Group(string name, Transform parent)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        return g;
    }

    internal static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider = true, Quaternion? rot = null)
    {
        GameObject g = Prim(PrimitiveType.Cube, name, parent, pos, rot ?? Quaternion.identity, size, mat, collider);
        if (mat != null && tiled.Contains(mat)) g.GetComponent<MeshFilter>().sharedMesh = TiledBox(size);
        return g;
    }

    internal static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, bool collider)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = rot;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }

    internal static Light PointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        var l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        return l;
    }

    internal static QRZone Zone(string name, Transform parent, Vector3 pos, Vector3 size, QRZone.Kind kind, string text = null)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        var bc = g.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = size;
        var rb = g.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        var z = g.AddComponent<QRZone>();
        z.kind = kind;
        z.text = text;
        return z;
    }

    internal static void Falling(GameObject g, float mass, float releaseTime, string reason)
    {
        var rb = g.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        g.AddComponent<QRFalling>().releaseTime = releaseTime;
        g.AddComponent<QRHazard>().reason = reason;
    }

    // Only the top is solid. The player crouches under it from any side (the thin legs do not block),
    // and counts as "under the desk" when the middle of the body is below the top.
    // like Pattern, but in colour
    internal static Texture2D ColorPattern(string name, int size, System.Func<float, float, Color> paint)
    {
        string path = ArtDir + "/" + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (old != null) return old;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) px[y * size + x] = paint((x + 0.5f) / size, (y + 0.5f) / size);
        tex.SetPixels(px);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 8;
        tex.Apply(true, false);
        AssetDatabase.CreateAsset(tex, path);
        return tex;
    }

    // The outside wall of a building: one piece is 3.4 m x 3.4 m = one floor with one window.
    // Tiles in the colour 'wall', a light band at every floor, a window with a frame and a sill.
    internal static Material FacadeMat(string name, Color wall, Color band, Color glass)
    {
        Material m = Mat(name, Color.white, 0.3f);
        Texture2D tex = ColorPattern("Tex_" + name, 256, (u, v) =>
        {
            if (v < 0.075f || v > 0.955f) return band * (0.96f + 0.04f * Mathf.PerlinNoise(u * 20f, v * 20f));
            bool inU = u > 0.13f && u < 0.87f, inV = v > 0.33f && v < 0.84f;
            if (inU && inV)
            {
                float fu = (u - 0.13f) / 0.74f, fv = (v - 0.33f) / 0.51f;
                bool frame = fu < 0.03f || fu > 0.97f || fv < 0.045f || fv > 0.955f || Mathf.Abs(fu - 0.5f) < 0.018f || Mathf.Abs(fv - 0.68f) < 0.02f;
                if (frame) return new Color(0.82f, 0.83f, 0.84f);
                // glass: darker below, the sky on top, a soft curtain on one side
                Color g = Color.Lerp(glass * 0.75f, glass * 1.5f + new Color(0.1f, 0.14f, 0.18f), fv);
                if (fu < 0.5f && fv > 0.25f) g = Color.Lerp(g, new Color(0.75f, 0.74f, 0.68f), 0.25f);
                g.a = 1f;
                return g;
            }
            if (inU && v > 0.3f && v <= 0.33f) return new Color(0.9f, 0.9f, 0.88f);                 // sill
            // tiles: small, with thin joints
            float tu = u * 17f, tv = v * 34f;
            bool joint = tu - Mathf.Floor(tu) < 0.06f || tv - Mathf.Floor(tv) < 0.1f;
            float tone = 0.94f + 0.06f * Mathf.PerlinNoise(Mathf.Floor(tu) * 3.3f, Mathf.Floor(tv) * 1.7f);
            Color w = wall * (joint ? 0.86f : tone);
            w.a = 1f;
            return w;
        });
        Textured(m, tex, 3.4f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // a text that can be read from far away (the name on a building)
    internal static TextMesh FarText(Transform parent, string text, Vector3 pos, float yaw, float charSize, Color color)
    {
        TextMesh tm = WorldText(parent, text, pos, Quaternion.Euler(0f, yaw, 0f), charSize, color);
        tm.GetComponent<QRBillboard>().maxDistance = 160f;
        return tm;
    }

    // The rest of Yuan Ze University around the sports field (Zhongli, Taoyuan), after photos and the description of
    // its architects: the Library with its big portal, a hanging glass box and wide steps; the round tower of the
    // Administration building with thin slits and a glass top; teaching buildings with tiles; a paved plaza with
    // trees in blossom, the name stone, lamps, benches, a basketball court and the red running track.
    static void YzuCampus(Transform env, List<Rect> clear, List<Vector4> trees, Material concreteM, Material wallM, Material metalM, Material yellowM,
                          Material whiteM, Material brickM, Material roofM, Material lampM)
    {
        const float G = -3f;                                   // height of the ground
        Transform c = Group("YZU_Campus", env).transform;
        Material light = Mat("Concrete_Light", new Color(0.8f, 0.8f, 0.78f), 0.2f);
        Material glassDark = Mat("Glass_Dark", new Color(0.14f, 0.22f, 0.29f), 0.93f);
        Material glassLight = Mat("Glass_Light", new Color(0.42f, 0.6f, 0.72f), 0.92f);
        Material paving = Mat("Paving", new Color(0.78f, 0.76f, 0.72f), 0.25f);
        Textured(paving, Pattern("Tex_Paving", 128, (u, v) =>
        {
            float fu = u * 4f - Mathf.Floor(u * 4f), fv = v * 4f - Mathf.Floor(v * 4f);
            return Mathf.Min(fu, fv) < 0.035f ? 0.78f : 0.93f + 0.07f * Mathf.PerlinNoise(u * 14f, v * 14f);
        }), 2.4f);
        Material tile = FacadeMat("Facade_Tile", new Color(0.84f, 0.8f, 0.72f), new Color(0.94f, 0.93f, 0.9f), new Color(0.2f, 0.3f, 0.38f));
        Material brick = FacadeMat("Facade_Brick", new Color(0.66f, 0.36f, 0.28f), new Color(0.92f, 0.9f, 0.86f), new Color(0.18f, 0.27f, 0.34f));
        Material grey = FacadeMat("Facade_Grey", new Color(0.7f, 0.71f, 0.72f), new Color(0.86f, 0.86f, 0.86f), new Color(0.16f, 0.25f, 0.33f));
        Material trackM = Mat("Track_Red", new Color(0.7f, 0.3f, 0.24f), 0.15f);
        Material courtM = Mat("Court", new Color(0.3f, 0.5f, 0.42f), 0.2f);
        Material stoneM = Mat("Name_Stone", new Color(0.5f, 0.5f, 0.52f), 0.35f);

        // ---- the Library (north): a portal of two heavy towers and a beam, glass between them, a hanging glass box, wide steps
        Transform lib = Group("Library", c).transform;
        Box("Tower_W", lib, new Vector3(5f, G + 13.6f, 58f), new Vector3(9f, 27.2f, 20f), grey);
        Box("Tower_E", lib, new Vector3(43f, G + 13.6f, 58f), new Vector3(9f, 27.2f, 20f), grey);
        Box("Beam", lib, new Vector3(24f, G + 24.7f, 58f), new Vector3(47f, 5f, 20.4f), light, false);
        Box("Hall", lib, new Vector3(24f, G + 11f, 61f), new Vector3(29f, 22f, 15f), glassDark);
        for (int i = 1; i < 6; i++)
            Box("Floor_Line_" + i, lib, new Vector3(24f, G + i * 3.7f, 53.4f), new Vector3(29f, 0.25f, 0.3f), light, false);
        for (int i = 0; i <= 8; i++)
            Box("Post_" + i, lib, new Vector3(9.9f + i * 3.52f, G + 11f, 53.42f), new Vector3(0.22f, 22f, 0.26f), light, false);
        Box("Glass_Box", lib, new Vector3(24f, G + 14.5f, 49.2f), new Vector3(15f, 6.4f, 8.4f), glassLight, false);
        Box("Glass_Box_Top", lib, new Vector3(24f, G + 17.85f, 49.2f), new Vector3(15.4f, 0.3f, 8.8f), light, false);
        Box("Glass_Box_Floor", lib, new Vector3(24f, G + 11.15f, 49.2f), new Vector3(15.4f, 0.3f, 8.8f), light, false);
        for (int i = 0; i < 11; i++)
            Box("Step_" + i, lib, new Vector3(24f, G + 0.2f * (i + 1), 38.6f + i * 1.25f), new Vector3(24f, 0.4f * (i + 1), 1.25f), light);
        Box("Roof", lib, new Vector3(24f, G + 27.4f, 58f), new Vector3(47.6f, 0.4f, 21f), roofM, false);
        FarText(lib, "圖書資訊大樓   LIBRARY", new Vector3(24f, G + 24.7f, 47.75f), 0f, 0.26f, new Color(0.25f, 0.27f, 0.3f));
        clear.Add(new Rect(-20f, 32f, 48f, 34f));

        // ---- the Administration building (north-west): a round tower with thin slits and a glass top, and a long wing
        Transform adm = Group("Administration", c).transform;
        var towerAt = new Vector3(-22f, G, 44f);
        Prim(PrimitiveType.Cylinder, "Tower", adm, towerAt + new Vector3(0f, 16f, 0f), Quaternion.identity, new Vector3(18f, 16f, 18f), light, true);
        for (int i = 0; i < 26; i++)
        {
            float a = i / 26f * Mathf.PI * 2f;
            Box("Slit_" + i, adm, towerAt + new Vector3(Mathf.Cos(a) * 9.02f, 15.5f, Mathf.Sin(a) * 9.02f), new Vector3(0.5f, 26f, 0.3f), glassDark, false,
                Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f));
        }
        Prim(PrimitiveType.Cylinder, "Glass_Top", adm, towerAt + new Vector3(0f, 34.5f, 0f), Quaternion.identity, new Vector3(17.4f, 2.5f, 17.4f), glassLight, false);
        Prim(PrimitiveType.Cylinder, "Cap", adm, towerAt + new Vector3(0f, 37.2f, 0f), Quaternion.identity, new Vector3(18.6f, 0.2f, 18.6f), light, false);
        Box("Wing", adm, new Vector3(-44.5f, G + 8.5f, 44f), new Vector3(27f, 17f, 13f), tile);
        Box("Wing_Roof", adm, new Vector3(-44.5f, G + 17.2f, 44f), new Vector3(27.6f, 0.4f, 13.6f), roofM, false);
        clear.Add(new Rect(-80f, 28f, 48f, 24f));

        // ---- teaching buildings: east (red tiles), south (light tiles), west
        Box("Building_East", c, new Vector3(84f, G + 10.2f, 4f), new Vector3(14f, 20.4f, 61.2f), brick);
        Box("Building_East_Roof", c, new Vector3(84f, G + 20.6f, 4f), new Vector3(14.8f, 0.4f, 62f), roofM, false);
        clear.Add(new Rect(55f, -32f, 18f, 64f));
        Box("Building_South", c, new Vector3(20f, G + 8.5f, -58f), new Vector3(61.2f, 17f, 14f), tile);
        Box("Building_South_Roof", c, new Vector3(20f, G + 17.2f, -58f), new Vector3(62f, 0.4f, 14.8f), roofM, false);
        clear.Add(new Rect(-32f, -71f, 64f, 18f));
        Box("Building_West", c, new Vector3(-44f, G + 11.9f, -18f), new Vector3(14f, 23.8f, 40.8f), brick);
        Box("Building_West_Roof", c, new Vector3(-44f, G + 24f, -18f), new Vector3(14.8f, 0.4f, 41.6f), roofM, false);
        clear.Add(new Rect(-73f, -44f, 18f, 44f));

        // ---- the plaza between the field and the Library: paving, a round bed with a tree, trees in blossom, benches, lamps
        Box("Plaza", c, new Vector3(24f, G + 0.015f, 27.5f), new Vector3(46f, 0.03f, 19f), paving, false);
        Prim(PrimitiveType.Cylinder, "Round_Bed_Rim", c, new Vector3(24f, G + 0.2f, 27.5f), Quaternion.identity, new Vector3(7f, 0.2f, 7f), light, true);
        Prim(PrimitiveType.Cylinder, "Round_Bed", c, new Vector3(24f, G + 0.24f, 27.5f), Quaternion.identity, new Vector3(6.4f, 0.2f, 6.4f), Mat("Grass", new Color(0.23f, 0.46f, 0.17f)), false);
        trees.Add(new Vector4(4f, 23.5f, 1.25f, 0f));
        foreach (float tx in new[] { -15f, -7f, 15f, 23f })
        {
            trees.Add(new Vector4(tx, 15f, 0.9f, 2f));
            trees.Add(new Vector4(tx, 30.5f, 0.9f, 2f));
        }
        clear.Add(new Rect(-19f, 14f, 46f, 19f));
        for (int i = 0; i < 4; i++)
        {
            Transform bench = Group("Bench", c).transform;
            bench.localPosition = new Vector3(10f + i * 9.3f, G, 21.2f);
            Box("Seat", bench, new Vector3(0f, 0.45f, 0f), new Vector3(1.8f, 0.06f, 0.45f), Mat("Chair_Wood", new Color(0.7f, 0.5f, 0.32f)), true);
            Box("Back", bench, new Vector3(0f, 0.8f, 0.2f), new Vector3(1.8f, 0.3f, 0.05f), Mat("Chair_Wood", new Color(0.7f, 0.5f, 0.32f)), false);
            Box("Leg_A", bench, new Vector3(-0.75f, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.4f), metalM, false);
            Box("Leg_B", bench, new Vector3(0.75f, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.4f), metalM, false);
        }
        Vector3[] lamps = { new Vector3(3f, G, 18.6f), new Vector3(17f, G, 18.6f), new Vector3(31f, G, 18.6f), new Vector3(45f, G, 18.6f),
                            new Vector3(3f, G, 36.4f), new Vector3(45f, G, 36.4f), new Vector3(19f, G, 9.4f), new Vector3(31f, G, -8f) };
        for (int i = 0; i < lamps.Length; i++)
        {
            Prim(PrimitiveType.Cylinder, "Lamp_Post_" + i, c, lamps[i] + new Vector3(0f, 2f, 0f), Quaternion.identity, new Vector3(0.1f, 2f, 0.1f), metalM, true);
            Prim(PrimitiveType.Sphere, "Lamp_Globe_" + i, c, lamps[i] + new Vector3(0f, 4.15f, 0f), Quaternion.identity, Vector3.one * 0.42f, lampM, false);
        }

        // ---- the name stone of the university, next to the field
        Transform stone = Group("Name_Stone", c).transform;
        stone.localPosition = new Vector3(37.5f, G, 16.2f);
        stone.localRotation = Quaternion.Euler(0f, 205f, 0f);
        Box("Base", stone, new Vector3(0f, 0.2f, 0f), new Vector3(6.4f, 0.4f, 1.6f), light, true);
        Box("Stone", stone, new Vector3(0f, 1.25f, 0f), new Vector3(5.6f, 1.7f, 0.9f), stoneM, true);
        FarText(stone, "元智大學", new Vector3(0f, 1.5f, 0.47f), 180f, 0.11f, new Color(0.95f, 0.85f, 0.5f));
        FarText(stone, "YUAN ZE UNIVERSITY", new Vector3(0f, 0.78f, 0.47f), 180f, 0.05f, new Color(0.95f, 0.9f, 0.75f));

        // ---- sport: the red track under the white lines, a basketball court with two hoops
        Box("Track", c, new Vector3(30f, G + 0.004f, -3.75f), new Vector3(26f, 0.008f, 6.6f), trackM, false);
        Transform court = Group("Basketball_Court", c).transform;
        court.localPosition = new Vector3(46f, G, -15f);
        Box("Floor", court, new Vector3(0f, 0.012f, 0f), new Vector3(28f, 0.024f, 15f), courtM, false);
        Box("Line_N", court, new Vector3(0f, 0.03f, 7.4f), new Vector3(28f, 0.01f, 0.08f), whiteM, false);
        Box("Line_S", court, new Vector3(0f, 0.03f, -7.4f), new Vector3(28f, 0.01f, 0.08f), whiteM, false);
        Box("Line_W", court, new Vector3(-13.9f, 0.03f, 0f), new Vector3(0.08f, 0.01f, 15f), whiteM, false);
        Box("Line_E", court, new Vector3(13.9f, 0.03f, 0f), new Vector3(0.08f, 0.01f, 15f), whiteM, false);
        Box("Line_Mid", court, new Vector3(0f, 0.03f, 0f), new Vector3(0.08f, 0.01f, 15f), whiteM, false);
        for (int k = -1; k <= 1; k += 2)
        {
            Box("Key_" + k, court, new Vector3(11f * k, 0.028f, 0f), new Vector3(5.8f, 0.01f, 4.9f), trackM, false);
            Prim(PrimitiveType.Cylinder, "Hoop_Post_" + k, court, new Vector3(14.6f * k, 1.6f, 0f), Quaternion.identity, new Vector3(0.16f, 1.6f, 0.16f), metalM, true);
            Box("Hoop_Arm_" + k, court, new Vector3(13.9f * k, 3.15f, 0f), new Vector3(1.5f, 0.1f, 0.1f), metalM, false);
            Box("Backboard_" + k, court, new Vector3(13.15f * k, 3.4f, 0f), new Vector3(0.06f, 1.05f, 1.8f), whiteM, false);
            Prim(PrimitiveType.Cylinder, "Ring_" + k, court, new Vector3(12.85f * k, 3.05f, 0f), Quaternion.identity, new Vector3(0.5f, 0.015f, 0.5f), Mat("Red", new Color(0.80f, 0.14f, 0.12f)), false);
        }
        clear.Add(new Rect(11f, -27.5f, 30f, 17f));
    }

    // a material with a given shader (the sky, window glass ...). Null when the shader is missing or did not compile.
    internal static Material ShaderMaterial(string name, string shader)
    {
        Shader sh = Shader.Find(shader);
        if (sh == null || ShaderUtil.ShaderHasError(sh)) return null;
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        else m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    // A wall along X with real windows in it (you can look outside, the sun shines in).
    // The wall is 3.2 m high and 0.2 m thick, from x0 to x1 at 'z'; every window is 'w' wide, from 'sill' to 'top'.
    internal static void WindowWall(Transform parent, string name, float x0, float x1, float z, float[] centres, float w, float sill, float top, Material wallM, Material frameM, Material glass)
    {
        Transform wall = Group(name, parent).transform;
        float left = x0;
        for (int i = 0; i <= centres.Length; i++)
        {
            float right = i < centres.Length ? centres[i] - w * 0.5f : x1;
            if (right - left > 0.01f) Box("Pier_" + i, wall, new Vector3((left + right) * 0.5f, 1.6f, z), new Vector3(right - left, 3.2f, 0.2f), wallM);
            if (i == centres.Length) break;
            float c = centres[i];
            Box("Below_" + i, wall, new Vector3(c, sill * 0.5f, z), new Vector3(w, sill, 0.2f), wallM);
            Box("Above_" + i, wall, new Vector3(c, (top + 3.2f) * 0.5f, z), new Vector3(w, 3.2f - top, 0.2f), wallM);
            float h = top - sill, mid = (top + sill) * 0.5f;
            Box("Sill_" + i, wall, new Vector3(c, sill + 0.02f, z), new Vector3(w + 0.1f, 0.04f, 0.34f), frameM, false);
            Box("Frame_Top_" + i, wall, new Vector3(c, top - 0.025f, z), new Vector3(w, 0.05f, 0.1f), frameM, false);
            Box("Frame_L_" + i, wall, new Vector3(c - w * 0.5f + 0.025f, mid, z), new Vector3(0.05f, h, 0.1f), frameM, false);
            Box("Frame_R_" + i, wall, new Vector3(c + w * 0.5f - 0.025f, mid, z), new Vector3(0.05f, h, 0.1f), frameM, false);
            Box("Frame_Middle_" + i, wall, new Vector3(c, mid, z), new Vector3(0.05f, h, 0.07f), frameM, false);
            Box("Frame_Bar_" + i, wall, new Vector3(c, sill + h * 0.7f, z), new Vector3(w, 0.04f, 0.07f), frameM, false);
            // the glass: almost invisible, but nobody can walk or fall through it
            GameObject pane = Box("Glass_" + i, wall, new Vector3(c, mid, z), new Vector3(w - 0.08f, h - 0.06f, 0.02f), glass != null ? glass : frameM, true);
            var pr = pane.GetComponent<MeshRenderer>();
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            if (glass == null) pr.enabled = false;
            left = c + w * 0.5f;
        }
    }

    // The lower metre of the walls of a room (x0..x1, z0..z1): a band of colour, a rail on top, a dark baseboard.
    // 'door' = the part of the south wall (x from, x to) that stays open.
    internal static void Wainscot(Transform parent, float x0, float x1, float z0, float z1, float[] door, Material bandM, Material railM, Material baseM)
    {
        Transform t = Group("Wainscot", parent).transform;
        float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, lx = x1 - x0, lz = z1 - z0;
        // x from, x to, z from, z to
        var runs = new List<Vector4>
        {
            new Vector4(x0, x0, z0, z1), new Vector4(x1, x1, z0, z1), new Vector4(x0, x1, z1, z1),
            new Vector4(x0, door[0], z0, z0), new Vector4(door[1], x1, z0, z0),
        };
        for (int i = 0; i < runs.Count; i++)
        {
            Vector4 r = runs[i];
            bool alongZ = Mathf.Abs(r.x - r.y) < 0.001f;
            float len = alongZ ? r.w - r.z : r.y - r.x;
            if (len < 0.05f) continue;
            // push the band a little into the room
            float inX = alongZ ? (r.x < cx ? 0.012f : -0.012f) : 0f;
            float inZ = alongZ ? 0f : (r.z < cz ? 0.012f : -0.012f);
            var mid = new Vector3((r.x + r.y) * 0.5f + inX, 0f, (r.z + r.w) * 0.5f + inZ);
            Vector3 size = alongZ ? new Vector3(0.024f, 1f, len) : new Vector3(len, 1f, 0.024f);
            Box("Band_" + i, t, mid + new Vector3(0f, 0.5f, 0f), size, bandM, false);
            Vector3 rail = alongZ ? new Vector3(0.04f, 0.045f, len) : new Vector3(len, 0.045f, 0.04f);
            Box("Rail_" + i, t, mid + new Vector3(inX * 0.6f, 1.02f, inZ * 0.6f), rail, railM, false);
            Vector3 skirt = alongZ ? new Vector3(0.036f, 0.1f, len) : new Vector3(len, 0.1f, 0.036f);
            Box("Baseboard_" + i, t, mid + new Vector3(inX * 0.5f, 0.05f, inZ * 0.5f), skirt, baseM, false);
        }
    }

    static readonly Dictionary<string, Mesh> lofts = new Dictionary<string, Mesh>();

    // A smooth closed shape made of rings (a leg, an arm, a body): at height ys[i] the ring is rx[i] wide and rz[i] deep.
    internal static Mesh Loft(string key, float[] ys, float[] rx, float[] rz)
    {
        Mesh m;
        if (lofts.TryGetValue(key, out m) && m != null) return m;
        const int sides = 16;
        int rings = ys.Length;
        var v = new List<Vector3>();
        var t = new List<int>();
        for (int i = 0; i < rings; i++)
        {
            for (int k = 0; k < sides; k++)
            {
                float a = k / (float)sides * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(a) * rx[i], ys[i], Mathf.Sin(a) * rz[i]));
            }
        }
        for (int i = 0; i < rings - 1; i++)
        {
            for (int k = 0; k < sides; k++)
            {
                int a = i * sides + k, b = i * sides + (k + 1) % sides, c = a + sides, d = b + sides;
                t.Add(a); t.Add(c); t.Add(b);
                t.Add(b); t.Add(c); t.Add(d);
            }
        }
        int bottom = v.Count;
        v.Add(new Vector3(0f, ys[0], 0f));
        int top = v.Count;
        v.Add(new Vector3(0f, ys[rings - 1], 0f));
        int last = (rings - 1) * sides;
        for (int k = 0; k < sides; k++)
        {
            t.Add(bottom); t.Add(k); t.Add((k + 1) % sides);
            t.Add(top); t.Add(last + (k + 1) % sides); t.Add(last + k);
        }
        m = new Mesh();
        m.name = "QR_Loft_" + key;
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        lofts[key] = m;
        return m;
    }

    // hair: the top and the back of a ball (radius 0.5); the face stays free. 'low' = how far down it goes at the back.
    internal static Mesh HairCap(string key, float low)
    {
        Mesh m;
        if (lofts.TryGetValue(key, out m) && m != null) return m;
        const int rings = 12, segs = 18;
        var v = new List<Vector3>();
        var t = new List<int>();
        for (int j = 0; j <= rings; j++)
        {
            float lat = (j / (float)rings - 0.5f) * Mathf.PI;
            for (int i = 0; i <= segs; i++)
            {
                float lon = i / (float)segs * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon)) * 0.5f);
            }
        }
        for (int j = 0; j < rings; j++)
        {
            for (int i = 0; i < segs; i++)
            {
                int a = j * (segs + 1) + i, b = a + 1, c = a + segs + 1, d = c + 1;
                Vector3 mid = (v[a] + v[b] + v[c] + v[d]) * 0.5f;        // direction of this piece (length about 1)
                float line = Mathf.Lerp(0.5f, low, Mathf.Clamp01((0.5f - mid.z) / 1.1f));
                if (mid.y < line) continue;
                // both sides, so the hair is never see-through
                t.Add(a); t.Add(c); t.Add(b); t.Add(b); t.Add(c); t.Add(d);
                t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c);
            }
        }
        m = new Mesh();
        m.name = "QR_Hair_" + key;
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        var n = new List<Vector3>();
        for (int i = 0; i < v.Count; i++) n.Add(v[i].normalized);
        m.SetNormals(n);
        m.RecalculateBounds();
        lofts[key] = m;
        return m;
    }

    static GameObject Part(string name, Transform parent, Mesh mesh, Vector3 pos, Material mat)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return g;
    }

    // A school desk: wooden top, steel frame with a shelf for books, and under it the safe place of the game.
    // chair: 0 = none, 1 = a chair on the +x side, -1 = on the -x side.
    internal static void Desk(Transform parent, Vector3 pos, float width, Material topM, Material legM, int chair = 0, Material chairM = null)
    {
        var d = Group("Desk", parent);
        d.transform.localPosition = pos;
        Box("Top", d.transform, new Vector3(0f, 0.955f, 0f), new Vector3(0.78f, 0.035f, width), topM);
        Box("Top_Edge_A", d.transform, new Vector3(0.385f, 0.953f, 0f), new Vector3(0.012f, 0.04f, width + 0.004f), legM, false);
        Box("Top_Edge_B", d.transform, new Vector3(-0.385f, 0.953f, 0f), new Vector3(0.012f, 0.04f, width + 0.004f), legM, false);
        Box("Frame", d.transform, new Vector3(0f, 0.915f, 0f), new Vector3(0.7f, 0.045f, width - 0.08f), legM, false);
        Box("Book_Shelf", d.transform, new Vector3(0.02f, 0.79f, 0f), new Vector3(0.62f, 0.015f, width - 0.16f), legM, false);
        float lz = width * 0.5f - 0.07f;
        foreach (float sx in new[] { -0.32f, 0.32f })
            foreach (float sz in new[] { -lz, lz })
            {
                Box("Leg", d.transform, new Vector3(sx, 0.455f, sz), new Vector3(0.032f, 0.88f, 0.032f), legM, false);
                Box("Leg_Cap", d.transform, new Vector3(sx, 0.012f, sz), new Vector3(0.045f, 0.024f, 0.045f), Mat("Rubber", new Color(0.1f, 0.1f, 0.1f)), false);
            }
        foreach (float sz in new[] { -lz, lz })
            Box("Foot_Rail", d.transform, new Vector3(0f, 0.12f, sz), new Vector3(0.64f, 0.026f, 0.026f), legM, false);
        Box("Back_Rail", d.transform, new Vector3(-0.32f, 0.5f, 0f), new Vector3(0.026f, 0.026f, lz * 2f), legM, false);
        Zone("Cover_Zone", d.transform, new Vector3(0f, 0.45f, 0f), new Vector3(0.2f, 0.88f, Mathf.Max(0.2f, width - 0.6f)), QRZone.Kind.Cover);
        var coverSpot = d.AddComponent<QRCoverSpot>();        // the Use key at a desk: get under it
        coverSpot.what = "desk";
        coverSpot.range = 1.7f;

        // things on the desk: a notebook, a book, a pencil (a little different on every desk)
        int seed = Mathf.Abs(Mathf.RoundToInt(pos.x * 31f + pos.z * 17f));
        float side = chair >= 0 ? 1f : -1f;
        Box("Notebook", d.transform, new Vector3(0.1f * side, 0.977f, -0.12f + (seed % 5) * 0.05f), new Vector3(0.2f, 0.008f, 0.28f), Mat("Paper_0", new Color(1f, 1f, 0.96f)), false,
            Quaternion.Euler(0f, (seed % 7) * 5f - 15f, 0f));
        Color[] cover = { new Color(0.8f, 0.2f, 0.2f), new Color(0.2f, 0.4f, 0.8f), new Color(0.2f, 0.6f, 0.3f), new Color(0.9f, 0.7f, 0.2f) };
        if (seed % 3 != 0)
            Box("Text_Book", d.transform, new Vector3(-0.12f * side, 0.985f, 0.3f - (seed % 4) * 0.04f), new Vector3(0.19f, 0.025f, 0.26f), Mat("Book_" + (seed % 4), cover[seed % 4]), false,
                Quaternion.Euler(0f, (seed % 5) * 8f - 12f, 0f));
        Box("Pencil", d.transform, new Vector3(0.24f * side, 0.978f, 0.1f), new Vector3(0.008f, 0.008f, 0.16f), Mat("Yellow", new Color(0.96f, 0.80f, 0.20f)), false,
            Quaternion.Euler(0f, (seed % 9) * 9f, 0f));

        if (chair == 0) return;
        if (chairM == null) chairM = topM;
        // the chair: nobody bumps into it (people and the player must reach the desk fast)
        Transform c = Group("Chair", d.transform).transform;
        c.localPosition = new Vector3(0.6f * side, 0f, 0f);
        Box("Seat", c, new Vector3(0f, 0.45f, 0f), new Vector3(0.4f, 0.03f, 0.4f), chairM, false);
        Box("Back", c, new Vector3(0.19f * side, 0.8f, 0f), new Vector3(0.028f, 0.22f, 0.38f), chairM, false, Quaternion.Euler(0f, 0f, -6f * side));
        foreach (float sx in new[] { -0.17f, 0.17f })
            foreach (float sz in new[] { -0.17f, 0.17f })
                Box("Chair_Leg", c, new Vector3(sx, sx * side > 0f ? 0.46f : 0.22f, sz), new Vector3(0.026f, sx * side > 0f ? 0.92f : 0.44f, 0.026f), legM, false);
        Box("Chair_Rail_A", c, new Vector3(0f, 0.2f, -0.17f), new Vector3(0.34f, 0.022f, 0.022f), legM, false);
        Box("Chair_Rail_B", c, new Vector3(0f, 0.2f, 0.17f), new Vector3(0.34f, 0.022f, 0.022f), legM, false);
    }

    // A person with a smooth body (made of rings, not of capsules): legs, hips, chest, arms, hands, a face and hair.
    // Mixamo models can replace these later (QuakeReadyModels).
    internal static GameObject Person(string name, Transform parent, Vector3 pos, float yaw, Color shirt, Color pants, Color hair, string label, bool collider, bool tie, bool longHair = false)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = pos;
        root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Material shirtM = Mat("Shirt_" + ColorUtility.ToHtmlStringRGB(shirt), shirt);
        Material pantsM = Mat("Pants_" + ColorUtility.ToHtmlStringRGB(pants), pants);
        Material hairM = Mat("Hair_" + ColorUtility.ToHtmlStringRGB(hair), hair, 0.45f);
        Material skinM = Mat("Skin", new Color(0.93f, 0.74f, 0.6f), 0.3f);
        Material eyeM = Mat("Eye", new Color(0.08f, 0.07f, 0.07f), 0.7f);
        Material whiteM = Mat("Eye_White", new Color(0.96f, 0.96f, 0.95f), 0.5f);
        Material lipM = Mat("Lips", new Color(0.72f, 0.4f, 0.38f));
        Material shoeM = Mat("Shoes", new Color(0.13f, 0.13f, 0.15f), 0.4f);
        Transform r = root.transform;
        Quaternion none = Quaternion.identity;

        Mesh leg = Loft("leg", new[] { 0.05f, 0.1f, 0.28f, 0.47f, 0.52f, 0.72f, 0.9f, 0.97f },
            new[] { 0.045f, 0.048f, 0.062f, 0.055f, 0.06f, 0.078f, 0.088f, 0.07f }, new[] { 0.05f, 0.052f, 0.068f, 0.062f, 0.066f, 0.086f, 0.096f, 0.08f });
        Part("Leg_L", r, leg, new Vector3(-0.09f, 0f, 0f), pantsM);
        Part("Leg_R", r, leg, new Vector3(0.09f, 0f, 0f), pantsM);
        Prim(PrimitiveType.Sphere, "Shoe_L", r, new Vector3(-0.09f, 0.05f, 0.045f), none, new Vector3(0.108f, 0.1f, 0.27f), shoeM, false);
        Prim(PrimitiveType.Sphere, "Shoe_R", r, new Vector3(0.09f, 0.05f, 0.045f), none, new Vector3(0.108f, 0.1f, 0.27f), shoeM, false);
        Part("Hips", r, Loft("hips", new[] { 0.84f, 0.9f, 0.98f, 1.05f }, new[] { 0.12f, 0.166f, 0.164f, 0.15f }, new[] { 0.085f, 0.112f, 0.11f, 0.1f }), Vector3.zero, pantsM);
        Part("Body", r, Loft("body", new[] { 1.02f, 1.08f, 1.2f, 1.32f, 1.4f, 1.455f, 1.5f }, new[] { 0.152f, 0.15f, 0.166f, 0.19f, 0.196f, 0.15f, 0.062f },
            new[] { 0.101f, 0.098f, 0.108f, 0.118f, 0.112f, 0.092f, 0.052f }), Vector3.zero, shirtM);
        Mesh sleeve = Loft("sleeve", new[] { -0.27f, -0.2f, -0.08f, 0f, 0.035f }, new[] { 0.05f, 0.054f, 0.058f, 0.055f, 0.03f }, new[] { 0.05f, 0.054f, 0.058f, 0.055f, 0.03f });
        Mesh forearm = Loft("forearm", new[] { -0.6f, -0.56f, -0.4f, -0.25f }, new[] { 0.028f, 0.033f, 0.042f, 0.046f }, new[] { 0.028f, 0.033f, 0.042f, 0.046f });
        for (int k = -1; k <= 1; k += 2)
        {
            Transform arm = Group(k < 0 ? "Arm_L" : "Arm_R", r).transform;
            arm.localPosition = new Vector3(0.228f * k, 1.42f, 0f);
            arm.localRotation = Quaternion.Euler(4f, 0f, 7f * k);
            Part("Sleeve", arm, sleeve, Vector3.zero, shirtM);
            Part("Forearm", arm, forearm, Vector3.zero, skinM);
            Prim(PrimitiveType.Sphere, "Hand", arm, new Vector3(0f, -0.66f, 0.01f), none, new Vector3(0.062f, 0.11f, 0.042f), skinM, false);
        }
        Prim(PrimitiveType.Cylinder, "Neck", r, new Vector3(0f, 1.52f, 0f), none, new Vector3(0.1f, 0.045f, 0.1f), skinM, false);
        if (tie) Box("Tie", r, new Vector3(0f, 1.24f, 0.113f), new Vector3(0.05f, 0.3f, 0.014f), Mat("Red", new Color(0.80f, 0.14f, 0.12f)), false);
        else Box("Collar", r, new Vector3(0f, 1.47f, 0.075f), new Vector3(0.11f, 0.035f, 0.05f), Mat("Collar_White", new Color(0.95f, 0.95f, 0.95f)), false);

        // head, face, hair
        float hy = 1.665f;
        Prim(PrimitiveType.Sphere, "Head", r, new Vector3(0f, hy, 0f), none, new Vector3(0.2f, 0.245f, 0.215f), skinM, false);
        Prim(PrimitiveType.Sphere, "Jaw", r, new Vector3(0f, hy - 0.05f, 0.012f), none, new Vector3(0.17f, 0.17f, 0.18f), skinM, false);
        Part("Hair", r, HairCap(longHair ? "long" : "short", longHair ? -0.75f : -0.3f), new Vector3(0f, hy + 0.006f, -0.004f), hairM).transform.localScale = new Vector3(0.216f, 0.262f, 0.234f);
        if (longHair)
            Part("Hair_Back", r, Loft("hairback", new[] { -0.25f, -0.2f, -0.05f, 0.05f }, new[] { 0.07f, 0.09f, 0.098f, 0.09f }, new[] { 0.025f, 0.04f, 0.05f, 0.04f }), new Vector3(0f, hy - 0.06f, -0.075f), hairM);
        for (int k = -1; k <= 1; k += 2)
        {
            Prim(PrimitiveType.Sphere, "Eye_White", r, new Vector3(0.045f * k, hy + 0.012f, 0.089f), none, new Vector3(0.04f, 0.026f, 0.02f), whiteM, false);
            Prim(PrimitiveType.Sphere, k < 0 ? "Eye_L" : "Eye_R", r, new Vector3(0.045f * k, hy + 0.012f, 0.096f), none, new Vector3(0.022f, 0.024f, 0.012f), eyeM, false);
            Box("Brow", r, new Vector3(0.045f * k, hy + 0.042f, 0.097f), new Vector3(0.045f, 0.008f, 0.008f), hairM, false, Quaternion.Euler(0f, 0f, -5f * k));
            Prim(PrimitiveType.Sphere, "Ear", r, new Vector3(0.1f * k, hy - 0.005f, 0f), none, new Vector3(0.028f, 0.06f, 0.035f), skinM, false);
        }
        Prim(PrimitiveType.Sphere, "Nose", r, new Vector3(0f, hy - 0.02f, 0.106f), none, new Vector3(0.026f, 0.04f, 0.028f), skinM, false);
        Box("Mouth", r, new Vector3(0f, hy - 0.066f, 0.094f), new Vector3(0.05f, 0.009f, 0.01f), lipM, false);

        if (collider)
        {
            var cap = root.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.9f, 0f); cap.height = 1.8f; cap.radius = 0.25f;
        }
        if (!string.IsNullOrEmpty(label)) WorldText(root.transform, label, new Vector3(0f, 2.05f, 0f), Quaternion.identity, 0.035f, Color.white, true);
        return root;
    }

    internal static TextMesh WorldText(Transform parent, string text, Vector3 localPos, Quaternion rot, float charSize, Color color, bool billboard = false)
    {
        var g = new GameObject("Label");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.transform.localRotation = rot;
        var tm = g.AddComponent<TextMesh>();
        tm.text = text;
        tm.font = font;
        tm.fontSize = 48;
        tm.characterSize = charSize;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        g.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        var bb = g.AddComponent<QRBillboard>();        // also for signs: hidden behind walls, from the back and far away
        bb.faceCamera = billboard;
        bb.maxDistance = Mathf.Clamp(charSize * 320f, 5f, 18f);
        return tm;
    }

    internal static ParticleSystem Particles(string name, Transform parent, Vector3 pos, Vector3 box, Color color, float rate, float life, float size, float speed, float gravity, bool playOnAwake)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        var ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = playOnAwake;
        main.startLifetime = life;
        main.startSpeed = speed;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.maxParticles = 600;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = box;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(color.a, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var r = g.GetComponent<ParticleSystemRenderer>();
        string mpath = MatDir + "/Particle_" + name + ".mat";
        var pm = AssetDatabase.LoadAssetAtPath<Material>(mpath);
        if (pm == null) { pm = new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(pm, mpath); }
        pm.mainTexture = SoftDot();
        EditorUtility.SetDirty(pm);
        r.sharedMaterial = pm;
        return ps;
    }

    internal static void AddToBuildSettings(string path)
    {
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!list.Exists(s => s.path == path)) list.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    internal static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
#endif
