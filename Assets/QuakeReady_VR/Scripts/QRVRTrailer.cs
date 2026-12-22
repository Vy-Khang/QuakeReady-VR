#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace QuakeReady
{
    // Editor only: films the footage of the 30-second highlight video. Started by the file ClaudeJobs/trailer.flag
    // (its text: the shots to film, or "all") when the VR scene enters play mode.
    // The head and both hands are moved by this script (their tracking is switched off). Game time runs at exactly
    // 30 frames a second (Time.captureFramerate), and a second camera at the head renders 2560x1440, which is shrunk
    // to 1280x720 and saved as JPEG: ClaudeJobs/trailer/<shot>.mjpeg (the frames one after another) + trailer.txt.
    public class QRVRTrailer : MonoBehaviour
    {
        static string Dir { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../ClaudeJobs")); } }
        static string Flag { get { return Path.Combine(Dir, "trailer.flag"); } }
        static string Out { get { return Path.Combine(Dir, "trailer"); } }

        const int W = 1280, H = 720, Fps = 30;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!File.Exists(Flag)) return;
            string what = File.ReadAllText(Flag).Trim();
            File.Delete(Flag);
            var t = new GameObject("QRVR_Trailer").AddComponent<QRVRTrailer>();
            t.wanted = what.Length == 0 ? "all" : what;
        }

        string wanted = "all";
        readonly List<string> lines = new List<string>();
        QRVRRig rig;
        Transform head;
        readonly Transform[] hand = new Transform[2];
        XRInteractionManager mgr;
        Camera cap;
        RenderTexture big, small;
        Texture2D tex;
        FileStream rec;
        string recName = "";
        int recFrames;

        Vector3 headLocal0;          // where the simulator held the head: kept, only the rotation is set
        float yaw, pitch, shake, eyeDrop;

        static readonly Vector3 RestPos = new Vector3(0.17f, -0.17f, 0.42f);
        static readonly Vector3 RestEuler = new Vector3(0f, -6f, 38f);
        static readonly Vector3 LowPos = new Vector3(0.22f, -0.55f, 0.25f);

        // ------------------------------------------------------------ log
        void Log(string s) { lines.Add(Time.frameCount + "  " + s); Save(); }
        void Save() { try { Directory.CreateDirectory(Out); File.WriteAllLines(Path.Combine(Out, "trailer.txt"), lines); } catch (System.Exception) { } }

        static T Find<T>() where T : Object { return Object.FindAnyObjectByType<T>(FindObjectsInactive.Include); }

        static T Find<T>(System.Predicate<T> p) where T : Object
        {
            foreach (T t in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p(t)) return t;
            return null;
        }

        static void CallPrivate(object o, string method, params object[] args)
        {
            MethodInfo m = o.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (m != null) m.Invoke(o, args);
        }

        static float S(float a, float b, float t) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t)); }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // the film must not stop when the game was paused (Esc / the Menu button)
        void Unpause()
        {
            if (Time.timeScale > 0f) return;
            QRGame g = QRGame.Instance;
            if (g != null) g.TogglePause();
            Time.timeScale = 1f;
            Log("(the game was paused: went on)");
        }

        // ------------------------------------------------------------ the camera and the frames
        void MakeCamera()
        {
            Camera main = head.GetComponent<Camera>();
            var go = new GameObject("QRVR_TrailerCamera");
            go.transform.SetParent(head, false);
            cap = go.AddComponent<Camera>();
            if (main != null) cap.CopyFrom(main);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            cap.stereoTargetEye = StereoTargetEyeMask.None;
            cap.fieldOfView = 62f;
            cap.nearClipPlane = 0.03f;
            cap.cullingMask &= ~(1 << 31);                 // the far rays of the hands are put on layer 31
            big = new RenderTexture(W * 2, H * 2, 24, RenderTextureFormat.ARGB32);
            big.Create();
            small = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32);
            small.Create();
            cap.targetTexture = big;
            if (main != null) { cap.depth = main.depth - 1f; CopyUrp(main, cap); }
            tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        }

        // URP keeps post-processing and anti-aliasing in its own component: copy them (no URP using needed)
        static void CopyUrp(Camera from, Camera to)
        {
            Component src = null;
            foreach (Component c in from.GetComponents<Component>()) if (c != null && c.GetType().Name == "UniversalAdditionalCameraData") src = c;
            if (src == null) return;
            Component dst = to.GetComponent(src.GetType());
            if (dst == null) dst = to.gameObject.AddComponent(src.GetType());
            if (dst == null) return;
            foreach (string n in new[] { "renderPostProcessing", "antialiasing", "antialiasingQuality", "renderShadows", "stopNaN", "dithering", "volumeLayerMask" })
            {
                PropertyInfo p = src.GetType().GetProperty(n);
                if (p == null || !p.CanRead || !p.CanWrite) continue;
                try { p.SetValue(dst, p.GetValue(src, null), null); } catch (System.Exception) { }
            }
        }

        IEnumerator Grab()
        {
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                if (rec == null) continue;
                Graphics.Blit(big, small);
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = small;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
                tex.Apply(false);
                RenderTexture.active = prev;
                byte[] jpg = tex.EncodeToJPG(92);
                rec.Write(jpg, 0, jpg.Length);
                recFrames++;
            }
        }

        bool Want(string shot) { return wanted == "all" || wanted.Contains(shot); }

        void Roll(string shot)
        {
            Cut();
            if (!Want(shot)) return;
            Directory.CreateDirectory(Out);
            rec = new FileStream(Path.Combine(Out, shot + ".mjpeg"), FileMode.Create, FileAccess.Write);
            recName = shot;
            recFrames = 0;
            Log("roll " + shot);
        }

        void Cut()
        {
            if (rec == null) return;
            rec.Flush();
            rec.Dispose();
            rec = null;
            Log("cut " + recName + ": " + recFrames + " frames");
        }

        delegate void Anim(float t);

        // 'seconds' of game time, one call of 'a' per frame (t = 0, 1/30, 2/30 ...)
        IEnumerator Play(float seconds, Anim a)
        {
            int n = Mathf.RoundToInt(seconds * Fps);
            for (int i = 0; i < n; i++)
            {
                Unpause();
                a(i / (float)Fps);
                yield return null;
            }
        }

        IEnumerator Wait(float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds * Fps));
            for (int i = 0; i < n; i++) { Unpause(); ApplyHead(0f); yield return null; }
        }

        // ------------------------------------------------------------ the head
        Vector2 AimAt(Vector3 target)
        {
            Vector3 d = target - head.position;
            float y = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float p = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            return new Vector2(y, p);
        }

        void Look(Vector3 target) { Vector2 a = AimAt(target); yaw = a.x; pitch = a.y; }

        Quaternion View { get { return Quaternion.Euler(pitch, yaw, 0f); } }

        void ApplyHead(float t)
        {
            float y = yaw, p = pitch, r = 0f;
            if (shake > 0f)
            {
                y += (Mathf.PerlinNoise(t * 6.5f, 0.3f) - 0.5f) * 2f * shake;
                p += (Mathf.PerlinNoise(0.7f, t * 7.3f) - 0.5f) * 2f * shake;
                r = (Mathf.PerlinNoise(t * 5.1f, 4.2f) - 0.5f) * 1.4f * shake;
            }
            head.localPosition = headLocal0 + Vector3.down * eyeDrop;
            head.localRotation = Quaternion.Inverse(head.parent.rotation) * Quaternion.Euler(p, y, r);
        }

        // put the feet at 'pos' (the view keeps where it looks)
        void Stand(Vector3 pos)
        {
            QRPlayer.Instance.Teleport(pos, Quaternion.Euler(0f, head.eulerAngles.y, 0f));
        }

        // ------------------------------------------------------------ the hands
        // a pose in front of the eyes ('local' in the head's space, for the right hand; mirrored for the left)
        Pose Rest(int h, Vector3 local, Vector3 euler)
        {
            float s = h == 1 ? 1f : -1f;
            Quaternion v = View;
            Vector3 p = head.position + v * new Vector3(local.x * s, local.y, local.z);
            return new Pose(p, v * Quaternion.Euler(euler.x, euler.y * s, euler.z * s));
        }

        Pose Rest(int h, float t) { return Rest(h, Sway(h, t, RestPos), RestEuler); }

        static Vector3 Sway(int h, float t, Vector3 p)
        {
            return p + new Vector3(Mathf.Sin(t * 1.3f + h * 2f) * 0.006f, Mathf.Sin(t * 1.9f + h) * 0.008f, 0f);
        }

        // a pose that puts the palm at 'palm', the fingers along 'forward'
        Pose At(int h, Vector3 palm, Vector3 forward, Vector3 up)
        {
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            Quaternion r = Quaternion.LookRotation(forward, up);
            Vector3 off = hand[h].InverseTransformPoint(rig.hands[h].Palm);
            return new Pose(palm - r * off, r);
        }

        void Put(int h, Pose p) { hand[h].SetPositionAndRotation(p.position, p.rotation); }

        static Pose Mix(Pose a, Pose b, float k)
        {
            return new Pose(Vector3.Lerp(a.position, b.position, k), Quaternion.Slerp(a.rotation, b.rotation, k));
        }

        void Fingers(int h, float grip, float trigger) { rig.testGrip[h] = Mathf.Clamp01(grip); rig.testTrigger[h] = Mathf.Clamp01(trigger); }

        void HideRays()
        {
            int n = 0;
            for (int i = 0; i < 2; i++)
                if (rig.controllers[i] != null)
                    foreach (LineRenderer lr in rig.controllers[i].GetComponentsInChildren<LineRenderer>(true))
                    {
                        if (lr.GetComponent<Collider>() == null) lr.gameObject.layer = 31;
                        n++;
                    }
            Log("far rays hidden: " + n);
        }

        // ------------------------------------------------------------ the film
        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(2.5f);
            rig = QRVRRig.Instance;
            if (rig == null || rig.head == null || rig.controllers[0] == null || rig.controllers[1] == null) { Log("no VR rig"); Finish(); yield break; }
            head = rig.head;
            hand[0] = rig.controllers[0];
            hand[1] = rig.controllers[1];
            foreach (Transform tr in new[] { head, hand[0], hand[1] })
                foreach (Behaviour b in tr.GetComponents<Behaviour>()) if (b.GetType().Name.Contains("TrackedPoseDriver")) b.enabled = false;
            headLocal0 = head.localPosition;
            mgr = Find<XRInteractionManager>();
            HideRays();
            MakeCamera();
            Fingers(0, 0f, 0f);
            Fingers(1, 0f, 0f);
            Vector3 f = Flat(head.forward);
            if (f.sqrMagnitude < 0.001f) f = Vector3.forward;
            yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            pitch = 0f;
            ApplyHead(0f);
            Log("wanted: " + wanted + ", head " + head.position.ToString("F2") + " feet " + QRPlayer.Instance.transform.position.ToString("F2") + " local " + headLocal0.ToString("F2"));
            Time.captureFramerate = Fps;
            StartCoroutine(Grab());
            yield return Wait(0.3f);

            yield return Step("hands", ShotHands());
            yield return Step("talk", ShotTalk());
            yield return Step("quake", ShotQuake());
            yield return Step("flash", ShotFlash());
            yield return Step("fire", ShotFire());
            yield return Step("lever", ShotLever());
            yield return Step("valve", ShotValve());
            yield return Step("door", ShotDoor());
            Finish();
        }

        IEnumerator Step(string name, IEnumerator shot)
        {
            Log("---- " + name);
            yield return shot;
            Cut();
            Fingers(0, 0f, 0f);
            Fingers(1, 0f, 0f);
            shake = 0f;
        }

        // 1. the classroom: the hands come up, make fists, open, the right hand points
        IEnumerator ShotHands()
        {
            GameObject w = GameObject.Find("WelcomeCanvas");
            if (w != null) w.SetActive(false);
            float y0 = yaw;
            pitch = 7f;
            yaw = y0 - 16f;
            ApplyHead(0f);
            Put(0, Rest(0, LowPos, RestEuler));
            Put(1, Rest(1, LowPos, RestEuler));
            yield return Wait(0.2f);
            Roll("hands");
            yield return Play(4.8f, t =>
            {
                yaw = y0 - 16f + 28f * S(0f, 4.8f, t);
                pitch = 7f;
                ApplyHead(t);
                for (int h = 0; h < 2; h++)
                {
                    float rise = S(0.15f + 0.2f * (1 - h), 1.0f + 0.2f * (1 - h), t);
                    Pose low = Rest(h, LowPos, RestEuler);
                    Vector3 e = RestEuler + new Vector3(0f, 0f, -26f * S(1.0f, 1.8f, t) * (1f - S(3.4f, 4.0f, t)));   // palms turn in, then down again
                    Put(h, Mix(low, Rest(h, Sway(h, t, RestPos), e), rise));
                }
                float fist1 = S(1.3f, 1.6f, t) * (1f - S(2.3f, 2.6f, t));
                float fist0 = S(1.6f, 1.9f, t) * (1f - S(2.6f, 2.9f, t));
                float point = S(3.1f, 3.4f, t);
                Fingers(1, Mathf.Max(fist1, point), fist1);     // pointing: middle, ring, pinky curled (GRIP), index straight
                Fingers(0, fist0, fist0);
            });
        }

        // 2. Mr. Lin (Week 13 dialogue): point at "Talk to Mr. Lin", the dialogue opens and types
        IEnumerator ShotTalk()
        {
            var dm = Find<DialogueManager>();
            if (dm == null || dm.npc == null) { Log("no Mr. Lin"); yield break; }
            Vector3 away = Flat(dm.transform.position - dm.npc.position);
            if (away.sqrMagnitude < 0.01f) away = Flat(QRPlayer.Instance.transform.position - dm.npc.position);
            Stand(dm.npc.position + away.normalized * 2.0f + Vector3.up * 0.05f);
            Vector3 face = dm.npc.position + Vector3.up * 1.5f;
            Vector3 panel = dm.dialoguePanel != null ? dm.dialoguePanel.transform.position : face + Vector3.up * 0.8f;
            Vector3 button = dm.talkButton != null ? dm.talkButton.transform.position : face;
            Look(Vector3.Lerp(face, panel, 0.5f));
            yield return Wait(0.5f);
            Log("talk button " + (dm.talkButton != null && dm.talkButton.activeInHierarchy) + ", npc " + dm.npc.position.ToString("F2"));
            Vector2 a0 = AimAt(Vector3.Lerp(face, button, 0.6f)), a1 = AimAt(Vector3.Lerp(face, panel, 0.55f));
            bool started = false;
            Roll("talk");
            yield return Play(4.4f, t =>
            {
                float k = S(0.9f, 1.8f, t);
                yaw = Mathf.LerpAngle(a0.x, a1.x, k) + Mathf.Sin(t * 0.7f) * 1.2f;
                pitch = Mathf.Lerp(a0.y, a1.y, k);
                ApplyHead(t);
                Vector3 hp = head.position + View * new Vector3(0.12f, -0.12f, 0.40f);
                Vector3 toButton = button - hp;
                float poke = S(0.75f, 0.95f, t) * (1f - S(1.0f, 1.3f, t));
                Pose pointing = new Pose(hp + toButton.normalized * (0.08f * poke), Quaternion.LookRotation(toButton, Vector3.up) * Quaternion.Euler(0f, 0f, 20f));
                Pose rest = Rest(1, t);
                Put(1, Mix(Mix(Rest(1, LowPos, RestEuler), pointing, S(0.1f, 0.7f, t)), rest, S(1.6f, 2.4f, t)));
                Fingers(1, S(0.1f, 0.5f, t) * (1f - S(1.6f, 2.2f, t)), 0f);
                Put(0, Mix(Rest(0, LowPos, RestEuler), Rest(0, t), S(1.8f, 2.6f, t)));
                if (!started && t >= 0.95f) { started = true; dm.StartDialogue(); }
            });
            Log("dialogue active " + dm.IsActive);
            if (dm.IsActive) dm.CloseDialogue();
        }

        // 3. the earthquake: alarm, shaking, down under the desk, the right hand holds a desk leg
        IEnumerator ShotQuake()
        {
            QRGame g = QRGame.Instance;
            QRVRCoverHold desk = Find<QRVRCoverHold>(c => c.name == "Desk");
            if (desk == null || desk.legs == null || desk.legs.Length == 0) { Log("no desk"); yield break; }
            float floor = QRPlayer.Instance.transform.position.y;
            Bounds b = QRVRWork.Measure(desk);
            Vector3 c = new Vector3(b.center.x, floor, b.center.z);
            Vector3 d = Flat(QRPlayer.Instance.transform.position - c);
            if (d.sqrMagnitude < 0.04f) d = Flat(-desk.transform.forward);
            d.Normalize();
            float ext = Mathf.Max(b.extents.x, b.extents.z);
            Vector3 start = c + d * (ext + 0.55f), under = c + d * 0.05f;
            Vector3 fwd = -d, right = Vector3.Cross(Vector3.up, fwd);
            Transform leg = null;
            float best = -99f;
            foreach (Transform l in desk.legs)
            {
                if (l == null) continue;
                Vector3 o = l.position - c;
                float sc = Vector3.Dot(o, fwd) + 0.6f * Vector3.Dot(o, right);
                if (sc > best) { best = sc; leg = l; }
            }
            Stand(start);
            Look(new Vector3(c.x, b.max.y, c.z));
            yield return Wait(0.4f);
            float eye0 = head.position.y - floor;
            float gy = Mathf.Clamp(leg.position.y, floor + 0.3f, b.max.y - 0.15f);
            Vector3 legAxis = new Vector3(leg.position.x, gy, leg.position.z);
            Vector2 a0 = AimAt(new Vector3(c.x, b.max.y, c.z));
            Log("desk " + c.ToString("F2") + " size " + b.size.ToString("F2") + " leg " + leg.position.ToString("F2") + " eye " + eye0.ToString("F2"));
            bool alarm = false, quake = false;
            Roll("quake");
            yield return Play(5.4f, t =>
            {
                if (!alarm) { alarm = true; CallPrivate(g, "Enter", QRGame.Phase.Alarm); }
                if (!quake && t >= 0.9f) { quake = true; CallPrivate(g, "Enter", QRGame.Phase.Quake); }
                shake = quake ? Mathf.Lerp(0.5f, 1.7f, S(0.9f, 1.6f, t)) : 0f;
                float down = S(1.3f, 2.3f, t);
                eyeDrop = Mathf.Max(0f, eye0 - 0.58f) * down;
                Stand(Vector3.Lerp(start, under, down));
                Vector2 a1 = AimAt(Vector3.Lerp(c + fwd * 0.9f + Vector3.up * 0.35f, legAxis, 0.55f));
                yaw = Mathf.LerpAngle(a0.x, a1.x, down);
                pitch = Mathf.Lerp(a0.y, a1.y, down);
                ApplyHead(t);
                Vector3 toMe = Flat(head.position - legAxis).normalized;
                Pose holdLeg = At(1, legAxis + toMe * 0.035f, Flat(legAxis - head.position), Vector3.up);
                Put(1, Mix(Rest(1, t), holdLeg, S(2.4f, 3.0f, t)));
                Fingers(1, S(2.9f, 3.1f, t), S(2.9f, 3.1f, t));
                Put(0, Rest(0, Sway(0, t, RestPos + new Vector3(0.02f, 0.03f * down, 0f)), RestEuler));
            });
            Log("holding cover " + QRPlayer.vrHoldingCover + ", crouching " + QRPlayer.Instance.IsCrouching);
            Fingers(1, 0f, 0f);
            shake = 0f;
            CallPrivate(g, "Enter", QRGame.Phase.Evacuate);
            QRPlayer.Instance.stayDown = false;
            QRPlayer.Instance.vrCrouchButton = false;
            eyeDrop = 0f;
            Stand(start);
            yield return Wait(0.4f);
        }

        // 4. after the quake (power off): take the flashlight from the teacher's desk, it lights the way
        IEnumerator ShotFlash()
        {
            var fl = Find<QRVRFlashlight>();
            if (fl == null) { Log("no flashlight"); yield break; }
            var grab = fl.GetComponent<XRGrabInteractable>();
            Vector3 p = fl.transform.position;
            float floor = QRPlayer.Instance.transform.position.y;
            Vector3 toMe = Flat(QRPlayer.Instance.transform.position - p);
            if (toMe.sqrMagnitude < 0.01f) toMe = Vector3.back;
            Stand(new Vector3(p.x, floor, p.z) + toMe.normalized * 0.75f);
            Look(p);
            yield return Wait(0.4f);
            Vector2 a0 = AimAt(p), a1 = new Vector2(a0.x + 35f, 4f);
            bool taken = false;
            Roll("flash");
            yield return Play(3.4f, t =>
            {
                float k = S(1.2f, 2.8f, t);
                yaw = Mathf.LerpAngle(a0.x, a1.x, k);
                pitch = Mathf.Lerp(a0.y, a1.y, k);
                ApplyHead(t);
                Pose take = At(1, p + Vector3.up * 0.035f, Flat(p - head.position), Vector3.up);
                Pose aimPose = new Pose(head.position + View * new Vector3(0.15f, -0.14f, 0.42f), View * Quaternion.Euler(-4f, -4f, 0f));
                Pose r = taken ? Mix(take, aimPose, S(0.8f, 1.6f, t)) : Mix(Rest(1, t), take, S(0.1f, 0.65f, t));
                Put(1, r);
                Fingers(1, S(0.55f, 0.7f, t), 0f);
                Put(0, Rest(0, t));
                if (!taken && t >= 0.7f && grab != null && mgr != null)
                {
                    taken = true;
                    mgr.SelectEnter((IXRSelectInteractor)rig.interactors[1], (IXRSelectInteractable)grab);
                }
            });
            Log("flashlight held " + (grab != null && grab.isSelected) + ", lamp " + (fl.lamp != null && fl.lamp.enabled));
            if (grab != null && grab.isSelected) mgr.SelectExit((IXRSelectInteractor)rig.interactors[1], (IXRSelectInteractable)grab);
            yield return Wait(0.2f);
        }

        // 5. the fire on 8F: P-A-S-S with the extinguisher (the left hand pulls the pin)
        IEnumerator ShotFire()
        {
            var ex = Find<QRVRExtinguisher>();
            var fire = Find<QRVRFireTarget>();
            if (ex == null || fire == null || mgr == null) { Log("no extinguisher / fire"); yield break; }
            var grab = ex.GetComponent<XRGrabInteractable>();
            Vector3 fireAt = fire.transform.position;
            Vector3 toExt = Flat(ex.transform.position - fireAt);
            if (toExt.sqrMagnitude < 0.01f) toExt = Vector3.back;
            Vector3 standAt = fireAt + toExt.normalized * 2.5f;
            Stand(standAt);
            Look(fireAt + Vector3.up * 0.6f);
            yield return Wait(0.3f);
            Vector3 aim0 = fireAt + Vector3.up * 0.12f;
            Vector3 side = Vector3.Cross(Vector3.up, Flat(fireAt - standAt).normalized);
            grab.useDynamicAttach = false;
            Put(1, Hold(aim0));
            Fingers(1, 1f, 0f);
            mgr.SelectEnter((IXRSelectInteractor)rig.interactors[1], (IXRSelectInteractable)grab);
            for (int i = 0; i < 18; i++) { Put(1, Hold(aim0)); Put(0, Rest(0, 0f)); ApplyHead(0f); yield return null; }
            Log("extinguisher held " + grab.isSelected + ", pin " + (ex.pin != null ? ex.pin.position.ToString("F2") : "-"));
            Vector2 a0 = AimAt(fireAt + Vector3.up * 0.6f);
            Vector3 seat = ex.pin != null ? ex.pin.position : ex.transform.position;
            float tOut = -1f;
            Roll("fire");
            for (int i = 0; i < Fps * 10; i++)
            {
                float t = i / (float)Fps;
                Unpause();
                yaw = a0.x + Mathf.Sin(t * 0.8f) * 1.5f;
                pitch = a0.y + 2f * S(1.6f, 2.4f, t);
                ApplyHead(t);
                float sw = Mathf.Sin((t - 1.9f) * 3.3f) * 0.6f * S(1.9f, 2.4f, t);
                Put(1, Hold(aim0 + side * sw));
                // P: the left hand takes the pin and pulls it out
                if (t <= 1.0f && ex.pin != null && !ex.PinOut) seat = ex.pin.position;
                Vector3 pullDir = (head.position + View * new Vector3(-0.25f, -0.1f, 0.25f) - seat).normalized;
                Pose onPin = At(0, seat + pullDir * (0.22f * S(1.05f, 1.5f, t)), seat - head.position, Vector3.up);
                Pose l = Mix(Rest(0, t), onPin, S(0.3f, 0.9f, t));
                Put(0, Mix(l, Rest(0, t), S(1.6f, 2.2f, t)));
                Fingers(0, S(0.9f, 1.05f, t) * (1f - S(1.6f, 1.8f, t)), 0f);
                if (t >= 1.55f && !ex.PinOut) { ex.PullPin(); Log("pin pulled by the script"); }
                // S + S: squeeze and sweep
                bool squeeze = t >= 1.95f && (tOut < 0f || t < tOut + 0.5f);
                Fingers(1, 1f, squeeze ? 1f : 0f);
                if (fire.Out && tOut < 0f) { tOut = t; Log("fire out after " + t.ToString("0.0") + " s"); }
                if (tOut >= 0f && t > tOut + 1.2f) break;
                yield return null;
            }
            Log("fire out " + fire.Out + ", hits " + ex.HitFrames + ", missed " + ex.MissFrames + ", pin out " + ex.PinOut);
            Cut();
            Fingers(1, 0f, 0f);
            if (!fire.Out && fire.task != null) fire.task.Complete();
            if (grab.isSelected) mgr.SelectExit((IXRSelectInteractor)rig.interactors[1], (IXRSelectInteractable)grab);
            yield return Wait(0.3f);
        }

        // the right hand holds the extinguisher low on the right, the fingers toward 'aim'
        Pose Hold(Vector3 aim)
        {
            Vector3 p = head.position + View * new Vector3(0.17f, -0.25f, 0.45f);
            return new Pose(p, Quaternion.LookRotation(aim - p, Vector3.up));
        }

        // 6. 7F: the breaker lever, pulled down by the hand: power off
        IEnumerator ShotLever()
        {
            var lever = Find<QRVRLever>();
            if (lever == null) { Log("no lever"); yield break; }
            Vector3 outward = lever.transform.forward;
            Stand(lever.transform.position + outward * 0.72f - Vector3.up * 1.2f);
            Vector3 pivot = lever.pivot.position;
            Look(pivot);
            yield return Wait(0.4f);
            Vector3 v = lever.knob.position - pivot;
            float r = new Vector2(Vector3.Dot(v, outward), Vector3.Dot(v, Vector3.up)).magnitude;
            if (r < 0.05f) r = 0.15f;
            float a0 = Mathf.Atan2(Vector3.Dot(v, Vector3.up), Vector3.Dot(v, outward)) * Mathf.Rad2Deg;
            Vector2 look0 = AimAt(pivot + Vector3.up * 0.05f);
            Roll("lever");
            yield return Play(3.6f, t =>
            {
                yaw = look0.x + Mathf.Sin(t * 0.9f) * 1f;
                pitch = look0.y + 6f * S(0.9f, 2.0f, t);
                ApplyHead(t);
                float a = Mathf.Lerp(a0, -48f, S(0.85f, 2.0f, t)) * Mathf.Deg2Rad;
                Vector3 palm = pivot + outward * (Mathf.Cos(a) * r) + Vector3.up * (Mathf.Sin(a) * r);
                Pose on = At(1, palm, -outward + Vector3.down * 0.25f, Vector3.up);
                Pose p = Mix(Rest(1, t), on, S(0.05f, 0.7f, t));
                Put(1, Mix(p, Rest(1, t), S(2.6f, 3.3f, t)));
                Fingers(1, S(0.65f, 0.8f, t) * (1f - S(2.4f, 2.6f, t)), S(0.65f, 0.8f, t) * (1f - S(2.4f, 2.6f, t)));
                Put(0, Rest(0, t));
            });
            Log("lever done " + lever.Done);
            if (!lever.Done) lever.Finish();
        }

        // 7. 6F: the gas valve, turned shut by the hand on its rim
        IEnumerator ShotValve()
        {
            var valve = Find<QRVRValve>();
            if (valve == null) { Log("no valve"); yield break; }
            Transform w = valve.wheel;
            Stand(w.position - w.up * 0.75f - Vector3.up * 1.3f);       // the wheel's axis points into the wall
            Look(w.position);
            yield return Wait(0.4f);
            Vector3 axis = w.up, refd = Vector3.ProjectOnPlane(Vector3.up, axis).normalized;
            Vector3 c = w.position;
            Vector2 look0 = AimAt(c);
            Roll("valve");
            yield return Play(3.9f, t =>
            {
                yaw = look0.x + Mathf.Sin(t * 0.8f) * 1f;
                pitch = look0.y;
                ApplyHead(t);
                float ang = -305f * S(0.85f, 3.0f, t);
                Vector3 rad = Quaternion.AngleAxis(ang, axis) * refd;
                Vector3 palm = c + rad * valve.radius - axis * 0.02f;
                Vector3 up = Vector3.Slerp(refd, rad, 0.3f);
                Pose on = At(1, palm, axis, up);
                Pose p = Mix(Rest(1, t), on, S(0.05f, 0.7f, t));
                Put(1, Mix(p, Rest(1, t), S(3.2f, 3.8f, t)));
                Fingers(1, S(0.65f, 0.8f, t) * (1f - S(3.05f, 3.25f, t)), S(0.65f, 0.8f, t) * (1f - S(3.05f, 3.25f, t)));
                Put(0, Rest(0, t));
            });
            Log("valve finished " + valve.task.Finished + " (" + valve.Turned.ToString("0") + " deg)");
            if (!valve.task.Finished) valve.task.Complete();
        }

        // 8. 2F: the crowbar from the locker into the jammed fire door (XR Socket), then worked like a lever
        IEnumerator ShotDoor()
        {
            QRVRWork rubble = Find<QRVRWork>(x => x.target is QRTask && ((QRTask)x.target).title == "Clear the rubble");
            if (rubble != null) ((QRTask)rubble.target).Complete();
            var door = Find<QRVRCrowbarDoor>();
            QRTask search = Find<QRTask>(x => x.reveal != null && System.Array.Exists(x.reveal, o => o != null && o.name == "VR_Crowbar"));
            if (door == null || search == null || mgr == null) { Log("no crowbar door"); yield break; }
            Stand(search.transform.position + Vector3.back * 1.2f - Vector3.up * 0.95f);
            search.Complete();
            yield return Wait(0.3f);
            var bar = Find<QRVRGrabItem>(x => x.item == "crowbar");
            if (bar == null) { Log("no crowbar"); yield break; }
            Put(1, At(1, bar.transform.position + Vector3.up * 0.05f, Vector3.forward, Vector3.up));
            mgr.SelectEnter((IXRSelectInteractor)rig.interactors[1], (IXRSelectInteractable)bar.Grab);
            yield return Wait(0.3f);
            mgr.SelectExit((IXRSelectInteractor)rig.interactors[1], (IXRSelectInteractable)bar.Grab);
            yield return null;
            mgr.SelectEnter((IXRSelectInteractor)door.socket, (IXRSelectInteractable)bar.Grab);
            yield return Wait(0.4f);
            Log("crowbar in the door " + door.InDoor);
            Vector3 gap = door.socket != null ? door.socket.transform.position : door.transform.position;
            Vector3 end = door.barEnd.position;
            Vector3 back = (end - gap).normalized;
            Stand(end + back * 0.6f - Vector3.up * 1.0f);
            door.task.VRWork(door.task.seconds * 0.5f);              // the film shows the last half of the work
            Look(Vector3.Lerp(end, gap, 0.35f));
            yield return Wait(0.4f);
            Vector2 look0 = AimAt(Vector3.Lerp(end, gap, 0.35f));
            float tDone = -1f;
            Roll("door");
            for (int i = 0; i < Fps * 8; i++)
            {
                float t = i / (float)Fps;
                Unpause();
                yaw = look0.x + Mathf.Sin(t * 0.8f) * 1f;
                pitch = look0.y;
                ApplyHead(t);
                end = door.barEnd.position;
                float pump = t > 0.75f && tDone < 0f ? (0.5f + 0.5f * Mathf.Sin((t - 0.75f) * 7f - 1.57f)) * 0.12f : 0f;
                Pose on = At(1, end + Vector3.down * pump, Flat(end - head.position) + Vector3.down * 0.3f, Vector3.up);
                Pose p = Mix(Rest(1, t), on, S(0.05f, 0.6f, t));
                float release = tDone >= 0f ? S(tDone + 0.3f, tDone + 0.9f, t) : 0f;
                Put(1, Mix(p, Rest(1, t), release));
                Fingers(1, S(0.55f, 0.7f, t) * (1f - release), S(0.55f, 0.7f, t) * (1f - release));
                Put(0, Rest(0, t));
                if (door.task.Finished && tDone < 0f) { tDone = t; Log("door open after " + t.ToString("0.0") + " s"); }
                if (tDone >= 0f && t > tDone + 1.3f) break;
                yield return null;
            }
            Log("door finished " + door.task.Finished);
        }

        void Finish()
        {
            Cut();
            Time.captureFramerate = 0;
            Log("DONE");
            UnityEditor.EditorApplication.isPlaying = false;
        }

        void OnDestroy()
        {
            Cut();
            Time.captureFramerate = 0;
            if (big != null) big.Release();
            if (small != null) small.Release();
        }
    }
}
#endif
