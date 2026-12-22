#if UNITY_EDITOR
// QRVRSetup.cs - the XR settings of IN309 Week 14, done by a click.
//   Tools > QuakeReady > VR - Set up Meta Quest 3   Android tab: OpenXR + Oculus Touch Controller Profile + Meta Quest Support,
//                                                   Player: Android 10 (API 29), IL2CPP, ARM64 (slides 3.2 - 3.4)
//   Tools > QuakeReady > VR - PC: XR Interaction Simulator   PC tab: OpenXR off (slide "Play on Desktop PC" 1.2);
//                                                   the simulator then starts by itself in Act 1 (QRVRRig)
//   Tools > QuakeReady > VR - PC: Quest Link        PC tab: OpenXR on, for a Quest 3 connected to the PC with a cable
// After the Quest set-up: Edit > Project Settings > XR Plug-in Management > Project Validation > Fix All (Android tab).
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace QuakeReady
{
    public static class QRVRSetup
    {
        const string Loader = "UnityEngine.XR.OpenXR.OpenXRLoader";

        [MenuItem("Tools/QuakeReady/VR - Set up Meta Quest 3 (Android, OpenXR)", false, 42)]
        public static void QuestMenu() { Debug.Log("[QuakeReady VR] " + Quest()); }

        [MenuItem("Tools/QuakeReady/VR - PC: XR Interaction Simulator (no headset)", false, 43)]
        public static void SimulatorMenu() { Debug.Log("[QuakeReady VR] " + PC(false)); }

        [MenuItem("Tools/QuakeReady/VR - PC: Quest Link (headset on this PC)", false, 44)]
        public static void LinkMenu() { Debug.Log("[QuakeReady VR] " + PC(true)); }

        static XRGeneralSettings Settings(BuildTargetGroup g)
        {
            XRGeneralSettingsPerBuildTarget all;
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out all);
            if (all == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/XR")) AssetDatabase.CreateFolder("Assets", "XR");
                all = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(all, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, all, true);
            }
            if (!all.HasSettingsForBuildTarget(g)) all.CreateDefaultSettingsForBuildTarget(g);
            if (!all.HasManagerSettingsForBuildTarget(g)) all.CreateDefaultManagerSettingsForBuildTarget(g);
            return all.SettingsForBuildTarget(g);
        }

        static string Features(BuildTargetGroup g, bool quest)
        {
            UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(g);
            OpenXRSettings s = OpenXRSettings.GetSettingsForBuildTargetGroup(g);
            if (s == null) return "no OpenXR settings for " + g;
            var on = new List<string>();
            foreach (OpenXRFeature f in s.GetFeatures())
            {
                if (f == null) continue;
                string n = f.GetType().Name;
                if (n == "OculusTouchControllerProfile" || (quest && n == "MetaQuestFeature")) { f.enabled = true; on.Add(n); }
            }
            EditorUtility.SetDirty(s);
            return on.Count > 0 ? string.Join(" + ", on) : "NONE found";
        }

        public static string Quest()
        {
            XRGeneralSettings gs = Settings(BuildTargetGroup.Android);
            gs.InitManagerOnStart = true;
            bool assigned = XRPackageMetadataStore.AssignLoader(gs.AssignedSettings, Loader, BuildTargetGroup.Android);
            string f = Features(BuildTargetGroup.Android, true);
            string player = "";
            try
            {
                PlayerSettings.productName = "QuakeReady VR";
                PlayerSettings.companyName = "IN309 Group 17";
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.in309.group17.quakereadyvr");
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.runInBackground = true;
                player = "API 29, IL2CPP, ARM64";
            }
            catch (System.Exception e) { player = "player settings: " + e.Message; }
            EditorUtility.SetDirty(gs);
            AssetDatabase.SaveAssets();
            return "Android: OpenXR " + (assigned ? "on" : "(was on)") + ", " + f + ", " + player;
        }

        // the game keeps running when another window has the focus (else Play mode stops while you look at another window)
        public static string RunInBackground()
        {
            PlayerSettings.runInBackground = true;
            Application.runInBackground = true;
            return "run in background: on";
        }

        public static string Simulator() { return PC(false); }
        public static string Link() { return PC(true); }

        public static string PC(bool link)
        {
            XRGeneralSettings gs = Settings(BuildTargetGroup.Standalone);
            gs.InitManagerOnStart = true;
            string r;
            if (link)
            {
                XRPackageMetadataStore.AssignLoader(gs.AssignedSettings, Loader, BuildTargetGroup.Standalone);
                r = "PC: OpenXR on (Quest Link), " + Features(BuildTargetGroup.Standalone, false);
            }
            else
            {
                XRPackageMetadataStore.RemoveLoader(gs.AssignedSettings, Loader, BuildTargetGroup.Standalone);
                r = "PC: OpenXR off, the XR Interaction Simulator starts by itself";
            }
            EditorUtility.SetDirty(gs);
            AssetDatabase.SaveAssets();
            return r;
        }
    }
}
#endif
