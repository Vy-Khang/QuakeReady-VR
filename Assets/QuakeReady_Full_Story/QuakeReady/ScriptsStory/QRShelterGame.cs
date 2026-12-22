using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace QuakeReady
{
    // Act 2 - "180 seconds". The way out of the school has collapsed and rescue will take days.
    // The player has 3:00 to carry supplies (4 hands) and bring people down to the shelter under the school.
    //   inside the shelter when the time is up  -> Act 2B, fourteen days under the school (QRShelterDays)
    //   not inside the shelter                  -> the building collapses -> Act 3 (another world)
    public class QRShelterGame : MonoBehaviour
    {
        public const int MaxHands = 4;
        public static QRShelterGame Instance { get; private set; }

        enum State { Intro, Run, Sealing, Days, Collapse, Over }

        [Header("Rules")]
        public float runTime = 180f;
        public float introTime = 7f;

        [Header("Scene")]
        public Transform spawnPoint;
        public Vector3 shelterMin = new Vector3(18.1f, -3.3f, -0.1f);
        public Vector3 shelterMax = new Vector3(25f, -0.3f, 5.75f);
        public Transform[] shelterSpots;     // where rescued people sit
        public Transform supplyPoint;        // the shelf where carried supplies appear
        public GameObject shelterDoor;       // shown (closed) when the run ends
        public Light[] lights;               // flicker in the aftershocks
        public ParticleSystem dust;

        public bool Scavenging { get { return state == State.Run || state == State.Intro; } }
        public int HandsUsed { get { return hands.Count + (carried != null ? 3 : 0); } }
        public int FreeHands { get { return MaxHands - HandsUsed; } }
        public bool PlayerInShelter { get { return player != null && InShelter(player.transform.position); } }

        readonly List<QRItem> hands = new List<QRItem>();
        readonly List<QRSurvivor> followers = new List<QRSurvivor>();
        readonly List<QRSurvivor> saved = new List<QRSurvivor>();
        readonly int[] stock = new int[QRItems.Count];
        QRSurvivor carried;
        QRPlayer player;
        State state;
        float timeLeft, introT, nextQuake, toastUntil;
        int supplyCount;
        AudioSource sfx, rumble;

        // HUD (made in code)
        GameObject hudRoot, bannerRoot, promptRoot, toastRoot, pauseRoot;
        Text timerText, bannerText, stockText, handsText, promptText, toastText, centerText;
        Image redFlash, fade;

        static readonly Color Good = new Color(0.5f, 1f, 0.6f);
        static readonly Color Warn = new Color(1f, 0.85f, 0.4f);
        static readonly Color Bad = new Color(1f, 0.45f, 0.4f);

        void Awake()
        {
            Instance = this;
            QRInput.SetScheme(0, 1, true);     // hold left mouse = walk, right mouse = use, scroll = crouch
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            rumble = gameObject.AddComponent<AudioSource>();
            rumble.playOnAwake = false;
            rumble.loop = true;
            rumble.volume = 0.7f;
            rumble.clip = QRAudio.Rumble;
        }

        void Start()
        {
            Time.timeScale = 1f;
            player = QRPlayer.Instance;
            if (player != null && spawnPoint != null) player.Teleport(spawnPoint.position, spawnPoint.rotation);
            QRInteractor.PromptSink = SetPrompt;
            QRPlayer.PauseChanged += OnPause;
            BuildHud();
            if (shelterDoor != null) shelterDoor.SetActive(false);
            timeLeft = runTime;
            nextQuake = runTime - 25f;
            introT = introTime;
            state = State.Intro;
            SetTimer(runTime);
            SetBanner("AFTERSHOCK!  The way out has collapsed. Rescue will take days.");
            if (!string.IsNullOrEmpty(QRFlow.failReason)) Toast(QRFlow.failReason, Bad, 4f);
            RefreshHud();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            QRInteractor.PromptSink = null;
            QRPlayer.extraShake = 0f;
        }

        void OnPause(bool paused)
        {
            if (pauseRoot != null) pauseRoot.SetActive(paused);
            if (paused) rumble.Pause(); else rumble.UnPause();
        }

        // ------------------------------------------------------------------ HUD
        void BuildHud()
        {
            Canvas canvas = QRUi.MakeCanvas("Shelter_HUD", 5);
            Transform c = canvas.transform;
            Color panel = new Color(0f, 0f, 0f, 0.55f);
            Vector2 topLeft = new Vector2(0f, 1f), topCentre = new Vector2(0.5f, 1f), topRight = new Vector2(1f, 1f);
            Vector2 botLeft = new Vector2(0f, 0f), botCentre = new Vector2(0.5f, 0f), botRight = new Vector2(1f, 0f), centre = new Vector2(0.5f, 0.5f);

            redFlash = QRUi.FullScreen("Red_Flash", c, new Color(0.8f, 0.05f, 0.05f, 0f));
            hudRoot = QRUi.Fill("HUD", c, 0f).gameObject;
            Transform h = hudRoot.transform;

            Image tp = QRUi.Panel("Timer", h, topCentre, topCentre, new Vector2(0f, -30f), new Vector2(300f, 100f), panel);
            timerText = QRUi.Label(tp.transform, "03:00", 64, Color.white, TextAnchor.MiddleCenter, true);

            Image bp = QRUi.Panel("Banner", h, topCentre, topCentre, new Vector2(0f, -145f), new Vector2(740f, 110f), new Color(0.78f, 0.12f, 0.1f, 0.92f));
            bannerText = QRUi.Label(bp.transform, "", 32, Color.white, TextAnchor.MiddleCenter, true);
            bannerRoot = bp.gameObject;
            bannerRoot.SetActive(false);

            Image gp = QRUi.Panel("Goal", h, topLeft, topLeft, new Vector2(30f, -30f), new Vector2(560f, 190f), panel);
            QRUi.Label(gp.transform,
                "GOAL\n1. Search the rooms: open fridges, cupboards, boxes\n2. Help the people you meet\n3. Carry everything DOWN to the shelter (B1)\n4. Be inside the shelter before 00:00",
                23, Color.white, TextAnchor.UpperLeft, false);

            Image sp = QRUi.Panel("Stock", h, topRight, topRight, new Vector2(-30f, -30f), new Vector2(520f, 330f), panel);
            stockText = QRUi.Label(sp.transform, "", 23, Color.white, TextAnchor.UpperLeft, false);

            Image hp = QRUi.Panel("Hands", h, botLeft, botLeft, new Vector2(30f, 30f), new Vector2(600f, 70f), panel);
            handsText = QRUi.Label(hp.transform, "", 26, Warn, TextAnchor.MiddleLeft, true);

            Image kp = QRUi.Panel("Keys", h, botRight, botRight, new Vector2(-30f, 30f), new Vector2(1200f, 70f), panel);
            QRUi.Label(kp.transform, "Walk: W A S D or hold LEFT mouse   ·   Run: Shift   ·   Take / open / help: E, RIGHT mouse or click on it   ·   Pause: Esc",
                22, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter, false);

            Image pp = QRUi.Panel("Prompt", h, botCentre, botCentre, new Vector2(0f, 150f), new Vector2(1150f, 64f), new Color(0f, 0f, 0f, 0.7f));
            promptText = QRUi.Label(pp.transform, "", 27, Warn, TextAnchor.MiddleCenter, true);
            promptRoot = pp.gameObject;
            promptRoot.SetActive(false);

            Image op = QRUi.Panel("Toast", h, centre, centre, new Vector2(0f, -210f), new Vector2(1400f, 80f), new Color(0f, 0f, 0f, 0.65f));
            toastText = QRUi.Label(op.transform, "", 28, Color.white, TextAnchor.MiddleCenter, true);
            toastRoot = op.gameObject;
            toastRoot.SetActive(false);

            Image cross = QRUi.Panel("Crosshair", h, centre, centre, Vector2.zero, new Vector2(8f, 8f), new Color(1f, 1f, 1f, 0.8f));
            cross.sprite = QRUi.Circle;

            fade = QRUi.FullScreen("Fade", c, new Color(0f, 0f, 0f, 0f));
            centerText = QRUi.TextBox("Center_Text", c, centre, centre, Vector2.zero, new Vector2(1500f, 400f), "", 48, Color.white, TextAnchor.MiddleCenter, true);

            Image pz = QRUi.Panel("Pause", c, centre, centre, Vector2.zero, new Vector2(760f, 220f), new Color(0f, 0f, 0f, 0.85f));
            QRUi.Label(pz.transform, "PAUSED\nEsc: continue   ·   F1: menu", 38, Color.white, TextAnchor.MiddleCenter, true);
            pauseRoot = pz.gameObject;
            pauseRoot.SetActive(false);
        }

        static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return string.Format("{0:00}:{1:00}", s / 60, s % 60);
        }

        void SetTimer(float seconds)
        {
            if (timerText == null) return;
            timerText.text = Clock(seconds);
            timerText.color = seconds <= 30f ? Bad : Color.white;
        }

        void SetBanner(string s)
        {
            if (bannerText != null) bannerText.text = s ?? "";
            if (bannerRoot != null) bannerRoot.SetActive(!string.IsNullOrEmpty(s));
        }

        void SetPrompt(string s)
        {
            if (promptText != null) promptText.text = s ?? "";
            if (promptRoot != null) promptRoot.SetActive(!string.IsNullOrEmpty(s));
        }

        void Toast(string s, Color c, float seconds)
        {
            if (toastText == null) return;
            toastText.text = s;
            toastText.color = c;
            toastRoot.SetActive(true);
            toastUntil = Time.time + seconds;
        }

        void RefreshHud()
        {
            if (handsText != null)
            {
                var sb = new System.Text.StringBuilder();
                sb.Append("HANDS ").Append(HandsUsed).Append("/").Append(MaxHands).Append(":  ");
                if (carried != null) sb.Append(carried.displayName).Append(" (3)");
                for (int i = 0; i < hands.Count; i++)
                {
                    if (i > 0 || carried != null) sb.Append(" · ");
                    sb.Append(QRItems.Name(hands[i]));
                }
                if (HandsUsed == 0) sb.Append("empty");
                handsText.text = sb.ToString();
            }
            if (stockText != null)
            {
                var sb = new System.Text.StringBuilder();
                sb.Append("IN THE SHELTER\n");
                bool any = false;
                for (int i = 0; i < stock.Length; i++)
                {
                    if (stock[i] <= 0) continue;
                    sb.Append(QRItems.Name((QRItem)i)).Append("  x").Append(stock[i]).Append("\n");
                    any = true;
                }
                if (!any) sb.Append("(nothing yet)\n");
                sb.Append("\nPEOPLE: ");
                if (saved.Count == 0) sb.Append("only you");
                for (int i = 0; i < saved.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(saved[i].displayName);
                }
                if (followers.Count > 0) sb.Append("\nFollowing you: ").Append(followers.Count);
                stockText.text = sb.ToString();
            }
        }

        // ------------------------------------------------------------------ carrying
        bool InShelter(Vector3 p)
        {
            return p.x > shelterMin.x && p.x < shelterMax.x && p.y > shelterMin.y && p.y < shelterMax.y && p.z > shelterMin.z && p.z < shelterMax.z;
        }

        public bool TryTake(QRPickup pickup)
        {
            if (!Scavenging || pickup == null) return false;
            if (FreeHands < 1)
            {
                Toast("Your hands are full! Drop everything in the shelter first.", Warn, 2.5f);
                return false;
            }
            hands.Add(pickup.item);
            sfx.PlayOneShot(QRAudio.Ding, 0.6f);
            RefreshHud();
            return true;
        }

        public bool TryRescue(QRSurvivor s)
        {
            if (!Scavenging || s == null) return false;
            if (s.mustCarry)
            {
                if (FreeHands < 3)
                {
                    Toast("You need 3 free hands to carry " + s.displayName + ". Drop your things in the shelter first.", Warn, 3f);
                    return false;
                }
                carried = s;
                if (player != null) player.speedScale = 0.72f;
            }
            s.order = followers.Count;
            followers.Add(s);
            sfx.PlayOneShot(QRAudio.Ding);
            Toast(s.mustCarry ? s.displayName + " leans on you. Take her down to the shelter!" : s.displayName + " follows you. Lead the way to the shelter!", Good, 3f);
            RefreshHud();
            return true;
        }

        // everything in the player's hands and everybody following goes into the shelter
        void Deposit()
        {
            var sb = new System.Text.StringBuilder();
            if (hands.Count > 0)
            {
                int[] got = new int[QRItems.Count];
                for (int i = 0; i < hands.Count; i++)
                {
                    got[(int)hands[i]]++;
                    stock[(int)hands[i]]++;
                    SpawnSupply(hands[i]);
                }
                hands.Clear();
                sb.Append("Stored: ");
                bool first = true;
                for (int i = 0; i < got.Length; i++)
                {
                    if (got[i] <= 0) continue;
                    if (!first) sb.Append(", ");
                    sb.Append(got[i]).Append(" ").Append(QRItems.Name((QRItem)i));
                    first = false;
                }
                sb.Append(".  ");
            }
            for (int i = 0; i < followers.Count; i++)
            {
                QRSurvivor s = followers[i];
                Transform spot = shelterSpots != null && saved.Count < shelterSpots.Length ? shelterSpots[saved.Count] : null;
                s.Saved(spot);
                saved.Add(s);
                sb.Append(s.displayName).Append(" is safe.  ");
            }
            followers.Clear();
            if (carried != null)
            {
                carried = null;
                if (player != null) player.speedScale = 1f;
            }
            sfx.PlayOneShot(QRAudio.Ding);
            Toast(sb.ToString(), Good, 3.5f);
            RefreshHud();
        }

        void SpawnSupply(QRItem item)
        {
            if (supplyPoint == null) return;
            int n = supplyCount++;
            Vector3 local = new Vector3((n % 10) * 0.26f, (n / 20) * 0.3f, ((n / 10) % 2) * 0.26f);
            QRFx.Box("Stored_" + QRItems.Name(item), supplyPoint, local, new Vector3(0.2f, 0.24f, 0.2f), QRFx.Lit(QRItems.Tint(item)));
        }

        public void CloseDoorEarly()
        {
            if (Scavenging) Seal("You closed the shelter door.");
        }

        // ------------------------------------------------------------------ flow
        void Update()
        {
            QRFlow.Hotkeys();
            float dt = Time.deltaTime;
            if (toastRoot != null && toastRoot.activeSelf && Time.time > toastUntil) toastRoot.SetActive(false);

            switch (state)
            {
                case State.Intro:
                    introT -= dt;
                    if (PlayerInShelter && (hands.Count > 0 || followers.Count > 0)) Deposit();
                    if (introT <= 0f)
                    {
                        state = State.Run;
                        SetBanner(null);
                        Toast("GO!  " + Clock(runTime) + " until the building comes down. The shelter is at the EAST end of the corridor.", Warn, 4f);
                        sfx.PlayOneShot(QRAudio.Alarm, 0.4f);
                    }
                    break;
                case State.Run:
                    if (PlayerInShelter && (hands.Count > 0 || followers.Count > 0)) Deposit();
                    UpdateRun(dt);
                    break;
                case State.Over:
                    if (QRInput.RestartDown()) QRFlow.Load(QRFlow.Shelter);
                    break;
            }
        }

        void UpdateRun(float dt)
        {
            if (dt <= 0f) return;      // paused
            timeLeft -= dt;
            SetTimer(timeLeft);

            // aftershocks come closer and closer together; the last 12 seconds never stop shaking
            if (timeLeft > 12f && timeLeft < nextQuake)
            {
                nextQuake = timeLeft - Mathf.Lerp(14f, 30f, timeLeft / runTime);
                StartCoroutine(Aftershock(1.5f, 0.05f));
            }
            if (timeLeft <= 12f)
            {
                QRPlayer.extraShake = Mathf.Lerp(0.1f, 0.03f, Mathf.Clamp01(timeLeft / 12f));
                if (!rumble.isPlaying) rumble.Play();
                FlickerLights();
                SetBanner(PlayerInShelter ? "Stay inside!  " + Mathf.CeilToInt(Mathf.Max(0f, timeLeft)) : "THE BUILDING IS COMING DOWN!  Get to the shelter:  " + Mathf.CeilToInt(Mathf.Max(0f, timeLeft)));
            }
            if (timeLeft <= 0f)
            {
                if (PlayerInShelter) Seal("Time is up. You made it into the shelter!");
                else StartCoroutine(Collapse());
            }
        }

        void FlickerLights()
        {
            if (lights == null) return;
            for (int i = 0; i < lights.Length; i++)
                if (lights[i] != null) lights[i].enabled = Random.value > 0.35f;
        }

        void LightsOn()
        {
            if (lights == null) return;
            for (int i = 0; i < lights.Length; i++)
                if (lights[i] != null) lights[i].enabled = true;
        }

        IEnumerator Aftershock(float time, float amount)
        {
            Toast("Aftershock! The building is breaking apart...", Warn, 2f);
            sfx.PlayOneShot(QRAudio.Hit);
            if (dust != null) dust.Play();
            if (!rumble.isPlaying) rumble.Play();
            float t = 0f;
            while (t < time && state == State.Run)
            {
                t += Time.deltaTime;
                QRPlayer.extraShake = amount;
                FlickerLights();
                yield return null;
            }
            if (state == State.Run)
            {
                QRPlayer.extraShake = 0f;
                if (timeLeft > 12f) rumble.Stop();
                if (dust != null) dust.Stop();
                LightsOn();
            }
        }

        void Seal(string message)
        {
            if (!Scavenging) return;
            if (PlayerInShelter && (hands.Count > 0 || followers.Count > 0)) Deposit();
            state = State.Sealing;
            StartCoroutine(SealRoutine(message));
        }

        IEnumerator SealRoutine(string message)
        {
            if (player != null)
            {
                player.controlsLocked = true;
                player.allowPause = false;
            }
            SetBanner(null);
            SetPrompt(null);
            if (shelterDoor != null) shelterDoor.SetActive(true);
            sfx.PlayOneShot(QRAudio.Door);
            Toast(message, Good, 3f);
            if (!rumble.isPlaying) rumble.Play();
            if (dust != null) dust.Play();

            // the school falls in above the shelter
            float t = 0f;
            while (t < 3f)
            {
                t += Time.deltaTime;
                QRPlayer.extraShake = Mathf.Lerp(0.09f, 0f, t / 3f);
                FlickerLights();
                if (fade != null) fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01((t - 1f) / 2f));
                yield return null;
            }
            QRPlayer.extraShake = 0f;
            rumble.Stop();
            if (dust != null) dust.Stop();
            LightsOn();
            if (hudRoot != null) hudRoot.SetActive(false);
            state = State.Days;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (toastRoot != null) toastRoot.SetActive(false);
            QRShelterDays days = GetComponent<QRShelterDays>();
            if (days != null)
            {
                if (fade != null) fade.color = new Color(0f, 0f, 0f, 0f);    // the days have their own black screen
                days.Begin(stock, saved);
            }
        }

        IEnumerator Collapse()
        {
            state = State.Collapse;
            if (player != null) player.allowPause = false;
            SetPrompt(null);
            SetBanner("THE BUILDING IS COLLAPSING!");
            if (!rumble.isPlaying) rumble.Play();
            if (dust != null) dust.Play();
            sfx.PlayOneShot(QRAudio.Hit);

            // debris rains down around the player
            Material rubble = QRFx.Lit(new Color(0.55f, 0.55f, 0.57f));
            float t = 0f;
            int spawned = 0;
            while (t < 2.8f)
            {
                t += Time.deltaTime;
                QRPlayer.extraShake = Mathf.Lerp(0.12f, 0.3f, t / 2.8f);
                FlickerLights();
                Vector3 centre = player != null ? player.transform.position : Vector3.zero;
                while (spawned < t * 20f)
                {
                    spawned++;
                    Vector3 p = centre + new Vector3(Random.Range(-4f, 4f), Random.Range(2.3f, 2.9f), Random.Range(-4f, 4f));
                    Vector3 size = new Vector3(Random.Range(0.3f, 1.1f), Random.Range(0.15f, 0.5f), Random.Range(0.3f, 1.1f));
                    GameObject d = QRFx.Box("Debris", null, p, size, rubble, true);
                    d.transform.rotation = Random.rotation;
                    d.AddComponent<Rigidbody>().mass = 20f;
                }
                if (redFlash != null) redFlash.color = new Color(0.8f, 0.05f, 0.05f, Mathf.Clamp01(t / 2.8f) * 0.5f);
                yield return null;
            }
            sfx.PlayOneShot(QRAudio.Hit);
            if (player != null) player.controlsLocked = true;

            // white out
            t = 0f;
            while (t < 1.2f)
            {
                t += Time.deltaTime;
                if (fade != null) fade.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t / 1.2f));
                yield return null;
            }
            QRPlayer.extraShake = 0f;
            rumble.Stop();
            if (hudRoot != null) hudRoot.SetActive(false);
            if (redFlash != null) redFlash.color = new Color(0f, 0f, 0f, 0f);
            centerText.color = new Color(0.1f, 0.1f, 0.12f);
            centerText.text = "The school collapsed.\nYou did not reach the shelter in time.";
            yield return new WaitForSeconds(3.2f);
            centerText.text = "...but your story is not over.";
            yield return new WaitForSeconds(2.6f);
            if (!QRFlow.Load(QRFlow.Isekai))
            {
                state = State.Over;
                centerText.text = "GAME OVER\n\nPress R to try again   ·   F1 menu";
            }
        }
    }
}
