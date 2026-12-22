using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace QuakeReady
{
    // The game flow from the proposal:
    // Tutorial -> Class -> phone alarm -> Earthquake (40 s, 5 s to take cover) -> Evacuate
    // (flashlight, corridor, Amy, no elevator, stairs, aftershock) -> Assembly point -> result board.
    // 3 hearts and a 10:00 timer (starts at the alarm). 0 hearts or time up = an aftershock blocks the way out
    // and the story goes on in Act 2 (the shelter). Without the Act 2 scene the player respawns in the classroom.
    public class QRGame : MonoBehaviour
    {
        public enum Phase { Tutorial, Class, Alarm, Quake, Evacuate, Done }

        public static QRGame Instance { get; private set; }
        public static bool skipTutorial;      // after a respawn the tutorial is skipped

        [Header("Rules")]
        public int maxHearts = 3;
        public float timeLimit = 900f;        // 15 minutes to get out; after that the story goes on in the shelter (Act 2)
        public float quakeLength = 40f;
        public float coverWindow = 7f;

        [Header("Scene")]
        public Transform spawnPoint;
        public GameObject classroomDoor;
        public Light[] normalLights;
        public Light[] emergencyLights;
        public QRNPC[] npcs;
        public ParticleSystem dust;

        public Phase phase { get; private set; }
        public int hearts;
        public float timeLeft;
        public float shake;                   // read by the player camera and the lamps

        QRHud hud;
        QRPlayer player;
        AudioSource sfx, rumble;
        float phaseT, crouchT, coverTime = -1f, holdTime, aftershockT;
        int tutStep, coverCount, mistakes;
        bool coverChecked, helpedAmy, hasFlashlight, respawning, paused;
        // a big aftershock on the way out: how long it has been shaking, how long it will, the things that fall, was cover taken
        float shockT = -1f, shockLen;
        int shockWave, shocks, shocksCovered, rescued, tasksDone;
        bool shockChecked, shockCovered;
        string shockHint;
        readonly HashSet<string> items = new HashSet<string>();
        Vector3 tutStart;

        void Awake()
        {
            Instance = this;
            QRInput.SetScheme(0, 1, true);     // hold left mouse = walk, right mouse = use, scroll = crouch
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            rumble = gameObject.AddComponent<AudioSource>();
            rumble.playOnAwake = false;
            rumble.loop = true;
            rumble.volume = 0.8f;
        }

        void Start()
        {
            Time.timeScale = 1f;
            hud = QRHud.Instance;
            player = QRPlayer.Instance;
            hearts = maxHearts;
            // The 3D escape and the 360 lesson (QR360Tour) are one story: a finished lesson gives one more minute here,
            // and every safety tip read there 5 more seconds (60 at most).
            int lessonBonus = 0;
            timeLimit += lessonBonus;
            timeLeft = timeLimit;
            SetPower(true);
            if (player != null && spawnPoint != null) player.Teleport(spawnPoint.position, spawnPoint.rotation);
            if (hud != null)
            {
                hud.SetHearts(hearts);
                hud.SetTime(timeLeft);
                hud.SetBanner(null);
                hud.SetPrompt(null);
            }
            if (skipTutorial)
            {
                Enter(Phase.Class);
                if (QRFlow.loops > 0) Toast("A second chance! You remember everything: Drop, Cover, Hold On.", new Color(0.6f, 0.9f, 1f));
                else Toast("Try again! You have " + maxHearts + " hearts and " + Clock(timeLimit) + ".", new Color(1f, 0.85f, 0.4f));
            }
            else Enter(Phase.Tutorial);
            if (lessonBonus > 0) Toast("Bonus: +" + Clock(lessonBonus) + " on the clock.", new Color(0.5f, 1f, 0.6f));
        }

        // ------------------------------------------------------------ phases
        void Enter(Phase p)
        {
            phase = p;
            phaseT = 0f;
            switch (p)
            {
                case Phase.Tutorial:
                    tutStep = 0;
                    if (player != null) tutStart = player.transform.position;
                    SetGoal("Tutorial: learn the controls");
                    break;
                case Phase.Class:
                    SetGoal("Listen to Mr. Lin");
                    Hint("Mr. Lin: Good morning class! Today we talk about earthquakes in Taiwan...");
                    break;
                case Phase.Alarm:
                    sfx.PlayOneShot(QRAudio.Alarm);
                    if (hud != null) hud.SetBanner("EARTHQUAKE ALERT  地震警報");
                    Hint("Your phone: Strong earthquake! Protect yourself!");
                    break;
                case Phase.Quake:
                    rumble.clip = QRAudio.Rumble;
                    rumble.Play();
                    if (dust != null) dust.Play();
                    foreach (var n in npcs) if (n != null) n.OnQuake();
                    SetGoal("Take cover under a desk!");
                    break;
                case Phase.Evacuate:
                    shake = 0f;
                    rumble.Stop();
                    if (dust != null) dust.Stop();
                    SetPower(false);
                    if (classroomDoor != null) { classroomDoor.SetActive(false); sfx.PlayOneShot(QRAudio.Door); }
                    foreach (var n in npcs) if (n != null) n.OnEvacuate();
                    if (hud != null) hud.SetBanner(null);
                    if (player != null)
                    {
                        // in a damaged building nobody runs: "do not push, do not run, do not shout"
                        player.walkSpeed = Mathf.Min(player.walkSpeed, 2.6f);
                        player.runSpeed = Mathf.Min(player.runSpeed, 3.1f);
                    }
                    SetGoal("Take the flashlight on the teacher's desk");
                    Hint("Mr. Lin: The shaking stopped! Take the flashlight and walk out. Do NOT use the elevator!");
                    break;
                case Phase.Done:
                    shake = 0f;
                    foreach (var n in npcs) if (n != null) n.OnDone();
                    SetGoal("Mission complete");
                    Hint("Press R to play again  ·  F1 menu");
                    if (hud != null) hud.ShowResult(ResultText());
                    sfx.PlayOneShot(QRAudio.Ding);
                    break;
            }
        }

        void Update()
        {
            QRFlow.Hotkeys();
            if (paused) return;
            float dt = Time.deltaTime;
            phaseT += dt;

            // the timer starts with the phone alarm
            if (phase >= Phase.Alarm && phase < Phase.Done && !respawning)
            {
                timeLeft -= dt;
                if (hud != null) hud.SetTime(timeLeft);
                if (timeLeft <= 0f) { Respawn("Time is up!"); return; }
            }

            switch (phase)
            {
                case Phase.Tutorial: UpdateTutorial(dt); break;
                case Phase.Class: if (phaseT > 6f) Enter(Phase.Alarm); break;
                case Phase.Alarm:
                    shake = Mathf.Lerp(0f, 0.015f, phaseT / 3f);
                    if (phaseT > 3f) Enter(Phase.Quake);
                    break;
                case Phase.Quake: UpdateQuake(dt); break;
                case Phase.Evacuate:
                    if (shockT >= 0f) UpdateShock(dt);
                    else if (aftershockT > 0f) { aftershockT -= dt; shake = aftershockT > 0f ? 0.04f : 0f; }
                    break;
                case Phase.Done:
                    if (QRInput.RestartDown()) StartCoroutine(Reload(false, 0f));
                    break;
            }
        }

        void UpdateTutorial(float dt)
        {
            if (player == null) return;
            if (QRInput.SubmitDown())          // Enter: skip the tutorial
            {
                Enter(Phase.Class);
                return;
            }
            switch (tutStep)
            {
                case 0:
                    Hint(QRPlayer.vr ? "Mr. Lin: Welcome! Walk with the LEFT stick (or walk for real). Turn with the RIGHT stick. Look around!"
                                     : "Mr. Lin: Welcome! Walk with W A S D (or hold the LEFT mouse button) and look around with the mouse.");
                    Vector3 d = player.transform.position - tutStart; d.y = 0f;
                    if (d.magnitude > 2f) tutStep = 1;
                    break;
                case 1:
                    Hint(QRPlayer.vr ? "Mr. Lin: Good! Now crouch down for real (or press B)."
                                     : "Mr. Lin: Good! Now hold C to crouch down (or scroll the mouse wheel DOWN).");
                    crouchT = player.IsCrouching ? crouchT + dt : 0f;
                    if (crouchT > 0.6f) tutStep = 2;
                    break;
                case 2:
                    Hint(QRPlayer.vr ? "Mr. Lin: In an earthquake we hide under a desk. Crouch and get under a free desk (or put your hand on it and press GRIP).   [A = skip]"
                                     : "Mr. Lin: In an earthquake we hide under a desk. Walk to any free desk and press E to get under it (or stay crouched and crawl under).   [Enter = skip]");
                    if (Covered()) { tutStep = 3; phaseT = 0f; Toast("Safe spot found!", new Color(0.5f, 1f, 0.6f)); }
                    break;
                case 3:
                    Hint("Mr. Lin: Perfect! Remember this. Now walk out from under the desk (you stand up by yourself), class is starting.");
                    if (phaseT > 3f) Enter(Phase.Class);
                    break;
            }
        }

        void UpdateQuake(float dt)
        {
            float t = phaseT;
            // strong in the middle, weaker at the end
            shake = t < 2f ? Mathf.Lerp(0.02f, 0.09f, t / 2f) : (t > quakeLength - 6f ? Mathf.Lerp(0.09f, 0f, (t - (quakeLength - 6f)) / 6f) : 0.09f);
            for (int i = 0; i < QRFalling.All.Count; i++)
            {
                QRFalling f = QRFalling.All[i];
                if (f != null && f.wave == 0 && !f.released && t >= f.releaseTime) f.Release();
            }

            bool covered = Covered();
            if (t <= coverWindow)
            {
                if (covered && coverTime < 0f) { coverTime = t; Toast("Good! You took cover in " + t.ToString("0.0") + " s", new Color(0.5f, 1f, 0.6f)); }
                if (hud != null) hud.SetBanner(coverTime < 0f ? "EARTHQUAKE!  Take cover: " + Mathf.CeilToInt(coverWindow - t) : "EARTHQUAKE!  Hold on!");
            }
            else
            {
                if (!coverChecked)
                {
                    coverChecked = true;
                    if (coverTime < 0f) Damage("You did not take cover in time!");
                }
                if (hud != null) hud.SetBanner("Hold on until the shaking stops: " + Mathf.CeilToInt(quakeLength - t) + " s");
            }
            if (covered && (QRPlayer.vr ? QRPlayer.vrHoldingCover : QRInput.InteractHeld())) holdTime += dt;
            if (QRPlayer.vr)
                Hint(covered ? (QRPlayer.vrHoldingCover ? "HOLD ON! Keep holding the desk leg until the shaking stops."
                                                        : "Good! Now GRAB a desk leg (GRIP) and hold on.")
                             : "Mr. Lin: Get under a desk! Crouch down and crawl under it (or put your hand on it and press GRIP).");
            else
                Hint(covered ? "Good! Hold E (or the right mouse button) to grip the desk leg and stay down."
                             : "Mr. Lin: Get under a desk! Walk to a desk and press E (or hold C and crawl under it).");
            if (t >= quakeLength) Enter(Phase.Evacuate);
        }

        // ------------------------------------------------------------ called by zones / objects
        public void EnterCover(int delta) { coverCount = Mathf.Max(0, coverCount + delta); }
        bool Covered() { return coverCount > 0 && player != null && player.IsCrouching; }

        public void Damage(string reason)
        {
            if (phase == Phase.Done || respawning) return;
            hearts--;
            mistakes++;
            if (hud != null) { hud.SetHearts(hearts); hud.RedFlash(); }
            if (hearts <= 0) { Respawn(reason + "  No hearts left!"); return; }
            Toast(reason + "  -1 heart", new Color(1f, 0.45f, 0.4f));
        }

        // ------------------------------------------------------------ the way out: aftershocks, things to carry, jobs
        // A big aftershock: the ground shakes for 'seconds'. Drop, cover, hold on: crouched under a table or beside an inner wall
        // within the first seconds, or it costs a heart. The loose things with this wave number fall.
        public void BigAftershock(float seconds, int wave, string hint)
        {
            if (phase != Phase.Evacuate || shockT >= 0f) return;
            shockT = 0f;
            shockLen = seconds;
            shockWave = wave;
            shockChecked = false;
            shockCovered = false;
            shockHint = string.IsNullOrEmpty(hint) ? "Drop, cover, hold on! Go to the table and press E to get under it." : hint;
            shocks++;
            rumble.clip = QRAudio.Rumble;
            rumble.Play();
            sfx.PlayOneShot(QRAudio.Alarm);
            if (dust != null && player != null)
            {
                dust.transform.position = player.transform.position + Vector3.up * 3f;
                dust.Play();
            }
            if (hud != null) hud.RedFlash();
        }

        public bool Shaking { get { return phase == Phase.Quake || shockT >= 0f; } }

        void UpdateShock(float dt)
        {
            const float window = 6f;
            shockT += dt;
            float t = shockT;
            shake = t < 1.5f ? Mathf.Lerp(0.02f, 0.075f, t / 1.5f) : (t > shockLen - 4f ? Mathf.Lerp(0.075f, 0f, (t - (shockLen - 4f)) / 4f) : 0.075f);
            for (int i = 0; i < QRFalling.All.Count; i++)
            {
                QRFalling f = QRFalling.All[i];
                if (f != null && f.wave == shockWave && !f.released && t >= f.releaseTime) f.Release();
            }
            bool covered = Covered();
            if (player != null) player.quakeSlow = covered ? 1f : 0.4f;       // nobody walks well on a shaking floor
            if (covered && !shockCovered)
            {
                shockCovered = true;
                if (!shockChecked) { shocksCovered++; Toast("Good! You took cover in " + t.ToString("0.0") + " s", new Color(0.5f, 1f, 0.6f)); }
            }
            if (t <= window)
            {
                if (hud != null) hud.SetBanner(shockCovered ? "AFTERSHOCK!  Hold on!" : "AFTERSHOCK!  Take cover: " + Mathf.CeilToInt(window - t));
            }
            else
            {
                if (!shockChecked)
                {
                    shockChecked = true;
                    if (!shockCovered) Damage("You did not take cover in time!");
                }
                if (hud != null) hud.SetBanner("Hold on until the shaking stops: " + Mathf.CeilToInt(shockLen - t) + " s");
            }
            Hint(covered ? "Good! Stay down and protect your head until the shaking stops." : shockHint);
            if (t >= shockLen)
            {
                shockT = -1f;
                shake = 0f;
                if (player != null) player.quakeSlow = 1f;
                rumble.Stop();
                if (dust != null) dust.Stop();
                if (hud != null) hud.SetBanner(null);
                Hint("The shaking stopped. Keep going down - there may be more aftershocks.");
            }
        }

        public bool Has(string item) { return items.Contains(item); }

        public void Give(string item, string say)
        {
            items.Add(item);
            sfx.PlayOneShot(QRAudio.Ding);
            if (!string.IsNullOrEmpty(say)) Toast(say, new Color(0.6f, 0.9f, 1f));
        }

        // a job on the way out is done (rubble cleared, a door forced, somebody freed)
        public void TaskDone(string say, bool rescue)
        {
            tasksDone++;
            if (rescue) rescued++;
            sfx.PlayOneShot(QRAudio.Ding);
            if (!string.IsNullOrEmpty(say)) Toast(say, new Color(0.5f, 1f, 0.6f));
        }

        public void Warn(string say) { Toast(say, new Color(1f, 0.85f, 0.4f)); }
        public void Say(string say) { Hint(say); }
        public void Banner(string say) { if (hud != null && shockT < 0f) hud.SetBanner(say); }

        public void TookFlashlight()
        {
            hasFlashlight = true;
            SetGoal("Leave the classroom and go to the stairs (east). You are on the 10th floor.");
            Hint("Do not run, do not push, do not shout. Watch out for glass and smoke. Help anyone who is hurt.");
        }

        public void HelpedAmy()
        {
            helpedAmy = true;
            Toast("You helped Amy! She follows you.  +100", new Color(0.5f, 1f, 0.6f));
        }

        public void Aftershock()
        {
            aftershockT = 3f;
            Toast("Aftershock! Hold the handrail.", new Color(1f, 0.85f, 0.4f));
        }

        public void ReachAssembly()
        {
            if (phase != Phase.Evacuate) return;
            Enter(Phase.Done);
        }

        public void SetGoal(string s) { if (hud != null) hud.SetGoal(s); }
        void Hint(string s) { if (hud != null) hud.SetHint(s); }
        void Toast(string s, Color c) { if (hud != null) hud.Toast(s, c); }

        public void TogglePause()
        {
            if (respawning || phase == Phase.Done) return;
            paused = !paused;
            Time.timeScale = paused ? 0f : 1f;
            if (!QRPlayer.vr)
            {
                Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = paused;
            }
            if (paused) rumble.Pause(); else rumble.UnPause();
            if (hud != null) hud.ShowPause(paused);
        }

        void SetPower(bool on)
        {
            if (normalLights != null) foreach (var l in normalLights) if (l != null) l.enabled = on;
            if (emergencyLights != null) foreach (var l in emergencyLights) if (l != null) l.enabled = !on;
        }

        void Respawn(string why)
        {
            if (respawning) return;
            respawning = true;
            if (player != null) player.controlsLocked = true;
            if (QRFlow.CanLoad(QRFlow.Shelter))
            {
                // Act 1 is lost: a big aftershock blocks the way out, the story goes on in the shelter (Act 2)
                QRFlow.failReason = why;
                rumble.clip = QRAudio.Rumble;
                rumble.Play();
                if (hud != null)
                {
                    hud.SetBanner("AFTERSHOCK!  The way out has collapsed!");
                    hud.RedFlash();
                    hud.Toast(why + "  You are trapped inside the school...", new Color(1f, 0.45f, 0.4f), 4f);
                }
                StartCoroutine(GoToShelter());
                return;
            }
            Toast(why + "  Back to the classroom...", new Color(1f, 0.45f, 0.4f));
            StartCoroutine(Reload(true, 2.5f));
        }

        IEnumerator GoToShelter()
        {
            float t = 0f;
            while (t < 4f)
            {
                t += Time.unscaledDeltaTime;
                shake = 0.1f;
                yield return null;
            }
            shake = 0f;
            QRFlow.Load(QRFlow.Shelter);
        }

        static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return string.Format("{0:00}:{1:00}", s / 60, s % 60);
        }

        IEnumerator Reload(bool skip, float delay)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            skipTutorial = skip;
            Time.timeScale = 1f;
            Scene s = SceneManager.GetActiveScene();
            if (s.buildIndex >= 0) SceneManager.LoadScene(s.buildIndex);
            else SceneManager.LoadScene(s.name);
        }

        string ResultText()
        {
            int coverPts = coverTime < 0f ? 0 : (coverTime <= 2.5f ? 200 : 120);
            int heartPts = hearts * 100;
            int holdPts = holdTime > quakeLength * 0.4f ? 50 : 0;
            int amyPts = helpedAmy ? 100 : 0;
            int timePts = Mathf.RoundToInt(Mathf.Max(0f, timeLeft));
            int shockPts = shocksCovered * 60, rescuePts = rescued * 100;
            int total = 200 + coverPts + heartPts + holdPts + amyPts + shockPts + rescuePts + Mathf.Min(timePts, 400);
            string grade = total >= 1100 ? "A" : total >= 800 ? "B" : "C";
            // shared with the 360 lesson (QR360Tour) and the menu
            int best3D = Mathf.Max(total, PlayerPrefs.GetInt("QR_3D_Best", 0));
            PlayerPrefs.SetInt("QR_3D_Won", 1);          // the 360 lesson gives +0:30 for it
            PlayerPrefs.SetInt("QR_3D_Best", best3D);
            PlayerPrefs.Save();
            float used = timeLimit - timeLeft;
            return "MISSION COMPLETE\n\n" +
                   "Time used:  " + string.Format("{0:00}:{1:00}", (int)used / 60, (int)used % 60) + "   (+" + timePts + ")\n" +
                   "Hearts left:  " + hearts + " / " + maxHearts + "   (+" + heartPts + ")\n" +
                   "Took cover:  " + (coverTime < 0f ? "too late" : coverTime.ToString("0.0") + " s") + "   (+" + coverPts + ")\n" +
                   "Held the desk leg:  " + (holdPts > 0 ? "yes" : "no") + "   (+" + holdPts + ")\n" +
                   "Helped Amy:  " + (helpedAmy ? "yes" : "no") + "   (+" + amyPts + ")\n" +
                   "Aftershocks, took cover:  " + shocksCovered + " / " + shocks + "   (+" + shockPts + ")\n" +
                   "People freed:  " + rescued + "   (+" + rescuePts + ")\n" +
                   "Mistakes:  " + mistakes + "\n\n" +
                   "SCORE  " + total + "   Grade " + grade + "\n" +
                   "Best score:  " + best3D + "\n\n" +
                   "Press R to play again";
        }
    }
}
