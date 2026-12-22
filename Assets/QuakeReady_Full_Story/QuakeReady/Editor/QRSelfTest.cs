using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using B = global::QuakeReadyBuilder;

namespace QuakeReady
{
    // Automatic check of the game (Tools > QuakeReady > Self Test).
    // It builds the scenes, plays each act by itself, puts the player at fixed places, uses things through the same
    // code as the E key, and saves screenshots + a log in the folder  <project>/QRTest .
    // It can also be started by a file:  <project>/QRTest/run.flag  with the text  build,act1,act2,act3  (any of them).
    [InitializeOnLoad]
    public static class QRSelfTest
    {
        const string Dir = "QRTest";
        const string KeyAct = "QR_SelfTest_Act";         // the act that is playing now ("" = none)
        const string KeyQueue = "QR_SelfTest_Queue";     // acts still to play, separated by commas
        const string KeyActive = "QR_SelfTest_Active";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        class Step
        {
            public float wait;              // seconds to wait before this step
            public string name;
            public System.Action act;
            public System.Func<bool> until;     // the step waits until this is true ...
            public float timeout;               // ... or this many seconds have passed
            public double deadline;
        }

        static QRRobot robot;

        static List<Step> steps;
        static int index;
        static double nextTime, lastPoll;

        static QRSelfTest()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("Tools/QuakeReady/Self Test (build + screenshots of every act)", false, 60)]
        static void RunFromMenu() { Begin("build,act1,walk,act2,act3"); }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetString(KeyAct, "");      // a test never continues by itself after Play was stopped
                steps = null;
            }
        }

        static string unwritten = "";       // lines the file did not take (it was open in another program); they go out with the next line

        static void Log(string s)
        {
            unwritten += System.DateTime.Now.ToString("HH:mm:ss") + "  " + s + "\n";
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    Directory.CreateDirectory(Dir);
                    File.AppendAllText(Dir + "/log.txt", unwritten);
                    unwritten = "";
                    return;
                }
                catch (System.Exception)
                {
                    System.Threading.Thread.Sleep(15);
                }
            }
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            string first = stack ?? "";
            int cut = first.IndexOf('\n');
            if (cut > 0) first = first.Substring(0, cut);
            Log("UNITY " + type + ": " + condition + "   @ " + first);
        }

        // while the scenes are built: errors, and what was found of the scanned assets
        static void OnBuildLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception) Log("BUILD " + type + ": " + condition);
            else if (condition.Contains("Megascans:") || condition.Contains("Mixamo")) Log("      " + condition);
        }

        // ------------------------------------------------------------------ edit mode: start, build, next act
        static void Begin(string what)
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Dir + "/log.txt", "");
            if (File.Exists(Dir + "/done.txt")) File.Delete(Dir + "/done.txt");
            Log("self test: " + what + "   Unity " + Application.unityVersion);
            var acts = new List<string>();
            bool build = false;
            foreach (string raw in what.Split(','))
            {
                string t = raw.Trim().ToLower();
                if (t == "build") build = true;
                else if (t == "all") { acts.Add("act1"); acts.Add("act2"); acts.Add("act3"); }
                else if (t.Length > 0) acts.Add(t);
            }
            if (build)
            {
                B.quiet = true;
                Application.logMessageReceived += OnBuildLog;
                try
                {
                    QuakeReadyStoryBuilder.BuildAll();
                    Log("build finished");
                }
                catch (System.Exception e)
                {
                    Log("BUILD FAILED: " + e);
                }
                finally
                {
                    B.quiet = false;
                    Application.logMessageReceived -= OnBuildLog;
                }
                ShaderReport();
            }
            SessionState.SetString(KeyQueue, string.Join(",", acts.ToArray()));
            SessionState.SetBool(KeyActive, true);
        }

        // what the shader compiler says about the shaders of the game (errors, and the first warnings)
        static void ShaderReport()
        {
            foreach (string sh in new[] { "QuakeReady/Grass", "QuakeReady/Sky", "QuakeReady/Leaves", "QuakeReady/Additive", "QuakeReady/Rim",
                "QuakeReady/Sigil", "QuakeReady/Billow", "QuakeReady/Fireball", "QuakeReady/Tongue", "QuakeReady/HoleDisc", "QuakeReady/HoleLens",
                "QuakeReady/Stream", "QuakeReady/Funnel", "QuakeReady/Lid", "QuakeReady/Strike", "QuakeReady/Screen" })
            {
                Shader s = Shader.Find(sh);
                Log("shader " + sh + ": " + (s == null ? "NOT FOUND" : (ShaderUtil.ShaderHasError(s) ? "HAS ERRORS" : "ok")));
                if (s == null) continue;
                // what the compiler said (errors, and the first warnings)
                ShaderMessage[] said = ShaderUtil.GetShaderMessages(s);
                int shown = 0;
                for (int m = 0; m < said.Length && shown < 6; m++)
                {
                    if (said[m].severity != UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error && shown >= 2) continue;
                    Log("   " + said[m].severity + " line " + said[m].line + ": " + said[m].message);
                    shown++;
                }
            }
        }

        static void StartNext()
        {
            string[] queue = SessionState.GetString(KeyQueue, "").Split(',');
            string act = queue[0];
            SessionState.SetString(KeyQueue, string.Join(",", queue, 1, queue.Length - 1));
            string scene = act == "act1" || act == "walk" ? B.ScenePath : (act == "act3" ? QuakeReadyStoryBuilder.IsekaiScene : QuakeReadyStoryBuilder.ShelterScene);
            if (!File.Exists(scene))
            {
                Log("SKIPPED " + act + ": the scene " + scene + " does not exist");
                return;
            }
            EditorSceneManager.SaveOpenScenes();
            EditorSceneManager.OpenScene(scene);
            SessionState.SetString(KeyAct, act);
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (!EditorApplication.isPlaying)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                if (now - lastPoll < 1.0) return;
                lastPoll = now;
                string flag = Dir + "/run.flag";
                if (File.Exists(flag))
                {
                    // first take in files that changed on disk; when scripts must be compiled, the test starts after that
                    AssetDatabase.Refresh();
                    if (EditorApplication.isCompiling) return;
                    string what = File.ReadAllText(flag);
                    File.Delete(flag);
                    Begin(what);
                    return;
                }
                if (!SessionState.GetBool(KeyActive, false) || SessionState.GetString(KeyAct, "") != "") return;
                if (SessionState.GetString(KeyQueue, "") != "") StartNext();
                else
                {
                    SessionState.SetBool(KeyActive, false);
                    Log("self test finished");
                    File.WriteAllText(Dir + "/done.txt", System.DateTime.Now.ToString());
                }
                return;
            }

            // play mode: run the steps of the act
            string act = SessionState.GetString(KeyAct, "");
            if (act == "")
            {
                // somebody plays by hand and a new test was asked for: stop playing; the test then starts in edit mode
                if (now - lastPoll > 1.0)
                {
                    lastPoll = now;
                    if (File.Exists(Dir + "/run.flag")) EditorApplication.isPlaying = false;
                }
                return;
            }
            if (steps == null)
            {
                Application.runInBackground = true;      // the test goes on when another window is in front
                steps = MakeSteps(act);
                index = 0;
                nextTime = now + (steps.Count > 0 ? steps[0].wait : 0f);
                Application.logMessageReceived += OnLog;
                Log("--- " + act + " started, Game view " + Screen.width + " x " + Screen.height);
            }
            if (now < nextTime) return;
            if (index >= steps.Count)
            {
                if (act == "act3") ShaderReport();       // now that the spells were drawn, their shaders have been compiled
                Log("--- " + act + " finished");
                SessionState.SetString(KeyAct, "");
                steps = null;
                EditorApplication.isPlaying = false;
                return;
            }
            Step s = steps[index];
            if (s.until != null)
            {
                if (s.deadline <= 0.0) s.deadline = now + s.timeout;
                if (now < s.deadline && !s.until()) return;
            }
            try
            {
                s.act();
                Log("ok    " + s.name);
            }
            catch (System.Exception e)
            {
                Log("FAIL  " + s.name + ": " + (e.InnerException != null ? e.InnerException.ToString() : e.ToString()));
            }
            index++;
            nextTime = now + (index < steps.Count ? steps[index].wait : 1f);
        }

        // ------------------------------------------------------------------ helpers for the steps
        static void Add(List<Step> list, float wait, string name, System.Action act)
        {
            list.Add(new Step { wait = wait, name = name, act = act });
        }

        static void Shot(List<Step> list, float wait, string name)
        {
            Add(list, wait, "screenshot " + name, () => ScreenCapture.CaptureScreenshot(Dir + "/" + name + ".png"));
        }

        static void SetField(object target, string name, object value)
        {
            FieldInfo f = target.GetType().GetField(name, Any);
            if (f == null) throw new System.Exception("no field " + name + " in " + target.GetType().Name);
            f.SetValue(target, value);
        }

        static object GetField(object target, string name)
        {
            FieldInfo f = target.GetType().GetField(name, Any);
            if (f == null) throw new System.Exception("no field " + name + " in " + target.GetType().Name);
            return f.GetValue(target);
        }

        static object Call(object target, string name, params object[] args)
        {
            MethodInfo m = target.GetType().GetMethod(name, Any);
            if (m == null) throw new System.Exception("no method " + name + " in " + target.GetType().Name);
            return m.Invoke(target, args);
        }

        static List<T> All<T>() where T : Component
        {
            var list = new List<T>();
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                list.AddRange(root.GetComponentsInChildren<T>(true));
            return list;
        }

        static void Go(float x, float y, float z, float yaw, float pitch)
        {
            QRPlayer p = QRPlayer.Instance;
            p.Teleport(new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f));
            SetField(p, "pitch", pitch);
        }

        static void Crouch(bool on)
        {
            FieldInfo f = typeof(QRInput).GetField("crouchLatch", Any);
            if (f == null) throw new System.Exception("no field crouchLatch");
            f.SetValue(null, on);
        }

        static QRShelterThing Thing(QRShelterThing.Kind kind)
        {
            foreach (QRShelterThing t in All<QRShelterThing>())
                if (t.kind == kind) return t;
            throw new System.Exception("no thing " + kind + " in the scene");
        }

        static QRShelterDays Days()
        {
            QRShelterDays d = QRShelterDays.Instance;
            if (d == null) throw new System.Exception("no QRShelterDays");
            return d;
        }

        static string Prompt(QRInteractable it)
        {
            return it.name + ": available=" + it.Available + ", prompt=\"" + it.Prompt() + "\"";
        }

        // ------------------------------------------------------------------ the three acts
        static List<Step> MakeSteps(string act)
        {
            var s = new List<Step>();
            if (act == "act1") Act1(s);
            else if (act == "walk") Walk(s);
            else if (act == "act2") Act2(s);
            else if (act == "act3") Act3(s);
            return s;
        }

        // Act 1 once more, played by a robot with the player's own keys: every corridor, every flight of stairs, every job.
        // It proves that the way out can be walked from the classroom to the assembly point, and measures the time.
        static void Walk(List<Step> s)
        {
            robot = null;
            Add(s, 2.5f, "the earthquake is over: evacuate", () =>
            {
                Call(QRGame.Instance, "Enter", QRGame.Phase.Evacuate);
                Crouch(false);
                Go(7.7f, 0.05f, 0.9f, 180f, 0f);
            });
            Add(s, 1f, "the robot starts in the classroom, at the door", () =>
            {
                robot = new GameObject("QR_Robot").AddComponent<QRRobot>();
                robot.shotDir = Dir;
            });
            WaitForRobot(s);
            Shot(s, 0.5f, "walk_end");
        }

        static void WaitForRobot(List<Step> s)
        {
            s.Add(new Step
            {
                wait = 1f, name = "the robot walks out of the school", timeout = 420f,
                until = () => robot == null || robot.finished,
                act = () =>
                {
                    if (robot == null) throw new System.Exception("there is no robot");
                    foreach (string line in robot.report.Split('\n')) if (line.Length > 0) Log("      " + line);
                    QRGame g = QRGame.Instance;
                    Log("      game clock: " + (g.timeLimit - g.timeLeft).ToString("0") + " s used of " + g.timeLimit.ToString("0") + ", phase " + g.phase);
                    if (!robot.finished) throw new System.Exception("the robot was still on the way after 7 minutes (real time)");
                    if (robot.failed) throw new System.Exception("the robot did not get out, see the lines above");
                }
            });
        }

        static void Act1(List<Step> s)
        {
            Shot(s, 2.5f, "a1_1_start");
            Add(s, 0.2f, "go to the back of the classroom", () => Go(8.7f, 0.05f, 6.8f, 235f, 8f));
            Shot(s, 1f, "a1_2_classroom");
            Add(s, 0.2f, "look at the blackboard", () => Go(4.2f, 0.05f, 4f, 270f, -3f));
            Shot(s, 1f, "a1_3_blackboard");
            Add(s, 0.2f, "look at the windows", () => Go(6.2f, 0.05f, 2.6f, 335f, -4f));
            Shot(s, 1f, "a1_3b_windows");
            Add(s, 0.2f, "look at a classmate", () => Go(6.6f, 0.05f, 3.2f, 60f, 3f));
            Shot(s, 1f, "a1_3c_people");
            Add(s, 0.2f, "look at the corridor before the earthquake", () => Go(4.5f, 0.05f, -1.5f, 90f, 0f));
            Shot(s, 1f, "a1_3d_corridor_before");
            Add(s, 0.2f, "crouch in the aisle next to a free desk", () => { Crouch(true); Go(8.15f, 0.05f, 4.8f, 270f, 0f); });
            Add(s, 1.2f, "move under the desk", () => Go(7.2f, 0.05f, 4.8f, 270f, 0f));
            Add(s, 1f, "check: under the desk?", () =>
            {
                QRGame g = QRGame.Instance;
                Log("      crouching=" + QRPlayer.Instance.IsCrouching + "  coverCount=" + GetField(g, "coverCount") + "  Covered()=" + Call(g, "Covered") + "  tutStep=" + GetField(g, "tutStep"));
            });
            Shot(s, 0.1f, "a1_4_under_desk");
            Add(s, 0.3f, "start the earthquake", () => Call(QRGame.Instance, "Enter", QRGame.Phase.Quake));
            Shot(s, 3f, "a1_5_quake");
            Add(s, 0.3f, "everything the earthquake breaks", () =>
            {
                List<QRQuakeDebris> all = All<QRQuakeDebris>();
                Log("      damage controls: " + all.Count + (all.Count > 0 && all[0].hidden != null ? ", pieces: " + all[0].hidden.transform.childCount : ""));
                foreach (QRQuakeDebris q in all) q.ShowAll();
                Crouch(false);
            });
            Add(s, 0.6f, "look at the broken ceiling of the classroom", () => Go(4.1f, 0.05f, 4.6f, 302f, -14f));
            Shot(s, 1f, "a1_5b_class_damage");
            Add(s, 0.2f, "look at the door corner", () => Go(6.2f, 0.05f, 3.4f, 128f, -10f));
            Shot(s, 1f, "a1_5c_class_damage2");
            Add(s, 0.3f, "evacuate", () => { Call(QRGame.Instance, "Enter", QRGame.Phase.Evacuate); Crouch(false); });
            Add(s, 1.5f, "go to the corridor", () => Go(5f, 0.05f, -1.5f, 90f, 2f));
            Shot(s, 1.2f, "a1_6_corridor");
            Add(s, 0.2f, "look at the buried end of the corridor", () => Go(6.6f, 0.05f, -1.5f, 270f, -3f));
            Shot(s, 1.2f, "a1_6b_collapse");
            Add(s, 0.2f, "look up at the hole in the ceiling", () => Go(4.3f, 0.05f, -1.3f, 255f, -26f));
            Shot(s, 1.2f, "a1_6c_ceiling");
            Add(s, 0.2f, "look at a heap under the windows", () => Go(8.3f, 0.05f, -1.1f, 228f, 20f));
            Shot(s, 1.2f, "a1_6d_heap");
            Add(s, 0.2f, "things to use in act 1", () =>
            {
                foreach (QRInteractable it in All<QRInteractable>())
                    if (it.isActiveAndEnabled) Log("      " + Prompt(it));
            });
            // the way down: floors 5 to 1
            Add(s, 0.2f, "9th floor: the smoke", () => Go(11.3f, -2.95f, 6.9f, 270f, 4f));
            Shot(s, 1.5f, "a1_f9_smoke");
            Add(s, 0.2f, "9th floor: walk into the aftershock", () => Go(4.3f, -2.95f, 6.9f, 270f, 6f));
            Shot(s, 2f, "a1_f9_aftershock");
            Add(s, 0.2f, "take cover under the table (Use key)", () =>
            {
                QRCoverSpot best = null;
                foreach (QRCoverSpot c in All<QRCoverSpot>())
                    if (best == null || (c.transform.position - QRPlayer.Instance.transform.position).sqrMagnitude < (best.transform.position - QRPlayer.Instance.transform.position).sqrMagnitude) best = c;
                Log("      cover spot: " + best.Prompt() + "   available=" + best.Available);
                best.Interact(QRPlayer.Instance);
            });
            Add(s, 1f, "check: covered?", () => Log("      crouching=" + QRPlayer.Instance.IsCrouching + "  stayDown=" + QRPlayer.Instance.stayDown + "  Covered()=" + Call(QRGame.Instance, "Covered")));
            Shot(s, 6.5f, "a1_f9_cover");
            Add(s, 7f, "8th floor: the fire", () => Go(3.2f, -5.95f, -1.5f, 90f, 2f));
            Shot(s, 1.5f, "a1_f8_fire");
            Add(s, 0.2f, "7th floor: the live cable", () => Go(11.3f, -8.95f, 6.9f, 270f, 4f));
            Shot(s, 1.5f, "a1_f7_cable");
            Add(s, 0.2f, "6th floor: the gas valve", () => Go(-0.6f, -11.95f, -1.5f, 80f, 2f));
            Shot(s, 1.5f, "a1_f6_gas");
            Add(s, 0.2f, "6th floor: the fallen ceiling", () => Go(7.1f, -11.95f, -1.5f, 90f, 6f));
            Shot(s, 1.5f, "a1_f6_crawl");
            Add(s, 0.2f, "5th floor: the trapped student", () => Go(8.7f, -14.95f, 7.5f, 250f, 14f));
            Shot(s, 1.5f, "a1_f5_kai");
            Add(s, 0.2f, "4th floor: the shelves", () => Go(-1f, -17.95f, -1.5f, 90f, 6f));
            Shot(s, 1.5f, "a1_f4_shelves");
            Add(s, 0.2f, "4th floor: the teacher and the beam", () => Go(7.2f, -17.95f, -2.2f, 68f, 6f));
            Shot(s, 1.5f, "a1_f4_teacher");
            Add(s, 0.2f, "3rd floor: the jammed door", () => Go(7.4f, -20.95f, 7.3f, 262f, 6f));
            Shot(s, 1.5f, "a1_f3_door");
            Add(s, 0.2f, "2nd floor: lockers and the fire door", () => Go(-1f, -23.95f, -1.5f, 90f, 2f));
            Shot(s, 1.5f, "a1_f2_door");
            Add(s, 0.2f, "1st floor: the way out", () => Go(14f, -26.95f, 6.6f, 80f, 0f));
            Shot(s, 1.5f, "a1_f1_exit");
            Add(s, 0.2f, "jobs on the way out", () =>
            {
                foreach (QRTask t in All<QRTask>())
                    Log("      " + t.transform.parent.name + "/" + t.name + " at " + t.transform.position.ToString("0.0") + ": " + t.Prompt() + "   available=" + t.Available);
            });
            Add(s, 0.2f, "go to the sports field", () => Go(20f, -26.95f, 2f, 45f, 0f));
            Shot(s, 1.2f, "a1_7_field");
            Add(s, 0.2f, "look back at the school", () => Go(31f, -26.95f, 15f, 235f, -6f));
            Shot(s, 1.2f, "a1_8_school");
            Add(s, 0.2f, "look at the Library", () => Go(24f, -26.95f, 12f, 0f, -14f));
            Shot(s, 1.2f, "a1_9_library");
            Add(s, 0.2f, "look at the round tower", () => Go(18f, -26.95f, 12f, 312f, -16f));
            Shot(s, 1.2f, "a1_10_tower");
            Add(s, 0.2f, "look at the lawn from close by", () => Go(34f, -26.95f, 2f, 120f, 18f));
            Shot(s, 1.2f, "a1_11_lawn");
            Add(s, 0.2f, "frames per second", () => Log("      " + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0") + " fps"));
        }

        static void Act2(List<Step> s)
        {
            Shot(s, 8f, "a2_1_lobby");
            Add(s, 0.2f, "look at the blocked way out", () => Go(9f, 0.05f, 4.7f, 180f, 0f));
            Shot(s, 1f, "a2_1b_exit");
            Add(s, 0.2f, "go to the canteen", () => Go(3.9f, 0.05f, 3.8f, 150f, 5f));
            Shot(s, 1f, "a2_2_canteen");
            Add(s, 0.2f, "open the fridge", () =>
            {
                foreach (QRContainer c in All<QRContainer>())
                {
                    Log("      " + Prompt(c));
                    if (c.label == "fridge") c.Interact(QRPlayer.Instance);
                }
            });
            Shot(s, 0.8f, "a2_3_fridge_open");
            Add(s, 0.2f, "take two bottles of water", () =>
            {
                int n = 0;
                foreach (QRPickup p in All<QRPickup>())
                {
                    if (n >= 2 || !p.isActiveAndEnabled || p.item != QRItem.Water) continue;
                    Log("      " + Prompt(p));
                    p.Interact(QRPlayer.Instance);
                    n++;
                }
                Log("      hands used: " + QRShelterGame.Instance.HandsUsed);
            });
            Shot(s, 0.6f, "a2_4_hands");
            Add(s, 0.2f, "go to the nurse room", () => Go(3f, 0.05f, 11.4f, 40f, 5f));
            Shot(s, 1f, "a2_5_nurse");
            Add(s, 0.2f, "go to the corridor", () => Go(4f, 0.05f, 7.5f, 90f, 0f));
            Shot(s, 1f, "a2_6_corridor");
            Add(s, 0.2f, "look at the broken ceiling and the water", () => Go(8.8f, 0.05f, 7.4f, 272f, -8f));
            Shot(s, 1f, "a2_6b_damage");
            Add(s, 0.2f, "look up at the cables", () => Go(10.6f, 0.05f, 7.9f, 108f, -20f));
            Shot(s, 1f, "a2_6c_cables");
            Add(s, 0.2f, "look at a heap", () => Go(10.6f, 0.05f, 7.9f, 122f, 22f));
            Shot(s, 1f, "a2_6d_heap");
            Add(s, 0.2f, "two people are already safe in the shelter (Amy, Mr. Lin)", () =>
            {
                QRShelterGame g = QRShelterGame.Instance;
                var saved = (List<QRSurvivor>)GetField(g, "saved");
                foreach (QRSurvivor v in All<QRSurvivor>())
                {
                    if (v.who != QRSurvivor.Who.Amy && v.who != QRSurvivor.Who.Teacher) continue;
                    v.Saved(g.shelterSpots[saved.Count]);
                    saved.Add(v);
                }
            });
            Add(s, 0.2f, "go down into the shelter", () => Go(22.2f, -2.95f, 4.3f, 215f, 8f));
            Shot(s, 1.5f, "a2_7_shelter");
            Add(s, 0.2f, "close the shelter door", () => QRShelterGame.Instance.CloseDoorEarly());
            Shot(s, 6f, "a2b_1_intro");
            Add(s, 0.2f, "begin day 1", () => Call(Days(), "NightContinue"));
            Shot(s, 2.5f, "a2b_2_day1");
            Add(s, 0.2f, "things in the shelter", () =>
            {
                foreach (QRShelterThing t in All<QRShelterThing>()) Log("      " + Prompt(t));
                foreach (QRSurvivor v in All<QRSurvivor>())
                    if (v.isActiveAndEnabled) Log("      " + Prompt(v));
            });
            Add(s, 0.2f, "look at the boxes", () => Go(23.9f, -2.95f, 1.9f, 180f, 18f));
            Shot(s, 1f, "a2b_3_boxes");
            Add(s, 0.2f, "take water and drink it at the mat", () =>
            {
                Thing(QRShelterThing.Kind.Water).Interact(QRPlayer.Instance);
                Thing(QRShelterThing.Kind.Water).Interact(QRPlayer.Instance);
                Thing(QRShelterThing.Kind.Mat).Interact(QRPlayer.Instance);
                foreach (QRSurvivor v in All<QRSurvivor>())
                    if (v.isActiveAndEnabled && v.Available) { Log("      " + Prompt(v)); v.Interact(QRPlayer.Instance); break; }
            });
            Add(s, 0.3f, "look at the people", () => Go(21.6f, -2.95f, 3.6f, 262f, 6f));
            Shot(s, 1f, "a2b_4_people");
            Add(s, 0.2f, "open today's event at the lamp", () => Thing(QRShelterThing.Kind.Lamp).Interact(QRPlayer.Instance));
            Shot(s, 1f, "a2b_5_event");
            Add(s, 0.2f, "choose answer 2", () => Call(Days(), "Choose", 1));
            Shot(s, 1f, "a2b_6_result");
            Add(s, 0.2f, "close the event, jump to day 2 and sleep", () =>
            {
                Call(Days(), "CloseChoice");
                SetField(Days(), "day", 2);
                Thing(QRShelterThing.Kind.Mat).Interact(QRPlayer.Instance);
                Thing(QRShelterThing.Kind.Mat).Interact(QRPlayer.Instance);
            });
            Shot(s, 3.5f, "a2b_7_night");
            Add(s, 0.2f, "wake up on day 3", () => Call(Days(), "NightContinue"));
            Add(s, 2f, "open the event at the crack", () => Thing(QRShelterThing.Kind.Crack).Interact(QRPlayer.Instance));
            Shot(s, 1f, "a2b_8_crack_event");
            Add(s, 0.2f, "knock back, close", () => { Call(Days(), "Choose", 1); });
            Add(s, 0.8f, "close the event", () => Call(Days(), "CloseChoice"));
            Add(s, 0.3f, "look at the crack", () => Go(22.9f, -2.95f, 4.4f, 86f, 12f));
            Shot(s, 1.2f, "a2b_9_underfolk");
        }

        static void Act3(List<Step> s)
        {
            Shot(s, 3f, "a3_1_intro");
            Shot(s, 14f, "a3_2_meadow");
            Add(s, 0.2f, "look north", () => Go(0f, 0.05f, -8f, 20f, -4f));
            Shot(s, 1.2f, "a3_3_north");
            Add(s, 0.2f, "look south", () => Go(-6f, 0.05f, 2f, 200f, -6f));
            Shot(s, 1.2f, "a3_4_south");
            Add(s, 0.2f, "look west", () => Go(10f, 0.05f, 6f, 300f, -2f));
            Shot(s, 1.2f, "a3_5_west");
            Add(s, 0.2f, "look at the hamlet", () => Go(-3.6f, 0.05f, 0.6f, 288f, -5f));
            Shot(s, 1.2f, "a3_5b_village");
            Add(s, 0.2f, "stand in front of the long house", () => Go(-7.9f, 0.05f, 4.4f, 262f, -8f));
            Shot(s, 1.2f, "a3_5c_house");
            Add(s, 0.2f, "go inside", () => Go(-12.4f, 0.45f, 4.2f, 205f, 4f));
            Shot(s, 1.2f, "a3_5d_inside");
            Add(s, 0.2f, "look at the well", () => Go(-4.2f, 0.05f, 7.6f, 222f, 0f));
            Shot(s, 1.2f, "a3_5e_well");
            Add(s, 0.2f, "look at the house with the porch", () => Go(-5.6f, 0.05f, 8.8f, 300f, -10f));
            Shot(s, 1.2f, "a3_5f_porch");
            Add(s, 0.2f, "look at the store and the old stones", () => Go(6.6f, 0.05f, 3.6f, 96f, -6f));
            Shot(s, 1.2f, "a3_5g_store");
            Add(s, 0.2f, "look at the ruins", () => Go(9.6f, 0.05f, 5.6f, 28f, 4f));
            Shot(s, 1.2f, "a3_5h_ruins");
            Add(s, 0.2f, "look at a lantern and the fence", () => Go(0.4f, 0.05f, -20.5f, 4f, -9f));
            Shot(s, 1.2f, "a3_5i_lantern");
            Add(s, 0.2f, "frames per second (before the spells)", () => Log("      " + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0") + " fps"));
            Add(s, 0.2f, "look at a tree in blossom", () => Go(-15.6f, 0.05f, 17.6f, 316f, -24f));
            Shot(s, 1.2f, "a3_6b_blossom");
            Add(s, 0.2f, "stand next to a leafy tree", () => Go(-2.5f, 0.05f, -17.5f, 309f, -14f));
            Shot(s, 1.2f, "a3_6_tree");
            Add(s, 0.2f, "stand next to a pine", () => Go(3.5f, 0.05f, -21f, 54f, -16f));
            Shot(s, 1.2f, "a3_7_pine");
            Add(s, 0.2f, "look down at the grass", () => Go(3f, 0.05f, -3f, 45f, 25f));
            Shot(s, 1.2f, "a3_8_grass");
            Add(s, 0.3f, "aim", () => Aim(120f, 6f));
            Add(s, 0.3f, "cast fire", () => CastSpell(0));
            Shot(s, 0.9f, "a3_9_fire");
            Add(s, 0.3f, "set the grass on fire", () =>
            {
                IsekaiWorld.Instance.Ignite(new Vector3(6.5f, 0f, -11f), 2.6f, 1f);
                Go(2.6f, 0.05f, -14.6f, 46f, 2f);
            });
            Shot(s, 2.6f, "a3_9b_grassfire");
            Add(s, 0.2f, "go close to the flames", () => Go(4.4f, 0.05f, -12.8f, 48f, 4f));
            Shot(s, 1.2f, "a3_9c_flames");
            Add(s, 0.2f, "go back", () => Go(3f, 0.05f, -3f, 45f, 0f));
            Add(s, 0.5f, "aim", () => Aim(60f, 2f));
            Add(s, 0.3f, "cast explosion", () => CastSpell(4));
            Shot(s, 2.3f, "a3_10_explosion_charge");
            Shot(s, 1.25f, "a3_10_explosion");
            Shot(s, 1.6f, "a3_10b_billows");
            Shot(s, 3f, "a3_10c_smoke");
            Add(s, 0.2f, "frames per second", () => Log("      " + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0") + " fps (after the explosion)"));
            Add(s, 3f, "aim", () => Aim(200f, 10f));
            Add(s, 0.3f, "cast frost", () => CastSpell(1));
            Shot(s, 0.6f, "a3_11_frost");
            Shot(s, 1.1f, "a3_11b_ice");
            Add(s, 0.5f, "aim", () => Aim(280f, 10f));
            Add(s, 0.3f, "cast growth", () => CastSpell(3));
            Shot(s, 1.6f, "a3_12_growth");
            Add(s, 1.2f, "aim", () => Aim(340f, 6f));
            Add(s, 0.3f, "cast tornado", () => CastSpell(6));
            Shot(s, 0.95f, "a3_13_tornado_gather");
            Shot(s, 2.6f, "a3_13b_tornado");
            Add(s, 0.2f, "frames per second", () => Log("      " + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0") + " fps (tornado)"));
            Add(s, 0.2f, "look up at the cloud", () => Aim(340f, -32f));
            Shot(s, 1f, "a3_13c_cloud");
            Add(s, 8.5f, "stand on the path and aim at open ground", () => Go(0f, 0.05f, -20f, 0f, 4f));
            Add(s, 0.4f, "cast singularity", () => CastSpell(5));
            Add(s, 0.1f, "look up at it", () => Aim(0f, -13f));
            Shot(s, 1.2f, "a3_14_singularity_open");
            Shot(s, 1.6f, "a3_14_singularity");
            Add(s, 0.2f, "frames per second", () => Log("      " + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0") + " fps (singularity)"));
            Shot(s, 2.75f, "a3_14b_shut");
            Shot(s, 0.5f, "a3_14c_nova");
            Add(s, 1.5f, "go back", () => Go(3f, 0.05f, -3f, 30f, 4f));
            Add(s, 0.3f, "cast thunder", () => CastSpell(2));
            Shot(s, 0.3f, "a3_15_thunder");
            // a tornado over burning grass becomes a pillar of fire
            Add(s, 1.5f, "set the grass on fire again", () =>
            {
                Go(3f, 0.05f, -3f, 150f, 5f);
                Vector3 f = QRPlayer.Instance.transform.forward;
                IsekaiWorld.Instance.Grow(QRPlayer.Instance.transform.position + f * 22f, 9f);
                IsekaiWorld.Instance.Ignite(QRPlayer.Instance.transform.position + f * 22f, 7f, 1f);
            });
            Add(s, 0.6f, "cast tornado into the fire", () =>
            {
                CastSpell(6);
            });
            Shot(s, 5.5f, "a3_13d_firetornado");
            Add(s, 0.5f, "look at the leaves from close by", () => Go(-5.5f, 0.05f, -15f, 300f, -38f));
            Shot(s, 1.2f, "a3_16_leaves");
            Add(s, 0.2f, "look at the flowers from close by", () => Go(-12f, 0.05f, -4f, 150f, 38f));
            Shot(s, 1.4f, "a3_17_flowers");
            Add(s, 0.2f, "frames per second", () => Log("      " + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0") + " fps"));
        }

        static void Aim(float yaw, float pitch)
        {
            Vector3 p = QRPlayer.Instance.transform.position;
            Go(p.x, p.y, p.z, yaw, pitch);
        }

        static void CastSpell(int spell)
        {
            List<IsekaiSpells> all = All<IsekaiSpells>();
            if (all.Count == 0) throw new System.Exception("no IsekaiSpells in the scene");
            all[0].Select(spell);
            Call(all[0], "Cast");
        }
    }
}
