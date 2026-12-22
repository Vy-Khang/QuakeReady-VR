// QuakeReadyModels.cs - optional: replace the block people with Mixamo characters.
//   1. On mixamo.com pick a character and an animation ("Idle" and "Walking" are enough), download as  FBX for Unity (.fbx), With Skin.
//   2. Put the .fbx files into  Assets/QuakeReady/Models   (the file with the idle animation needs "idle" in its name).
//   3. Tools > QuakeReady > Models - Use Mixamo Characters in This Scene   (or build the scenes again: it is done automatically).
// Every FBX with a skinned character becomes one look; the people in the scene take turns using them.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using B = global::QuakeReadyBuilder;

namespace QuakeReady
{
    public static class QuakeReadyModels
    {
        public const string ModelsFolder = "Assets/QuakeReady/Models";
        const string ControllerPath = ModelsFolder + "/QR_Person.controller";
        const string Mark = "QuakeReadyModel2";        // written into the import settings of a file that has been set up

        [MenuItem("Tools/QuakeReady/Models - Use Mixamo Characters in This Scene", false, 40)]
        public static void ApplyMenu()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("QuakeReady", "Stop Play mode first.", "OK");
                return;
            }
            B.Init();
            int n = ApplyToOpenScene(true);
            if (n > 0) EditorUtility.DisplayDialog("QuakeReady", n + " people in this scene now use the Mixamo characters.\nSave the scene (Ctrl+S).", "OK");
        }

        // returns how many people were changed. Does nothing (and shows nothing when dialogs is false) if there are no models.
        public static int ApplyToOpenScene(bool dialogs)
        {
            if (!AssetDatabase.IsValidFolder(ModelsFolder))
            {
                if (dialogs)
                {
                    AssetDatabase.CreateFolder("Assets/QuakeReady", "Models");
                    EditorUtility.DisplayDialog("QuakeReady",
                        "Put your Mixamo .fbx files (FBX for Unity, With Skin) into\n\n  " + ModelsFolder + "\n\nthen use this menu again.\n" +
                        "Tip: one character with \"Idle\" and one FBX with \"Walking\" are enough.", "OK");
                }
                return 0;
            }

            var characters = new List<string>();
            AnimationClip idle = null, move = null, cover = null;
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.ToLowerInvariant().EndsWith(".fbx")) continue;
                    EditorUtility.DisplayProgressBar("QuakeReady", "Setting up " + Path.GetFileName(path) + " (Humanoid, Loop Time) ...", 0.5f);
                    AnimationClip clip = Configure(path);
                    string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (asset != null && asset.GetComponentInChildren<SkinnedMeshRenderer>(true) != null) characters.Add(path);
                    if (clip == null) continue;
                    bool isCover = file.Contains("cover") || file.Contains("crouch") || file.Contains("kneel");
                    bool isIdle = file.Contains("idle") || file.Contains("breath") || file.Contains("stand");
                    if (isCover) { if (cover == null) cover = clip; }
                    else if (isIdle) { if (idle == null) idle = clip; }
                    else if (move == null) move = clip;
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            if (characters.Count == 0)
            {
                if (dialogs)
                    EditorUtility.DisplayDialog("QuakeReady", "No character found in " + ModelsFolder + ".\nDownload from Mixamo as  FBX for Unity,  With Skin.", "OK");
                return 0;
            }
            RuntimeAnimatorController controller = MakeController(idle, move, cover);
            // The crowd: girls (the block person has long hair) and boys take turns with the characters that fit them.
            // (Amy and Lewis are kept for the people with those roles as long as there are others.)
            var girls = new List<string>();
            var boys = new List<string>();
            foreach (string path in characters)
            {
                string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (file.Contains("amy")) continue;
                bool she = false;
                foreach (string n in GirlNames) she |= file.Contains(n);
                (she ? girls : boys).Add(path);
            }
            if (girls.Count == 0) girls.AddRange(boys);
            if (boys.Count == 0) boys.AddRange(girls);
            if (girls.Count == 0)
            {
                girls.AddRange(characters);
                boys.AddRange(characters);
            }

            int count = 0, girlTurn = 0, boyTurn = 0;
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null || t.name != "Head" || t.parent == null) continue;
                    Transform person = t.parent;
                    if (person.Find("Leg_L") == null || person.Find("MixamoModel") != null) continue;
                    // the people with a name get the character that fits them when it is there; the others take turns
                    string pick = Named(person, characters);
                    if (pick == null)
                        pick = person.Find("Hair_Back") != null ? girls[girlTurn++ % girls.Count] : boys[boyTurn++ % boys.Count];
                    Dress(person, pick, controller);
                    count++;
                }
            }
            if (count > 0) EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            return count;
        }

        static readonly string[] GirlNames = { "megan", "kate", "sophie", "elizabeth", "jody", "louise", "martha", "regina", "shae", "stefani", "suzie", "jennifer", "olivia", "girl", "woman" };

        // Amy -> "Amy", the teacher Mr. Lin -> "Remy", Wei -> "Bryce", the janitor and the safety officer -> "Lewis"
        // (by the name of the FBX file); null: nobody special
        static string Named(Transform person, List<string> characters)
        {
            Transform root = person.parent;
            string want = null;
            if (person.name == "Mr_Lin") want = "remy";
            else if (person.name == "Safety_Officer") want = "lewis";
            if (root != null && root.GetComponent<QRAmy>() != null) want = "amy";
            QRSurvivor sv = root != null ? root.GetComponent<QRSurvivor>() : null;
            if (sv != null)
            {
                if (sv.who == QRSurvivor.Who.Amy) want = "amy";
                else if (sv.who == QRSurvivor.Who.Teacher) want = "remy";
                else if (sv.who == QRSurvivor.Who.Wei) want = "bryce";
                else if (sv.who == QRSurvivor.Who.Janitor) want = "lewis";
            }
            if (want == null) return null;
            foreach (string path in characters)
                if (Path.GetFileNameWithoutExtension(path).ToLowerInvariant().Contains(want)) return path;
            // no "Lewis": the janitor is a man too, so he looks like the teacher rather than like one of the girls
            if (want == "lewis")
                foreach (string path in characters)
                    if (Path.GetFileNameWithoutExtension(path).ToLowerInvariant().Contains("remy")) return path;
            return null;
        }

        static void Dress(Transform person, string path, RuntimeAnimatorController controller)
        {
            // hide the block body (the name label stays); remember the colour of its shirt
            Color shirt = Color.white;
            foreach (MeshRenderer r in person.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.gameObject.name == "Label") continue;
                r.enabled = false;
                if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("Shirt_")) shirt = r.sharedMaterial.color;
            }
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            model.name = "MixamoModel";
            model.transform.SetParent(person, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            FitHeight(model, 1.72f);
            // its own materials (plain, not shiny, never see-through), made from the pictures of the character
            string file = Path.GetFileNameWithoutExtension(path).Replace(" ", "_").Replace("@", "_");
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                    if (ms[i] != null) ms[i] = Skin(ms[i], file, shirt);
                r.sharedMaterials = ms;
            }
            // the block body is squashed while somebody sits; the character keeps its natural size (QRModelAnim does the same while the game runs)
            Vector3 fit = model.transform.localScale, squash = person.localScale;
            model.transform.localScale = new Vector3(fit.x / Mathf.Max(0.05f, squash.x), fit.y / Mathf.Max(0.05f, squash.y), fit.z / Mathf.Max(0.05f, squash.z));

            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            if (anim.avatar == null) anim.avatar = LoadSub<Avatar>(path);
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;                    // the scripts move the person, the clip only animates it
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // the object that really moves is the survivor / Amy root, one level above the body
            Transform mover = person;
            if (person.parent != null && (person.parent.GetComponent<QRSurvivor>() != null || person.parent.GetComponent<QRAmy>() != null)) mover = person.parent;
            var ma = mover.GetComponent<QRModelAnim>();
            if (ma == null) ma = mover.gameObject.AddComponent<QRModelAnim>();
            ma.animator = anim;
            ma.model = model.transform;
            ma.fit = fit;
        }

        static readonly HashSet<string> told = new HashSet<string>();

        // The colour picture of one part of a character, among the pictures that were taken out of its FBX.
        // Remy: Remy_Body_Diffuse, Remy_Hair_Diffuse ... (the word in the middle is in the name of the material);
        // the others: Ch42_1001_Diffuse (body and clothes) and Ch42_1002_Diffuse (hair).
        static Texture2D FindPicture(string folder, string part)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return null;
            var colour = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                if (n.Contains("diffuse") || n.Contains("albedo") || n.Contains("basecolor")) colour.Add(p);
            }
            if (colour.Count == 0) return null;
            colour.Sort();
            string low = part.ToLowerInvariant();
            string best = null;
            foreach (string p in colour)
            {
                string[] words = Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Split('_');
                for (int i = 1; i < words.Length; i++)
                {
                    string w = words[i];
                    if (w.Length < 3 || char.IsDigit(w[0]) || w == "diffuse" || w == "albedo" || w == "basecolor") continue;
                    if (low.Contains(w)) best = p;
                }
            }
            if (best == null) best = low.Contains("hair") && colour.Count > 1 ? colour[colour.Count - 1] : colour[0];
            return AssetDatabase.LoadAssetAtPath<Texture2D>(best);
        }

        // a Lit material with the picture of one part of a character (body, clothes, hair ...)
        static Material Skin(Material src, string file, Color shirt)
        {
            string part = src.name;
            foreach (char c in Path.GetInvalidFileNameChars()) part = part.Replace(c, '_');
            string name = "QR_" + file + "_" + part.Replace(" ", "_");
            // a character whose top is a part of its own (Remy) wears the colour of the shirt of the block person: not everybody looks the same
            bool top = part.ToLowerInvariant().Contains("top");
            if (top) name += "_" + ColorUtility.ToHtmlStringRGB(shirt);
            Texture tex = src.mainTexture;
            if (tex == null && src.HasProperty("_BaseMap")) tex = src.GetTexture("_BaseMap");
            if (tex == null && src.HasProperty("_MainTex")) tex = src.GetTexture("_MainTex");
            if (tex == null) tex = FindPicture(ModelsFolder + "/Textures_" + file, part);
            Color col = Color.white;
            if (tex == null)
            {
                if (src.HasProperty("_BaseColor")) col = src.GetColor("_BaseColor");
                else if (src.HasProperty("_Color")) col = src.GetColor("_Color");
                col.a = 1f;
            }
            if (top) col = Color.Lerp(Color.white, shirt, 0.65f);
            Material m = B.Mat(name, col, 0.12f);
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                m.mainTexture = tex;
            }
            // hair and lashes are flat cards with holes: cut out, seen from both sides
            string low = part.ToLowerInvariant();
            bool seeThrough = src.HasProperty("_Surface") && src.GetFloat("_Surface") > 0.5f;
            bool cut = tex != null && (low.Contains("hair") || low.Contains("lash") || low.Contains("brow") || seeThrough)
                && UnityEngine.Experimental.Rendering.GraphicsFormatUtility.HasAlphaChannel(tex.graphicsFormat);
            if (m.HasProperty("_AlphaClip"))
            {
                m.SetFloat("_AlphaClip", cut ? 1f : 0f);
                m.SetFloat("_Cutoff", 0.35f);
                if (cut) m.EnableKeyword("_ALPHATEST_ON");
                else m.DisableKeyword("_ALPHATEST_ON");
                if (m.HasProperty("_Cull")) m.SetFloat("_Cull", cut ? 0f : 2f);
                m.renderQueue = cut ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : -1;
            }
            // lashes whose picture has no holes would be dark flaps over the eyes: they are left out
            if (low.Contains("lash") && !cut && m.HasProperty("_AlphaClip"))
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                Color clear = Color.white;
                clear.a = 0f;
                m.color = clear;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", clear);
            }
            EditorUtility.SetDirty(m);
            if (told.Add(name))
                Debug.Log("[QuakeReady] Mixamo character part " + name + ": picture " + (tex != null ? tex.name : "none") + (cut ? " (cut out)" : "") + ", was " + src.shader.name);
            return m;
        }

        static T LoadSub<T>(string path) where T : Object
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is T && !o.name.StartsWith("__preview__")) return (T)o;
            return null;
        }

        // Rig = Humanoid (Create From This Model), Loop Time, Bake Y into pose
        static AnimationClip Configure(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) return null;
            string mark = imp.userData ?? "";
            if (!mark.Contains(Mark))
            {
                // A Mixamo FBX carries its pictures (skin, clothes) inside the file. Unity only uses them after they
                // have been taken out into the project; without this the character is plain white.
                string texFolder = "Textures_" + Path.GetFileNameWithoutExtension(path).Replace(" ", "_").Replace("@", "_");
                if (!AssetDatabase.IsValidFolder(ModelsFolder + "/" + texFolder)) AssetDatabase.CreateFolder(ModelsFolder, texFolder);
                try
                {
                    imp.ExtractTextures(ModelsFolder + "/" + texFolder);
                    AssetDatabase.Refresh();
                }
                catch (System.Exception e) { Debug.LogWarning("[QuakeReady] Could not take the pictures out of " + path + ": " + e.Message); }
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = true;
                imp.SaveAndReimport();

                ModelImporterClipAnimation[] clips = imp.defaultClipAnimations;
                foreach (ModelImporterClipAnimation c in clips)
                {
                    c.loopTime = true;
                    c.lockRootHeightY = true;
                    c.keepOriginalPositionY = true;
                    c.lockRootRotation = true;
                    c.keepOriginalOrientation = true;
                }
                imp.clipAnimations = clips;
                imp.userData = Mark;
                imp.SaveAndReimport();
            }
            return LoadSub<AnimationClip>(path);
        }

        // Idle <-> Walk, switched by the float parameter "Speed" (set by QRModelAnim)
        static RuntimeAnimatorController MakeController(AnimationClip idle, AnimationClip move, AnimationClip cover)
        {
            // rebuilt in place: the scenes saved earlier keep pointing at the same asset
            var ac = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath);
            if (ac == null) ac = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var sm = ac.layers[0].stateMachine;
            foreach (var old in sm.states) sm.RemoveState(old.state);
            foreach (var old in sm.anyStateTransitions) sm.RemoveAnyStateTransition(old);
            while (ac.parameters.Length > 0) ac.RemoveParameter(0);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var sIdle = sm.AddState("Idle");
            sIdle.motion = idle != null ? idle : move;
            if (idle == null) sIdle.speed = 0f;              // no idle clip: stand still in the first frame of the walk
            sm.defaultState = sIdle;
            if (move != null)
            {
                var sMove = sm.AddState("Walk");
                sMove.motion = move;
                var go = sIdle.AddTransition(sMove);
                go.hasExitTime = false;
                go.duration = 0.15f;
                go.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Greater, 0.3f, "Speed");
                var stop = sMove.AddTransition(sIdle);
                stop.hasExitTime = false;
                stop.duration = 0.2f;
                stop.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Less, 0.3f, "Speed");
            }
            // taking cover in an earthquake: a low crouch (the hands go over the head by IK, see QRCoverPose)
            ac.AddParameter("Cover", AnimatorControllerParameterType.Bool);
            if (cover != null)
            {
                var sCover = sm.AddState("Cover");
                sCover.motion = cover;
                var down = sm.AddAnyStateTransition(sCover);
                down.hasExitTime = false;
                down.duration = 0.25f;
                down.canTransitionToSelf = false;
                down.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, "Cover");
                var up = sCover.AddTransition(sIdle);
                up.hasExitTime = false;
                up.duration = 0.3f;
                up.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0f, "Cover");
            }
            UnityEditor.Animations.AnimatorControllerLayer[] layers = ac.layers;
            layers[0].iKPass = true;
            ac.layers = layers;
            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
            return ac;
        }

        // Mixamo models are about 1.8 m tall; only rescale when the FBX came in with the wrong units
        static void FitHeight(GameObject model, float height)
        {
            var rs = model.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            // the block person may be squashed (sitting): measure the model as if its parent had scale 1
            Transform parent = model.transform.parent;
            float h = b.size.y / Mathf.Max(0.01f, Mathf.Abs(parent != null ? parent.lossyScale.y : 1f));
            if (h > 0.01f && (h < 1.0f || h > 2.6f)) model.transform.localScale *= height / h;
        }
    }
}
#endif
