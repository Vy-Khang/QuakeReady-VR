using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace QuakeReady
{
    // Act 3 - "Another world". The player did not reach the shelter and is reborn as a mage.
    //   Chapter 0  the meadow: try all seven spells (a free sandbox)
    //   Gate       when all seven are learned the Gate of Trials opens; walking through it starts the story
    //   Chapter 1  slimes  ->  the three Quake Shards  ->  the Quake Titan
    //   Ending     the blue portal goes home (back to the classroom, Act 1) or the crown makes the player Emperor
    public class IsekaiGame : MonoBehaviour
    {
        public static IsekaiGame Instance { get; private set; }

        enum Stage { Intro, Sandbox, GateOpen, Slimes, Shards, Titan, Choice, Ending }

        [Header("Scene (set by the builder)")]
        public Material litBase;
        public Material unlitBase, addBase, alphaBase;
        public Material grassBase;          // QuakeReady/Grass (optional: the meadow uses Lit without it)
        public Material leavesBase;         // QuakeReady/Leaves (optional: the trees use Lit without it)
        public Material rimBase;            // QuakeReady/Rim (optional: the shells of light of the spells)
        // the shaders of the spells (optional; see QRMagic): rune circles, billows, the ball of fire, flames with a body,
        // the disc and the lens of the black hole, the stream from the staff, the funnel and the cloud of the tornado, lightning, the screen
        public Material sigilBase, billowBase, fireballBase, tongueBase, discBase, lensBase, streamBase, funnelBase, lidBase, strikeBase, screenBase;
        public QRScans scans;               // scanned ground, leaves and plants (optional)
        public Light sun;
        public Transform spawnPoint;

        [Header("Rules")]
        public int maxHearts = 5;
        public int slimeGoal = 8;

        public Vector3 PlayerPos { get; private set; }
        public bool PlayerGrounded { get; private set; }
        public bool CanCast { get { return stage != Stage.Intro && stage != Stage.Ending && !busy && !QRPlayer.Paused; } }

        IsekaiWorld world;
        IsekaiSpells spells;
        IsekaiStaff staff;
        QRPlayer player;
        Stage stage;
        bool busy;
        readonly bool[] learned = new bool[IsekaiSpells.Count];
        int learnedCount, hearts, slimesDown, shardsDown, revives;
        float safeUntil, toastUntil, subtitleUntil, shakeAmt, shakeT, shakeDur, tremorAt, playTime;
        readonly Queue<string> lines = new Queue<string>();
        IsekaiEnemy titan;
        Vector3 portalPos, crownPos;
        GameObject choiceRoot;
        AudioSource sfx;

        // sky / mood
        Material skyMat;
        Color baseSky, baseFog, baseSun, baseAmbient, stageColor = Color.white, moodColor = Color.white;
        float stageAmt, stageAmtTo, moodAmt, moodAmtTo;

        // HUD
        readonly Image[] icons = new Image[IsekaiSpells.Count];
        readonly Image[] cools = new Image[IsekaiSpells.Count];
        Image[] heartImgs;
        Image ring, redFlash, whiteFlash, fade, bossFill;
        Text spellName, spellNumber, questText, hintText, subtitleText, toastText, centerText, bossName;
        const float IconY = -66f;
        static float IconX(int i) { return 66f + i * 70f; }
        GameObject subtitleRoot, toastRoot, bossRoot, pauseRoot, heartsRoot;
        float flash, glare;
        Color glareColor = Color.white;

        static readonly Color Good = new Color(0.5f, 1f, 0.6f);
        static readonly Color Warn = new Color(1f, 0.85f, 0.4f);
        static readonly Color Bad = new Color(1f, 0.45f, 0.4f);

        // ================================================================== set-up
        void Awake()
        {
            Instance = this;
            QRInput.SetScheme(1, -1, false);      // hold RIGHT mouse = walk, left mouse = cast, wheel = choose a spell
            QRFx.SetBases(litBase, unlitBase, addBase, alphaBase);
            QRFx.grassBase = grassBase;
            QRNature.leavesBase = leavesBase;
            QRFx.rimBase = rimBase;
            QRMagic.sigilBase = sigilBase;
            QRMagic.billowBase = billowBase;
            QRMagic.fireballBase = fireballBase;
            QRMagic.tongueBase = tongueBase;
            QRMagic.discBase = discBase;
            QRMagic.lensBase = lensBase;
            QRMagic.streamBase = streamBase;
            QRMagic.funnelBase = funnelBase;
            QRMagic.lidBase = lidBase;
            QRMagic.strikeBase = strikeBase;
            QRMagic.screenBase = screenBase;
            QRMagic.Reset();
            QRMagic.WantPicture();
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            QRNature.scans = scans;
            QRNature.groundY = 0f;
            world = new GameObject("Isekai_World").AddComponent<IsekaiWorld>();
            world.scans = scans;
            world.Build();
        }

        void Start()
        {
            Time.timeScale = 1f;
            player = QRPlayer.Instance;
            if (player == null) { Debug.LogError("[QuakeReady] Act 3 needs the Player. Use Tools > QuakeReady > Build Full Game."); enabled = false; return; }
            player.canJump = true;
            player.runSpeed = 7f;
            Vector3 sp = spawnPoint != null ? spawnPoint.position : new Vector3(0f, 0.05f, -20f);
            Quaternion sr = spawnPoint != null ? spawnPoint.rotation : Quaternion.identity;
            player.Teleport(sp, sr);
            QRPlayer.PauseChanged += OnPause;

            var staffGo = new GameObject("Staff");
            staffGo.transform.SetParent(player.cam, false);
            staff = staffGo.AddComponent<IsekaiStaff>();
            spells = gameObject.AddComponent<IsekaiSpells>();
            spells.Init(this, world, staff, player.cam);

            // the sky can change colour with the story and the big spells
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_SkyTint"))
            {
                skyMat = new Material(RenderSettings.skybox);
                RenderSettings.skybox = skyMat;
                baseSky = skyMat.GetColor("_SkyTint");
                if (sun != null && skyMat.HasProperty("_SunDir")) skyMat.SetVector("_SunDir", -sun.transform.forward);
            }
            baseFog = RenderSettings.fogColor;
            baseAmbient = RenderSettings.ambientLight;
            baseSun = sun != null ? sun.color : Color.white;

            hearts = maxHearts;
            BuildHud();
            RefreshQuest();
            StartCoroutine(Intro());
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            QRPlayer.extraShake = 0f;
            if (skyMat != null) Destroy(skyMat);
        }

        void OnPause(bool paused) { if (pauseRoot != null) pauseRoot.SetActive(paused); }

        // ================================================================== HUD
        void BuildHud()
        {
            Canvas canvas = QRUi.MakeCanvas("Isekai_HUD", 5);
            Transform c = canvas.transform;
            Vector2 tl = new Vector2(0f, 1f), tc = new Vector2(0.5f, 1f), tr = new Vector2(1f, 1f), bc = new Vector2(0.5f, 0f), mid = new Vector2(0.5f, 0.5f);
            Color panel = new Color(0f, 0f, 0f, 0.5f);

            redFlash = QRUi.FullScreen("Red_Flash", c, new Color(0.85f, 0.05f, 0.05f, 0f));
            whiteFlash = QRUi.FullScreen("White_Flash", c, new Color(1f, 1f, 1f, 0f));

            // seven spell icons (top left), like the tech demo: a round badge with the sign of the spell;
            // the chosen one is bigger, has a gold ring and its number under it
            for (int i = 0; i < IsekaiSpells.Count; i++)
            {
                Vector2 pos = new Vector2(IconX(i), IconY);
                icons[i] = QRUi.Panel("Spell_" + (i + 1), c, tl, mid, pos, new Vector2(60f, 60f), Color.white);
                icons[i].sprite = IsekaiIcons.Get(i);
                cools[i] = QRUi.Panel("Cooldown_" + (i + 1), c, tl, mid, pos, new Vector2(60f, 60f), new Color(0f, 0f, 0f, 0.72f));
                cools[i].sprite = QRUi.Circle;
                cools[i].type = Image.Type.Filled;
                cools[i].fillMethod = Image.FillMethod.Radial360;
                cools[i].fillAmount = 0f;
            }
            ring = QRUi.Panel("Selected", c, tl, mid, new Vector2(IconX(0), IconY), new Vector2(84f, 84f), Color.white);
            ring.sprite = IsekaiIcons.Ring;
            spellNumber = QRUi.TextBox("Spell_Number", c, tl, mid, new Vector2(IconX(0), IconY - 52f), new Vector2(60f, 26f), "1", 19, new Color(1f, 0.9f, 0.6f), TextAnchor.MiddleCenter, true);
            spellName = QRUi.TextBox("Spell_Name", c, tl, tl, new Vector2(36f, -128f), new Vector2(800f, 34f), "", 21, Color.white, TextAnchor.MiddleLeft, true);

            heartsRoot = QRUi.Rect("Hearts", c, tl, tl, new Vector2(36f, -168f), new Vector2(400f, 50f)).gameObject;
            heartImgs = new Image[maxHearts];
            for (int i = 0; i < maxHearts; i++)
            {
                heartImgs[i] = QRUi.Panel("Heart_" + (i + 1), heartsRoot.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(i * 48f, 0f), new Vector2(42f, 42f), Color.white);
                heartImgs[i].sprite = QRUi.Heart;
            }
            heartsRoot.SetActive(false);

            Image qp = QRUi.Panel("Quest", c, tr, tr, new Vector2(-30f, -30f), new Vector2(560f, 300f), panel);
            questText = QRUi.Label(qp.transform, "", 23, Color.white, TextAnchor.UpperLeft, false);

            Image bp = QRUi.Panel("Boss", c, tc, tc, new Vector2(0f, -30f), new Vector2(720f, 54f), new Color(0f, 0f, 0f, 0.7f));
            bossFill = QRUi.Panel("Boss_Fill", bp.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(708f, 42f), new Color(0.8f, 0.2f, 0.15f, 0.95f));
            bossName = QRUi.Label(bp.transform, "QUAKE TITAN", 26, Color.white, TextAnchor.MiddleCenter, true);
            bossRoot = bp.gameObject;
            bossRoot.SetActive(false);

            Image hp = QRUi.Panel("Hint", c, bc, bc, new Vector2(0f, 30f), new Vector2(1500f, 64f), panel);
            hintText = QRUi.Label(hp.transform, "", 24, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleCenter, false);

            Image sp = QRUi.Panel("Subtitle", c, bc, bc, new Vector2(0f, 190f), new Vector2(1500f, 110f), new Color(0f, 0f, 0f, 0.6f));
            subtitleText = QRUi.Label(sp.transform, "", 30, Color.white, TextAnchor.MiddleCenter, false);
            subtitleRoot = sp.gameObject;
            subtitleRoot.SetActive(false);

            Image tp = QRUi.Panel("Toast", c, mid, mid, new Vector2(0f, -150f), new Vector2(1200f, 70f), new Color(0f, 0f, 0f, 0.6f));
            toastText = QRUi.Label(tp.transform, "", 28, Color.white, TextAnchor.MiddleCenter, true);
            toastRoot = tp.gameObject;
            toastRoot.SetActive(false);

            Image cross = QRUi.Panel("Crosshair", c, mid, mid, Vector2.zero, new Vector2(10f, 10f), new Color(1f, 1f, 1f, 0.85f));
            cross.sprite = QRUi.Circle;

            fade = QRUi.FullScreen("Fade", c, new Color(1f, 1f, 1f, 1f));
            centerText = QRUi.TextBox("Center_Text", c, mid, mid, Vector2.zero, new Vector2(1500f, 700f), "", 40, Color.white, TextAnchor.MiddleCenter, true);

            Image pz = QRUi.Panel("Pause", c, mid, mid, Vector2.zero, new Vector2(760f, 220f), new Color(0f, 0f, 0f, 0.85f));
            QRUi.Label(pz.transform, "PAUSED\nEsc: continue   ·   F1: menu", 38, Color.white, TextAnchor.MiddleCenter, true);
            pauseRoot = pz.gameObject;
            pauseRoot.SetActive(false);
        }

        static string Spaced(string s)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        void RefreshQuest()
        {
            if (questText == null) return;
            var sb = new System.Text.StringBuilder();
            switch (stage)
            {
                case Stage.Intro:
                case Stage.Sandbox:
                    sb.Append("LEARN THE SEVEN ELEMENTS  ").Append(learnedCount).Append("/7\n");
                    for (int i = 0; i < IsekaiSpells.Count; i++)
                        sb.Append(learned[i] ? "[x] " : "[  ] ").Append(i + 1).Append("  ").Append(IsekaiSpells.Names[i]).Append("\n");
                    break;
                case Stage.GateOpen:
                    sb.Append("THE GATE OF TRIALS IS OPEN\n\nFollow the path NORTH and walk through the gate to begin the adventure:\nmonsters, quests and a story.\n\nOr stay and play. This meadow is yours.");
                    break;
                case Stage.Slimes:
                    sb.Append("QUEST 1:  SLIMES!\n\nDrive away the slimes:  ").Append(Mathf.Min(slimesDown, slimeGoal)).Append(" / ").Append(slimeGoal);
                    sb.Append("\n\nFire burns them. Frost freezes them.\nGrowth calms them down.\nDo not let them touch you.");
                    break;
                case Stage.Shards:
                    sb.Append("QUEST 2:  THE QUAKE SHARDS\n\nBreak the three shards:  ").Append(shardsDown).Append(" / 3");
                    sb.Append("\n\nFollow the beams of light.\nFrozen shard: FIRE\nBurning shard: FROST\nWithered shard: GROWTH");
                    break;
                case Stage.Titan:
                    sb.Append("QUEST 3:  THE QUAKE TITAN\n\nStomp: JUMP (Space) over the shockwave.\nBoulder: leave the red circle.\n\nExplosion and Thunder hurt it most.\nFrost slows it. Growth roots it.");
                    break;
                case Stage.Choice:
                    sb.Append("THE LAND IS STILL\n\nChoose your ending:\n\nBlue PORTAL: go home, to the moment before the earthquake.\n\nGolden CROWN: stay and rule this world.");
                    break;
                default:
                    sb.Append("EMPEROR ENDING\n\nR: play Act 3 again\nF1: menu\nF2: back to school");
                    break;
            }
            questText.text = sb.ToString();
        }

        void SetHint(string s) { if (hintText != null) hintText.text = s; }

        public void Toast(string s, Color c)
        {
            if (toastText == null) return;
            toastText.text = s;
            toastText.color = c;
            toastRoot.SetActive(true);
            toastUntil = Time.time + 3f;
        }

        // subtitles are shown one after another
        void Say(string line) { lines.Enqueue(line); }

        // ================================================================== things the spells and enemies ask for
        public void Shake(float amount, float time)
        {
            float now = shakeDur > 0f ? shakeAmt * Mathf.Clamp01(shakeT / shakeDur) : 0f;
            if (amount < now) return;
            shakeAmt = amount;
            shakeT = time;
            shakeDur = time;
        }

        public void SetMood(Color c, float amount)
        {
            moodColor = c;
            moodAmtTo = amount;
        }

        public void ClearMood() { moodAmtTo = 0f; }

        // the whole screen lights up for a moment (a big blast, a lightning strike)
        public void Glare(Color c, float amount)
        {
            glareColor = c;
            glare = Mathf.Max(glare, amount);
        }

        void SetStageMood(Color c, float amount)
        {
            stageColor = c;
            stageAmtTo = amount;
        }

        public void OnSpellCast(int spell)
        {
            if (spell < 0 || spell >= learned.Length || learned[spell]) return;
            learned[spell] = true;
            learnedCount++;
            sfx.PlayOneShot(QRAudio.Ding, 0.7f);
            Toast(IsekaiSpells.Names[spell] + " learned!   " + learnedCount + " / 7", IsekaiSpells.Colors[spell]);
            if (learnedCount >= IsekaiSpells.Count && stage == Stage.Sandbox) OpenGate();
            RefreshQuest();
        }

        public void HurtPlayer(int damage, string why)
        {
            if (stage != Stage.Slimes && stage != Stage.Shards && stage != Stage.Titan) return;
            if (busy || Time.time < safeUntil) return;
            safeUntil = Time.time + 1.3f;
            hearts -= damage;
            flash = 0.5f;
            Shake(0.12f, 0.35f);
            sfx.PlayOneShot(QRAudio.Hit);
            if (hearts <= 0)
            {
                // the Voice never lets the hero die: back to the start of the meadow with full hearts
                hearts = maxHearts;
                revives++;
                safeUntil = Time.time + 3f;
                Vector3 sp = spawnPoint != null ? spawnPoint.position : new Vector3(0f, 0.05f, -20f);
                player.Teleport(sp, Quaternion.identity);
                Toast("A VOICE: Not yet, hero! I carry you back. Try again.", Warn);
            }
            else Toast(why, Bad);
            RefreshHearts();
        }

        void RefreshHearts()
        {
            if (heartImgs == null) return;
            for (int i = 0; i < heartImgs.Length; i++)
                heartImgs[i].color = i < hearts ? Color.white : new Color(0.2f, 0.2f, 0.22f, 0.6f);
        }

        public void OnEnemyDown(IsekaiEnemy e)
        {
            if (e == null) return;
            if (e.kind == IsekaiEnemy.Kind.Slime)
            {
                slimesDown++;
                if (stage == Stage.Slimes && slimesDown >= slimeGoal) StartCoroutine(StartShards());
            }
            else if (e.kind == IsekaiEnemy.Kind.Shard)
            {
                shardsDown++;
                sfx.PlayOneShot(QRAudio.Ding);
                Toast("A Quake Shard is broken!   " + shardsDown + " / 3", Good);
                SetStageMood(new Color(1f, 0.6f, 0.4f), Mathf.Lerp(0.55f, 0.25f, shardsDown / 3f));
                if (stage == Stage.Shards && shardsDown >= 3) StartCoroutine(StartTitan());
            }
            else if (e.kind == IsekaiEnemy.Kind.Titan)
            {
                StartCoroutine(Victory());
            }
            RefreshQuest();
        }

        // ================================================================== story
        IEnumerator Intro()
        {
            stage = Stage.Intro;
            player.controlsLocked = true;
            SetHint("");
            Say("...The classroom. The shaking. The ceiling. Then nothing.");
            Say("A VOICE:  Brave student. The falling school took your life, but your courage carried you here.");
            Say("A VOICE:  In this world you are an Archmage. Take the staff. Learn the seven elements.");
            float t = 0f;
            while (t < 3f)
            {
                t += Time.deltaTime;
                fade.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((t - 0.8f) / 2.2f));
                yield return null;
            }
            fade.color = new Color(1f, 1f, 1f, 0f);
            player.controlsLocked = false;
            stage = Stage.Sandbox;
            SetHint("Spell: keys 1-7 or mouse wheel   ·   Cast: LEFT mouse   ·   Walk: W A S D or hold RIGHT mouse   ·   Run: Shift   ·   Jump: Space");
            RefreshQuest();
        }

        void OpenGate()
        {
            stage = Stage.GateOpen;
            if (world.gatePortal != null) world.gatePortal.SetActive(true);
            LineRenderer beam = QRFx.Line("Gate_Beam", world.transform, QRFx.Additive(QRFx.BeamTex, new Color(0.5f, 0.8f, 1f, 0.5f)), 1.2f, 2);
            beam.SetPosition(0, world.gatePos + Vector3.up * 6f);
            beam.SetPosition(1, world.gatePos + Vector3.up * 80f);
            sfx.PlayOneShot(QRAudio.Door);
            Say("A VOICE:  You have learned all seven. The GATE OF TRIALS in the north is open.");
            Say("A VOICE:  Walk through it when you want a real adventure. Or stay and play: this meadow is yours.");
            RefreshQuest();
        }

        IEnumerator FadeTo(Color c, float from, float to, float time)
        {
            float t = 0f;
            while (t < time)
            {
                t += Time.deltaTime;
                fade.color = new Color(c.r, c.g, c.b, Mathf.Lerp(from, to, t / time));
                yield return null;
            }
            fade.color = new Color(c.r, c.g, c.b, to);
        }

        IEnumerator BeginStory()
        {
            busy = true;
            player.controlsLocked = true;
            sfx.PlayOneShot(QRAudio.Door);
            yield return FadeTo(Color.white, 0f, 1f, 0.8f);
            if (world.gatePortal != null) world.gatePortal.SetActive(false);
            player.Teleport(new Vector3(0f, 0.05f, 19f), Quaternion.Euler(0f, 180f, 0f));
            SetStageMood(new Color(1f, 0.55f, 0.35f), 0.55f);
            stage = Stage.Slimes;
            hearts = maxHearts;
            heartsRoot.SetActive(true);
            RefreshHearts();
            for (int i = 0; i < slimeGoal; i++) SpawnSlime(new Vector3(0f, 0f, -3f), 5f, 16f);
            RefreshQuest();
            SetHint("Slimes hop toward you. Burn them, freeze them, blow them away, or calm them with Growth.");
            yield return new WaitForSeconds(0.4f);
            yield return FadeTo(Color.white, 1f, 0f, 1.2f);
            player.controlsLocked = false;
            busy = false;
            Say("Beyond the gate lies the same meadow, many years later. The ground here never stops shaking.");
            Say("A VOICE:  Slimes! They grow wherever the Quake Shards poison the land. Drive them away!");
        }

        void SpawnSlime(Vector3 around, float minDist, float maxDist)
        {
            Vector3 p = around;
            for (int tries = 0; tries < 12; tries++)
            {
                float ang = Random.value * Mathf.PI * 2f;
                p = world.Clamp(around + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * Random.Range(minDist, maxDist));
                p.y = 0f;
                if (!world.Blocked(p)) break;         // not inside a house or the well
            }
            Color col = Random.value < 0.5f ? new Color(0.4f, 0.85f, 0.4f) : new Color(0.4f, 0.6f, 0.95f);
            IsekaiEnemy.SpawnSlime(p, col, Random.Range(0.9f, 1.25f));
        }

        IEnumerator StartShards()
        {
            stage = Stage.Shards;
            tremorAt = Time.time + 14f;
            hearts = maxHearts;
            RefreshHearts();
            RefreshQuest();
            sfx.PlayOneShot(QRAudio.Ding);
            Toast("The slimes are gone!", Good);
            yield return new WaitForSeconds(2f);
            Shake(0.1f, 1.5f);
            IsekaiEnemy.SpawnShard(new Vector3(-19f, 0f, -12f), IsekaiSpells.Fire, new Color(0.55f, 0.85f, 1f), "FROZEN SHARD\nneeds FIRE");
            IsekaiEnemy.SpawnShard(new Vector3(19f, 0f, -13f), IsekaiSpells.Frost, new Color(1f, 0.4f, 0.15f), "BURNING SHARD\nneeds FROST");
            IsekaiEnemy.SpawnShard(new Vector3(-17f, 0f, 17f), IsekaiSpells.Growth, new Color(0.6f, 0.5f, 0.65f), "WITHERED SHARD\nneeds GROWTH");
            tremorAt = Time.time + 12f;
            SetHint("Three beams of light mark the Quake Shards. Each one breaks only to the right element.");
            Say("A VOICE:  Three Quake Shards rose from the ground. They are the reason this land shakes.");
            Say("A VOICE:  Follow the beams of light. Ice fears fire, fire fears frost, and dead roots wait for life.");
        }

        IEnumerator StartTitan()
        {
            stage = Stage.Titan;
            hearts = maxHearts;
            RefreshHearts();
            RefreshQuest();
            SetStageMood(new Color(0.75f, 0.2f, 0.15f), 0.7f);
            Say("The last shard breaks. For a moment everything is quiet...");
            yield return new WaitForSeconds(2.5f);
            Shake(0.2f, 2.5f);
            sfx.PlayOneShot(QRAudio.Rumble, 0.9f);
            Vector3 p = new Vector3(0f, 0f, 6f);
            QRFx.Ring(p + Vector3.up * 0.1f, new Color(1f, 0.4f, 0.2f), 2f, 40f, 1.5f);
            QRFx.Burst(world.smoke, p, 40, 3f, 8f, 5f, 2f, 5f, 1.5f, 3f, new Color(0.4f, 0.35f, 0.3f, 0.6f), new Color(0.6f, 0.55f, 0.5f, 0.5f));
            world.Scorch(p, 4f);
            yield return new WaitForSeconds(1.2f);
            titan = IsekaiEnemy.SpawnTitan(p);
            bossRoot.SetActive(true);
            SetHint("JUMP (Space) over its shockwave. Leave the red circle before the boulder lands.");
            Say("THE QUAKE TITAN rises from the earth. It is the earthquake itself.");
            Say("A VOICE:  This is what killed you, hero. This time, you can fight back!");
        }

        IEnumerator Victory()
        {
            stage = Stage.Choice;
            titan = null;
            bossRoot.SetActive(false);
            hearts = maxHearts;
            RefreshHearts();
            SetStageMood(new Color(1f, 0.85f, 0.5f), 0.4f);
            sfx.PlayOneShot(QRAudio.Ding);
            // the slimes that are left become friendly
            for (int i = IsekaiEnemy.All.Count - 1; i >= 0; i--)
            {
                if (i >= IsekaiEnemy.All.Count) continue;
                IsekaiEnemy e = IsekaiEnemy.All[i];
                if (e != null && e.kind == IsekaiEnemy.Kind.Slime) e.Hit(0f, IsekaiSpells.Growth);
            }
            Toast("THE QUAKE TITAN HAS FALLEN!", Good);
            RefreshQuest();
            yield return new WaitForSeconds(3f);
            Say("A VOICE:  The land is still. You did it, Archmage.");
            Say("A VOICE:  Now choose. The blue PORTAL takes you home, to the moment before the earthquake.");
            Say("A VOICE:  The golden CROWN makes you Emperor of this world. Walk into the one you want.");
            BuildChoice();
            SetHint("Walk into the blue PORTAL (go home) or the golden CROWN (rule this world).");
        }

        void BuildChoice()
        {
            // always inside the meadow, 10 m apart and at least 7 m away from the player
            Vector3 anchor = PlayerPos;
            anchor.x = Mathf.Clamp(anchor.x, -IsekaiWorld.Half + 7f, IsekaiWorld.Half - 7f);
            anchor.z = Mathf.Clamp(anchor.z, -IsekaiWorld.Half + 1f, IsekaiWorld.Half - 1f);
            float ahead = anchor.z > 10f ? -7f : 7f;
            portalPos = anchor + new Vector3(-5f, 0f, ahead);
            crownPos = anchor + new Vector3(5f, 0f, ahead);
            portalPos.y = 0f;
            crownPos.y = 0f;
            choiceRoot = new GameObject("Ending_Choice");

            // portal home
            Color blue = new Color(0.4f, 0.75f, 1f, 1f);
            GameObject door = QRFx.Decal("Portal_Home", portalPos + Vector3.up * 2.2f, 4f, QRFx.Additive(QRFx.CircleTex, blue));
            door.transform.SetParent(choiceRoot.transform, true);
            door.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var da = door.AddComponent<QRFxAnim>();
            da.life = 0f;
            da.destroyAtEnd = false;
            da.spin = new Vector3(0f, 60f, 0f);
            QRFx.Decal("Portal_Ring", portalPos + Vector3.up * 0.08f, 5f, QRFx.Additive(QRFx.RingTex, blue)).transform.SetParent(choiceRoot.transform, true);
            Beam(portalPos, blue);
            Label(portalPos + Vector3.up * 5f, "PORTAL HOME\nback to the classroom");

            // crown
            Color gold = new Color(1f, 0.82f, 0.25f, 1f);
            Material goldMat = QRFx.Unlit(new Color(1f, 0.8f, 0.2f));
            QRFx.Box("Pedestal", choiceRoot.transform, crownPos + Vector3.up * 0.6f, new Vector3(1.2f, 1.2f, 1.2f), QRFx.Lit(new Color(0.85f, 0.85f, 0.88f)), true);
            var crown = new GameObject("Crown").transform;
            crown.SetParent(choiceRoot.transform, false);
            crown.position = crownPos + Vector3.up * 1.6f;
            QRFx.Prim(PrimitiveType.Cylinder, "Band", crown, Vector3.zero, new Vector3(0.7f, 0.1f, 0.7f), goldMat);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                QRFx.Box("Point", crown, new Vector3(Mathf.Cos(a) * 0.3f, 0.22f, Mathf.Sin(a) * 0.3f), new Vector3(0.1f, 0.3f, 0.1f), goldMat);
            }
            var ca = crown.gameObject.AddComponent<QRFxAnim>();
            ca.life = 0f;
            ca.destroyAtEnd = false;
            ca.spin = new Vector3(0f, 50f, 0f);
            QRFx.Decal("Crown_Ring", crownPos + Vector3.up * 0.08f, 5f, QRFx.Additive(QRFx.RingTex, gold)).transform.SetParent(choiceRoot.transform, true);
            Beam(crownPos, gold);
            Label(crownPos + Vector3.up * 5f, "CROWN\nrule this world as Emperor");
        }

        void Beam(Vector3 at, Color c)
        {
            LineRenderer beam = QRFx.Line("Beam", choiceRoot.transform, QRFx.Additive(QRFx.BeamTex, new Color(c.r, c.g, c.b, 0.5f)), 1f, 2);
            beam.SetPosition(0, at + Vector3.up * 3f);
            beam.SetPosition(1, at + Vector3.up * 70f);
        }

        void Label(Vector3 at, string text)
        {
            var g = new GameObject("Label");
            g.transform.SetParent(choiceRoot.transform, false);
            g.transform.position = at;
            var tm = g.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = QRUi.Font;
            tm.fontSize = 48;
            tm.characterSize = 0.1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = Color.white;
            g.GetComponent<MeshRenderer>().sharedMaterial = QRUi.Font.material;
            g.AddComponent<QRBillboard>();
        }

        IEnumerator GoHome()
        {
            busy = true;
            stage = Stage.Ending;
            player.controlsLocked = true;
            sfx.PlayOneShot(QRAudio.Door);
            yield return FadeTo(Color.white, 0f, 1f, 1.5f);
            centerText.color = new Color(0.1f, 0.1f, 0.14f);
            centerText.text = "You step into the light...";
            yield return new WaitForSeconds(2.5f);
            centerText.text = "\"Wake up! Class is starting.\"\n\nYou are back at your desk.\nThis time, you know what to do.";
            yield return new WaitForSeconds(4f);
            QRGame.skipTutorial = true;
            QRFlow.loops++;
            if (!QRFlow.Load(QRFlow.Escape) && !QRFlow.Load(QRFlow.Menu))
                centerText.text = "THE END\n\nR: play Act 3 again";
        }

        IEnumerator TakeCrown()
        {
            busy = true;
            stage = Stage.Ending;
            if (choiceRoot != null) Destroy(choiceRoot);
            SetStageMood(new Color(1f, 0.9f, 0.6f), 0.35f);
            sfx.PlayOneShot(QRAudio.Ding);
            RefreshQuest();
            SetHint("R: play Act 3 again   ·   F1: menu   ·   F2: back to school");
            int s = Mathf.RoundToInt(playTime);
            centerText.color = Color.white;
            centerText.text = "EMPEROR ENDING\n\nLong live the Archmage Emperor!\nThe Shaking Lands are still at last, and the meadow blooms again.\n\n" +
                              "Time in this world:  " + string.Format("{0:00}:{1:00}", s / 60, s % 60) + "\n" +
                              "Slimes driven away:  " + slimesDown + "\n" +
                              "Times the Voice revived you:  " + revives;
            // fireworks, and the whole meadow blooms
            float t = 0f, next = 0f;
            while (t < 30f)
            {
                t += Time.deltaTime;
                if (t >= next)
                {
                    next += 0.45f;
                    Vector3 p = PlayerPos + new Vector3(Random.Range(-25f, 25f), Random.Range(14f, 26f), Random.Range(8f, 40f));
                    Color col = IsekaiSpells.Colors[Random.Range(0, IsekaiSpells.Count)];
                    QRFx.Burst(world.sparks, p, 60, 0.3f, 12f, 3f, 0.25f, 0.6f, 0.8f, 1.8f, col, Color.white);
                    QRFx.Flash(p, col, 6f, 40f, 0.4f);
                    world.Grow(Vector3.zero, Mathf.Min(40f, t * 2.5f));
                }
                if (t > 14f && centerText.text.Length > 0) centerText.text = "";
                yield return null;
            }
        }

        // ================================================================== every frame
        void Update()
        {
            QRFlow.Hotkeys();
            float dt = Time.deltaTime;
            if (player != null)
            {
                // the world ends in hills: the player stays on the meadow and the grass around it
                Vector3 at = player.transform.position;
                float away = Mathf.Sqrt(at.x * at.x + at.z * at.z);
                if (away > 39f)
                {
                    at.x *= 39f / away;
                    at.z *= 39f / away;
                    player.Teleport(at, player.transform.rotation);
                }
                PlayerPos = player.transform.position;
                PlayerGrounded = player.Grounded;
            }
            if (stage != Stage.Intro && stage != Stage.Ending) playTime += dt;

            // camera shake
            if (shakeT > 0f)
            {
                shakeT -= dt;
                QRPlayer.extraShake = shakeDur > 0f ? shakeAmt * Mathf.Clamp01(shakeT / shakeDur) : 0f;
            }
            else QRPlayer.extraShake = 0f;

            // messages
            if (toastRoot != null && toastRoot.activeSelf && Time.time > toastUntil) toastRoot.SetActive(false);
            if (Time.time > subtitleUntil)
            {
                if (lines.Count > 0)
                {
                    string line = lines.Dequeue();
                    subtitleText.text = line;
                    subtitleRoot.SetActive(true);
                    subtitleUntil = Time.time + Mathf.Clamp(line.Length * 0.06f, 2.8f, 6f);
                }
                else if (subtitleRoot.activeSelf) subtitleRoot.SetActive(false);
            }
            flash = Mathf.MoveTowards(flash, 0f, dt * 0.8f);
            redFlash.color = new Color(0.85f, 0.05f, 0.05f, flash);
            glare = Mathf.MoveTowards(glare, 0f, dt * 0.9f);
            whiteFlash.color = new Color(glareColor.r, glareColor.g, glareColor.b, glare * glare);

            UpdateHud();
            UpdateSky(dt);

            switch (stage)
            {
                case Stage.GateOpen:
                    if (!busy && Flat(PlayerPos, world.gatePos) < 1.8f) StartCoroutine(BeginStory());
                    break;
                case Stage.Shards:
                    if (Time.time > tremorAt)
                    {
                        tremorAt = Time.time + 14f;
                        Shake(0.07f, 1.2f);
                        Toast("The shards make the ground tremble...", Warn);
                        int slimes = 0;
                        for (int i = 0; i < IsekaiEnemy.All.Count; i++)
                            if (IsekaiEnemy.All[i] != null && IsekaiEnemy.All[i].kind == IsekaiEnemy.Kind.Slime) slimes++;
                        for (int i = slimes; i < 4; i++) SpawnSlime(PlayerPos, 12f, 20f);
                    }
                    break;
                case Stage.Titan:
                    if (titan != null && bossFill != null)
                        bossFill.rectTransform.sizeDelta = new Vector2(708f * Mathf.Clamp01(titan.hp / titan.maxHp), 42f);
                    break;
                case Stage.Choice:
                    if (!busy && choiceRoot != null)
                    {
                        if (Flat(PlayerPos, portalPos) < 1.6f) StartCoroutine(GoHome());
                        else if (Flat(PlayerPos, crownPos) < 1.6f) StartCoroutine(TakeCrown());
                    }
                    break;
                case Stage.Ending:
                    if (QRInput.RestartDown()) QRFlow.Load(QRFlow.Isekai);
                    break;
            }
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        void UpdateHud()
        {
            if (spells == null) return;
            int cur = spells.current;
            ring.rectTransform.anchoredPosition = new Vector2(IconX(cur), IconY);
            spellNumber.rectTransform.anchoredPosition = new Vector2(IconX(cur), IconY - 52f);
            spellNumber.text = (cur + 1).ToString();
            for (int i = 0; i < IsekaiSpells.Count; i++)
            {
                float size = Mathf.MoveTowards(icons[i].rectTransform.sizeDelta.x, i == cur ? 74f : 56f, Time.unscaledDeltaTime * 160f);
                icons[i].rectTransform.sizeDelta = new Vector2(size, size);
                cools[i].rectTransform.sizeDelta = new Vector2(size, size);
                icons[i].color = new Color(1f, 1f, 1f, i == cur ? 1f : 0.82f);
                cools[i].fillAmount = spells.CooldownPart(i);
            }
            spellName.text = Spaced(IsekaiSpells.Names[cur]);
            spellName.color = Color.Lerp(Color.white, IsekaiSpells.Colors[cur], 0.45f);
        }

        void UpdateSky(float dt)
        {
            stageAmt = Mathf.MoveTowards(stageAmt, stageAmtTo, dt * 0.4f);
            moodAmt = Mathf.MoveTowards(moodAmt, moodAmtTo, dt * 1.2f);
            if (skyMat != null)
                skyMat.SetColor("_SkyTint", Color.Lerp(Color.Lerp(baseSky, stageColor, stageAmt), moodColor, moodAmt));
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(baseFog, stageColor, stageAmt * 0.7f), moodColor, moodAmt * 0.7f);
            RenderSettings.ambientLight = Color.Lerp(Color.Lerp(baseAmbient, stageColor * 0.7f, stageAmt * 0.6f), moodColor * 0.8f, moodAmt * 0.6f);
            if (sun != null) sun.color = Color.Lerp(Color.Lerp(baseSun, stageColor, stageAmt * 0.6f), moodColor, moodAmt * 0.5f);
        }
    }
}
