using UnityEngine;
using UnityEngine.SceneManagement;

namespace QuakeReady
{
    // Better picture in every QuakeReady scene, with no setup in the editor:
    //   - post-processing on the main camera: bloom (lamps, fire and spells glow), tone mapping, stronger colours, vignette
    //   - anti-aliasing
    //   - soft shadows from the main lamps and the flashlight in the school
    // Everything goes through reflection, so these scripts also compile in a project without URP (then nothing happens).
    public static class QRLook
    {
        const string VolumeName = "QR_Look_Volume";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Apply(SceneManager.GetActiveScene());
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode) { Apply(scene); }

        static void Apply(Scene scene)
        {
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.name)) return;
            if (!scene.name.StartsWith("QuakeReady") || scene.name == QRFlow.Tour) return;
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                    if (roots[i].name == VolumeName) return;      // already done

                bool world = scene.name == QRFlow.Isekai;
                bool menu = scene.name == QRFlow.Menu;
                SetupCamera(Camera.main);
                if (world) SetupVolume(0.85f, 0.85f, 0.72f, 0.1f, 14f, 22f, 0.22f);
                else if (menu) SetupVolume(0.4f, 0.9f, 0.6f, 0f, 8f, 8f, 0.25f);
                else
                {
                    SetupVolume(0.5f, 0.9f, 0.62f, 0.15f, 12f, 10f, 0.3f);
                    SoftShadows(roots);
                }
            }
            catch (System.Exception e)
            {
                Debug.Log("[QuakeReady] The extra graphics settings were not applied (this is fine): " + e.Message);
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

        // sets a public property or field by name (an int is turned into the right enum)
        static void SetMember(object target, string name, object value)
        {
            if (target == null) return;
            try
            {
                System.Type type = target.GetType();
                System.Reflection.PropertyInfo p = type.GetProperty(name);
                if (p != null && p.CanWrite)
                {
                    p.SetValue(target, p.PropertyType.IsEnum ? System.Enum.ToObject(p.PropertyType, System.Convert.ToInt32(value)) : value, null);
                    return;
                }
                System.Reflection.FieldInfo f = type.GetField(name);
                if (f != null) f.SetValue(target, f.FieldType.IsEnum ? System.Enum.ToObject(f.FieldType, System.Convert.ToInt32(value)) : value);
            }
            catch (System.Exception)
            {
                // this setting does not exist in this version: skip it
            }
        }

        static void SetupCamera(Camera cam)
        {
            if (cam == null) return;
            cam.allowHDR = true;
            System.Type dataType = FindType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData");
            if (dataType == null) return;
            Component data = cam.GetComponent(dataType);
            if (data == null) data = cam.gameObject.AddComponent(dataType);
            SetMember(data, "renderPostProcessing", true);
            SetMember(data, "antialiasing", 2);        // SMAA
            SetMember(data, "dithering", true);
        }

        // one setting of a post-processing effect, for example Bloom.intensity
        static void SetParam(object effect, string field, object value)
        {
            if (effect == null) return;
            try
            {
                System.Reflection.FieldInfo f = effect.GetType().GetField(field);
                if (f == null) return;
                object param = f.GetValue(effect);
                if (param == null) return;
                System.Reflection.MethodInfo m = param.GetType().GetMethod("Override");
                if (m == null) return;
                System.Type t = m.GetParameters()[0].ParameterType;
                object v = value;
                if (t.IsEnum) v = System.Enum.ToObject(t, System.Convert.ToInt32(value));
                else if (t == typeof(float)) v = System.Convert.ToSingle(value);
                m.Invoke(param, new object[] { v });
            }
            catch (System.Exception)
            {
                // this setting does not exist in this version: skip it
            }
        }

        static object AddEffect(ScriptableObject profile, string typeName)
        {
            System.Type t = FindType(typeName);
            if (t == null) return null;
            System.Reflection.MethodInfo add = profile.GetType().GetMethod("Add", new[] { typeof(System.Type), typeof(bool) });
            return add != null ? add.Invoke(profile, new object[] { t, false }) : null;
        }

        static void SetupVolume(float bloom, float threshold, float scatter, float exposure, float contrast, float saturation, float vignette)
        {
            System.Type volumeType = FindType("UnityEngine.Rendering.Volume");
            System.Type profileType = FindType("UnityEngine.Rendering.VolumeProfile");
            if (volumeType == null || profileType == null) return;

            var go = new GameObject(VolumeName);
            Component volume = go.AddComponent(volumeType);
            ScriptableObject profile = ScriptableObject.CreateInstance(profileType);
            profile.name = "QR_Look_Profile";
            SetMember(volume, "isGlobal", true);
            SetMember(volume, "priority", 50f);
            SetMember(volume, "sharedProfile", profile);

            const string ns = "UnityEngine.Rendering.Universal.";
            object fx = AddEffect(profile, ns + "Bloom");
            SetParam(fx, "threshold", threshold);
            SetParam(fx, "intensity", bloom);
            SetParam(fx, "scatter", scatter);

            fx = AddEffect(profile, ns + "Tonemapping");
            SetParam(fx, "mode", 1);                   // Neutral: keeps the colours, tames the brightest parts

            fx = AddEffect(profile, ns + "ColorAdjustments");
            SetParam(fx, "postExposure", exposure);
            SetParam(fx, "contrast", contrast);
            SetParam(fx, "saturation", saturation);

            fx = AddEffect(profile, ns + "Vignette");
            SetParam(fx, "intensity", vignette);
            SetParam(fx, "smoothness", 0.45f);
        }

        // real shadows make box furniture look much more solid
        static void SoftShadows(GameObject[] roots)
        {
            int on = 0, off = 0;
            for (int r = 0; r < roots.Length; r++)
            {
                Light[] lights = roots[r].GetComponentsInChildren<Light>(true);
                for (int i = 0; i < lights.Length; i++)
                {
                    Light l = lights[i];
                    if (l.type == LightType.Spot)
                    {
                        l.shadows = LightShadows.Soft;
                        l.shadowStrength = 0.8f;
                        continue;
                    }
                    if (l.type != LightType.Point || l.range < 6f) continue;
                    bool lit = l.enabled && l.gameObject.activeInHierarchy;
                    if (lit && on < 4) on++;
                    else if (!lit && off < 3) off++;
                    else continue;
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.7f;
                }
            }
        }
    }
}
