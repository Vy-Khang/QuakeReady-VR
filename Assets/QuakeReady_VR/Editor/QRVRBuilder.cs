#if UNITY_EDITOR
// QRVRBuilder.cs - Act 1 in VR (Meta Quest 3, or the PC with the XR Interaction Simulator).
// Tools > QuakeReady > VR - Build Act 1 VR Scene: opens the Act 1 scene (QuakeReady.unity), turns it into a VR scene and
// saves it as QuakeReady_VR.unity (first in the Build Settings). The keyboard scene is not changed.
// What it does (IN309 Week 11-14):
//   the player       XR Origin (XR Rig) of the Starter Assets under the old Player (the body, stairs and rules stay),
//                    hands instead of controller models, a belt with two holsters (XR Socket Interactors)
//   the HUD          a panel in front of the eyes; Welcome panel + Mr. Lin's dialogue (XR UI Canvas, Week 13)
//   the jobs         flashlight (grab, TRIGGER = on/off), fire extinguisher (P-A-S-S), breaker lever (hinge), gas valve
//                    (turn the wheel), crowbar into the jammed fire door (socket), first-aid kit (grab), desk legs to hold on,
//                    everything else done with the hands (QRVRWork)
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;
using B = global::QuakeReadyBuilder;

namespace QuakeReady
{
    public static class QRVRBuilder
    {
        public const string ScenePC = "Assets/QuakeReady/Scenes/QuakeReady.unity";
        public const string SceneVR = "Assets/QuakeReady/Scenes/QuakeReady_VR.unity";
        static readonly List<string> log = new List<string>();
        static Material red, steel, black, yellow, white, green, darkRed, skyBlue;
        static readonly Color Sky = new Color(0.45f, 0.78f, 1f), Navy = new Color(0.08f, 0.14f, 0.3f, 0.95f);

        [MenuItem("Tools/QuakeReady/VR - Build Act 1 VR Scene", false, 40)]
        public static void BuildMenu() { Debug.Log("[QuakeReady VR] " + Build()); }

        [MenuItem("Tools/QuakeReady/VR - Play Act 1 VR", false, 41)]
        public static void PlayMenu()
        {
            if (!File.Exists(SceneVR)) Build();
            EditorSceneManager.OpenScene(SceneVR);
            EditorApplication.EnterPlaymode();
        }

        // plays Act 1 VR by itself (QRVRTestDriver): ClaudeJobs/vrtest.txt + ClaudeJobs/shots/vr_*.png
        [MenuItem("Tools/QuakeReady/VR - Self Test", false, 45)]
        public static string SelfTest()
        {
            if (!File.Exists(SceneVR)) Build();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../ClaudeJobs"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "vrtest.flag"), "run");
            EditorSceneManager.OpenScene(SceneVR);
            EditorApplication.EnterPlaymode();
            return "self test started";
        }

        public static string Build()
        {
            log.Clear();
            if (!File.Exists(ScenePC)) return "NO Act 1 scene " + ScenePC + " (Tools > QuakeReady > Build FULL GAME first)";
            B.Init();
            red = B.Mat("VR_Red", new Color(0.78f, 0.06f, 0.05f), 0.6f);
            darkRed = B.Mat("VR_Dark_Red", new Color(0.5f, 0.05f, 0.04f), 0.4f);
            steel = B.Mat("VR_Steel", new Color(0.62f, 0.64f, 0.66f), 0.75f);
            black = B.Mat("VR_Black", new Color(0.06f, 0.06f, 0.07f), 0.35f);
            yellow = B.Mat("VR_Yellow", new Color(1f, 0.82f, 0.1f), 0.4f);
            white = B.Mat("VR_White", new Color(0.95f, 0.95f, 0.93f), 0.3f);
            green = B.Mat("VR_Green", new Color(0.1f, 0.65f, 0.25f), 0.3f);
            skyBlue = B.Mat("VR_Socket", new Color(1f, 0.85f, 0.2f), 0.3f, new Color(0.9f, 0.7f, 0.1f));

            Scene scene = EditorSceneManager.OpenScene(ScenePC, OpenSceneMode.Single);
            QRPlayer qp = Object.FindAnyObjectByType<QRPlayer>(FindObjectsInactive.Include);
            if (qp == null) return "NO QRPlayer in the Act 1 scene";
            QRVRRig rig = Rig(qp);
            if (rig == null) return "rig FAILED: " + string.Join(" | ", log);
            Managers();
            QRHud hud = Object.FindAnyObjectByType<QRHud>(FindObjectsInactive.Include);
            if (hud != null) hud.gameObject.AddComponent<QRVRHud>(); else log.Add("no HUD");

            var handled = new HashSet<QRInteractable>();
            Flashlight();
            Extinguisher(handled);
            Breaker(handled);
            Valve(handled);
            Crowbar(handled);
            FirstAid();
            Covers();
            Generic(handled);
            Belt();
            QRGame gm = Object.FindAnyObjectByType<QRGame>(FindObjectsInactive.Include);
            if (gm != null && gm.spawnPoint != null)
            {
                Welcome(gm.spawnPoint);
                Dialogue(rig, gm.spawnPoint);
            }
            else log.Add("no GameManager / spawn point");

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, SceneVR)) return "SAVE FAILED " + SceneVR;
            FirstInBuild(SceneVR);
            AssetDatabase.SaveAssets();
            return "built " + SceneVR + " | " + string.Join(" | ", log);
        }

        // ------------------------------------------------------------------ helpers
        static T[] All<T>() where T : Object { return Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None); }

        static Transform Deep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                Transform t = Deep(c, name);
                if (t != null) return t;
            }
            return null;
        }

        static GameObject Prefab(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Samples" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<GameObject>(p);
            }
            return null;
        }

        static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material m)
        {
            return B.Prim(type, name, parent, pos, Quaternion.Euler(euler), scale, m, false);
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        static XRGrabInteractable Grabbable(GameObject go, float mass, bool dynamicAttach)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var g = go.AddComponent<XRGrabInteractable>();
            g.movementType = XRBaseInteractable.MovementType.Instantaneous;
            g.throwOnDetach = true;
            g.useDynamicAttach = dynamicAttach;
            if (dynamicAttach) { g.matchAttachPosition = false; g.matchAttachRotation = false; g.snapToColliderVolume = false; }
            return g;
        }

        static void FirstInBuild(string path)
        {
            var list = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ------------------------------------------------------------------ the player
        static QRVRRig Rig(QRPlayer qp)
        {
            GameObject prefab = Prefab("XR Origin (XR Rig)");
            if (prefab == null) { log.Add("XR Origin (XR Rig) prefab NOT found: import the XR Interaction Toolkit sample Starter Assets"); return null; }
            Transform player = qp.transform;
            if (qp.cam != null) Object.DestroyImmediate(qp.cam.gameObject);           // the XR Origin has its own camera
            foreach (Camera c in player.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c.gameObject);

            var body = new GameObject("VR_Body").transform;
            body.SetParent(player, false);
            var origin = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.gameObject.scene);
            PrefabUtility.UnpackPrefabInstance(origin, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            origin.transform.SetParent(body, false);
            origin.transform.localPosition = Vector3.zero;
            origin.transform.localRotation = Quaternion.identity;

            // the Player keeps its own body (CharacterController): the XR Origin does not walk, fall or climb by itself
            var occ = origin.GetComponent<CharacterController>();
            if (occ != null)
            {
                Object.DestroyImmediate(occ);
                occ = origin.GetComponent<CharacterController>();
                if (occ != null) { occ.enabled = false; log.Add("XR Origin CharacterController switched off"); }
            }
            foreach (string n in new[] { "Move", "Gravity", "Teleportation", "Climb", "Grab Move", "Jump" })
            {
                Transform t = Deep(origin.transform, n);
                if (t != null) t.gameObject.SetActive(false);
            }
            foreach (Transform t in origin.GetComponentsInChildren<Transform>(true))
                if (t.name == "Teleport Interactor") t.gameObject.SetActive(false);
            var xo = origin.GetComponent<XROrigin>();
            if (xo != null) xo.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;

            Camera cam = origin.GetComponentInChildren<Camera>(true);
            if (cam == null) { log.Add("no camera in the XR Origin"); return null; }
            cam.tag = "MainCamera";
            cam.nearClipPlane = 0.03f;
            qp.cam = cam.transform;

            var rig = player.gameObject.AddComponent<QRVRRig>();
            rig.body = body;
            rig.xrOrigin = origin.transform;
            rig.head = cam.transform;
            string[] names = { "Left Controller", "Right Controller" };
            for (int i = 0; i < 2; i++)
            {
                Transform c = Deep(origin.transform, names[i]);
                rig.controllers[i] = c;
                if (c == null) { log.Add("no " + names[i]); continue; }
                rig.interactors[i] = c.GetComponentInChildren<NearFarInteractor>(true);
                rig.haptics[i] = c.GetComponentInChildren<HapticImpulsePlayer>(true);
                if (rig.interactors[i] == null) log.Add("no Near-Far Interactor on " + names[i]);
                if (rig.haptics[i] == null) log.Add("no haptics on " + names[i]);
            }
            rig.simulatorPrefab = Prefab("XR Interaction Simulator");
            if (rig.simulatorPrefab == null) rig.simulatorPrefab = Prefab("XR Device Simulator");
            log.Add("rig ok, simulator " + (rig.simulatorPrefab != null ? rig.simulatorPrefab.name : "NOT found"));
            return rig;
        }

        static void Managers()
        {
            if (Object.FindAnyObjectByType<XRInteractionManager>(FindObjectsInactive.Include) == null)
                new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();
            var es = Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include);
            if (es == null) es = new GameObject("EventSystem").AddComponent<EventSystem>();
            foreach (BaseInputModule m in es.GetComponents<BaseInputModule>()) if (!(m is XRUIInputModule)) Object.DestroyImmediate(m);
            if (es.GetComponent<XRUIInputModule>() == null) es.gameObject.AddComponent<XRUIInputModule>();
        }

        // ------------------------------------------------------------------ the flashlight (10F, teacher's desk)
        static void Flashlight()
        {
            QRFlashlight fl = Object.FindAnyObjectByType<QRFlashlight>(FindObjectsInactive.Include);
            if (fl == null) { log.Add("no flashlight"); return; }
            Transform old = fl.transform;
            Object.DestroyImmediate(fl);
            foreach (Collider c in old.GetComponents<Collider>()) Object.DestroyImmediate(c);
            var root = new GameObject("VR_Flashlight").transform;
            root.SetParent(old.parent, false);
            root.position = old.position;
            root.rotation = Quaternion.LookRotation(old.up, Vector3.up);       // +Z = where the light shines
            old.SetParent(root, true);
            Shape(PrimitiveType.Cylinder, "Lens", root, new Vector3(0f, 0f, 0.131f), new Vector3(90f, 0f, 0f), new Vector3(0.075f, 0.004f, 0.075f),
                B.Mat("VR_Lens", new Color(1f, 1f, 0.85f), 0.9f, new Color(1f, 0.95f, 0.7f)));
            Shape(PrimitiveType.Cube, "Switch", root, new Vector3(0f, 0.04f, 0.02f), Vector3.zero, new Vector3(0.015f, 0.01f, 0.03f), black);
            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.direction = 2;
            col.radius = 0.045f;
            col.height = 0.27f;
            XRGrabInteractable g = Grabbable(root.gameObject, 0.4f, false);
            var attach = new GameObject("Attach").transform;
            attach.SetParent(root, false);
            attach.localPosition = new Vector3(0f, 0f, -0.05f);
            g.attachTransform = attach;
            var beam = new GameObject("Beam").transform;
            beam.SetParent(root, false);
            beam.localPosition = new Vector3(0f, 0f, 0.14f);
            Light l = beam.gameObject.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = 16f;
            l.spotAngle = 55f;
            l.intensity = 4f;
            l.color = new Color(1f, 0.95f, 0.8f);
            l.shadows = LightShadows.None;
            l.enabled = false;
            root.gameObject.AddComponent<QRVRFlashlight>().lamp = l;
            var item = root.gameObject.AddComponent<QRVRGrabItem>();
            item.belt = true;
            log.Add("flashlight");
        }

        // ------------------------------------------------------------------ the fire extinguisher (8F): P-A-S-S
        static void Extinguisher(HashSet<QRInteractable> handled)
        {
            QRTask take = All<QRTask>().FirstOrDefault(t => t.gives == "extinguisher");
            QRTask put = All<QRTask>().FirstOrDefault(t => t.need == "extinguisher");
            QRFire fire = Object.FindAnyObjectByType<QRFire>(FindObjectsInactive.Include);
            if (take == null || put == null || fire == null) { log.Add("extinguisher parts missing"); return; }
            Transform floor = take.transform.parent;
            Vector3 at = take.transform.position;
            Transform board = floor.Find("Extinguisher_Board");
            Vector3 outward = board != null ? Flat(at - board.position) : Vector3.back;
            Object.DestroyImmediate(take.gameObject);

            Vector3 bottom = new Vector3(at.x, at.y - 0.3f, at.z);
            B.Box("Extinguisher_Bracket", floor, floor.InverseTransformPoint(bottom + Vector3.down * 0.016f - outward * 0.02f), new Vector3(0.24f, 0.03f, 0.24f), steel, true);
            var root = new GameObject("VR_Fire_Extinguisher").transform;
            root.SetParent(floor, false);
            root.position = bottom;
            root.rotation = Quaternion.LookRotation(outward);
            Shape(PrimitiveType.Cylinder, "Body", root, new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.16f, 0.22f, 0.16f), red);
            Shape(PrimitiveType.Cylinder, "Label", root, new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(0.163f, 0.06f, 0.163f), white);
            Shape(PrimitiveType.Sphere, "Dome", root, new Vector3(0f, 0.46f, 0f), Vector3.zero, new Vector3(0.16f, 0.07f, 0.16f), red);
            Shape(PrimitiveType.Cylinder, "Neck", root, new Vector3(0f, 0.505f, 0f), Vector3.zero, new Vector3(0.045f, 0.025f, 0.045f), steel);
            Shape(PrimitiveType.Cube, "Valve", root, new Vector3(0f, 0.545f, 0f), Vector3.zero, new Vector3(0.05f, 0.05f, 0.07f), steel);
            Shape(PrimitiveType.Cube, "Carry_Handle", root, new Vector3(0f, 0.575f, -0.05f), new Vector3(-8f, 0f, 0f), new Vector3(0.03f, 0.012f, 0.13f), black);
            Shape(PrimitiveType.Cube, "Squeeze_Lever", root, new Vector3(0f, 0.6f, -0.04f), new Vector3(12f, 0f, 0f), new Vector3(0.028f, 0.012f, 0.12f), black);
            var pin = new GameObject("Pin").transform;
            pin.SetParent(root, false);
            pin.localPosition = new Vector3(0.04f, 0.555f, 0f);
            Shape(PrimitiveType.Cylinder, "Ring", pin, new Vector3(0.012f, 0f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.032f, 0.004f, 0.032f), yellow);
            Shape(PrimitiveType.Cube, "Rod", pin, new Vector3(-0.012f, 0f, 0f), Vector3.zero, new Vector3(0.03f, 0.004f, 0.004f), steel);
            var nozzle = new GameObject("Nozzle").transform;
            nozzle.SetParent(root, false);
            nozzle.localPosition = new Vector3(0f, 0.53f, 0.035f);
            Shape(PrimitiveType.Cylinder, "Hose", nozzle, new Vector3(0f, 0f, 0.04f), new Vector3(90f, 0f, 0f), new Vector3(0.025f, 0.04f, 0.025f), black);
            Shape(PrimitiveType.Cylinder, "Horn", nozzle, new Vector3(0f, 0f, 0.1f), new Vector3(90f, 0f, 0f), new Vector3(0.05f, 0.025f, 0.05f), black);
            var tip = new GameObject("Tip").transform;
            tip.SetParent(nozzle, false);
            tip.localPosition = new Vector3(0f, 0f, 0.13f);
            var second = new GameObject("Second_Hand").transform;
            second.SetParent(nozzle, false);
            second.localPosition = new Vector3(0f, 0f, 0.08f);

            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.3f, 0f);
            col.radius = 0.085f;
            col.height = 0.62f;
            XRGrabInteractable g = Grabbable(root.gameObject, 4f, true);
            g.throwOnDetach = false;
            g.selectMode = InteractableSelectMode.Multiple;          // two hands: one on the handle, one on the horn to aim
            g.secondaryAttachTransform = second;

            ParticleSystem spray = B.Particles("Extinguisher_Spray", tip, Vector3.zero, Vector3.one * 0.02f, new Color(0.95f, 0.97f, 1f, 0.75f), 240f, 0.55f, 0.35f, 6f, 0.05f, false);
            var shape = spray.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.01f;
            shape.scale = Vector3.one;
            var sol = spray.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.25f, 1f, 1.6f));
            var audio = root.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 1f;

            var ex = root.gameObject.AddComponent<QRVRExtinguisher>();
            ex.pin = pin;
            ex.nozzle = tip;
            ex.spray = spray;
            ex.hiss = audio;

            Quaternion signRot = board != null ? Quaternion.LookRotation(-outward) : Quaternion.identity;
            Vector3 signAt = board != null ? board.position + Vector3.up * 1.0f + outward * 0.02f : at + Vector3.up * 1.0f;
            B.WorldText(floor, "P-A-S-S\nPull the pin  ·  Aim at the base\nSqueeze  ·  Sweep", floor.InverseTransformPoint(signAt), signRot, 0.016f, new Color(1f, 0.9f, 0.4f));

            var ft = fire.gameObject.AddComponent<QRVRFireTarget>();
            ft.task = put;
            ft.fire = fire;
            handled.Add(put);
            log.Add("extinguisher + fire");
        }

        // ------------------------------------------------------------------ the main breaker (7F): a lever on a hinge
        static void Breaker(HashSet<QRInteractable> handled)
        {
            QRTask power = All<QRTask>().FirstOrDefault(t => t.title.StartsWith("Switch off the power"));
            if (power == null) { log.Add("no breaker"); return; }
            Transform lever = power.transform;
            Transform box = lever.parent.Find("Breaker_Box");
            Vector3 outward = box != null ? Flat(lever.position - box.position) : Vector3.forward;
            var mr = lever.GetComponent<MeshRenderer>();
            if (mr != null) mr.enabled = false;                       // the job stays on it; the new lever is what you see
            var holder = new GameObject("VR_Breaker_Lever").transform;
            holder.SetParent(lever.parent, false);
            holder.position = lever.position + Vector3.up * 0.04f;
            holder.rotation = Quaternion.LookRotation(outward);
            Shape(PrimitiveType.Cube, "Base", holder, Vector3.zero, Vector3.zero, new Vector3(0.1f, 0.12f, 0.03f), black);
            var pivot = new GameObject("Hinge").transform;
            pivot.SetParent(holder, false);
            Shape(PrimitiveType.Cube, "Handle", pivot, new Vector3(0f, 0f, 0.07f), Vector3.zero, new Vector3(0.03f, 0.03f, 0.14f), red);
            GameObject knob = Shape(PrimitiveType.Sphere, "Knob", pivot, new Vector3(0f, 0f, 0.145f), Vector3.zero, Vector3.one * 0.05f, black);
            B.WorldText(holder, "ON", new Vector3(0f, 0.12f, 0.02f), Quaternion.Euler(0f, 180f, 0f), 0.012f, Color.white);
            B.WorldText(holder, "OFF  (pull down)", new Vector3(0f, -0.12f, 0.02f), Quaternion.Euler(0f, 180f, 0f), 0.012f, Color.white);
            var lv = holder.gameObject.AddComponent<QRVRLever>();
            lv.pivot = pivot;
            lv.knob = knob.transform;
            lv.task = power;
            handled.Add(power);
            log.Add("breaker lever");
        }

        // ------------------------------------------------------------------ the gas valve (6F): turn the wheel
        static void Valve(HashSet<QRInteractable> handled)
        {
            QRTask shut = All<QRTask>().FirstOrDefault(t => t.title.StartsWith("Close the gas valve"));
            if (shut == null) { log.Add("no gas valve"); return; }
            Transform wheel = shut.transform;                          // a flat cylinder: its Y axis points out of the wall
            Shape(PrimitiveType.Cube, "Spoke_A", wheel, new Vector3(0f, 1.2f, 0f), Vector3.zero, new Vector3(0.95f, 1.5f, 0.12f), darkRed);
            Shape(PrimitiveType.Cube, "Spoke_B", wheel, new Vector3(0f, 1.2f, 0f), new Vector3(0f, 90f, 0f), new Vector3(0.95f, 1.5f, 0.12f), darkRed);
            Shape(PrimitiveType.Cylinder, "Hub", wheel, new Vector3(0f, 1.6f, 0f), Vector3.zero, new Vector3(0.22f, 1.2f, 0.22f), steel);
            Shape(PrimitiveType.Sphere, "Grip_Knob", wheel, new Vector3(0.42f, 2.2f, 0f), Vector3.zero, new Vector3(0.12f, 1.4f, 0.12f), black);
            var vv = wheel.gameObject.AddComponent<QRVRValve>();
            vv.wheel = wheel;
            vv.task = shut;
            vv.radius = wheel.lossyScale.x * 0.5f;
            handled.Add(shut);
            log.Add("gas valve");
        }

        // ------------------------------------------------------------------ the crowbar (2F): locker -> socket in the fire door
        static void Crowbar(HashSet<QRInteractable> handled)
        {
            QRTask search = All<QRTask>().FirstOrDefault(t => t.gives == "crowbar");
            QRTask force = All<QRTask>().FirstOrDefault(t => t.need == "crowbar");
            if (search == null || force == null) { log.Add("crowbar parts missing"); return; }
            Transform floor = search.transform.parent;
            // the locker search shows the crowbar on the floor in front of it (take it with GRIP)
            search.gives = "";
            var bar = new GameObject("VR_Crowbar").transform;
            bar.SetParent(floor, false);
            bar.position = search.transform.position + new Vector3(0f, -0.95f, -0.45f);
            bar.rotation = Quaternion.Euler(0f, 25f, 0f);
            Shape(PrimitiveType.Cylinder, "Shaft", bar, Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0.024f, 0.3f, 0.024f), darkRed);
            Shape(PrimitiveType.Cylinder, "Hook", bar, new Vector3(0f, 0.03f, 0.31f), new Vector3(30f, 0f, 0f), new Vector3(0.022f, 0.05f, 0.022f), darkRed);
            Shape(PrimitiveType.Cube, "Flat_End", bar, new Vector3(0f, -0.005f, -0.31f), Vector3.zero, new Vector3(0.032f, 0.008f, 0.05f), steel);
            var bc = bar.gameObject.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.04f, 0.08f, 0.68f);
            bc.center = new Vector3(0f, 0.01f, 0f);
            Grabbable(bar.gameObject, 1.5f, true);
            var item = bar.gameObject.AddComponent<QRVRGrabItem>();
            item.item = "crowbar";
            item.takeText = "You have the crowbar! Put its flat end into the gap of the fire door, next to the lock (the yellow dot).";
            item.belt = true;
            bar.gameObject.SetActive(false);
            var reveal = new List<GameObject>(search.reveal ?? new GameObject[0]) { bar.gameObject };
            search.reveal = reveal.ToArray();

            // the socket in the gap next to the lock (only the crowbar fits)
            Transform door = force.transform.parent;
            var sock = new GameObject("Crowbar_Socket").transform;
            sock.SetParent(door, false);
            sock.localPosition = new Vector3(-0.12f, 1.05f, 0f);
            var sc = sock.gameObject.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 0.18f;
            var socket = sock.gameObject.AddComponent<QRVRToolSocket>();
            socket.accepts = "crowbar";
            Shape(PrimitiveType.Sphere, "Socket_Mark", sock, Vector3.zero, Vector3.zero, Vector3.one * 0.05f, skyBlue);
            B.WorldText(door, "crowbar here", new Vector3(-0.1f, 1.2f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.012f, new Color(1f, 0.9f, 0.4f));
            // the crowbar in the gap (appears when it is put in) and its end, where the hand pushes
            var inGap = new GameObject("Crowbar_In_Gap").transform;
            inGap.SetParent(door, false);
            inGap.localPosition = new Vector3(-0.08f, 1.05f, 0f);
            Shape(PrimitiveType.Cylinder, "Shaft", inGap, new Vector3(-0.3f, 0f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.024f, 0.3f, 0.024f), darkRed);
            var end = new GameObject("Bar_End").transform;
            end.SetParent(inGap, false);
            end.localPosition = new Vector3(-0.58f, 0f, 0f);
            var cd = door.gameObject.AddComponent<QRVRCrowbarDoor>();
            cd.socket = socket;
            cd.task = force;
            cd.barInDoor = inGap;
            cd.barEnd = end;
            handled.Add(force);
            log.Add("crowbar + socket");
        }

        // ------------------------------------------------------------------ the first-aid kit (4F): take it with GRIP
        static void FirstAid()
        {
            QRTask take = All<QRTask>().FirstOrDefault(t => t.gives == "first-aid kit");
            if (take == null) { log.Add("no first-aid kit"); return; }
            Transform floor = take.transform.parent;
            Transform box = floor.Find("First_Aid_Box");
            Vector3 boxAt = box != null ? box.position : take.transform.position;
            Vector3 outward = Flat(take.transform.position - boxAt);
            if (box == null) outward = Vector3.back;
            Object.DestroyImmediate(take);                              // the cross stays as a sign; the kit is the real thing
            Vector3 shelf = boxAt + Vector3.down * 0.3f + outward * 0.12f;
            B.Box("First_Aid_Shelf", floor, floor.InverseTransformPoint(shelf), new Vector3(0.5f, 0.03f, 0.2f), steel, true, Quaternion.LookRotation(outward));
            var kit = new GameObject("VR_First_Aid_Kit").transform;
            kit.SetParent(floor, false);
            kit.position = shelf + Vector3.up * 0.09f;
            kit.rotation = Quaternion.LookRotation(outward);
            Shape(PrimitiveType.Cube, "Case", kit, Vector3.zero, Vector3.zero, new Vector3(0.26f, 0.14f, 0.09f), white);
            Shape(PrimitiveType.Cube, "Cross_A", kit, new Vector3(0f, 0f, 0.046f), Vector3.zero, new Vector3(0.09f, 0.03f, 0.004f), red);
            Shape(PrimitiveType.Cube, "Cross_B", kit, new Vector3(0f, 0f, 0.046f), Vector3.zero, new Vector3(0.03f, 0.09f, 0.004f), red);
            Shape(PrimitiveType.Cube, "Handle", kit, new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(0.1f, 0.02f, 0.02f), black);
            var bc = kit.gameObject.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.26f, 0.16f, 0.09f);
            Grabbable(kit.gameObject, 0.8f, true);
            var item = kit.gameObject.AddComponent<QRVRGrabItem>();
            item.item = "first-aid kit";
            item.takeText = "You have the first-aid kit! Ms. Chen is further on: put your hands on her leg and work (GRIP).";
            item.belt = true;
            log.Add("first-aid kit");
        }

        // ------------------------------------------------------------------ desks / tables / wall marks: take cover, hold the leg
        // (The saved Act 1 scene lost its QRCoverSpot components: they were saved while the class still lived in QREscape.cs.
        //  They are put back here, with the values of QuakeReadyBuilder.Desk / QRLowerFloors.Table / WallSpot.)
        static void Covers()
        {
            int n = 0, back = 0;
            foreach (Transform t in All<Transform>())
            {
                string what = null;
                bool beside = false;
                float range = 0f;
                if (t.name == "Desk" && t.Find("Cover_Zone") != null) { what = "desk"; range = 1.7f; }
                else if (t.name == "Sturdy_Table") { what = "table"; range = 3.8f; }
                else if (t.name == "Wall_Spot") { what = "inner wall, away from the windows"; beside = true; range = 3.6f; }
                if (what == null) continue;
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                if (t.GetComponent<QRCoverSpot>() == null)
                {
                    var spot = t.gameObject.AddComponent<QRCoverSpot>();
                    spot.what = what;
                    spot.beside = beside;
                    spot.range = range;
                    back++;
                }
                Transform[] legs = t.GetComponentsInChildren<Transform>(true).Where(x => x.name == "Leg").ToArray();
                if (legs.Length > 0) { t.gameObject.AddComponent<QRVRCoverHold>().legs = legs; n++; }
            }
            log.Add(back + " cover spots put back, " + n + " desks / tables to hold on to");
        }

        // ------------------------------------------------------------------ everything else: done with the hands
        static void Generic(HashSet<QRInteractable> handled)
        {
            int n = 0;
            foreach (QRInteractable it in All<QRInteractable>())
            {
                if (it == null || handled.Contains(it)) continue;
                if (it.GetComponents<QRVRWork>().Any(w => w.target == it)) continue;
                var w = it.gameObject.AddComponent<QRVRWork>();
                w.target = it;
                if (it is QRElevator) w.poke = true;
                var t = it as QRTask;
                if (t != null && t.title.StartsWith("Lift the locker"))
                {
                    w.lift = t.transform;
                    w.liftMove = new Vector3(0f, 0.25f, 0f);
                    w.liftTurn = new Vector3(0f, 0f, -35f);
                }
                n++;
            }
            log.Add(n + " things done with the hands");
        }

        // ------------------------------------------------------------------ the belt (two holsters)
        static void Belt()
        {
            var root = new GameObject("VR_Belt");
            var belt = root.AddComponent<QRVRBelt>();
            for (int i = 0; i < 2; i++)
            {
                var h = new GameObject(i == 0 ? "Holster_Left" : "Holster_Right");
                h.transform.SetParent(root.transform, false);
                var sc = h.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = 0.13f;
                var s = h.AddComponent<QRVRToolSocket>();
                s.accepts = "";
                Shape(PrimitiveType.Cylinder, "Mark", h.transform, Vector3.zero, Vector3.zero, new Vector3(0.1f, 0.004f, 0.1f), black);
                belt.holsters[i] = s;
            }
        }

        // ------------------------------------------------------------------ Week 13 UI: XR UI Canvas, panels, buttons
        static Sprite uiSprite;

        static GameObject XRCanvas(string name, Vector3 pos, Quaternion rot, Vector2 size, float scale)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size;
            rt.SetPositionAndRotation(pos, rot);
            rt.localScale = Vector3.one * scale;
            return go;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        static Image Panel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color c, bool outline)
        {
            if (uiSprite == null) uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            RectTransform rt = Rect(name, parent, aMin, aMax, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = uiSprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 0.25f;
            img.color = c;
            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = Sky;
                o.effectDistance = new Vector2(8f, -8f);
            }
            return img;
        }

        static TextMeshProUGUI Text(string name, Transform parent, string s, float size, Color c, TextAlignmentOptions align, bool bold, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 sizeDelta)
        {
            RectTransform rt = Rect(name, parent, aMin, aMax, pos, sizeDelta);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = s;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }

        static Button MakeButton(string name, Transform parent, string label, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, float fontSize, out TextMeshProUGUI text)
        {
            Image img = Panel(name, parent, aMin, aMax, pos, size, Color.white, false);
            var b = img.gameObject.AddComponent<Button>();
            ColorBlock cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = Sky;
            cb.pressedColor = new Color(0.3f, 0.85f, 0.4f);
            cb.selectedColor = Color.white;
            b.colors = cb;
            text = Text("Text (TMP)", img.transform, label, fontSize, Color.black, TextAlignmentOptions.Center, true, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return b;
        }

        static void Welcome(Transform spawn)
        {
            Vector3 fwd = Flat(spawn.forward);
            GameObject canvas = XRCanvas("WelcomeCanvas", spawn.position + fwd * 2.1f + Vector3.up * 1.55f, Quaternion.LookRotation(fwd), new Vector2(1150f, 800f), 0.0013f);
            Image bg = Panel("Background", canvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Navy, true);
            Text("Title", bg.transform, "Welcome to QuakeReady VR!", 64, Sky, TextAlignmentOptions.Center, true, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -70f), new Vector2(-60f, 100f));
            Text("Body", bg.transform,
                "An earthquake will hit your class on the 10th floor. Drop, Cover, Hold On, then get out!\n\n" +
                "•  Look around: turn your head\n" +
                "•  Walk: LEFT stick (or walk for real)  ·  Turn: RIGHT stick\n" +
                "•  Crouch: bend down for real (or press B)\n" +
                "•  GRIP: take things, hold a desk leg, work with your hands\n" +
                "•  TRIGGER: click buttons, flashlight on / off, spray the extinguisher\n" +
                "•  Menu button: pause    ·    A: skip the tutorial",
                34, Color.white, TextAlignmentOptions.TopLeft, false, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, -10f), new Vector2(-110f, -330f));
            TextMeshProUGUI label;
            Button close = MakeButton("CloseButton", bg.transform, "Got it!", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 85f), new Vector2(300f, 100f), 40, out label);
            UnityEventTools.AddBoolPersistentListener(close.onClick, canvas.SetActive, false);      // Week 13: On Click -> SetActive (unticked)
            log.Add("welcome panel");
        }

        static void Dialogue(QRVRRig rig, Transform spawn)
        {
            QRNPC lin = All<QRNPC>().FirstOrDefault(n => n.role == QRNPC.Role.Teacher);
            if (lin == null) { log.Add("no Mr. Lin"); return; }
            Transform npc = lin.transform;
            Vector3 toClass = Flat(spawn.position - npc.position);
            Vector3 side = Vector3.Cross(Vector3.up, toClass);
            Vector3 pos = npc.position + Vector3.up * 2.05f + side * 0.2f + toClass * 0.4f;
            GameObject canvas = XRCanvas("DialogueCanvas", pos, Quaternion.LookRotation(-toClass), new Vector2(1200f, 420f), 0.0012f);
            Image panel = Panel("DialoguePanel", canvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Navy, true);
            Image tag = Panel("SpeakerTag", panel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(220f, -50f), new Vector2(360f, 80f), Sky, false);
            TextMeshProUGUI speaker = Text("SpeakerText", tag.transform, "Mr. Lin", 36, Color.black, TextAlignmentOptions.Center, true, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            TextMeshProUGUI body = Text("DialogueText", panel.transform, "", 40, Color.white, TextAlignmentOptions.TopLeft, false, Vector2.zero, Vector2.one, new Vector2(0f, -30f), new Vector2(-80f, -200f));
            TextMeshProUGUI nextText;
            Button next = MakeButton("NextButton", panel.transform, "Next", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-170f, 60f), new Vector2(260f, 80f), 36, out nextText);
            TextMeshProUGUI talkText;
            Button talk = MakeButton("TalkButton", canvas.transform, "Talk to Mr. Lin", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(440f, 80f), 40, out talkText);

            var dm = canvas.AddComponent<DialogueManager>();
            dm.dialoguePanel = panel.gameObject;
            dm.speakerText = speaker;
            dm.dialogueText = body;
            dm.nextButtonText = nextText;
            dm.talkButton = talk.gameObject;
            dm.player = rig.head;
            dm.npc = npc;
            dm.npcAnimator = npc.GetComponentInChildren<Animator>();
            dm.interactionDistance = 3.2f;
            string[] say =
            {
                "Good morning! I'm Mr. Lin. Before class, let's practise what to do in an earthquake.",
                "Remember three words: DROP, COVER, HOLD ON.",
                "DROP: get down low. Bend your knees for real, or press B.",
                "COVER: crawl under a desk. HOLD ON: grab a desk leg with GRIP until the shaking stops.",
                "After the shaking: take the flashlight from my desk, use the stairs, never the elevator. Good luck!"
            };
            dm.lines = say.Select(s => new DialogueLine { speaker = "Mr. Lin", text = s }).ToArray();
            UnityEventTools.AddPersistentListener(next.onClick, dm.Next);
            UnityEventTools.AddPersistentListener(talk.onClick, dm.StartDialogue);
            log.Add("Mr. Lin dialogue");
        }
    }
}
#endif
