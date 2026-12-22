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
    // Editor only: plays Act 1 VR by itself (Tools > QuakeReady > VR - Self Test) and writes ClaudeJobs/vrtest.txt + screenshots.
    // The right hand is moved by the script (its tracking is switched off) and presses GRIP / TRIGGER through QRVRRig's test hooks.
    public class QRVRTestDriver : MonoBehaviour
    {
        static string Dir { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../ClaudeJobs")); } }
        static string Flag { get { return Path.Combine(Dir, "vrtest.flag"); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!File.Exists(Flag)) return;
            File.Delete(Flag);
            new GameObject("QRVR_Test").AddComponent<QRVRTestDriver>();
        }

        readonly List<string> lines = new List<string>();
        int ok, bad;
        QRVRRig rig;
        Transform hand;
        XRInteractionManager mgr;

        // the test must not stop when the game was paused (Esc / the Menu button)
        void Unpause()
        {
            if (Time.timeScale > 0f) return;
            QRGame g = QRGame.Instance;
            if (g != null) g.TogglePause();
            Time.timeScale = 1f;
            Log("(the game was paused: test went on)");
        }

        void Log(string s) { lines.Add(Time.time.ToString("0.0") + "  " + s); Save(); }
        void Check(bool cond, string what) { if (cond) ok++; else bad++; Log((cond ? "OK    " : "FAIL  ") + what); }
        void Save() { try { File.WriteAllLines(Path.Combine(Dir, "vrtest.txt"), lines); } catch (System.Exception) { } }

        IEnumerator Shot(string name)
        {
            Directory.CreateDirectory(Path.Combine(Dir, "shots"));
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(Dir, "shots", name + ".png"));
            yield return null;
            Log("shot " + name);
        }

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

        // put the player (head) at 'pos' looking at 'look'
        void Stand(Vector3 pos, Vector3 look)
        {
            QRPlayer p = QRPlayer.Instance;
            Vector3 d = look - pos;
            d.y = 0f;
            p.Teleport(pos, Quaternion.LookRotation(d.sqrMagnitude > 0.001f ? d : Vector3.forward));
        }

        void HandAt(Vector3 pos, Vector3 forward)
        {
            hand.SetPositionAndRotation(pos, Quaternion.LookRotation(forward.sqrMagnitude > 0.0001f ? forward : Vector3.forward));
        }

        IEnumerator Grip(bool on) { Unpause(); rig.testGrip[1] = on ? 1f : 0f; yield return null; yield return null; }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(2f);
            rig = QRVRRig.Instance;
            Check(rig != null, "VR rig in the scene");
            if (rig == null) { Finish(); yield break; }
            Check(QRPlayer.vr, "QRPlayer.vr is on");
            Check(rig.Simulated, "XR Interaction Simulator started (no headset)");
            Check(rig.hands[0] != null && rig.hands[1] != null, "two hands made");
            Check(rig.interactors[0] != null && rig.interactors[1] != null, "Near-Far interactors found");
            var hud = Find<QRHud>();
            Check(hud != null && hud.GetComponent<Canvas>().renderMode == RenderMode.WorldSpace, "HUD is a world panel");
            float headH = rig.head.position.y - QRPlayer.Instance.transform.position.y;
            Log("head above the feet: " + headH.ToString("0.00") + " m, lift " + rig.BaseLift.ToString("0.00"));
            Check(headH > 1.3f && !QRPlayer.Instance.IsCrouching, "standing height in the simulator");
            mgr = Find<XRInteractionManager>();
            yield return new WaitForSecondsRealtime(0.5f);
            QRGame.Instance.SetGoal("Tutorial: learn the controls");
            yield return Shot("vr_01_start");
            // the right hand is driven by this script from now on
            hand = rig.controllers[1];
            foreach (Behaviour b in hand.GetComponents<Behaviour>()) if (b.GetType().Name.Contains("TrackedPoseDriver")) b.enabled = false;

            // ---------------- Week 13: Mr. Lin
            var dm = Find<DialogueManager>();
            Check(dm != null, "Mr. Lin's dialogue in the scene");
            if (dm != null && dm.npc != null)
            {
                Vector3 away = dm.transform.position - dm.npc.position;
                away.y = 0f;
                Stand(dm.npc.position + away.normalized * 2f + Vector3.up * 0.05f, dm.npc.position);
                yield return new WaitForSecondsRealtime(0.6f);
                Check(dm.talkButton.activeSelf, "'Talk to Mr. Lin' shows when near");
                dm.StartDialogue();
                yield return new WaitForSecondsRealtime(1.5f);
                Check(dm.IsActive, "dialogue started");
                yield return Shot("vr_02_dialogue");
                for (int i = 0; i < 12 && dm.IsActive; i++) { dm.Next(); yield return new WaitForSecondsRealtime(0.1f); }
                Check(!dm.IsActive, "dialogue closes after the last line");
            }

            // ---------------- the earthquake: under the desk, hold the leg
            QRGame g = QRGame.Instance;
            QRVRCoverHold desk = Find<QRVRCoverHold>(c => c.name == "Desk");
            Check(desk != null, "a desk with legs to hold");
            CallPrivate(g, "Enter", QRGame.Phase.Quake);
            yield return new WaitForSecondsRealtime(0.5f);
            if (desk != null)
            {
                Transform leg = desk.legs[0];
                Vector3 under = desk.transform.position;
                Stand(under + Vector3.up * 0.05f, under + Vector3.forward);
                QRPlayer.Instance.vrCrouchButton = true;          // the B button
                yield return new WaitForSecondsRealtime(1.2f);
                Check(QRPlayer.Instance.IsCrouching, "B crouches (view lowered)");
                HandAt(leg.position, Vector3.down);
                yield return Grip(true);
                yield return new WaitForSecondsRealtime(0.3f);
                Check(QRPlayer.vrHoldingCover, "the hand holds the desk leg");
                yield return Shot("vr_03_under_desk");
                yield return Grip(false);
                QRPlayer.Instance.vrCrouchButton = false;
                QRPlayer.Instance.stayDown = false;
            }
            CallPrivate(g, "Enter", QRGame.Phase.Evacuate);
            yield return new WaitForSecondsRealtime(0.5f);

            // ---------------- the flashlight
            var fl = Find<QRVRFlashlight>();
            Check(fl != null, "flashlight");
            if (fl != null)
            {
                var grab = fl.GetComponent<XRGrabInteractable>();
                Stand(fl.transform.position + Vector3.back * 0.8f, fl.transform.position);
                HandAt(fl.transform.position + Vector3.up * 0.1f, Vector3.forward);
                mgr.SelectEnter((IXRSelectInteractor)rig.interactors[1], (IXRSelectInteractable)grab);
                yield return new WaitForSecondsRealtime(0.5f);
                Check(grab.isSelected && fl.lamp.enabled, "flashlight taken and on");
                mgr.SelectExit((IXRSelectInteractor)rig.interactors[1], (IXRSelectInteractable)grab);
                yield return new WaitForSecondsRealtime(0.3f);
            }

            // ---------------- 8F: the extinguisher, P-A-S-S
            var ex = Find<QRVRExtinguisher>();
            var fire = Find<QRVRFireTarget>();
            Check(ex != null && fire != null, "extinguisher and fire");
            if (ex != null && fire != null)
            {
                var grab = ex.GetComponent<XRGrabInteractable>();
                Vector3 fireAt = fire.transform.position;
                Vector3 toExt = ex.transform.position - fireAt;
                toExt.y = 0f;
                Vector3 standAt = fireAt + toExt.normalized * 2.6f;
                Stand(standAt, fireAt);
                yield return new WaitForSecondsRealtime(0.3f);
                grab.useDynamicAttach = false;                     // the test hand holds it straight
                HandAt(standAt + Vector3.up * 0.9f, (fireAt + Vector3.up * 0.1f) - (standAt + Vector3.up * 1.4f));
                mgr.SelectEnter((IXRSelectInteractor)rig.interactors[1], (IXRSelectInteractable)grab);
                yield return new WaitForSecondsRealtime(0.4f);
                Check(grab.isSelected && QRGame.Instance.Has("extinguisher"), "extinguisher taken");
                Log("root " + QRPlayer.Instance.transform.position.ToString("F2") + " head " + rig.head.position.ToString("F2") + " origin " + rig.xrOrigin.position.ToString("F2"));
                rig.testTrigger[1] = 1f;
                yield return new WaitForSecondsRealtime(0.5f);
                Check(!ex.Spraying, "no spray before the pin is pulled");
                Log("root " + QRPlayer.Instance.transform.position.ToString("F2") + " head " + rig.head.position.ToString("F2") + " origin " + rig.xrOrigin.position.ToString("F2"));
                ex.PullPin();
                yield return new WaitForSecondsRealtime(0.2f);
                for (int k = 0; k < 8; k++)
                {
                    Log("spray " + k + ": root " + QRPlayer.Instance.transform.position.ToString("F2") + " headLocal " + rig.xrOrigin.InverseTransformPoint(rig.head.position).ToString("F2")
                        + " stick " + QRInput.vrMove.ToString("F2") + " speedScale " + QRPlayer.Instance.speedScale + " walk " + QRPlayer.Instance.walkSpeed + " ext rb kin " + ex.GetComponent<Rigidbody>().isKinematic
                        + " pin " + (ex.pin != null ? ex.pin.position.ToString("F2") : "-"));
                    yield return new WaitForSecondsRealtime(0.1f);
                }
                QRVRFireTarget hit;
                Vector3 p;
                bool aims = ex.Aim(out hit, out p);
                Log("nozzle " + ex.nozzle.position.ToString("F2") + " -> " + ex.nozzle.forward.ToString("F2") + " hits fire: " + aims + " at y " + (aims ? (p.y - fireAt.y).ToString("0.00") : "-"));
                Check(aims, "the spray reaches the fire");
                yield return new WaitForSecondsRealtime(1.5f);
                Check(ex.Spraying, "spraying");
                Check(Vector3.Distance(QRPlayer.Instance.transform.position, standAt) < 0.5f, "the player stays where he stands while holding it");
                Log("after 1.5 s: fire health " + fire.Health.ToString("0.00") + ", hit frames " + ex.HitFrames + ", missed " + ex.MissFrames + ", height " + ex.LastHeight.ToString("0.00")
                    + ", extinguisher " + ex.transform.position.ToString("F2") + " hand " + hand.position.ToString("F2") + " nozzle -> " + ex.nozzle.forward.ToString("F2"));
                yield return Shot("vr_04_extinguisher");
                float t = 0f;
                while (!fire.Out && t < 14f)
                {
                    // sweep: swing the hand left and right
                    Vector3 aim = (fireAt + Vector3.up * 0.05f + Vector3.Cross(Vector3.up, -toExt.normalized) * Mathf.Sin(t * 3f) * 0.7f) - hand.position;
                    HandAt(hand.position, aim);
                    t += Time.unscaledDeltaTime; Unpause();
                    yield return null;
                }
                Log("end: fire health " + fire.Health.ToString("0.00") + ", hit frames " + ex.HitFrames + ", missed " + ex.MissFrames + ", sweep " + ex.Sweep.ToString("0.0"));
                Check(fire.Out, "the fire is out (" + t.ToString("0.0") + " s)");
                yield return new WaitForSecondsRealtime(0.3f);
                Check(!fire.gameObject.activeInHierarchy, "the fire is gone, the way is free");
                rig.testTrigger[1] = -1f;
                mgr.SelectExit((IXRSelectInteractor)rig.interactors[1], (IXRSelectInteractable)grab);
            }

            // ---------------- 7F: the breaker lever
            var lever = Find<QRVRLever>();
            Check(lever != null, "breaker lever");
            if (lever != null)
            {
                Vector3 outward = lever.transform.forward;
                Stand(lever.transform.position + outward * 0.7f - Vector3.up * 1.2f, lever.transform.position);
                yield return new WaitForSecondsRealtime(0.3f);
                HandAt(lever.knob.position, -outward);
                yield return null;
                yield return Grip(true);
                Vector3 pivot = lever.pivot.position;
                for (int i = 0; i <= 40 && !lever.Done; i++)
                {
                    float a = Mathf.Lerp(40f, -50f, i / 40f) * Mathf.Deg2Rad;
                    hand.position = pivot + outward * (Mathf.Cos(a) * 0.15f) + Vector3.up * (Mathf.Sin(a) * 0.15f);
                    yield return null;
                    yield return null;
                }
                yield return Shot("vr_05_lever");
                Check(lever.Done && lever.task.Finished, "pulled the lever down: power off");
                yield return Grip(false);
            }

            // ---------------- 6F: the gas valve
            var valve = Find<QRVRValve>();
            Check(valve != null, "gas valve");
            if (valve != null)
            {
                Transform w = valve.wheel;
                Stand(w.position - w.up * 0.7f - Vector3.up * 1.3f, w.position);       // the wheel's axis points into the wall
                yield return new WaitForSecondsRealtime(0.3f);
                Vector3 axis = w.up, refd = Vector3.ProjectOnPlane(Vector3.up, axis).normalized;
                HandAt(w.position + refd * valve.radius, -axis);
                yield return null;
                yield return Grip(true);
                QRVRHand rh = rig.hands[1];
                Log("valve: available " + valve.task.Available + ", shaking " + QRGame.Instance.Shaking + ", on rim " + valve.OnRim(rh.Palm) + ", hand " + valve.HandIndex
                    + ", palm " + rh.Palm.ToString("F2") + ", wheel " + w.position.ToString("F2") + " axis " + axis.ToString("F2") + ", grip " + rh.Grip);
                for (int i = 0; i <= 90 && !valve.task.Finished; i++)
                {
                    Vector3 r = Quaternion.AngleAxis(-i * 4f, axis) * refd;
                    hand.position = w.position + r * valve.radius + axis * 0.03f;
                    yield return null;
                }
                yield return Shot("vr_06_valve");
                Check(valve.task.Finished, "turned the gas valve shut (" + valve.Turned.ToString("0") + " deg)");
                yield return Grip(false);
            }

            // ---------------- 5F: rubble with the hands (generic work)
            QRVRWork rubble = Find<QRVRWork>(x => x.target is QRTask && ((QRTask)x.target).title == "Clear the rubble");
            Check(rubble != null, "rubble to clear");
            if (rubble != null)
            {
                var task = (QRTask)rubble.target;
                Bounds b = QRVRWork.Measure(task);
                Stand(b.center + Vector3.right * 1.2f - Vector3.up * (b.center.y - task.transform.position.y), b.center);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Grip(true);
                float t = 0f;
                while (!task.Finished && t < 20f)
                {
                    hand.position = b.ClosestPoint(b.center + Vector3.right * 2f) + Vector3.up * Mathf.Sin(t * 6f) * 0.15f;
                    t += Time.unscaledDeltaTime; Unpause();
                    yield return null;
                }
                Check(task.Finished, "rubble cleared with the hands (" + t.ToString("0.0") + " s)");
                yield return Grip(false);
            }

            // ---------------- 2F: the crowbar into the fire door
            var door = Find<QRVRCrowbarDoor>();
            QRTask search = Find<QRTask>(x => x.reveal != null && System.Array.Exists(x.reveal, o => o != null && o.name == "VR_Crowbar"));
            Check(door != null && search != null, "crowbar locker and fire door");
            if (door != null && search != null)
            {
                Stand(search.transform.position + Vector3.back * 1.2f - Vector3.up * 0.95f, search.transform.position);
                search.Complete();
                yield return new WaitForSecondsRealtime(0.3f);
                var bar = Find<QRVRGrabItem>(x => x.item == "crowbar");
                Check(bar != null && bar.gameObject.activeInHierarchy, "the crowbar appears after searching the locker");
                if (bar != null)
                {
                    HandAt(bar.transform.position + Vector3.up * 0.1f, Vector3.forward);
                    mgr.SelectEnter((IXRSelectInteractor)rig.interactors[1], (IXRSelectInteractable)bar.Grab);
                    yield return new WaitForSecondsRealtime(0.3f);
                    Check(QRGame.Instance.Has("crowbar"), "crowbar taken");
                    mgr.SelectExit((IXRSelectInteractor)rig.interactors[1], (IXRSelectInteractable)bar.Grab);
                    yield return null;
                    mgr.SelectEnter((IXRSelectInteractor)door.socket, (IXRSelectInteractable)bar.Grab);
                    yield return new WaitForSecondsRealtime(0.4f);
                    Check(door.InDoor, "the socket takes the crowbar");
                    Stand(door.barEnd.position + (door.barEnd.position - door.socket.transform.position).normalized * 0.6f - Vector3.up * 1.0f, door.barEnd.position);
                    yield return new WaitForSecondsRealtime(0.3f);
                    yield return Grip(true);
                    float t = 0f;
                    while (!door.task.Finished && t < 20f)
                    {
                        hand.position = door.barEnd.position + Vector3.up * Mathf.Sin(t * 5f) * 0.1f;
                        t += Time.unscaledDeltaTime; Unpause();
                        yield return null;
                    }
                    yield return Shot("vr_07_crowbar");
                    Check(door.task.Finished, "fire door forced open (" + t.ToString("0.0") + " s)");
                    yield return Grip(false);
                }
            }

            // ---------------- the HUD and the Welcome panel from the start
            var welcome = GameObject.Find("WelcomeCanvas");
            Log("welcome panel " + (welcome != null ? "there" : "missing"));
            Finish();
        }

        void Finish()
        {
            Log("DONE: " + ok + " ok, " + bad + " failed");
            UnityEditor.EditorApplication.isPlaying = false;
        }
    }
}
#endif
