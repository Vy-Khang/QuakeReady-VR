// QuakeReadyStoryBuilder.cs - builds the scenes of the story mode.
//   Tools > QuakeReady > Build FULL GAME      menu + Act 1 (escape) + Act 2 (shelter) + Act 3 (another world)
//   Tools > QuakeReady > Play FULL GAME       starts from the menu
// Act 2 scene: the ground floor of the school (canteen, lobby, classroom 1A, nurse, teachers' office, storage),
//              a staircase down to the shelter (B1), 28 supplies, 4 people to rescue,
//              and the things used during the 14 days in the shelter (boxes, mat, radio, fan, pipe, the crack of the Underfolk).
// Act 3 scene: only the player, the sun and the sky; the world itself is made in code when the game starts.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using B = global::QuakeReadyBuilder;

namespace QuakeReady
{
    public static class QuakeReadyStoryBuilder
    {
        const string Root = "Assets/QuakeReady";
        internal const string ShelterScene = Root + "/Scenes/QuakeReady_Shelter.unity";
        internal const string IsekaiScene = Root + "/Scenes/QuakeReady_Isekai.unity";
        const string MenuScene = Root + "/Scenes/QuakeReady_Menu.unity";
        const string TourScene = Root + "/Scenes/QuakeReady360.unity";

        // ================================================================== menu items
        [MenuItem("Tools/QuakeReady/Build FULL GAME (Act 1 + 2 + 3)", false, 0)]
        public static void BuildAll()
        {
            if (!Ready()) return;
            B.BuildScene();                                        // Act 1
            if (!File.Exists(FullPath(B.ScenePath))) return;
            if (!BuildShelter()) return;
            if (!BuildIsekai()) return;
            BuildMenu();
            if (!B.quiet) EditorUtility.DisplayDialog("QuakeReady",
                "The full game is ready.\n\nUse  Tools > QuakeReady > Play FULL GAME : the story starts with Act 1.\n\n" +
                "Shortcuts in the game:  F1 list of acts,  F2 Act 1 (escape),  F3 Act 2 (shelter),  F4 Act 3 (another world).", "OK");
        }

        [MenuItem("Tools/QuakeReady/Play FULL GAME (starts with Act 1)", false, 0)]
        public static void PlayAll() { PlayScene(B.ScenePath); }

        [MenuItem("Tools/QuakeReady/Act 2 - Build Shelter Scene", false, 10)]
        public static void BuildShelterMenu() { if (Ready() && BuildShelter()) SetBuildScenes(); }

        [MenuItem("Tools/QuakeReady/Act 2 - Play Shelter Run", false, 11)]
        public static void PlayShelter() { PlayScene(ShelterScene); }

        [MenuItem("Tools/QuakeReady/Act 3 - Build Another World Scene", false, 12)]
        public static void BuildIsekaiMenu() { if (Ready() && BuildIsekai()) SetBuildScenes(); }

        [MenuItem("Tools/QuakeReady/Act 3 - Play Another World", false, 13)]
        public static void PlayIsekai() { PlayScene(IsekaiScene); }

        static bool Ready()
        {
            if (EditorApplication.isPlaying)
            {
                if (!B.quiet) EditorUtility.DisplayDialog("QuakeReady", "Stop Play mode first.", "OK");
                return false;
            }
            if (B.quiet)
            {
                EditorSceneManager.SaveOpenScenes();
                return true;
            }
            return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }

        static void PlayScene(string path)
        {
            if (EditorApplication.isPlaying) return;
            if (!File.Exists(FullPath(path)))
            {
                EditorUtility.DisplayDialog("QuakeReady", "That scene is not built yet.\nUse  Tools > QuakeReady > Build FULL GAME  first.", "OK");
                return;
            }
            if (SceneManager.GetActiveScene().path != path)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(path);
            }
            QRGame.skipTutorial = false;
            EditorApplication.EnterPlaymode();
        }

        static string FullPath(string assetPath)
        {
            return Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath);
        }

        // menu first, then the three acts, then whatever else was already in the list
        static void SetBuildScenes()
        {
            string[] ours = { B.ScenePath, ShelterScene, IsekaiScene, MenuScene, TourScene };     // the story starts with Act 1
            var list = new List<EditorBuildSettingsScene>();
            foreach (string p in ours)
                if (File.Exists(FullPath(p))) list.Add(new EditorBuildSettingsScene(p, true));
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                bool mine = false;
                foreach (string p in ours) if (s.path == p) mine = true;
                if (!mine && !string.IsNullOrEmpty(s.path)) list.Add(s);
            }
            EditorBuildSettings.scenes = list.ToArray();
        }

        static QRPlayer MakePlayer(Vector3 pos, float yaw, bool interactor, bool flashlight)
        {
            var player = new GameObject("Player");
            player.tag = "Player";
            player.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 50f;
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            var cam = camGo.GetComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 600f;
            cam.fieldOfView = 70f;
            var qp = player.AddComponent<QRPlayer>();
            qp.cam = camGo.transform;
            if (interactor) player.AddComponent<QRInteractor>();
            if (flashlight)
            {
                var lg = new GameObject("Flashlight");
                lg.transform.SetParent(camGo.transform, false);
                lg.transform.localPosition = new Vector3(0.2f, -0.2f, 0.1f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Spot;
                l.range = 18f;
                l.spotAngle = 60f;
                l.intensity = 3.5f;
                l.color = new Color(1f, 0.95f, 0.8f);
                l.shadows = LightShadows.None;
            }
            return qp;
        }

        // ================================================================== ACT 2: the shelter run
        static bool BuildShelter()
        {
            B.Init();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                EditorUtility.DisplayProgressBar("QuakeReady", "Act 2: the school ground floor and the shelter ...", 0.4f);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.24f, 0.24f, 0.27f);
                RenderSettings.fog = false;

                Material wallM = B.Mat("Wall_Cream", new Color(0.88f, 0.86f, 0.80f));
                Material hallM = B.Mat("Corridor_Wall", new Color(0.80f, 0.82f, 0.84f));
                Material floorM = B.Mat("Corridor_Floor", new Color(0.55f, 0.56f, 0.58f), 0.4f);
                Material ceilM = B.Mat("Ceiling_White", new Color(0.93f, 0.93f, 0.93f));
                Material concreteM = B.Mat("Concrete", new Color(0.62f, 0.62f, 0.64f));
                Material bunkerM = B.Mat("Shelter_Wall", new Color(0.42f, 0.5f, 0.46f));
                Material steelM = B.Mat("Elevator_Steel", new Color(0.66f, 0.69f, 0.72f), 0.7f);
                Material woodM = B.Mat("Desk_Top", new Color(0.78f, 0.58f, 0.38f), 0.35f);
                Material metalM = B.Mat("Metal", new Color(0.38f, 0.40f, 0.43f), 0.5f);
                Material redM = B.Mat("Red", new Color(0.80f, 0.14f, 0.12f));
                Material yellowM = B.Mat("Yellow", new Color(0.96f, 0.80f, 0.20f));
                Material whiteM = B.Mat("Bed_White", new Color(0.95f, 0.95f, 0.95f));
                Material darkM = B.Mat("Dark", new Color(0.12f, 0.12f, 0.14f));
                Material signM = B.Mat("Exit_Green", new Color(0.15f, 0.75f, 0.35f), 0.3f, new Color(0.1f, 0.9f, 0.3f));
                Material panelM = B.Mat("Ceiling_Panel", new Color(0.82f, 0.82f, 0.80f));

                Transform world = new GameObject("World").transform;
                Transform env = B.Group("School_Ground_Floor", world).transform;
                var lights = new List<Light>();

                // walls along X (at a fixed z) and along Z (at a fixed x); y0..y1 is the height range
                System.Action<string, float, float, float, float, float, Material> wallX = (n, x0, x1, z, y0, y1, m) =>
                    B.Box(n, env, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z), new Vector3(x1 - x0, y1 - y0, 0.2f), m);
                System.Action<string, float, float, float, float, float, Material> wallZ = (n, x, z0, z1, y0, y1, m) =>
                    B.Box(n, env, new Vector3(x, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(0.2f, y1 - y0, z1 - z0), m);

                // ---------------- the building: x 0..18, z 0..14
                B.Box("Floor", env, new Vector3(9f, -0.1f, 7f), new Vector3(18f, 0.2f, 14f), floorM);
                B.Box("Ceiling", env, new Vector3(9f, 3.3f, 7f), new Vector3(18.4f, 0.2f, 14.4f), ceilM);
                wallZ("Wall_West", -0.1f, -0.2f, 14.2f, 0f, 3.2f, wallM);
                wallX("Wall_North", -0.2f, 18.2f, 14.1f, 0f, 3.2f, wallM);
                wallX("Wall_South", -0.2f, 18.2f, -0.1f, 0f, 3.2f, wallM);
                wallZ("Wall_East_South", 18.1f, -0.2f, 6f, 0f, 3.2f, wallM);
                wallZ("Wall_East_North", 18.1f, 9f, 14.2f, 0f, 3.2f, wallM);
                // north rooms | corridor (z 6..9) | south rooms
                float[] northWall = { 0f, 2.3f, 3.7f, 8.3f, 9.7f, 14.3f, 15.7f, 18f };
                for (int i = 0; i < northWall.Length; i += 2) wallX("Wall_Corridor_North", northWall[i], northWall[i + 1], 9f, 0f, 3.2f, hallM);
                for (int i = 1; i < northWall.Length - 1; i += 2) wallX("Lintel", northWall[i], northWall[i + 1], 9f, 2.2f, 3.2f, hallM);
                float[] southWall = { 0f, 2.3f, 3.7f, 7f, 11f, 14.3f, 15.7f, 18f };
                for (int i = 0; i < southWall.Length; i += 2) wallX("Wall_Corridor_South", southWall[i], southWall[i + 1], 6f, 0f, 3.2f, hallM);
                wallX("Lintel", 2.3f, 3.7f, 6f, 2.2f, 3.2f, hallM);
                wallX("Lintel", 14.3f, 15.7f, 6f, 2.2f, 3.2f, hallM);
                wallX("Lintel_Lobby", 7f, 11f, 6f, 2.7f, 3.2f, hallM);
                wallZ("Wall_Room", 6f, 9.1f, 14f, 0f, 3.2f, wallM);
                wallZ("Wall_Room", 12f, 9.1f, 14f, 0f, 3.2f, wallM);
                wallZ("Wall_Room", 6f, 0f, 5.9f, 0f, 3.2f, wallM);
                wallZ("Wall_Room", 12f, 0f, 5.9f, 0f, 3.2f, wallM);

                // ---------------- stair hall (x 18..25, z 6..9) down to the basement (y -3)
                Transform stairs = B.Group("Stairs_To_Shelter", world).transform;
                B.Box("Top_Landing", stairs, new Vector3(18.3f, -1.5f, 7.5f), new Vector3(0.6f, 3f, 3f), concreteM);
                for (int i = 0; i < 9; i++)
                {
                    float top = -0.3f * (i + 1);
                    B.Box("Step_" + i, stairs, new Vector3(18.85f + 0.5f * i, (top - 3f) * 0.5f, 7.5f), new Vector3(0.5f, top + 3f, 3f), concreteM);
                }
                B.Box("Bottom_Landing", stairs, new Vector3(24.05f, -3.1f, 7.5f), new Vector3(1.9f, 0.2f, 3f), concreteM);
                B.Box("Wall_North", stairs, new Vector3(21.6f, 0.1f, 9.1f), new Vector3(7.2f, 6.2f, 0.2f), hallM);
                B.Box("Wall_East", stairs, new Vector3(25.1f, 0.1f, 7.5f), new Vector3(0.2f, 6.2f, 3.4f), hallM);
                B.Box("Wall_South_Top", stairs, new Vector3(21.6f, 1.45f, 5.9f), new Vector3(7.2f, 3.5f, 0.2f), hallM);
                B.Box("Wall_South_A", stairs, new Vector3(20.65f, -1.65f, 5.9f), new Vector3(5.3f, 2.7f, 0.2f), bunkerM);
                B.Box("Wall_South_B", stairs, new Vector3(24.95f, -1.65f, 5.9f), new Vector3(0.5f, 2.7f, 0.2f), bunkerM);
                B.Box("Door_Lintel", stairs, new Vector3(24f, -0.55f, 5.9f), new Vector3(1.4f, 0.5f, 0.2f), bunkerM);
                B.Box("Ceiling", stairs, new Vector3(21.6f, 3.3f, 7.5f), new Vector3(7.4f, 0.2f, 3.4f), ceilM);
                B.Box("Handrail", stairs, new Vector3(20.85f, -0.45f, 8.85f), new Vector3(5.25f, 0.07f, 0.07f), yellowM, true, Quaternion.Euler(0f, 0f, -30.96f));
                lights.Add(B.PointLight("Stairs_Light", stairs, new Vector3(21.5f, 2.4f, 7.5f), new Color(1f, 0.3f, 0.25f), 1.1f, 9f));
                lights.Add(B.PointLight("Landing_Light", stairs, new Vector3(24.1f, -0.9f, 7.5f), new Color(0.5f, 1f, 0.6f), 1.2f, 6f));

                // ---------------- the shelter (x 18..25, z 0..5.8, y -3..-0.3)
                Transform shelter = B.Group("Shelter_B1", world).transform;
                B.Box("Floor", shelter, new Vector3(21.5f, -3.1f, 2.9f), new Vector3(7.4f, 0.2f, 6.2f), concreteM);
                B.Box("Ceiling", shelter, new Vector3(21.5f, -0.15f, 2.9f), new Vector3(7.4f, 0.3f, 6.2f), concreteM);
                B.Box("Wall_West", shelter, new Vector3(17.9f, -1.65f, 2.9f), new Vector3(0.2f, 2.7f, 6.2f), bunkerM);
                B.Box("Wall_South", shelter, new Vector3(21.5f, -1.65f, -0.1f), new Vector3(7.4f, 2.7f, 0.2f), bunkerM);
                B.Box("Wall_East", shelter, new Vector3(25.1f, -1.65f, 2.9f), new Vector3(0.2f, 2.7f, 6.2f), bunkerM);
                GameObject door = B.Box("Shelter_Door", shelter, new Vector3(24f, -1.9f, 5.9f), new Vector3(1.4f, 2.2f, 0.26f), steelM);
                B.Box("Stripe", door.transform, new Vector3(0f, 0.2f, 0f), new Vector3(1.02f, 0.08f, 1.05f), yellowM, false);
                B.Box("Stripe", door.transform, new Vector3(0f, -0.2f, 0f), new Vector3(1.02f, 0.08f, 1.05f), yellowM, false);
                GameObject wheel = B.Prim(PrimitiveType.Cylinder, "Door_Wheel", shelter, new Vector3(23f, -1.6f, 5.72f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.45f, 0.04f, 0.45f), yellowM, false);
                wheel.AddComponent<QRShelterDoor>().range = 1.7f;
                B.WorldText(wheel.transform.parent, "Door wheel", new Vector3(23f, -1.15f, 5.7f), Quaternion.Euler(0f, 0f, 0f), 0.03f, new Color(1f, 0.9f, 0.4f), true);
                B.Box("Shelf", shelter, new Vector3(21f, -2.2f, 0.42f), new Vector3(3.4f, 0.06f, 0.7f), metalM);
                B.Box("Shelf_Leg", shelter, new Vector3(19.4f, -2.6f, 0.42f), new Vector3(0.06f, 0.8f, 0.6f), metalM);
                B.Box("Shelf_Leg", shelter, new Vector3(22.6f, -2.6f, 0.42f), new Vector3(0.06f, 0.8f, 0.6f), metalM);
                Transform supply = new GameObject("Supply_Point").transform;
                supply.SetParent(shelter, false);
                supply.localPosition = new Vector3(19.7f, -2.05f, 0.3f);
                B.Box("Bench", shelter, new Vector3(18.5f, -2.75f, 2.7f), new Vector3(0.6f, 0.5f, 3.6f), woodM);
                B.Box("Sign", shelter, new Vector3(21.5f, -0.9f, 0.02f), new Vector3(3.4f, 0.5f, 0.04f), signM, false);
                B.WorldText(shelter, "EARTHQUAKE SHELTER  B1", new Vector3(21.5f, -0.9f, 0.06f), Quaternion.Euler(0f, 180f, 0f), 0.045f, Color.white);
                lights.Add(B.PointLight("Shelter_Light_A", shelter, new Vector3(20f, -0.8f, 3f), new Color(0.9f, 1f, 0.92f), 1.4f, 7f));
                lights.Add(B.PointLight("Shelter_Light_B", shelter, new Vector3(23.2f, -0.8f, 3f), new Color(0.9f, 1f, 0.92f), 1.4f, 7f));

                // ---------------- things for the 14 days in the shelter (Act 2B): the player walks to them and uses them
                Material crateBlueM = B.Mat("Crate_Water", new Color(0.2f, 0.45f, 0.8f), 0.3f);
                Material crateRedM = B.Mat("Crate_Food", new Color(0.7f, 0.32f, 0.2f), 0.3f);
                Material matM = B.Mat("Sleeping_Mat", new Color(0.18f, 0.28f, 0.5f), 0.1f);
                Material lampM = B.Mat("Lamp_Glow", new Color(1f, 0.85f, 0.5f), 0.4f, new Color(1f, 0.7f, 0.3f));

                QRShelterThing tWater = Thing(shelter, QRShelterThing.Kind.Water, "WATER", new Vector3(23.3f, -3f, 0.45f), 0.85f, 1.5f);
                B.Box("Crate", tWater.transform, new Vector3(0f, 0.22f, 0f), new Vector3(0.55f, 0.44f, 0.45f), crateBlueM);
                B.Prim(PrimitiveType.Cylinder, "Bottle", tWater.transform, new Vector3(-0.12f, 0.56f, 0f), Quaternion.identity, new Vector3(0.09f, 0.12f, 0.09f), crateBlueM, false);
                B.Prim(PrimitiveType.Cylinder, "Bottle", tWater.transform, new Vector3(0.12f, 0.56f, 0f), Quaternion.identity, new Vector3(0.09f, 0.12f, 0.09f), crateBlueM, false);

                QRShelterThing tFood = Thing(shelter, QRShelterThing.Kind.Food, "FOOD", new Vector3(24f, -3f, 0.45f), 0.85f, 1.5f);
                B.Box("Crate", tFood.transform, new Vector3(0f, 0.22f, 0f), new Vector3(0.55f, 0.44f, 0.45f), crateRedM);
                B.Prim(PrimitiveType.Cylinder, "Can", tFood.transform, new Vector3(0f, 0.5f, 0f), Quaternion.identity, new Vector3(0.14f, 0.06f, 0.14f), metalM, false);

                QRShelterThing tAid = Thing(shelter, QRShelterThing.Kind.FirstAid, "FIRST AID", new Vector3(24.68f, -3f, 0.45f), 0.85f, 1.5f);
                B.Box("Box", tAid.transform, new Vector3(0f, 0.18f, 0f), new Vector3(0.5f, 0.36f, 0.4f), whiteM);
                B.Box("Cross_A", tAid.transform, new Vector3(0f, 0.365f, 0f), new Vector3(0.26f, 0.01f, 0.08f), redM, false);
                B.Box("Cross_B", tAid.transform, new Vector3(0f, 0.365f, 0f), new Vector3(0.08f, 0.01f, 0.26f), redM, false);

                QRShelterThing tPipe = Thing(shelter, QRShelterThing.Kind.Pipe, "WATER PIPE", new Vector3(24.75f, -3f, 1.9f), 1.75f, 1.6f);
                B.Prim(PrimitiveType.Cylinder, "Pipe", tPipe.transform, new Vector3(0.14f, 1.35f, 0f), Quaternion.identity, new Vector3(0.1f, 1.35f, 0.1f), metalM, false);
                B.Prim(PrimitiveType.Cylinder, "Valve", tPipe.transform, new Vector3(0.05f, 1.2f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.22f, 0.02f, 0.22f), redM, false);

                QRShelterThing tMat = Thing(shelter, QRShelterThing.Kind.Mat, "YOUR MAT", new Vector3(24.3f, -3f, 3.3f), 0.7f, 1.5f);
                B.Box("Mat", tMat.transform, new Vector3(0f, 0.03f, 0f), new Vector3(0.8f, 0.06f, 1.8f), matM, false);
                B.Box("Pillow", tMat.transform, new Vector3(0f, 0.1f, 0.68f), new Vector3(0.5f, 0.08f, 0.3f), whiteM, false);

                QRShelterThing tCrack = Thing(shelter, QRShelterThing.Kind.Crack, "CRACK IN THE WALL", new Vector3(24.9f, -3f, 4.5f), 1.6f, 1.6f);
                B.Box("Crack_A", tCrack.transform, new Vector3(0.09f, 0.5f, 0f), new Vector3(0.02f, 1.05f, 0.26f), darkM, false, Quaternion.Euler(10f, 0f, 0f));
                B.Box("Crack_B", tCrack.transform, new Vector3(0.09f, 1.05f, 0.14f), new Vector3(0.02f, 0.6f, 0.12f), darkM, false, Quaternion.Euler(-24f, 0f, 0f));
                B.Box("Crack_C", tCrack.transform, new Vector3(0.09f, 0.3f, -0.2f), new Vector3(0.02f, 0.5f, 0.1f), darkM, false, Quaternion.Euler(30f, 0f, 0f));
                GameObject folk = Underfolk(shelter, new Vector3(24.45f, -3f, 4.5f), 270f);

                QRShelterThing tDoor = Thing(shelter, QRShelterThing.Kind.Door, "SHELTER DOOR", new Vector3(24f, -3f, 5.5f), 1.9f, 1.5f);

                QRShelterThing tVent = Thing(shelter, QRShelterThing.Kind.Vent, "AIR FAN", new Vector3(19f, -3f, 5.55f), 1.0f, 1.6f);
                B.Box("Housing", tVent.transform, new Vector3(0f, 1.7f, 0.2f), new Vector3(0.7f, 0.7f, 0.1f), darkM, false);
                B.Box("Blade_A", tVent.transform, new Vector3(0f, 1.7f, 0.14f), new Vector3(0.56f, 0.08f, 0.02f), metalM, false, Quaternion.Euler(0f, 0f, 25f));
                B.Box("Blade_B", tVent.transform, new Vector3(0f, 1.7f, 0.14f), new Vector3(0.56f, 0.08f, 0.02f), metalM, false, Quaternion.Euler(0f, 0f, 115f));
                B.Box("Crank_Arm", tVent.transform, new Vector3(0.5f, 1.25f, 0.2f), new Vector3(0.05f, 0.3f, 0.05f), yellowM, false);
                B.Prim(PrimitiveType.Sphere, "Crank_Handle", tVent.transform, new Vector3(0.5f, 1.08f, 0.16f), Quaternion.identity, Vector3.one * 0.11f, yellowM, false);

                Table(shelter, new Vector3(21.7f, -3f, 5.4f), 0.9f, 0.5f, woodM, metalM);
                QRShelterThing tRadio = Thing(shelter, QRShelterThing.Kind.Radio, "RADIO", new Vector3(21.7f, -2.17f, 5.4f), 0.5f, 1.6f);
                B.Box("Body", tRadio.transform, new Vector3(0f, 0.09f, 0f), new Vector3(0.34f, 0.18f, 0.12f), darkM, false);
                B.Prim(PrimitiveType.Cylinder, "Antenna", tRadio.transform, new Vector3(0.13f, 0.32f, 0f), Quaternion.identity, new Vector3(0.012f, 0.14f, 0.012f), whiteM, false);

                QRShelterThing tLamp = Thing(shelter, QRShelterThing.Kind.Lamp, "LAMP", new Vector3(21.6f, -3f, 2.9f), 1.05f, 1.7f);
                B.Box("Crate", tLamp.transform, new Vector3(0f, 0.2f, 0f), new Vector3(0.5f, 0.4f, 0.5f), woodM);
                B.Prim(PrimitiveType.Cylinder, "Lamp_Base", tLamp.transform, new Vector3(0f, 0.44f, 0f), Quaternion.identity, new Vector3(0.14f, 0.04f, 0.14f), metalM, false);
                B.Prim(PrimitiveType.Sphere, "Lamp_Glass", tLamp.transform, new Vector3(0f, 0.6f, 0f), Quaternion.identity, new Vector3(0.2f, 0.26f, 0.2f), lampM, false);
                Light lampLight = B.PointLight("Lamp_Light", tLamp.transform, new Vector3(0f, 0.75f, 0f), new Color(1f, 0.8f, 0.5f), 1.3f, 6f);
                lights.Add(lampLight);

                var spots = new List<Transform>();
                Vector3[] spotPos = { new Vector3(19.1f, -3f, 1.4f), new Vector3(19.1f, -3f, 2.6f), new Vector3(19.1f, -3f, 3.8f), new Vector3(20.2f, -3f, 5f) };
                for (int i = 0; i < spotPos.Length; i++)
                {
                    Transform s = new GameObject("Spot_" + (i + 1)).transform;
                    s.SetParent(shelter, false);
                    s.localPosition = spotPos[i];
                    s.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    spots.Add(s);
                }

                // ---------------- signs, arrows, the blocked exit
                Transform signs = B.Group("Signs", world).transform;
                string[] northNames = { "NURSE", "TEACHERS' OFFICE", "STORAGE" };
                for (int i = 0; i < 3; i++)
                    B.WorldText(signs, northNames[i], new Vector3(3f + i * 6f, 2.5f, 8.88f), Quaternion.identity, 0.04f, Color.white);
                B.WorldText(signs, "CANTEEN", new Vector3(3f, 2.5f, 6.12f), Quaternion.Euler(0f, 180f, 0f), 0.04f, Color.white);
                B.WorldText(signs, "CLASSROOM 1A", new Vector3(15f, 2.5f, 6.12f), Quaternion.Euler(0f, 180f, 0f), 0.04f, Color.white);
                B.Box("Shelter_Sign", signs, new Vector3(17.9f, 2.6f, 7.5f), new Vector3(0.06f, 0.5f, 2.7f), signM, false);
                B.WorldText(signs, "SHELTER  B1  >>", new Vector3(17.85f, 2.6f, 7.5f), Quaternion.Euler(0f, 90f, 0f), 0.05f, Color.white);
                B.Box("Shelter_Sign_Lobby", signs, new Vector3(11.4f, 1.9f, 8.88f), new Vector3(2f, 0.4f, 0.03f), signM, false);
                B.WorldText(signs, "SHELTER  >>", new Vector3(11.4f, 1.9f, 8.85f), Quaternion.identity, 0.045f, Color.white);
                for (int i = 0; i < 5; i++)
                {
                    float ax = 3f + i * 3.4f;
                    B.Box("Arrow", signs, new Vector3(ax, 0.008f, 7.65f), new Vector3(0.6f, 0.012f, 0.1f), yellowM, false, Quaternion.Euler(0f, 35f, 0f));
                    B.Box("Arrow", signs, new Vector3(ax, 0.008f, 7.35f), new Vector3(0.6f, 0.012f, 0.1f), yellowM, false, Quaternion.Euler(0f, -35f, 0f));
                }
                B.Box("Exit_Door", signs, new Vector3(9f, 1.2f, 0.03f), new Vector3(2f, 2.4f, 0.06f), darkM, false);
                B.Box("Exit_Sign", signs, new Vector3(9f, 2.75f, 0.04f), new Vector3(1.6f, 0.36f, 0.04f), redM, false);
                B.WorldText(signs, "EXIT BLOCKED", new Vector3(9f, 2.75f, 0.08f), Quaternion.Euler(0f, 180f, 0f), 0.04f, Color.white);
                var rnd = new System.Random(5);
                for (int i = 0; i < 12; i++)
                {
                    Vector3 p = new Vector3(8f + (float)rnd.NextDouble() * 2f, 0.2f + (float)rnd.NextDouble() * 1.1f, 0.3f + (float)rnd.NextDouble() * 0.9f);
                    Vector3 size = new Vector3(0.4f + (float)rnd.NextDouble() * 0.7f, 0.25f + (float)rnd.NextDouble() * 0.4f, 0.4f + (float)rnd.NextDouble() * 0.6f);
                    B.Box("Rubble", signs, p, size, concreteM, true, Quaternion.Euler((float)rnd.NextDouble() * 40f, (float)rnd.NextDouble() * 180f, (float)rnd.NextDouble() * 40f));
                }
                B.Box("Fallen_Panel", signs, new Vector3(7.2f, 0.04f, 7.9f), new Vector3(0.6f, 0.05f, 0.6f), panelM, true, Quaternion.Euler(0f, 25f, 5f));
                B.Box("Fallen_Panel", signs, new Vector3(13.4f, 0.04f, 6.9f), new Vector3(0.6f, 0.05f, 0.6f), panelM, true, Quaternion.Euler(0f, -30f, 4f));

                // ---------------- lights (weak: the power is on the emergency circuit)
                // (two lamps that still work, one red emergency lamp between them: no pink walls everywhere)
                lights.Add(B.PointLight("Corridor_Light_A", env, new Vector3(3f, 2.9f, 7.5f), new Color(1f, 0.9f, 0.74f), 0.85f, 8f));
                lights.Add(B.PointLight("Corridor_Light_B", env, new Vector3(9f, 2.9f, 7.5f), new Color(1f, 0.42f, 0.32f), 0.65f, 7f));
                lights.Add(B.PointLight("Corridor_Light_C", env, new Vector3(15f, 2.9f, 7.5f), new Color(1f, 0.9f, 0.74f), 0.7f, 8f));
                Vector3[] roomLights = { new Vector3(3f, 2.8f, 3f), new Vector3(9f, 2.8f, 3f), new Vector3(15f, 2.8f, 3f), new Vector3(3f, 2.8f, 11.5f), new Vector3(9f, 2.8f, 11.5f), new Vector3(15f, 2.8f, 11.5f) };
                for (int i = 0; i < roomLights.Length; i++)
                    lights.Add(B.PointLight("Room_Light_" + i, env, roomLights[i], new Color(1f, 0.93f, 0.8f), 1.0f, 8f));
                ParticleSystem dust = B.Particles("Dust", env, new Vector3(9f, 3f, 7.5f), new Vector3(17f, 0.1f, 2.6f), new Color(0.75f, 0.7f, 0.62f, 0.8f), 70f, 3f, 0.08f, 0.2f, 0.25f, false);

                // ---------------- furniture and supplies (28 in total). Most of them are inside something that must be opened.
                Transform items = B.Group("Supplies", world).transform;
                Transform props = B.Group("Furniture", world).transform;
                Material fridgeM = B.Mat("Fridge_White", new Color(0.9f, 0.92f, 0.94f), 0.6f);
                Material cardM = B.Mat("Cardboard", new Color(0.66f, 0.5f, 0.32f), 0.05f);
                Material bagM = B.Mat("Backpack_Blue", new Color(0.16f, 0.3f, 0.6f), 0.1f);
                Material lockerM = B.Mat("Locker_Grey", new Color(0.5f, 0.56f, 0.6f), 0.5f);

                // canteen (x 0..6, z 0..6): fridge, kitchen rack, a box on the floor
                B.Box("Counter", props, new Vector3(0.6f, 0.45f, 2.4f), new Vector3(0.8f, 0.9f, 3.4f), steelM);
                Table(props, new Vector3(3.3f, 0f, 3.4f), 2.2f, 0.9f, woodM, metalM);
                Pickup(items, QRItem.Water, new Vector3(0.6f, 0.9f, 3.3f));
                QRContainer fridge = Cabinet(props, "fridge", new Vector3(5.4f, 0f, 0.45f), 180f, new Vector3(0.9f, 1.9f, 0.7f), fridgeM, fridgeM, false, new[] { 0.5f, 1.05f });
                fridge.contents = new[]
                {
                    Pickup(fridge.transform, QRItem.Water, new Vector3(-0.2f, 0.51f, 0f)), Pickup(fridge.transform, QRItem.Water, new Vector3(0.2f, 0.51f, 0f)),
                    Pickup(fridge.transform, QRItem.Water, new Vector3(-0.2f, 1.06f, 0f)), Pickup(fridge.transform, QRItem.Water, new Vector3(0.2f, 1.06f, 0f)),
                };
                // open kitchen rack on the south wall: cans on three shelves
                Transform rack = B.Group("Kitchen_Rack", props).transform;
                rack.localPosition = new Vector3(2.6f, 0f, 0.3f);
                B.Box("Side_L", rack, new Vector3(-0.7f, 0.9f, 0f), new Vector3(0.04f, 1.8f, 0.4f), metalM);
                B.Box("Side_R", rack, new Vector3(0.7f, 0.9f, 0f), new Vector3(0.04f, 1.8f, 0.4f), metalM);
                for (int i = 0; i < 4; i++) B.Box("Shelf", rack, new Vector3(0f, 0.3f + i * 0.45f, 0f), new Vector3(1.4f, 0.03f, 0.4f), metalM, false);
                Pickup(rack, QRItem.Food, new Vector3(-0.4f, 0.32f, 0f));
                Pickup(rack, QRItem.Food, new Vector3(0.3f, 0.77f, 0f));
                Pickup(rack, QRItem.Food, new Vector3(-0.1f, 1.22f, 0f));
                QRContainer foodBox = Cabinet(props, "cardboard box", new Vector3(4.7f, 0f, 5.1f), 25f, new Vector3(0.6f, 0.42f, 0.45f), cardM, cardM, true, null);
                foodBox.contents = new[] { Pickup(foodBox.transform, QRItem.Food, new Vector3(-0.13f, 0.04f, 0f)), Pickup(foodBox.transform, QRItem.Food, new Vector3(0.13f, 0.04f, 0f)) };

                // lobby (x 6..12, z 0..6): the vending machine
                QRContainer vending = Cabinet(props, "vending machine", new Vector3(11.5f, 0f, 4.9f), 90f, new Vector3(0.9f, 2f, 0.8f), redM, darkM, false, new[] { 0.6f, 1.2f });
                vending.contents = new[] { Pickup(vending.transform, QRItem.Water, new Vector3(-0.2f, 0.61f, 0f)), Pickup(vending.transform, QRItem.Water, new Vector3(0.2f, 1.21f, 0f)) };
                B.Box("YZU_Sign", props, new Vector3(9f, 3.0f, 5.86f), new Vector3(3.4f, 0.34f, 0.04f), signM, false);
                B.WorldText(props, "YZU  元智大學  Yuan Ze University", new Vector3(9f, 3.0f, 5.82f), Quaternion.Euler(0f, 0f, 0f), 0.034f, Color.white);

                // classroom 1A (x 12..18, z 0..6): a forgotten backpack, cards on a desk
                Table(props, new Vector3(13.6f, 0f, 1.8f), 1.2f, 0.7f, woodM, metalM);
                Table(props, new Vector3(16.4f, 0f, 1.8f), 1.2f, 0.7f, woodM, metalM);
                Table(props, new Vector3(13.6f, 0f, 4.2f), 1.2f, 0.7f, woodM, metalM);
                Table(props, new Vector3(16.4f, 0f, 4.2f), 1.2f, 0.7f, woodM, metalM);
                Pickup(items, QRItem.Cards, new Vector3(16.5f, 0.83f, 1.75f));
                QRContainer bag = Cabinet(props, "backpack", new Vector3(13.1f, 0f, 3.1f), -30f, new Vector3(0.36f, 0.46f, 0.24f), bagM, bagM, true, null);
                bag.contents = new[] { Pickup(bag.transform, QRItem.Food, new Vector3(0f, 0.04f, 0f)) };

                // nurse (x 0..6, z 9..14): blankets on the bed, the rest in the medicine cabinet
                B.Box("Bed", props, new Vector3(1.2f, 0.3f, 12.5f), new Vector3(1.9f, 0.6f, 0.9f), whiteM);
                Table(props, new Vector3(4.9f, 0f, 10.6f), 1.4f, 0.7f, woodM, metalM);
                Pickup(items, QRItem.Blanket, new Vector3(0.8f, 0.6f, 12.5f));
                Pickup(items, QRItem.Blanket, new Vector3(1.6f, 0.6f, 12.45f));
                QRContainer medicine = Cabinet(props, "medicine cabinet", new Vector3(4.6f, 0f, 13.68f), 0f, new Vector3(1.1f, 1.8f, 0.5f), whiteM, whiteM, false, new[] { 0.55f, 1.1f });
                medicine.contents = new[]
                {
                    Pickup(medicine.transform, QRItem.FirstAid, new Vector3(-0.25f, 0.56f, 0f)), Pickup(medicine.transform, QRItem.FirstAid, new Vector3(0.22f, 1.11f, 0f)),
                    Pickup(medicine.transform, QRItem.Mask, new Vector3(0.25f, 0.56f, 0f)),
                };

                // teachers' office (x 6..12, z 9..14): batteries on the desk, radio and whistle in the locker
                Table(props, new Vector3(8.6f, 0f, 12.6f), 2.2f, 0.9f, woodM, metalM);
                Pickup(items, QRItem.Batteries, new Vector3(9.2f, 0.83f, 12.7f));
                QRContainer locker = Cabinet(props, "locker", new Vector3(11.3f, 0f, 13.62f), 0f, new Vector3(0.7f, 1.9f, 0.6f), lockerM, lockerM, false, new[] { 0.6f, 1.2f });
                locker.contents = new[] { Pickup(locker.transform, QRItem.Radio, new Vector3(0f, 0.61f, 0f)), Pickup(locker.transform, QRItem.Whistle, new Vector3(0f, 1.21f, 0f)) };

                // storage (x 12..18, z 9..14): open shelves, different heights
                B.Box("Storage_Shelf_Low", props, new Vector3(15f, 0.5f, 13.55f), new Vector3(5.4f, 0.05f, 0.7f), metalM);
                B.Box("Storage_Shelf_High", props, new Vector3(15f, 1.2f, 13.55f), new Vector3(5.4f, 0.05f, 0.7f), metalM);
                for (int i = 0; i < 4; i++) B.Box("Storage_Post", props, new Vector3(12.4f + i * 1.75f, 0.9f, 13.55f), new Vector3(0.06f, 1.8f, 0.7f), metalM);
                Pickup(items, QRItem.Flashlight, new Vector3(13.1f, 1.23f, 13.5f));
                Pickup(items, QRItem.Batteries, new Vector3(13.4f, 0.53f, 13.5f));
                Pickup(items, QRItem.Water, new Vector3(14.9f, 0.53f, 13.45f));
                Pickup(items, QRItem.Water, new Vector3(15.2f, 0.53f, 13.6f));
                Pickup(items, QRItem.Blanket, new Vector3(16.6f, 1.23f, 13.5f));
                Pickup(items, QRItem.Food, new Vector3(17.2f, 0.53f, 13.5f));

                // ---------------- people who can be rescued
                Transform people = B.Group("People", world).transform;
                Survivor(people, QRSurvivor.Who.Amy, "Amy", new Vector3(5.2f, 0f, 7.9f), 180f,
                    new Color(0.91f, 0.47f, 0.18f), new Color(0.2f, 0.22f, 0.3f), new Color(0.35f, 0.22f, 0.15f),
                    true, true, "My leg hurts... please help me!", "Thank you... I can lean on you.", false);
                Survivor(people, QRSurvivor.Who.Teacher, "Mr. Lin", new Vector3(10.6f, 0f, 11.2f), 200f,
                    new Color(0.17f, 0.23f, 0.33f), new Color(0.2f, 0.2f, 0.22f), new Color(0.15f, 0.15f, 0.15f),
                    false, false, "Is anybody still here?", "Good, you are safe. I am right behind you.", true);
                Survivor(people, QRSurvivor.Who.Wei, "Wei", new Vector3(16.4f, 0f, 3.2f), 300f,
                    new Color(0.2f, 0.45f, 0.8f), new Color(0.2f, 0.22f, 0.3f), new Color(0.12f, 0.1f, 0.08f),
                    false, true, "I am scared...", "Okay! I am coming with you!", false);
                Survivor(people, QRSurvivor.Who.Janitor, "Mr. Wu", new Vector3(13.2f, 0f, 10.8f), 150f,
                    new Color(0.3f, 0.5f, 0.35f), new Color(0.25f, 0.27f, 0.3f), new Color(0.6f, 0.6f, 0.6f),
                    false, false, "The shelter is downstairs! I know this building.", "Lead the way, I will follow.", false);

                // ---------------- what the earthquake broke (cracks, holes in the ceiling, heaps of broken concrete, water)
                QuakeDamage(world, QRMegascans.Make(world));

                // ---------------- player and the game
                Transform spawn = new GameObject("Spawn_Point").transform;
                spawn.SetParent(world, false);
                spawn.position = new Vector3(9f, 0.05f, 3.2f);
                spawn.rotation = Quaternion.identity;
                QRPlayer player = MakePlayer(spawn.position, 0f, true, true);

                var gmGo = new GameObject("ShelterGame");
                var gm = gmGo.AddComponent<QRShelterGame>();
                var days = gmGo.AddComponent<QRShelterDays>();
                days.underfolk = folk;
                days.lampLight = lampLight;
                gm.spawnPoint = spawn;
                gm.shelterSpots = spots.ToArray();
                gm.supplyPoint = supply;
                gm.shelterDoor = door;
                gm.lights = lights.ToArray();
                gm.dust = dust;

                QuakeReadyModels.ApplyToOpenScene(false);
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(scene, ShelterScene);
                SetBuildScenes();
                Selection.activeGameObject = player.gameObject;
                var sv = SceneView.lastActiveSceneView;
                if (sv != null) sv.LookAt(new Vector3(11f, 0f, 6f), Quaternion.Euler(60f, 20f, 0f), 30f);
                Debug.Log("[QuakeReady] Act 2 scene ready: " + ShelterScene);
            }
            finally { EditorUtility.ClearProgressBar(); }
            return true;
        }

        // Act 2 starts after the earthquake: the damage is there from the first moment.
        // Rooms with furniture only get damage on the ceiling and high on the walls, so nothing lies in the way.
        static void QuakeDamage(Transform world, QRScans scans)
        {
            Transform d = QRDamage.Begin(world, scans, "Quake_Damage", 9);
            Vector3 px = Vector3.right, nx = Vector3.left, pz = Vector3.forward, nz = Vector3.back;

            // the walls of the corridor, the lobby and the stairs: a painted lower part, dirt at the floor, water from the ceiling
            float[] north = { 0f, 2.3f, 3.7f, 8.3f, 9.7f, 14.3f, 15.7f, 18f }, south = { 0f, 2.3f, 3.7f, 7f, 11f, 14.3f, 15.7f, 18f };
            for (int i = 0; i < north.Length; i += 2)
            {
                QRDamage.Dado(d, new Vector3(north[i], 0f, 8.9f), new Vector3(north[i + 1], 0f, 8.9f), nz);
                QRDamage.Grime(d, new Vector3(north[i], 0f, 8.9f), new Vector3(north[i + 1], 0f, 8.9f), nz, 3.2f, 0.55f);
                QRDamage.Dado(d, new Vector3(south[i], 0f, 6.1f), new Vector3(south[i + 1], 0f, 6.1f), pz);
                QRDamage.Grime(d, new Vector3(south[i], 0f, 6.1f), new Vector3(south[i + 1], 0f, 6.1f), pz, 3.2f, 0.55f);
            }
            QRDamage.Dado(d, new Vector3(0f, 0f, 6.1f), new Vector3(0f, 0f, 8.9f), px);
            QRDamage.Grime(d, new Vector3(0f, 0f, 6.1f), new Vector3(0f, 0f, 8.9f), px, 3.2f, 1f);
            QRDamage.Dado(d, new Vector3(6.1f, 0f, 0f), new Vector3(6.1f, 0f, 5.9f), px);
            QRDamage.Grime(d, new Vector3(6.1f, 0f, 0f), new Vector3(6.1f, 0f, 5.9f), px, 3.2f, 0.5f);
            QRDamage.Dado(d, new Vector3(11.9f, 0f, 0f), new Vector3(11.9f, 0f, 5.9f), nx);
            QRDamage.Grime(d, new Vector3(11.9f, 0f, 0f), new Vector3(11.9f, 0f, 5.9f), nx, 3.2f, 0.5f);
            QRDamage.Dado(d, new Vector3(6.1f, 0f, 0f), new Vector3(7.95f, 0f, 0f), pz);
            QRDamage.Dado(d, new Vector3(10.05f, 0f, 0f), new Vector3(11.9f, 0f, 0f), pz);
            QRDamage.FloorDirt(d, 0f, 18f, 6.1f, 8.9f, 0f);
            QRDamage.FloorDirt(d, 6.1f, 11.9f, 0f, 6f, 0f);
            // big places where the plaster came down
            QRDamage.BigPeel(d, new Vector3(5.9f, 1.5f, 8.9f), nz, 2.8f, 2.2f, 0f);
            QRDamage.BigPeel(d, new Vector3(12.7f, 1.45f, 6.1f), pz, 2.4f, 2.0f, 0f);
            QRDamage.BigPeel(d, new Vector3(16.9f, 1.7f, 8.9f), nz, 1.9f, 1.7f, 0f);
            QRDamage.BigPeel(d, new Vector3(1.15f, 1.6f, 6.1f), pz, 1.9f, 1.8f, 0f);
            QRDamage.BigPeel(d, new Vector3(6.1f, 1.7f, 4.2f), px, 2.0f, 1.8f, 0f);

            // the corridor (z 6..9)
            QRDamage.Crack(d, new Vector3(1.2f, 1.8f, 8.9f), nz, 1.5f);
            QRDamage.Crack(d, new Vector3(6.0f, 2.0f, 8.9f), nz, 1.7f);
            QRDamage.Crack(d, new Vector3(13.4f, 1.7f, 8.9f), nz, 1.4f);
            QRDamage.Crack(d, new Vector3(16.9f, 1.9f, 8.9f), nz, 1.5f);
            QRDamage.Crack(d, new Vector3(1.1f, 1.9f, 6.1f), pz, 1.6f);
            QRDamage.Crack(d, new Vector3(5.3f, 1.7f, 6.1f), pz, 1.5f);
            QRDamage.Crack(d, new Vector3(12.6f, 1.8f, 6.1f), pz, 1.7f);
            QRDamage.Crack(d, new Vector3(17.0f, 1.6f, 6.1f), pz, 1.3f);
            QRDamage.Crack(d, new Vector3(0f, 2.0f, 7.5f), px, 1.9f);
            QRDamage.Peel(d, new Vector3(4.9f, 2.3f, 6.1f), pz, 0.9f, 0f);
            QRDamage.Peel(d, new Vector3(13.6f, 2.3f, 8.9f), nz, 1.0f, 0f);
            QRDamage.CeilingCrack(d, new Vector3(9f, 3.2f, 7.5f), 2.6f);
            QRDamage.CeilingCrack(d, new Vector3(2.6f, 3.2f, 7.2f), 1.8f);
            QRDamage.CeilingCrack(d, new Vector3(15.4f, 3.2f, 7.9f), 2.0f);
            QRDamage.FloorCrack(d, new Vector3(7.9f, 0f, 7.3f), 2.0f);
            QRDamage.FloorCrack(d, new Vector3(14.2f, 0f, 8.0f), 1.6f);
            QRDamage.CeilingHole(d, new Vector3(5.6f, 3.2f, 7.6f), 1.7f, 1.4f, 0f, true);
            QRDamage.CeilingHole(d, new Vector3(12.4f, 3.2f, 7.3f), 1.4f, 1.2f, 0f, false);
            QRDamage.CeilingHole(d, new Vector3(16.6f, 3.2f, 8.2f), 1.0f, 0.9f, 0f, false);
            QRDamage.Heap(d, new Vector3(6.2f, 0f, 8.5f), 1.5f, 8f, false);
            QRDamage.Heap(d, new Vector3(12.8f, 0f, 6.5f), 1.4f, -6f, false);
            QRDamage.Heap(d, new Vector3(0.9f, 0f, 8.3f), 1.3f, 60f, false);
            QRDamage.Heap(d, new Vector3(17.2f, 0f, 6.6f), 0.9f, 20f, false);
            QRDamage.Puddle(d, new Vector3(10.3f, 0f, 7.1f), 1.4f);
            QRDamage.Puddle(d, new Vector3(14.6f, 0f, 8.3f), 0.9f);
            QRDamage.Stain(d, new Vector3(3.2f, 0f, 7.9f), 1.6f);
            QRDamage.Stain(d, new Vector3(9.4f, 0f, 8.2f), 1.3f);

            // the lobby (x 6..12, z 0..6): the way out lies under the ceiling that came down
            QRDamage.CeilingHole(d, new Vector3(9f, 3.2f, 1.4f), 2.2f, 1.6f, 0f, false);
            QRDamage.Heap(d, new Vector3(9f, 0f, 1.25f), 2.6f, 0f, false);
            QRDamage.FallenSlab(d, new Vector3(9.9f, 0.85f, 1.45f), new Vector3(1.8f, 0.14f, 1.3f), Quaternion.Euler(0f, -15f, -34f));
            QRDamage.Crack(d, new Vector3(6.9f, 2.0f, 0f), pz, 1.6f);
            QRDamage.Crack(d, new Vector3(11.3f, 1.8f, 0f), pz, 1.4f);
            QRDamage.Crack(d, new Vector3(6.1f, 2.2f, 3f), px, 1.5f);
            QRDamage.Crack(d, new Vector3(11.9f, 1.9f, 2.6f), nx, 1.6f);
            QRDamage.CeilingCrack(d, new Vector3(8.2f, 3.2f, 4.2f), 2.4f);

            // the rooms: the canteen, classroom 1A, the nurse, the teachers' office, the storage
            QRDamage.CeilingHole(d, new Vector3(2.2f, 3.2f, 2.1f), 1.2f, 1.0f, -999f, false);
            QRDamage.Crack(d, new Vector3(0f, 2.5f, 3.6f), px, 1.3f);
            QRDamage.Crack(d, new Vector3(3.1f, 2.6f, 0f), pz, 1.2f);
            QRDamage.CeilingHole(d, new Vector3(15.9f, 3.2f, 4.3f), 1.2f, 1.1f, -999f, false);
            QRDamage.Crack(d, new Vector3(18f, 2.5f, 2.2f), nx, 1.4f);
            QRDamage.Crack(d, new Vector3(14.6f, 2.6f, 0f), pz, 1.2f);
            QRDamage.CeilingHole(d, new Vector3(1.9f, 3.2f, 12.5f), 1.1f, 1.0f, -999f, false);
            QRDamage.Crack(d, new Vector3(0f, 2.5f, 11.2f), px, 1.3f);
            QRDamage.Crack(d, new Vector3(3.4f, 2.6f, 14f), nz, 1.3f);
            QRDamage.CeilingHole(d, new Vector3(9.2f, 3.2f, 12.9f), 1.2f, 1.0f, -999f, false);
            QRDamage.Crack(d, new Vector3(8.4f, 2.6f, 14f), nz, 1.4f);
            QRDamage.CeilingHole(d, new Vector3(16.3f, 3.2f, 10.6f), 1.0f, 1.0f, -999f, false);
            QRDamage.Crack(d, new Vector3(18f, 2.5f, 12.4f), nx, 1.3f);

            // the stairs down to the shelter; the shelter itself held (one thin crack in its ceiling)
            QRDamage.Crack(d, new Vector3(21.2f, 1.2f, 9.0f), nz, 1.8f);
            QRDamage.Crack(d, new Vector3(25f, -0.6f, 7.5f), nx, 1.6f);
            QRDamage.CeilingCrack(d, new Vector3(21.5f, 3.2f, 7.5f), 2.0f);
            QRDamage.Heap(d, new Vector3(24.5f, -3f, 8.55f), 0.8f, 30f, false);
            QRDamage.CeilingCrack(d, new Vector3(21.5f, -0.3f, 2.9f), 1.9f);
        }

        static void Table(Transform parent, Vector3 pos, float lengthX, float depthZ, Material topM, Material legM)
        {
            Transform t = B.Group("Table", parent).transform;
            t.localPosition = pos;
            B.Box("Top", t, new Vector3(0f, 0.8f, 0f), new Vector3(lengthX, 0.06f, depthZ), topM);
            float lx = lengthX * 0.5f - 0.06f, lz = depthZ * 0.5f - 0.06f;
            B.Box("Leg", t, new Vector3(-lx, 0.39f, -lz), new Vector3(0.05f, 0.78f, 0.05f), legM);
            B.Box("Leg", t, new Vector3(lx, 0.39f, -lz), new Vector3(0.05f, 0.78f, 0.05f), legM);
            B.Box("Leg", t, new Vector3(-lx, 0.39f, lz), new Vector3(0.05f, 0.78f, 0.05f), legM);
            B.Box("Leg", t, new Vector3(lx, 0.39f, lz), new Vector3(0.05f, 0.78f, 0.05f), legM);
        }

        // a place in the shelter the player can use during the 14 days: name label + hidden yellow "!" for the event of the day
        static QRShelterThing Thing(Transform parent, QRShelterThing.Kind kind, string label, Vector3 pos, float labelHeight, float range)
        {
            var root = new GameObject("Thing_" + kind);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            var t = root.AddComponent<QRShelterThing>();
            t.kind = kind;
            t.range = range;
            B.WorldText(root.transform, label, new Vector3(0f, labelHeight, 0f), Quaternion.identity, 0.022f, new Color(0.8f, 0.95f, 1f), true);
            TextMesh mark = B.WorldText(root.transform, "!", new Vector3(0f, labelHeight + 0.3f, 0f), Quaternion.identity, 0.085f, new Color(1f, 0.85f, 0.1f), true);
            mark.fontStyle = FontStyle.Bold;
            mark.gameObject.name = "Marker";
            mark.gameObject.SetActive(false);
            t.marker = mark.gameObject;
            return t;
        }

        // one of the people who live in the tunnels under the school: small, grey, big pale eyes, a glowing mushroom
        static GameObject Underfolk(Transform parent, Vector3 pos, float yaw)
        {
            GameObject root = B.Group("Underfolk", parent);
            root.transform.localPosition = pos;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = root.transform;
            Material skin = B.Mat("Underfolk_Skin", new Color(0.55f, 0.6f, 0.62f), 0.15f);
            Material cloth = B.Mat("Underfolk_Cloth", new Color(0.3f, 0.26f, 0.22f), 0.1f);
            Material eye = B.Mat("Underfolk_Eye", new Color(0.85f, 1f, 0.9f), 0.6f, new Color(0.6f, 1f, 0.75f));
            Material glow = B.Mat("Mushroom_Glow", new Color(0.5f, 0.95f, 0.9f), 0.4f, new Color(0.3f, 0.9f, 0.85f));
            B.Prim(PrimitiveType.Capsule, "Body", t, new Vector3(0f, 0.4f, 0f), Quaternion.identity, new Vector3(0.36f, 0.4f, 0.3f), cloth, false);
            B.Prim(PrimitiveType.Sphere, "Folk_Head", t, new Vector3(0f, 0.92f, 0.02f), Quaternion.identity, new Vector3(0.46f, 0.4f, 0.42f), skin, false);
            B.Prim(PrimitiveType.Sphere, "Eye_L", t, new Vector3(-0.11f, 0.95f, 0.19f), Quaternion.identity, Vector3.one * 0.13f, eye, false);
            B.Prim(PrimitiveType.Sphere, "Eye_R", t, new Vector3(0.11f, 0.95f, 0.19f), Quaternion.identity, Vector3.one * 0.13f, eye, false);
            B.Box("Ear_L", t, new Vector3(-0.27f, 0.98f, 0f), new Vector3(0.14f, 0.05f, 0.1f), skin, false, Quaternion.Euler(0f, 0f, 25f));
            B.Box("Ear_R", t, new Vector3(0.27f, 0.98f, 0f), new Vector3(0.14f, 0.05f, 0.1f), skin, false, Quaternion.Euler(0f, 0f, -25f));
            B.Box("Arm_L", t, new Vector3(-0.24f, 0.42f, 0.08f), new Vector3(0.06f, 0.6f, 0.06f), skin, false, Quaternion.Euler(-15f, 0f, 8f));
            B.Box("Arm_R", t, new Vector3(0.24f, 0.42f, 0.08f), new Vector3(0.06f, 0.6f, 0.06f), skin, false, Quaternion.Euler(-15f, 0f, -8f));
            B.Prim(PrimitiveType.Cylinder, "Mushroom_Stem", t, new Vector3(0.3f, 0.2f, 0.22f), Quaternion.identity, new Vector3(0.03f, 0.08f, 0.03f), skin, false);
            B.Prim(PrimitiveType.Sphere, "Mushroom_Cap", t, new Vector3(0.3f, 0.3f, 0.22f), Quaternion.identity, new Vector3(0.16f, 0.08f, 0.16f), glow, false);
            B.PointLight("Mushroom_Light", t, new Vector3(0.2f, 0.6f, 0.4f), new Color(0.5f, 1f, 0.85f), 0.9f, 3f);
            B.WorldText(t, "Underfolk", new Vector3(0f, 1.3f, 0f), Quaternion.identity, 0.024f, new Color(0.7f, 1f, 0.85f), true);
            root.SetActive(false);
            return root;
        }

        // a supply made of simple shapes with a name label above it
        static GameObject Pickup(Transform parent, QRItem item, Vector3 pos)
        {
            var root = new GameObject("Pickup_" + item);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            Transform t = root.transform;
            Material m = B.Mat("Item_" + item, QRItems.Tint(item), 0.4f);
            Material white = B.Mat("Item_White", Color.white, 0.4f);
            Material red = B.Mat("Red", new Color(0.80f, 0.14f, 0.12f));
            Quaternion up = Quaternion.identity;
            switch (item)
            {
                case QRItem.Water:
                    B.Prim(PrimitiveType.Cylinder, "Bottle", t, new Vector3(0f, 0.14f, 0f), up, new Vector3(0.09f, 0.14f, 0.09f), m, false);
                    B.Prim(PrimitiveType.Cylinder, "Cap", t, new Vector3(0f, 0.3f, 0f), up, new Vector3(0.05f, 0.02f, 0.05f), white, false);
                    break;
                case QRItem.Food:
                    B.Prim(PrimitiveType.Cylinder, "Can", t, new Vector3(0f, 0.06f, 0f), up, new Vector3(0.12f, 0.06f, 0.12f), m, false);
                    B.Prim(PrimitiveType.Cylinder, "Lid", t, new Vector3(0f, 0.125f, 0f), up, new Vector3(0.12f, 0.005f, 0.12f), white, false);
                    break;
                case QRItem.FirstAid:
                    B.Box("Box", t, new Vector3(0f, 0.09f, 0f), new Vector3(0.26f, 0.18f, 0.16f), m, false);
                    B.Box("Cross_A", t, new Vector3(0f, 0.182f, 0f), new Vector3(0.13f, 0.006f, 0.04f), red, false);
                    B.Box("Cross_B", t, new Vector3(0f, 0.182f, 0f), new Vector3(0.04f, 0.006f, 0.13f), red, false);
                    break;
                case QRItem.Flashlight:
                    B.Prim(PrimitiveType.Cylinder, "Body", t, new Vector3(0f, 0.05f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.07f, 0.12f, 0.07f), m, false);
                    break;
                case QRItem.Radio:
                    B.Box("Body", t, new Vector3(0f, 0.07f, 0f), new Vector3(0.26f, 0.14f, 0.08f), m, false);
                    B.Prim(PrimitiveType.Cylinder, "Antenna", t, new Vector3(0.1f, 0.22f, 0f), up, new Vector3(0.012f, 0.09f, 0.012f), white, false);
                    break;
                case QRItem.Batteries:
                    B.Prim(PrimitiveType.Cylinder, "Battery", t, new Vector3(-0.04f, 0.05f, 0f), up, new Vector3(0.04f, 0.05f, 0.04f), m, false);
                    B.Prim(PrimitiveType.Cylinder, "Battery", t, new Vector3(0.04f, 0.05f, 0f), up, new Vector3(0.04f, 0.05f, 0.04f), m, false);
                    break;
                case QRItem.Whistle:
                    B.Prim(PrimitiveType.Sphere, "Whistle", t, new Vector3(0f, 0.04f, 0f), up, new Vector3(0.08f, 0.08f, 0.08f), m, false);
                    B.Box("Mouthpiece", t, new Vector3(0.06f, 0.05f, 0f), new Vector3(0.08f, 0.03f, 0.03f), m, false);
                    break;
                case QRItem.Blanket:
                    B.Box("Blanket", t, new Vector3(0f, 0.05f, 0f), new Vector3(0.4f, 0.1f, 0.3f), m, false);
                    break;
                case QRItem.Mask:
                    B.Box("Box", t, new Vector3(0f, 0.04f, 0f), new Vector3(0.22f, 0.08f, 0.12f), m, false);
                    break;
                default:
                    B.Box("Cards", t, new Vector3(0f, 0.02f, 0f), new Vector3(0.09f, 0.04f, 0.13f), m, false);
                    break;
            }
            TextMesh label = B.WorldText(t, QRItems.Name(item), new Vector3(0f, 0.42f, 0f), Quaternion.identity, 0.018f, new Color(1f, 0.95f, 0.6f), true);
            label.GetComponent<QRBillboard>().maxDistance = 3.2f;       // no cloud of names from far away
            var p = root.AddComponent<QRPickup>();
            p.item = item;
            p.range = 2.4f;
            return root;
        }

        // A fridge, cupboard, locker (door on the front, -Z before turning) or a box / bag (lid on top).
        // Nothing inside can be taken until the player opens it.
        static QRContainer Cabinet(Transform parent, string label, Vector3 pos, float yaw, Vector3 size, Material bodyM, Material doorM, bool lidOnTop, float[] shelves)
        {
            var root = new GameObject("Container_" + label.Replace(' ', '_'));
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = root.transform;
            float w = size.x, h = size.y, d = size.z, k = 0.03f;
            var solid = root.AddComponent<BoxCollider>();
            solid.center = new Vector3(0f, h * 0.5f, 0f);
            solid.size = size;
            Material insideM = B.Mat("Cabinet_Inside", new Color(0.2f, 0.2f, 0.22f));
            B.Box("Back", t, new Vector3(0f, h * 0.5f, d * 0.5f - k * 0.5f), new Vector3(w, h, k), insideM, false);
            B.Box("Side_L", t, new Vector3(-w * 0.5f + k * 0.5f, h * 0.5f, 0f), new Vector3(k, h, d), bodyM, false);
            B.Box("Side_R", t, new Vector3(w * 0.5f - k * 0.5f, h * 0.5f, 0f), new Vector3(k, h, d), bodyM, false);
            B.Box("Bottom", t, new Vector3(0f, k * 0.5f, 0f), new Vector3(w, k, d), bodyM, false);
            GameObject door = B.Group("Door", t);
            if (lidOnTop)
            {
                B.Box("Front", t, new Vector3(0f, h * 0.5f, -d * 0.5f + k * 0.5f), new Vector3(w, h, k), bodyM, false);
                B.Box("Lid", door.transform, new Vector3(0f, h - k * 0.5f, 0f), new Vector3(w + 0.02f, k, d + 0.02f), doorM, false);
                B.Box("Tape", door.transform, new Vector3(0f, h + 0.001f, 0f), new Vector3(w + 0.02f, 0.004f, 0.06f), B.Mat("Item_White", Color.white, 0.4f), false);
            }
            else
            {
                B.Box("Top", t, new Vector3(0f, h - k * 0.5f, 0f), new Vector3(w, k, d), bodyM, false);
                B.Box("Panel", door.transform, new Vector3(0f, h * 0.5f, -d * 0.5f + 0.012f), new Vector3(w - 0.02f, h - 0.02f, 0.024f), doorM, false);
                B.Box("Handle", door.transform, new Vector3(w * 0.5f - 0.1f, h * 0.55f, -d * 0.5f - 0.02f), new Vector3(0.03f, 0.22f, 0.04f), B.Mat("Metal", new Color(0.38f, 0.40f, 0.43f), 0.5f), false);
            }
            if (shelves != null)
                foreach (float y in shelves)
                    B.Box("Shelf", t, new Vector3(0f, y, 0.01f), new Vector3(w - 2f * k, 0.02f, d - 0.06f), bodyM, false);
            TextMesh name = B.WorldText(t, label.ToUpper(), new Vector3(0f, h + 0.22f, 0f), Quaternion.identity, 0.02f, new Color(0.8f, 0.95f, 1f), true);
            name.GetComponent<QRBillboard>().maxDistance = 4.5f;
            var c = root.AddComponent<QRContainer>();
            c.label = label;
            c.door = door;
            c.range = 1.7f + d * 0.5f;
            return c;
        }

        static QRSurvivor Survivor(Transform parent, QRSurvivor.Who who, string name, Vector3 pos, float yaw,
                                   Color shirt, Color pants, Color hair, bool carry, bool low, string call, string thanks, bool tie)
        {
            var root = new GameObject("Survivor_" + who);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            GameObject body = B.Person("Body", root.transform, Vector3.zero, 0f, shirt, pants, hair, null, false, tie);
            var s = root.AddComponent<QRSurvivor>();
            s.who = who;
            s.displayName = name;
            s.mustCarry = carry;
            s.startsLow = low;
            s.callLine = call;
            s.thanksLine = thanks;
            s.body = body.transform;
            s.label = B.WorldText(root.transform, name, new Vector3(0f, 2.05f, 0f), Quaternion.identity, 0.032f, new Color(1f, 0.9f, 0.5f), true);
            s.range = 2.4f;
            return s;
        }

        // ================================================================== ACT 3: another world
        static Material BaseMaterial(string name, params string[] shaders)
        {
            Shader sh = null;
            foreach (string n in shaders)
            {
                sh = Shader.Find(n);
                if (sh != null && ShaderUtil.ShaderHasError(sh)) sh = null;       // a shader that did not compile is not used
                if (sh != null) break;
            }
            if (sh == null) sh = Shader.Find("Sprites/Default");
            string path = B.MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = sh;
            EditorUtility.SetDirty(m);
            return m;
        }

        // a material for one of the spell shaders; null (and the spell does without it) when the shader is missing or did not compile
        static Material MagicBase(string name, string shader)
        {
            Shader sh = Shader.Find(shader);
            if (!B.urp || sh == null || ShaderUtil.ShaderHasError(sh))
            {
                Debug.Log("[QuakeReady] The shader " + shader + " is not used (that part of the spells is left out).");
                return null;
            }
            return BaseMaterial(name, shader);
        }

        static bool BuildIsekai()
        {
            B.Init();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                EditorUtility.DisplayProgressBar("QuakeReady", "Act 3: another world ...", 0.7f);

                // sun, sky, haze
                var sunGo = new GameObject("Sun");
                var sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
                sun.intensity = 1.3f;
                sun.color = new Color(1f, 0.95f, 0.84f);
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.8f;
                RenderSettings.sun = sun;

                // the sky with painted clouds (shader QuakeReady/Sky); Unity's own sky when that shader cannot be used
                Material sky;
                Shader skyShader = Shader.Find("QuakeReady/Sky");
                if (B.urp && skyShader != null && !ShaderUtil.ShaderHasError(skyShader))
                {
                    sky = BaseMaterial("Isekai_Sky_Clouds", "QuakeReady/Sky");
                    sky.SetVector("_SunDir", -sun.transform.forward);
                }
                else
                {
                    sky = BaseMaterial("Isekai_Sky", "Skybox/Procedural");
                    if (sky.HasProperty("_SkyTint"))
                    {
                        sky.SetColor("_SkyTint", new Color(0.42f, 0.6f, 0.9f));
                        sky.SetColor("_GroundColor", new Color(0.5f, 0.6f, 0.5f));
                        sky.SetFloat("_AtmosphereThickness", 0.9f);
                        sky.SetFloat("_Exposure", 1.25f);
                        sky.SetFloat("_SunSize", 0.05f);
                    }
                }
                EditorUtility.SetDirty(sky);
                RenderSettings.skybox = sky;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.56f, 0.63f, 0.78f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = new Color(0.68f, 0.8f, 0.95f);      // the colour of the horizon: far trees and hills fade into the sky
                RenderSettings.fogStartDistance = 26f;
                RenderSettings.fogEndDistance = 215f;

                Transform spawn = new GameObject("Spawn_Point").transform;
                spawn.position = new Vector3(0f, 0.05f, -20f);
                spawn.rotation = Quaternion.identity;
                QRPlayer player = MakePlayer(spawn.position, 0f, false, false);
                player.canJump = true;

                var game = new GameObject("IsekaiGame").AddComponent<IsekaiGame>();
                game.sun = sun;
                game.spawnPoint = spawn;
                game.litBase = B.Mat("QR_Base_Lit", Color.white, 0.1f);
                game.unlitBase = B.urp ? BaseMaterial("QR_Base_Unlit", "Universal Render Pipeline/Unlit", "Unlit/Color") : BaseMaterial("QR_Base_Unlit", "Unlit/Color");
                game.addBase = BaseMaterial("QR_Base_Additive", "QuakeReady/Additive", "Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive");
                game.alphaBase = BaseMaterial("QR_Base_Alpha", "Sprites/Default");
                Shader grassShader = Shader.Find("QuakeReady/Grass");
                if (B.urp && grassShader != null && !ShaderUtil.ShaderHasError(grassShader)) game.grassBase = BaseMaterial("QR_Base_Grass", "QuakeReady/Grass");
                else Debug.Log("[QuakeReady] The grass shader is not used (the meadow uses the normal Lit material instead).");
                Shader leafShader = Shader.Find("QuakeReady/Leaves");
                if (B.urp && leafShader != null && !ShaderUtil.ShaderHasError(leafShader)) game.leavesBase = BaseMaterial("QR_Base_Leaves", "QuakeReady/Leaves");
                else Debug.Log("[QuakeReady] The leaf shader is not used (the trees use the normal Lit material instead).");
                Shader rimShader = Shader.Find("QuakeReady/Rim");
                if (B.urp && rimShader != null && !ShaderUtil.ShaderHasError(rimShader)) game.rimBase = BaseMaterial("QR_Base_Rim", "QuakeReady/Rim");
                // the shaders of the spells (see QRMagic.cs)
                game.sigilBase = MagicBase("QR_Base_Sigil", "QuakeReady/Sigil");
                game.billowBase = MagicBase("QR_Base_Billow", "QuakeReady/Billow");
                game.fireballBase = MagicBase("QR_Base_Fireball", "QuakeReady/Fireball");
                game.tongueBase = MagicBase("QR_Base_Tongue", "QuakeReady/Tongue");
                game.discBase = MagicBase("QR_Base_HoleDisc", "QuakeReady/HoleDisc");
                game.lensBase = MagicBase("QR_Base_HoleLens", "QuakeReady/HoleLens");
                game.streamBase = MagicBase("QR_Base_Stream", "QuakeReady/Stream");
                game.funnelBase = MagicBase("QR_Base_Funnel", "QuakeReady/Funnel");
                game.lidBase = MagicBase("QR_Base_Lid", "QuakeReady/Lid");
                game.strikeBase = MagicBase("QR_Base_Strike", "QuakeReady/Strike");
                game.screenBase = MagicBase("QR_Base_Screen", "QuakeReady/Screen");

                game.scans = QRMegascans.Make(null);        // scanned ground, leaves and plants, when the folder is there

                TryPostProcessing(player.cam.GetComponent<Camera>());

                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(scene, IsekaiScene);
                SetBuildScenes();
                Selection.activeGameObject = game.gameObject;
                Debug.Log("[QuakeReady] Act 3 scene ready: " + IsekaiScene + ". The meadow, the buildings and the monsters are made in code when you press Play.");
            }
            finally { EditorUtility.ClearProgressBar(); }
            return true;
        }

        // bloom makes the spells glow. Only when this is a URP project with the template's volume profile; never an error.
        static void TryPostProcessing(Camera cam)
        {
            try
            {
                var profile = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Settings/SampleSceneProfile.asset");
                System.Type volumeType = FindType("UnityEngine.Rendering.Volume");
                System.Type cameraDataType = FindType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData");
                if (profile == null || volumeType == null || cameraDataType == null || cam == null) return;

                var vgo = new GameObject("Global Volume");
                Component volume = vgo.AddComponent(volumeType);
                var so = new SerializedObject(volume);
                SerializedProperty sp = so.FindProperty("sharedProfile");
                if (sp != null) sp.objectReferenceValue = profile;
                SerializedProperty global = so.FindProperty("m_IsGlobal");
                if (global == null) global = so.FindProperty("isGlobal");
                if (global != null) global.boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();

                Component data = cam.GetComponent(cameraDataType);
                if (data == null) data = cam.gameObject.AddComponent(cameraDataType);
                var cso = new SerializedObject(data);
                SerializedProperty post = cso.FindProperty("m_RenderPostProcessing");
                if (post != null)
                {
                    post.boolValue = true;
                    cso.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            catch (System.Exception e)
            {
                Debug.Log("[QuakeReady] Post-processing was not added (this is fine): " + e.Message);
            }
        }

        static System.Type FindType(string fullName)
        {
            foreach (System.Reflection.Assembly asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                System.Type t = asm.GetType(fullName);
                if (t != null) return t;
            }
            return null;
        }

        // ================================================================== menu scene
        static void BuildMenu()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.07f, 0.1f);
            new GameObject("Menu").AddComponent<QRMenu>();
            EditorSceneManager.SaveScene(scene, MenuScene);
            SetBuildScenes();
            Debug.Log("[QuakeReady] Menu scene ready: " + MenuScene + ". Press Play.");
        }
    }
}
#endif
