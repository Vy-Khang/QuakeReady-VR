using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace QuakeReady
{
    // Act 2B - fourteen days under the school (in the style of "60 Seconds!" and "Don't Sleep With The Fishes"),
    // but played in first person: nothing is done from a menu.
    //   - walk around the shelter, take water / food / first aid from the boxes and hand them to each person
    //   - every day one event waits at a place marked with a yellow "!" (the lamp, the fan, the door, the crack ...)
    //   - small jobs cost energy: turn the air fan, listen to the radio, fill bottles at the pipe, search the stairs
    //   - the UNDERFOLK live in the tunnels behind the crack in the wall: feed them, trade with them, or block the crack
    //   - sleep on your mat to end the day. The rescue team breaks through after day 14 (earlier if they hear you).
    public class QRShelterDays : MonoBehaviour
    {
        public static QRShelterDays Instance { get; private set; }

        [Header("Rules")]
        public int totalDays = 14;        // set to 5 for a short demo
        public int energyPerDay = 3;      // jobs the player can do in one day

        [Header("Scene (set by the builder)")]
        public GameObject underfolk;      // the visitor at the crack, hidden until it comes
        public Light lampLight;

        public bool Walking { get { return mode == Mode.Walk; } }

        enum Mode { Off, Walk, Choice, Night, End }

        class Person
        {
            public string name;
            public int who = -1;          // -1 = the player, else (int)QRSurvivor.Who
            public QRSurvivor body;       // the person sitting in the shelter (null for the player)
            public bool alive = true, hurt, sick;
            public int thirst, hunger, ill;   // days without water / without food / being hurt or sick
            public bool drank, ate;           // today
        }

        const int DrinksPerBottle = 3, MealsPerCan = 3, MaxCarry = 4;
        const int CarryWater = 0, CarryFood = 1, CarryAid = 2;
        const int EvQuiet = 0, EvCold = 1, EvDust = 2, EvScratch = 3, EvRadio = 4, EvSilence = 5, EvChild = 6, EvRats = 7,
                  EvPipe = 8, EvTrade = 9, EvKnock = 10, EvFear = 11, EvFan = 12, EvHurtOne = 13, EvCeiling = 14, EvGift = 15,
                  EvThieves = 16, EvLamp = 17, EvDigging = 18, EvLastNight = 19, EvPhone = 20;

        readonly List<Person> people = new List<Person>();
        readonly List<QRShelterThing> things = new List<QRShelterThing>();
        readonly List<int> carry = new List<int>();
        readonly List<string> evOptions = new List<string>();
        readonly List<bool> evEnabled = new List<bool>();
        readonly List<QRButton> choiceButtons = new List<QRButton>();
        readonly List<QRButton> nightButtons = new List<QRButton>();
        readonly List<QRButton> endButtons = new List<QRButton>();
        readonly QRButton[] optionButtons = new QRButton[4];
        readonly int[] stock = new int[QRItems.Count];
        int water, food;                  // drinks and meals left
        int day, lastDay, energy, hope, trust, lostCount, endState;
        int eventId, radioCharge, staleAir;
        QRShelterThing.Kind evPlace;
        string evTitle = "", evText = "";
        bool eventDone, knowsRescue, met, blocked, pipeFound, ratsDone, fanBroken, tiredTomorrow;
        bool fanDone, radioDone, pipeDone, doorDone, lampDone, giftDone;
        float sleepArmedUntil, toastUntil, inputAfter;
        Mode mode = Mode.Off;
        QRPlayer player;
        AudioSource sfx;

        // screen (made in code)
        Canvas canvas;
        GameObject hudRoot, promptRoot, toastRoot, choiceRoot, nightRoot;
        Text dayText, statusText, todoText, stockText, handsText, promptText, toastText;
        Text choiceTitle, choiceText, nightTitle, nightText;
        QRButton okButton, nightButton;
        Image fade;

        static readonly Color Amber = new Color(1f, 0.82f, 0.4f);
        static readonly Color Good = new Color(0.6f, 1f, 0.65f);
        static readonly Color Warn = new Color(1f, 0.85f, 0.4f);
        static readonly Color Bad = new Color(1f, 0.5f, 0.45f);

        void Awake() { Instance = this; }

        void Start()
        {
            CollectThings();
            ShowRadio(false);      // the radio stands on its table only when the player has carried one down
        }

        // the boxes, the mat, the radio ... placed in the shelter by the builder
        void CollectThings()
        {
            if (things.Count > 0) return;
            for (int i = 0; i < QRInteractable.All.Count; i++)
            {
                QRShelterThing t = QRInteractable.All[i] as QRShelterThing;
                if (t != null) things.Add(t);
            }
        }

        void ShowRadio(bool on)
        {
            for (int i = 0; i < things.Count; i++)
                if (things[i] != null && things[i].kind == QRShelterThing.Kind.Radio) things[i].gameObject.SetActive(on);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ start
        public void Begin(int[] shelterStock, List<QRSurvivor> saved)
        {
            player = QRPlayer.Instance;
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            for (int i = 0; i < stock.Length && i < shelterStock.Length; i++) stock[i] = shelterStock[i];
            water = stock[(int)QRItem.Water] * DrinksPerBottle;
            food = stock[(int)QRItem.Food] * MealsPerCan;

            people.Clear();
            people.Add(new Person { name = "You" });
            for (int i = 0; i < saved.Count; i++)
                people.Add(new Person { name = saved[i].displayName, who = (int)saved[i].who, body = saved[i], hurt = saved[i].mustCarry });

            CollectThings();
            ShowRadio(Has(QRItem.Radio));
            if (underfolk != null) underfolk.SetActive(false);

            day = 1;
            lastDay = Mathf.Max(1, totalDays);
            hope = 6;
            trust = 0;
            radioCharge = 2;

            BuildHud();
            QRInteractor.PromptSink = SetPrompt;

            string intro = "The steel door is shut. Above you the school has fallen in.\n" +
                           (people.Count > 1 ? "There are " + people.Count + " of you down here." : "You are alone down here.") +
                           "\nThe rescue team needs about " + lastDay + " days to dig through. The supplies must last.";
            if (With(QRSurvivor.Who.Wei))
            {
                food += 1;
                intro += "\nWei shares the snack from his backpack: +1 meal.";
            }
            if (With(QRSurvivor.Who.Amy)) intro += "\nAmy's leg is hurt. She needs a first aid kit.";
            intro += "\n\nEvery day: bring water and food to the people, go to the yellow  !  and do your jobs.\nThen sleep on your mat.";
            ShowNight("UNDER THE SCHOOL", intro, "Begin day 1");
        }

        // ------------------------------------------------------------------ small helpers
        bool Has(QRItem item) { return stock[(int)item] > 0; }

        bool Folk { get { return met && !blocked; } }

        bool With(QRSurvivor.Who w)
        {
            for (int i = 0; i < people.Count; i++)
                if (people[i].alive && people[i].who == (int)w) return true;
            return false;
        }

        bool AmyCanNurse()
        {
            for (int i = 0; i < people.Count; i++)
            {
                Person p = people[i];
                if (p.alive && p.who == (int)QRSurvivor.Who.Amy && !p.hurt && !p.sick) return true;
            }
            return false;
        }

        int Alive()
        {
            int n = 0;
            for (int i = 0; i < people.Count; i++) if (people[i].alive) n++;
            return n;
        }

        Person Find(QRSurvivor s)
        {
            for (int i = 0; i < people.Count; i++)
                if (people[i].body == s) return people[i];
            return null;
        }

        QRShelterThing Thing(QRShelterThing.Kind kind)
        {
            for (int i = 0; i < things.Count; i++)
                if (things[i] != null && things[i].kind == kind && things[i].gameObject.activeInHierarchy) return things[i];
            return null;
        }

        // the weakest people are picked first when something bad happens
        Person Victim()
        {
            Person best = people[0];
            float bestScore = -1f;
            for (int i = 0; i < people.Count; i++)
            {
                Person p = people[i];
                if (!p.alive) continue;
                float score = p.thirst * 2f + p.hunger + Random.value * 3f;
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        string MakeSick()
        {
            Person v = Victim();
            v.sick = true;
            return v.name;
        }

        string MakeHurt()
        {
            Person v = Victim();
            v.hurt = true;
            return v.name;
        }

        // the hurt or sick person who has waited the longest
        Person Worst()
        {
            Person best = null;
            for (int i = 0; i < people.Count; i++)
            {
                Person p = people[i];
                if (!p.alive || (!p.hurt && !p.sick)) continue;
                if (best == null || p.ill > best.ill) best = p;
            }
            return best;
        }

        void AddHope(int n) { hope = Mathf.Clamp(hope + n, 0, 10); }

        // the rescue team arrives this many days earlier (never before tonight)
        void Sooner(int days) { lastDay = Mathf.Max(day, lastDay - days); }

        void AllThirstier()
        {
            for (int i = 0; i < people.Count; i++)
                if (people[i].alive && !people[i].drank) people[i].thirst = Mathf.Min(2, people[i].thirst + 1);
        }

        bool Holding(int kind) { return carry.Contains(kind); }

        bool Spend()
        {
            if (energy <= 0)
            {
                Toast("You are too tired for another job today. Sleep on your mat.", Warn, 3f);
                return false;
            }
            energy--;
            return true;
        }

        void LockPlayer(bool locked)
        {
            if (player != null)
            {
                player.controlsLocked = locked;
                player.allowPause = !locked;
            }
            Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = locked;
        }

        IEnumerator Shake(float time, float amount)
        {
            sfx.PlayOneShot(QRAudio.Hit);
            float t = 0f;
            while (t < time)
            {
                t += Time.deltaTime;
                QRPlayer.extraShake = amount * (1f - t / time);
                yield return null;
            }
            QRPlayer.extraShake = 0f;
        }

        // ------------------------------------------------------------------ a day
        void StartDay()
        {
            mode = Mode.Walk;
            energy = Mathf.Max(1, energyPerDay - (tiredTomorrow ? 1 : 0));
            tiredTomorrow = false;
            fanDone = false;
            radioDone = false;
            pipeDone = false;
            doorDone = false;
            lampDone = false;
            giftDone = false;
            sleepArmedUntil = 0f;
            carry.Clear();
            for (int i = 0; i < people.Count; i++)
            {
                people[i].drank = false;
                people[i].ate = false;
            }
            nightRoot.SetActive(false);
            choiceRoot.SetActive(false);
            hudRoot.SetActive(true);

            // you wake up next to your mat
            if (player != null)
            {
                QRShelterThing mat = Thing(QRShelterThing.Kind.Mat);
                Vector3 wake = mat != null ? mat.transform.position + new Vector3(-0.8f, 0.05f, 0f) : new Vector3(22.6f, -2.95f, 3.6f);
                player.Teleport(wake, Quaternion.Euler(0f, 270f, 0f));
            }
            LockPlayer(false);

            BuildEvent();
            Refresh();
            if (eventDone) Toast("DAY " + day + ".  A quiet day: look after everybody.", Amber, 4f);
            else Toast("DAY " + day + ".  " + evTitle + ":  go to the yellow  !", Amber, 5f);
            inputAfter = Time.unscaledTime + 0.3f;

            // an old scene without the place for this event: ask right away
            if (!eventDone && Thing(evPlace) == null) OpenChoice();
        }

        int RatsOrQuiet() { return ratsDone ? EvQuiet : EvRats; }

        int PickEvent()
        {
            switch (day)
            {
                case 1: return EvCold;
                case 2: return EvDust;
                case 3: return EvScratch;
                case 4: return Thing(QRShelterThing.Kind.Radio) != null ? EvRadio : EvSilence;
                case 5: return Folk ? EvChild : RatsOrQuiet();
                case 6: return !pipeFound ? EvPipe : RatsOrQuiet();
                case 7: return Folk ? EvTrade : EvPhone;
                case 8: return EvKnock;
                case 9: return EvFear;
                case 10: return EvFan;
                case 11: return Folk ? EvHurtOne : EvCeiling;
                case 12:
                    if (Folk && trust >= 2) return EvGift;
                    if (Folk && trust < 0) return EvThieves;
                    return EvLamp;
                case 13: return EvDigging;
                case 14: return EvLastNight;
                default: return EvQuiet;
            }
        }

        void Ev(string title, QRShelterThing.Kind place, string text)
        {
            evTitle = title;
            evPlace = place;
            evText = text;
        }

        void Opt(string text, bool enabled)
        {
            evOptions.Add(text);
            evEnabled.Add(enabled);
        }

        void BuildEvent()
        {
            evOptions.Clear();
            evEnabled.Clear();
            eventId = PickEvent();
            eventDone = false;
            bool visitor = false;
            switch (eventId)
            {
                case EvCold:
                    Ev("A cold night is coming", QRShelterThing.Kind.Lamp, "It is dark, cold and wet underground. Everyone is shivering. Tonight will be worse.");
                    Opt("Share the blankets", Has(QRItem.Blanket));
                    Opt("Sit close together around the lamp", true);
                    break;
                case EvDust:
                    Ev("Aftershock!", QRShelterThing.Kind.Vent, "An aftershock shakes the shelter. Grey dust pours out of the air fan and fills the room.");
                    Opt("Hand out the dust masks", Has(QRItem.Mask));
                    Opt("Cover mouths and noses with your shirts", true);
                    StartCoroutine(Shake(1.8f, 0.07f));
                    break;
                case EvScratch:
                    Ev("Scratching in the wall", QRShelterThing.Kind.Crack, "Scratch... scratch... Something is moving behind the crack in the wall. It is too slow to be a rat, and it stops when you speak.");
                    Opt("Shine the flashlight into the crack", Has(QRItem.Flashlight));
                    Opt("Knock back gently, three times", true);
                    Opt("Push rubble into the crack and block it", true);
                    break;
                case EvRadio:
                    Ev("The radio", QRShelterThing.Kind.Radio, "The radio is picking up a voice between the noise. Maybe there is news from outside.");
                    Opt("Turn it up and listen", true);
                    Opt("Switch it off and save the battery", true);
                    break;
                case EvSilence:
                    Ev("Silence", QRShelterThing.Kind.Door, "You have no radio. Nobody down here knows what is happening above.");
                    Opt("Shout for help together at the door", true);
                    Opt("Stay calm and save your strength", true);
                    break;
                case EvChild:
                    Ev("A small hand", QRShelterThing.Kind.Crack, "A small Underfolk child squeezes out of the crack. It is very thin. It points at your food box and makes a soft clicking sound.");
                    Opt("Give it one meal", food >= 1);
                    Opt("Give it a drink of water", water >= 1);
                    Opt("Send it away", true);
                    visitor = true;
                    break;
                case EvRats:
                    Ev("Rats!", QRShelterThing.Kind.Food, "Something is chewing inside the food box. Rats have found your food.");
                    Opt("Scare them away with the flashlight", Has(QRItem.Flashlight));
                    Opt(With(QRSurvivor.Who.Janitor) ? "Let Mr. Wu build a trap (he has done this before)" : "Move all the food to the top shelf", true);
                    break;
                case EvPipe:
                    Ev("Dripping water", QRShelterThing.Kind.Pipe, "Drip... drip... You can hear water somewhere behind the pipe in the corner.");
                    Opt("Search with the flashlight", Has(QRItem.Flashlight));
                    Opt(With(QRSurvivor.Who.Janitor) ? "Let Mr. Wu find it (he knows every pipe)" : "Feel around in the dark", true);
                    Opt("Leave it alone", true);
                    break;
                case EvTrade:
                    Ev("The trade", QRShelterThing.Kind.Crack, "An old Underfolk sits at the crack with a basket of glowing mushrooms. She points at your things, then at the basket. She wants to trade.");
                    Opt("Trade the playing cards", Has(QRItem.Cards));
                    Opt("Trade one blanket", Has(QRItem.Blanket));
                    Opt("Trade two drinks of water", water >= 2);
                    Opt("Shake your head: no trade", true);
                    visitor = true;
                    break;
                case EvPhone:
                    Ev("A phone!", QRShelterThing.Kind.Lamp, "In an old school bag under the bench you find snacks and a phone. Battery: 4%. Next to the air fan it shows one bar of signal.");
                    Opt("Text your name and \"shelter B1\" to the emergency number", true);
                    Opt("Call home", true);
                    Opt("Keep it switched off", true);
                    break;
                case EvKnock:
                    Ev("Knocking", QRShelterThing.Kind.Door, "Tap... tap... tap. Somebody is knocking on the rubble far above the door!");
                    Opt("Blow the whistle", Has(QRItem.Whistle));
                    Opt("Bang on the steel door with a can", true);
                    Opt("Shout as loud as you can", true);
                    break;
                case EvFear:
                    Ev("The long wait", QRShelterThing.Kind.Lamp, "Nine days underground. Nobody talks. Everyone is scared, and the fear is spreading.");
                    Opt("Play cards together", Has(QRItem.Cards));
                    Opt(With(QRSurvivor.Who.Teacher) ? "Ask Mr. Lin to calm everyone down" : "Tell everyone it will be fine", true);
                    break;
                case EvFan:
                    fanBroken = true;
                    Ev("The fan is stuck", QRShelterThing.Kind.Vent, "The air fan has stopped. Dust has jammed it, and the air is getting heavy.");
                    Opt("Clean it with the flashlight", Has(QRItem.Flashlight));
                    Opt(With(QRSurvivor.Who.Janitor) ? "Let Mr. Wu repair it" : "Hit it until it turns again", true);
                    break;
                case EvHurtOne:
                    Ev("The hurt one", QRShelterThing.Kind.Crack, "The Underfolk push one of their own through the crack. A rock has crushed its leg. They all look at you and wait.");
                    Opt("Use a first aid kit on it", Has(QRItem.FirstAid));
                    Opt("Ask Amy to help it", AmyCanNurse());
                    Opt("Give it water, but keep the kit", water >= 1);
                    Opt("Turn away", true);
                    visitor = true;
                    break;
                case EvCeiling:
                    Ev("The ceiling cracks", QRShelterThing.Kind.Lamp, "CRACK! A long crack runs across the ceiling above the bench. Dust falls on the people sitting there.");
                    Opt("Move everyone next to the strong wall, away from the crack", true);
                    Opt("Stay where you are", true);
                    StartCoroutine(Shake(1.2f, 0.05f));
                    break;
                case EvGift:
                    Ev("A gift", QRShelterThing.Kind.Crack, "A bundle of leaves lies in front of the crack: grey moss and a basket of mushrooms. Small footprints lead back into the dark.");
                    Opt("Take it", true);
                    Opt("Do not touch it", true);
                    break;
                case EvThieves:
                    Ev("Eyes in the dark", QRShelterThing.Kind.Crack, "Many pale eyes are watching from the crack. The Underfolk are hungry, and they remember that you sent them away.");
                    Opt("Keep the flashlight on all night", Has(QRItem.Flashlight));
                    Opt("Put two meals in front of the crack", food >= 2);
                    Opt("Stay awake and guard the supplies", true);
                    visitor = true;
                    break;
                case EvLamp:
                    Ev("The lamp is dying", QRShelterThing.Kind.Lamp, "The lamp flickers. Without it the shelter will be completely dark.");
                    Opt("Put in the spare batteries", Has(QRItem.Batteries));
                    Opt("Use the flashlight as a lamp", Has(QRItem.Flashlight));
                    Opt("Sit in the dark", true);
                    break;
                case EvDigging:
                    Ev("Digging!", QRShelterThing.Kind.Door, "Machines! You can hear digging and voices right above the stairs.");
                    Opt("Blow the whistle", Has(QRItem.Whistle));
                    Opt("Bang on the steel door with a can", true);
                    Opt("Ask the Underfolk to lead the rescue dogs here", Folk && trust >= 3);
                    break;
                case EvLastNight:
                    Ev("The last night", QRShelterThing.Kind.Lamp, "Everybody is weak, but the digging is very close now.");
                    Opt("Tell everyone: one more night", true);
                    Opt("Sing the school song together", true);
                    break;
                default:
                    Ev("A quiet day", QRShelterThing.Kind.Lamp, "Nothing happens today. Only waiting.");
                    eventDone = true;
                    break;
            }
            if (underfolk != null) underfolk.SetActive(visitor);
        }

        // option = the answer the player chose (0, 1, 2 ...), or -1 when nobody went to the event
        string ResolveEvent(int option)
        {
            Person v;
            switch (eventId)
            {
                case EvCold:
                    if (option == 0)
                    {
                        AddHope(1);
                        return "The blankets kept everyone warm. You all slept a little.";
                    }
                    if (Random.value < (option < 0 ? 0.7f : 0.5f)) return "The night was freezing. " + MakeSick() + " caught a bad cold.";
                    return "You sat close together. It was a long, cold night, but everyone is fine.";

                case EvDust:
                    if (option == 0) return "Everyone wore a mask until the dust settled. Nobody is hurt.";
                    if (Random.value < (option < 0 ? 0.7f : 0.5f)) return MakeSick() + " breathed in too much dust and started coughing badly.";
                    return "You covered your faces. The dust settled after an hour.";

                case EvScratch:
                    if (option == 0)
                    {
                        met = true;
                        trust++;
                        if (underfolk != null) underfolk.SetActive(true);
                        return "Two big pale eyes look back at you. A small grey person with long fingers slowly lifts a hand. The UNDERFOLK live in the tunnels under the school, and they seem as scared as you are.";
                    }
                    if (option == 1)
                    {
                        met = true;
                        if (underfolk != null) underfolk.SetActive(true);
                        return "Three knocks answer you. Then a small grey face looks out of the crack. The UNDERFOLK live in the tunnels under the school. It looks at your food, then at you, and waits.";
                    }
                    if (option == 2)
                    {
                        blocked = true;
                        AddHope(-1);
                        return "You filled the crack with rubble. The scratching stopped. Now it is very quiet.";
                    }
                    met = true;
                    trust--;
                    if (food > 0)
                    {
                        food--;
                        return "Nobody went to the crack. In the night long grey fingers reached out of it and took one meal.";
                    }
                    return "Nobody went to the crack. In the night something watched you from it for a long time.";

                case EvRadio:
                    if (option == 0)
                    {
                        knowsRescue = true;
                        if (Has(QRItem.Batteries))
                        {
                            Sooner(1);
                            return "Radio: \"Rescue teams are at the school.\" With the spare batteries you kept it on and answered the roll call. Now they know that people are alive down here!";
                        }
                        return "Radio: \"Rescue teams are digging at the school. It will take many days.\" At least you know that help is coming.";
                    }
                    if (option == 1) return "You switched the radio off. Nobody knows what is happening outside.";
                    return "Nobody listened to the radio today.";

                case EvSilence:
                    if (option == 0)
                    {
                        AllThirstier();
                        return "You shouted until your throats hurt. Nobody answered. Everyone is thirstier.";
                    }
                    if (option == 1)
                    {
                        AddHope(1);
                        return "You stayed calm and saved your strength. That was the right thing to do.";
                    }
                    return "The day passed in silence.";

                case EvChild:
                    if (option == 0 && food > 0)
                    {
                        food--;
                        trust += 2;
                        AddHope(1);
                        return "The child ate very fast. Then it pushed a glowing mushroom into your hand and ran back into the crack. The mushroom lights up the corner like a small lamp.";
                    }
                    if (option == 1 && water > 0)
                    {
                        water--;
                        trust++;
                        return "The child drank, bowed its head and ran back into the crack.";
                    }
                    if (option == 2)
                    {
                        trust -= 2;
                        AddHope(-1);
                        return "You waved it away. The child looked at you for a long time. Then it was gone.";
                    }
                    trust--;
                    return "Nobody went to the crack. In the evening the child was gone.";

                case EvRats:
                    ratsDone = true;
                    if (option == 0) return "The light scared the rats away. You closed the food box with a heavy stone.";
                    if (option == 1)
                    {
                        if (With(QRSurvivor.Who.Janitor)) return "Mr. Wu built a trap from a bucket and a ruler. No more rats.";
                        if (Random.value < 0.5f)
                        {
                            food = Mathf.Max(0, food - 1);
                            return "You moved the food up, but the rats had already eaten some: -1 meal.";
                        }
                        return "You moved all the food to the top shelf. The rats cannot reach it.";
                    }
                    food = Mathf.Max(0, food - 3);
                    return "Nobody stopped the rats. They ate a lot in the night: -3 meals.";

                case EvPipe:
                    if (option == 0)
                    {
                        pipeFound = true;
                        water += 4;
                        return "Behind the valve you found a cracked pipe with clean water and filled the empty bottles: +4 drinks. You can fill bottles here every day now.";
                    }
                    if (option == 1)
                    {
                        if (With(QRSurvivor.Who.Janitor))
                        {
                            pipeFound = true;
                            water += 4;
                            return "Mr. Wu knew exactly where the pipe was: +4 drinks. You can fill bottles here every day now.";
                        }
                        if (Random.value < 0.5f)
                        {
                            pipeFound = true;
                            water += 2;
                            return "You found the pipe by touch and saved a little water: +2 drinks. You can fill bottles here every day now.";
                        }
                        people[0].hurt = true;
                        return "You slipped on the wet floor in the dark and hurt your arm. You need first aid.";
                    }
                    if (option == 2) return "You did not risk it.";
                    return "The dripping went on all night.";

                case EvTrade:
                    if (option == 0 && Has(QRItem.Cards))
                    {
                        stock[(int)QRItem.Cards]--;
                        food += 4;
                        trust++;
                        return "She turned the cards over one by one and laughed like a bird. She left the whole basket: +4 meals of mushrooms.";
                    }
                    if (option == 1 && Has(QRItem.Blanket))
                    {
                        stock[(int)QRItem.Blanket]--;
                        food += 4;
                        trust++;
                        return "She wrapped the blanket around her shoulders and left the whole basket: +4 meals of mushrooms.";
                    }
                    if (option == 2 && water >= 2)
                    {
                        water -= 2;
                        food += 3;
                        return "She drank slowly and gave you half of the basket: +3 meals of mushrooms.";
                    }
                    if (option == 3) return "She waited a little longer. Then she took her basket back into the dark.";
                    return "Nobody went to the crack. In the evening the basket was gone.";

                case EvPhone:
                    food += 2;
                    if (option == 0)
                    {
                        knowsRescue = true;
                        Sooner(1);
                        return "+2 meals of snacks. The text message was sent just before the battery died. A text needs much less signal than a call. Now the rescue team knows where you are.";
                    }
                    if (option == 1)
                    {
                        AddHope(2);
                        return "+2 meals of snacks. \"Mum? I am alive. I am in the shelter under the...\" The battery died. But she heard your voice.";
                    }
                    if (option == 2) return "+2 meals of snacks. You kept the phone switched off. Maybe later.";
                    return "+2 meals of snacks from an old school bag. Nobody tried the phone, and its battery died.";

                case EvKnock:
                    if (option == 0)
                    {
                        knowsRescue = true;
                        Sooner(2);
                        return "The whistle cut through the rubble. A voice shouted back: \"We hear you! Hold on!\"";
                    }
                    if (option == 1)
                    {
                        if (Random.value < 0.5f)
                        {
                            Sooner(1);
                            return "They heard the banging and knocked back. They are digging toward you now.";
                        }
                        return "You banged on the door for an hour. The knocking moved away.";
                    }
                    if (option == 2)
                    {
                        AllThirstier();
                        if (Random.value < 0.3f)
                        {
                            Sooner(1);
                            return "Your voices are gone and everyone is thirsty, but somebody above heard you.";
                        }
                        return "Your voices are gone and everyone is thirsty. Nobody heard you.";
                    }
                    return "Nobody answered the knocking. It moved away.";

                case EvFear:
                    if (option == 0)
                    {
                        AddHope(3);
                        return "You played cards for hours. For a while everybody forgot where they were.";
                    }
                    if (option == 1)
                    {
                        if (With(QRSurvivor.Who.Teacher))
                        {
                            AddHope(2);
                            return "Mr. Lin told stories from his own school days. Everyone calmed down.";
                        }
                        if (Random.value < 0.5f)
                        {
                            AddHope(1);
                            return "Your words helped. Everyone settled down.";
                        }
                    }
                    AddHope(-1);
                    if (water >= 2)
                    {
                        water -= 2;
                        return "Somebody panicked and knocked over the water: -2 drinks.";
                    }
                    return "Nobody slept. Everyone is more afraid than before.";

                case EvFan:
                    if (option == 0)
                    {
                        fanBroken = false;
                        fanDone = true;
                        return "With the light you could see the dust inside the fan and cleaned it out. Fresh air again!";
                    }
                    if (option == 1)
                    {
                        if (With(QRSurvivor.Who.Janitor))
                        {
                            fanBroken = false;
                            fanDone = true;
                            return "Mr. Wu opened the fan, cleaned it and closed it again in ten minutes. Fresh air!";
                        }
                        if (Random.value < 0.5f)
                        {
                            fanBroken = false;
                            fanDone = true;
                            return "BANG. The fan started to turn again. Fresh air!";
                        }
                        return "You hit the fan, but it did not move. Somebody must repair it at the fan (1 energy).";
                    }
                    return "Nobody repaired the fan. The air is getting bad.";

                case EvHurtOne:
                    if (option == 0 && Has(QRItem.FirstAid))
                    {
                        stock[(int)QRItem.FirstAid]--;
                        trust += 3;
                        AddHope(1);
                        return "You cleaned and bandaged the leg. The Underfolk carried their friend home. Before they left, every one of them bowed to you.";
                    }
                    if (option == 1)
                    {
                        trust += 2;
                        AddHope(1);
                        return "Amy made a splint from a ruler and a torn shirt. \"My mum is a nurse,\" she said. The Underfolk bowed to her.";
                    }
                    if (option == 2 && water > 0)
                    {
                        water--;
                        trust++;
                        return "It drank the water. The others carried it away slowly.";
                    }
                    if (option == 3)
                    {
                        trust -= 2;
                        AddHope(-1);
                        return "You turned away. They carried the hurt one back into the dark without a sound.";
                    }
                    trust -= 2;
                    return "Nobody helped. In the evening they were gone.";

                case EvCeiling:
                    if (option == 0) return "Everyone moved next to the strong wall. Ten minutes later a piece of concrete fell on the empty bench. Stay away from cracked ceilings and walls after an earthquake.";
                    if (Random.value < (option < 0 ? 0.8f : 0.6f)) return "A piece of concrete fell from the ceiling. " + MakeHurt() + " got hurt.";
                    return "The crack did not grow. You were lucky this time.";

                case EvGift:
                    if (option == 0)
                    {
                        food += 3;
                        v = Worst();
                        if (v == null) return "+3 meals of mushrooms. Nobody is sick, so you hang the moss up to dry.";
                        v.hurt = false;
                        v.sick = false;
                        v.ill = 0;
                        return "+3 meals of mushrooms. The moss is medicine: " + v.name + " felt much better by the evening.";
                    }
                    if (option == 1) return "You left the bundle where it was. In the evening it was gone.";
                    return "Nobody went to the crack. In the evening the bundle was gone.";

                case EvThieves:
                    if (option == 0) return "The light stayed on all night. The eyes did not come closer.";
                    if (option == 1 && food >= 2)
                    {
                        food -= 2;
                        trust += 2;
                        return "In the morning the food was gone. In its place lay a small white stone, carefully cleaned. Maybe that means: thank you.";
                    }
                    if (option == 2)
                    {
                        tiredTomorrow = true;
                        return "You sat in front of the boxes all night. Nothing was taken, but tomorrow you will be tired (1 energy less).";
                    }
                    food = Mathf.Max(0, food - 3);
                    water = Mathf.Max(0, water - 2);
                    return "In the night grey hands emptied your boxes: -3 meals, -2 drinks.";

                case EvLamp:
                    if (option == 0 && Has(QRItem.Batteries))
                    {
                        stock[(int)QRItem.Batteries]--;
                        return "New batteries. The lamp is bright again.";
                    }
                    if (option == 1) return "You tied the flashlight to the lamp. It is enough light to see each other's faces.";
                    AddHope(-2);
                    if (lampLight != null) lampLight.intensity *= 0.25f;
                    return "The lamp went out. In the dark every sound is frightening.";

                case EvDigging:
                    if (option == 0)
                    {
                        knowsRescue = true;
                        lastDay = day;
                        return "You blew the whistle with all the air you had. A voice came through the rubble: \"WE HEAR YOU! We will reach you tonight!\"";
                    }
                    if (option == 1)
                    {
                        if (Random.value < 0.6f)
                        {
                            knowsRescue = true;
                            lastDay = day;
                            return "Three knocks came back through the steel. They know exactly where you are. They will reach you tonight!";
                        }
                        return "The machines are too loud. They did not hear you today.";
                    }
                    if (option == 2)
                    {
                        knowsRescue = true;
                        lastDay = day;
                        trust++;
                        return "The old Underfolk nodded and disappeared. An hour later a dog was barking right above the door, and a voice shouted: \"Here! The dog has found something!\"";
                    }
                    return "Nobody made a sound. The machines went on digging.";

                case EvLastNight:
                    if (option == 0)
                    {
                        AddHope(1);
                        return "\"One more night,\" you said. Everybody nodded.";
                    }
                    if (option == 1)
                    {
                        AddHope(2);
                        return "You sang the school song, very badly. Somebody above knocked the rhythm back on the rubble.";
                    }
                    return "Everyone waited in silence.";

                default:
                    return "You waited.";
            }
        }

        // ------------------------------------------------------------------ things in the shelter (called by QRShelterThing)
        public string ThingPrompt(QRShelterThing t)
        {
            if (t == null || mode != Mode.Walk) return null;
            string use = "[" + QRInput.Use + "] ";
            if (!eventDone && t.kind == evPlace) return use + "TODAY:  " + evTitle;
            Person me = people[0];
            switch (t.kind)
            {
                case QRShelterThing.Kind.Water:
                    if (water <= 0) return "The water box is empty";
                    if (carry.Count >= MaxCarry) return "Your hands are full (" + MaxCarry + "/" + MaxCarry + ")";
                    return use + "Take 1 drink of water  (" + water + " left)";
                case QRShelterThing.Kind.Food:
                    if (food <= 0) return "The food box is empty";
                    if (carry.Count >= MaxCarry) return "Your hands are full (" + MaxCarry + "/" + MaxCarry + ")";
                    return use + "Take 1 meal  (" + food + " left)";
                case QRShelterThing.Kind.FirstAid:
                    if (!Has(QRItem.FirstAid)) return "No first aid kit left";
                    if (carry.Count >= MaxCarry) return "Your hands are full (" + MaxCarry + "/" + MaxCarry + ")";
                    return use + "Take a first aid kit  (" + stock[(int)QRItem.FirstAid] + " left)";
                case QRShelterThing.Kind.Mat:
                    if (Holding(CarryAid) && (me.hurt || me.sick)) return use + "Use the first aid kit on yourself";
                    if (Holding(CarryWater) && !me.drank) return use + "Drink the water yourself";
                    if (Holding(CarryFood) && !me.ate) return use + "Eat the meal yourself";
                    if (Time.time < sleepArmedUntil) return use + "Press again to SLEEP and end day " + day;
                    return use + "Sleep until tomorrow  (ends day " + day + ")";
                case QRShelterThing.Kind.Radio:
                    if (radioDone) return "You already listened to the radio today";
                    if (radioCharge <= 0 && !Has(QRItem.Batteries)) return "The radio battery is dead (you need spare batteries)";
                    return use + "Listen to the radio  (1 energy)";
                case QRShelterThing.Kind.Door:
                    if (doorDone) return "You already searched the stairs today";
                    return use + "Search the rubble on the stairs behind the door  (1 energy, risky)";
                case QRShelterThing.Kind.Pipe:
                    if (pipeDone) return pipeFound ? "The bottles are full for today" : "You already searched here today";
                    return use + (pipeFound ? "Fill bottles at the cracked pipe: +2 drinks  (1 energy)" : "Search for the dripping water  (1 energy)");
                case QRShelterThing.Kind.Crack:
                    if (blocked) return "The crack is filled with rubble";
                    if (!met) return "A crack in the wall. Cold air comes out of it";
                    if (giftDone) return "Your gift is gone. Something moves far away in the dark";
                    if (food <= 0) return "You have no food to leave for the Underfolk";
                    return use + "Leave 1 meal for the Underfolk";
                case QRShelterThing.Kind.Vent:
                    if (fanBroken) return use + "Repair the air fan  (1 energy)";
                    if (fanDone) return "The air is fresh today";
                    return use + "Turn the fan crank: fresh air  (1 energy)";
                default:
                    if (lampDone) return "You already sat together today";
                    return use + (Alive() > 1 ? "Sit together at the lamp and talk  (1 energy)" : "Write in your notebook by the lamp  (1 energy)");
            }
        }

        public void ThingUse(QRShelterThing t)
        {
            if (t == null || mode != Mode.Walk) return;
            if (!eventDone && t.kind == evPlace)
            {
                OpenChoice();
                return;
            }
            Person me = people[0];
            switch (t.kind)
            {
                case QRShelterThing.Kind.Water:
                    if (water <= 0 || carry.Count >= MaxCarry) return;
                    water--;
                    carry.Add(CarryWater);
                    sfx.PlayOneShot(QRAudio.Ding, 0.4f);
                    break;
                case QRShelterThing.Kind.Food:
                    if (food <= 0 || carry.Count >= MaxCarry) return;
                    food--;
                    carry.Add(CarryFood);
                    sfx.PlayOneShot(QRAudio.Ding, 0.4f);
                    break;
                case QRShelterThing.Kind.FirstAid:
                    if (!Has(QRItem.FirstAid) || carry.Count >= MaxCarry) return;
                    stock[(int)QRItem.FirstAid]--;
                    carry.Add(CarryAid);
                    sfx.PlayOneShot(QRAudio.Ding, 0.4f);
                    break;
                case QRShelterThing.Kind.Mat:
                    int kind = GiveKind(me);
                    if (kind >= 0)
                    {
                        Give(me, kind);
                        Toast(kind == CarryAid ? "You bandaged yourself. Much better." : (kind == CarryWater ? "You drank. That feels good." : "You ate. That feels good."), Good, 2.5f);
                    }
                    else TrySleep();
                    break;
                case QRShelterThing.Kind.Radio:
                    DoRadio();
                    break;
                case QRShelterThing.Kind.Door:
                    DoStairs();
                    break;
                case QRShelterThing.Kind.Pipe:
                    DoPipe();
                    break;
                case QRShelterThing.Kind.Crack:
                    DoGift();
                    break;
                case QRShelterThing.Kind.Vent:
                    DoFan();
                    break;
                default:
                    DoLamp();
                    break;
            }
            Refresh();
        }

        // what the player would hand to this person right now (-1 = nothing)
        int GiveKind(Person p)
        {
            if (Holding(CarryAid) && (p.hurt || p.sick)) return CarryAid;
            if (Holding(CarryWater) && !p.drank) return CarryWater;
            if (Holding(CarryFood) && !p.ate) return CarryFood;
            return -1;
        }

        void Give(Person p, int kind)
        {
            carry.Remove(kind);
            if (kind == CarryAid)
            {
                p.hurt = false;
                p.sick = false;
                p.ill = 0;
            }
            else if (kind == CarryWater) p.drank = true;
            else p.ate = true;
            sfx.PlayOneShot(QRAudio.Ding, 0.6f);
        }

        void DoFan()
        {
            if (fanDone && !fanBroken) return;
            if (!Spend()) return;
            fanDone = true;
            if (fanBroken)
            {
                fanBroken = false;
                Toast("You cleaned the dust out of the fan and turned the crank. Fresh air again!", Good, 4f);
            }
            else Toast("You turned the crank for a few minutes. Fresh air flows into the shelter.", Good, 3f);
            sfx.PlayOneShot(QRAudio.Door, 0.5f);
        }

        void DoRadio()
        {
            if (radioDone) return;
            if (radioCharge <= 0 && !Has(QRItem.Batteries))
            {
                Toast("The radio battery is dead. You need spare batteries.", Warn, 3f);
                return;
            }
            if (!Spend()) return;
            if (radioCharge <= 0)
            {
                stock[(int)QRItem.Batteries]--;
                radioCharge = 4;
            }
            radioCharge--;
            radioDone = true;
            AddHope(1);
            string[] lines =
            {
                "Radio: \"Magnitude 7.1. Many buildings are damaged. Rescue teams are on their way.\"",
                "Radio: \"If you are trapped, do not shout all the time. Knock three times, then listen.\"",
                "Radio: \"Do not light candles or matches. Gas pipes may be broken.\"",
                "Radio: \"Rescue dogs are searching the schools today.\"",
                "Radio: \"Drink in small sips. People live much longer without food than without water.\"",
                "Radio: \"Aftershocks will go on for many days. Stay away from cracked walls.\""
            };
            string line = lines[(day - 1) % lines.Length];
            if (day >= 4 && !knowsRescue)
            {
                knowsRescue = true;
                line += "  \"Teams are digging at the school now.\"";
            }
            Toast(line + "  Hope +1.", Good, 6f);
        }

        void DoPipe()
        {
            if (pipeDone) return;
            if (!Spend()) return;
            pipeDone = true;
            if (pipeFound)
            {
                water += 2;
                Toast("You filled two bottles at the cracked pipe: +2 drinks.", Good, 3f);
            }
            else if (Has(QRItem.Flashlight) || With(QRSurvivor.Who.Janitor) || Random.value < 0.35f)
            {
                pipeFound = true;
                water += 2;
                Toast("Behind the valve you found a cracked pipe with clean water: +2 drinks. You can fill bottles here every day.", Good, 5f);
            }
            else Toast("You searched in the dark but found only a wet wall. Try again tomorrow (a flashlight would help).", Warn, 4f);
        }

        void DoStairs()
        {
            if (doorDone) return;
            if (!Spend()) return;
            doorDone = true;
            float risk = 0.3f;
            if (Has(QRItem.Flashlight)) risk -= 0.12f;
            if (With(QRSurvivor.Who.Janitor)) risk -= 0.1f;
            string s;
            float r = Random.value;
            if (r < 0.35f)
            {
                water += 2;
                s = "Under the broken stairs you found two bottles of water: +2 drinks.";
            }
            else if (r < 0.6f)
            {
                food += 2;
                s = "You found a lunch box in a school bag: +2 meals.";
            }
            else if (r < 0.7f)
            {
                stock[(int)QRItem.FirstAid]++;
                s = "You found the first aid box from the wall of the stair hall: +1 first aid kit.";
            }
            else s = "You moved rubble for an hour and found nothing.";
            if (Random.value < risk)
            {
                people[0].hurt = true;
                sfx.PlayOneShot(QRAudio.Hit);
                Toast(s + "  A piece of concrete fell on your arm: you are HURT.", Bad, 6f);
            }
            else Toast(s, Good, 5f);
        }

        void DoLamp()
        {
            if (lampDone) return;
            if (!Spend()) return;
            lampDone = true;
            int gain = Has(QRItem.Cards) ? 2 : 1;
            AddHope(gain);
            string s;
            if (Alive() <= 1) s = "You wrote down everything that happened today. It helps a little.";
            else if (Has(QRItem.Cards)) s = "You played a few rounds of cards. Somebody even laughed.";
            else if (With(QRSurvivor.Who.Teacher)) s = "Mr. Lin asked everybody to tell one good memory.";
            else if (With(QRSurvivor.Who.Wei)) s = "Wei told the worst joke you have ever heard. Everybody laughed anyway.";
            else s = "You talked about what you will eat first when you get out.";
            Toast(s + "  Hope +" + gain + ".", Good, 4f);
        }

        void DoGift()
        {
            if (blocked || !met || giftDone) return;
            if (food <= 0)
            {
                Toast("You have no food to leave.", Warn, 2.5f);
                return;
            }
            food--;
            giftDone = true;
            trust++;
            Toast("You left one meal at the crack. Long grey fingers took it gently.", Good, 4f);
        }

        // ------------------------------------------------------------------ people in the shelter (called by QRSurvivor)
        public bool Knows(QRSurvivor s)
        {
            Person p = Find(s);
            return p != null && p.alive;
        }

        public string PersonPrompt(QRSurvivor s)
        {
            Person p = Find(s);
            if (p == null || mode != Mode.Walk) return null;
            string use = "[" + QRInput.Use + "] ";
            int kind = GiveKind(p);
            if (kind == CarryAid) return use + "Use the first aid kit on " + p.name;
            if (kind == CarryWater) return use + "Give water to " + p.name;
            if (kind == CarryFood) return use + "Give food to " + p.name;
            return use + "Talk to " + p.name;
        }

        public void PersonUse(QRSurvivor s)
        {
            Person p = Find(s);
            if (p == null || mode != Mode.Walk) return;
            int kind = GiveKind(p);
            if (kind >= 0)
            {
                Give(p, kind);
                Toast(kind == CarryAid ? p.name + " feels much better after first aid." : p.name + ": \"Thank you.\"", Good, 2.5f);
            }
            else Toast(Talk(p), Color.white, 4.5f);
            Refresh();
        }

        string Talk(Person p)
        {
            if (!p.drank && p.thirst >= 2) return p.name + ": \"Water... please. My mouth is so dry.\"";
            if (!p.ate && p.hunger >= 3) return p.name + ": \"I feel dizzy. Is there anything to eat?\"";
            if (p.hurt) return p.name + ": \"It hurts a lot. Is there a first aid kit?\"";
            if (p.sick) return p.name + ": \"I feel hot and cold at the same time...\"";
            if (Folk && Random.value < 0.3f) return p.name + ": \"Those grey people in the wall... do you think they are friendly?\"";
            bool odd = day % 2 == 1;
            if (p.who == (int)QRSurvivor.Who.Teacher)
                return odd ? "Mr. Lin: \"Stay calm. Rescue teams always check the shelters first.\"" : "Mr. Lin: \"Small sips. Down here water is worth more than food.\"";
            if (p.who == (int)QRSurvivor.Who.Amy)
                return odd ? "Amy: \"My mum is a nurse. If somebody is sick, I can look after them.\"" : "Amy: \"Thank you for carrying me. I will not forget it.\"";
            if (p.who == (int)QRSurvivor.Who.Wei)
                return odd ? "Wei: \"Do you think my mum knows that I am OK?\"" : "Wei: \"I am counting the days on the wall. Look.\"";
            return odd ? "Mr. Wu: \"I know every pipe in this school. If something breaks, ask me.\"" : "Mr. Wu: \"Turn the fan every day. Bad air is worse than hunger.\"";
        }

        // ------------------------------------------------------------------ today's event
        void OpenChoice()
        {
            mode = Mode.Choice;
            LockPlayer(true);
            SetPrompt(null);
            choiceRoot.SetActive(true);
            choiceTitle.text = "DAY " + day + ":  " + evTitle;
            choiceText.text = evText;
            for (int i = 0; i < optionButtons.Length; i++)
            {
                QRButton b = optionButtons[i];
                bool used = i < evOptions.Count;
                b.rect.gameObject.SetActive(used);
                if (!used) continue;
                b.enabled = evEnabled[i];
                b.label.text = (i + 1) + ".  " + evOptions[i] + (evEnabled[i] ? "" : "   (not possible now)");
            }
            okButton.rect.gameObject.SetActive(false);
            inputAfter = Time.unscaledTime + 0.25f;
        }

        void Choose(int index)
        {
            if (mode != Mode.Choice || index < 0 || index >= evOptions.Count || !evEnabled[index]) return;
            string result = ResolveEvent(index);
            eventDone = true;
            choiceText.text = result;
            for (int i = 0; i < optionButtons.Length; i++) optionButtons[i].rect.gameObject.SetActive(false);
            okButton.rect.gameObject.SetActive(true);
            sfx.PlayOneShot(QRAudio.Ding, 0.6f);
            inputAfter = Time.unscaledTime + 0.25f;
        }

        void CloseChoice()
        {
            if (mode != Mode.Choice) return;
            choiceRoot.SetActive(false);
            mode = Mode.Walk;
            LockPlayer(false);
            Refresh();
        }

        // ------------------------------------------------------------------ night
        string Undone()
        {
            string s = "";
            if (!eventDone) s = "today's event (the yellow !)";
            int thirsty = 0, starving = 0;
            for (int i = 0; i < people.Count; i++)
            {
                Person p = people[i];
                if (!p.alive) continue;
                if (!p.drank && p.thirst >= 2) thirsty++;
                if (!p.ate && p.hunger >= 3) starving++;
            }
            if (thirsty > 0) s += (s.Length > 0 ? ", " : "") + thirsty + (thirsty == 1 ? " person" : " people") + " MUST drink today";
            if (starving > 0) s += (s.Length > 0 ? ", " : "") + starving + (starving == 1 ? " person" : " people") + " MUST eat today";
            return s;
        }

        void TrySleep()
        {
            string undone = Undone();
            if (undone.Length > 0 && Time.time > sleepArmedUntil)
            {
                sleepArmedUntil = Time.time + 6f;
                Toast("Not done:  " + undone + ".   Use your mat again to sleep anyway.", Warn, 6f);
                return;
            }
            StartCoroutine(SleepRoutine());
        }

        IEnumerator SleepRoutine()
        {
            mode = Mode.Night;
            LockPlayer(true);
            SetPrompt(null);
            if (toastRoot != null) toastRoot.SetActive(false);
            for (int i = 0; i < things.Count; i++)
                if (things[i] != null) things[i].SetMarker(false);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime;
                fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t));
                yield return null;
            }
            int slept = day;
            string report = EndDay();
            fade.color = new Color(0f, 0f, 0f, 0f);
            if (endState == 1) Finish(true, report);
            else if (endState == 2) Finish(false, report);
            else ShowNight("NIGHT " + slept, report, "Wake up:  day " + day);
        }

        static void Line(System.Text.StringBuilder sb, string s)
        {
            if (sb.Length > 0) sb.Append("\n");
            sb.Append(s);
        }

        void Lose(Person p, System.Text.StringBuilder sb, string why)
        {
            p.alive = false;
            lostCount++;
            AddHope(-2);
            if (p.body != null) p.body.gameObject.SetActive(false);
            Line(sb, p.name + " " + why + " and did not make it.");
        }

        // everything that happens while the shelter sleeps. Returns the text for the night screen.
        string EndDay()
        {
            var sb = new System.Text.StringBuilder();

            // what is still in your hands goes back into the boxes
            for (int i = 0; i < carry.Count; i++)
            {
                if (carry[i] == CarryWater) water++;
                else if (carry[i] == CarryFood) food++;
                else stock[(int)QRItem.FirstAid]++;
            }
            carry.Clear();

            // today's event, if nobody went there
            if (!eventDone)
            {
                Line(sb, ResolveEvent(-1));
                eventDone = true;
            }
            if (underfolk != null) underfolk.SetActive(false);

            // water and food
            bool suffering = false;
            for (int i = 0; i < people.Count; i++)
            {
                Person p = people[i];
                if (!p.alive) continue;
                if (p.drank) p.thirst = 0; else p.thirst++;
                if (p.ate) p.hunger = 0; else p.hunger++;
                if (p.thirst >= 2 || p.hunger >= 3) suffering = true;
            }

            // air
            if (fanDone && !fanBroken) staleAir = 0; else staleAir++;
            if (fanBroken || staleAir >= 2)
            {
                staleAir = 1;
                Line(sb, "The air is heavy and stale. " + MakeSick() + " woke up with a fever. Turn the air fan every day!");
            }

            // the Underfolk answer a gift
            if (giftDone && Folk && Random.value < 0.6f)
            {
                if (Random.value < 0.5f)
                {
                    water += 2;
                    Line(sb, "In the morning a bowl of clean water stands at the crack: +2 drinks.");
                }
                else
                {
                    food += 2;
                    Line(sb, "In the morning a handful of glowing mushrooms lies at the crack: +2 meals.");
                }
            }

            // health
            bool nurse = AmyCanNurse();
            for (int i = 0; i < people.Count; i++)
            {
                Person p = people[i];
                if (!p.alive) continue;
                if (p.hurt || p.sick)
                {
                    if (nurse && p.sick && !p.hurt && Random.value < 0.5f)
                    {
                        p.sick = false;
                        p.ill = 0;
                        Line(sb, "Amy looked after " + (i == 0 ? "you" : p.name) + " all night. The fever is gone.");
                    }
                    else if (p.drank && p.ate && Random.value < 0.3f)
                    {
                        p.hurt = false;
                        p.sick = false;
                        p.ill = 0;
                        Line(sb, p.name + " ate, drank and rested, and felt better in the morning.");
                    }
                    else p.ill++;
                }
                else p.ill = 0;

                if (p.thirst >= 3) Lose(p, sb, "had no water for three days");
                else if (p.hunger >= 4) Lose(p, sb, "had no food for four days");
                else if (p.ill >= 5) Lose(p, sb, "got worse without first aid");
            }

            // hope
            if (suffering)
            {
                AddHope(-1);
                Line(sb, "People went to sleep thirsty or hungry. Hope is sinking.");
            }
            if (day % 3 == 0) AddHope(-1);
            if (hope <= 1 && water >= 2 && Random.value < 0.5f)
            {
                water -= 2;
                Line(sb, "Somebody lost hope, panicked in the dark and knocked over the water: -2 drinks. Sit together at the lamp more often.");
            }

            if (sb.Length == 0) sb.Append("A quiet night. Everybody slept a little.");
            day++;
            if (!people[0].alive) endState = 2;
            else if (day > lastDay) endState = 1;
            else endState = 0;
            return sb.ToString();
        }

        void ShowNight(string title, string text, string button)
        {
            mode = Mode.Night;
            LockPlayer(true);
            hudRoot.SetActive(false);
            choiceRoot.SetActive(false);
            nightRoot.SetActive(true);
            nightTitle.text = title;
            nightText.text = text;
            nightButton.label.text = button + "   (Enter)";
            inputAfter = Time.unscaledTime + 0.6f;
            sfx.PlayOneShot(QRAudio.Door, 0.5f);
        }

        void NightContinue()
        {
            if (mode != Mode.Night || !nightRoot.activeSelf) return;
            StartDay();
            StartCoroutine(FadeIn());
        }

        IEnumerator FadeIn()
        {
            float t = 1f;
            while (t > 0f)
            {
                t -= Time.deltaTime * 1.4f;
                fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t));
                yield return null;
            }
            fade.color = new Color(0f, 0f, 0f, 0f);
        }

        // ------------------------------------------------------------------ screen
        void BuildHud()
        {
            canvas = QRUi.MakeCanvas("Days_Canvas", 20);
            Transform c = canvas.transform;
            Color panel = new Color(0f, 0f, 0f, 0.6f);
            Vector2 topLeft = new Vector2(0f, 1f), topCentre = new Vector2(0.5f, 1f), topRight = new Vector2(1f, 1f);
            Vector2 botLeft = new Vector2(0f, 0f), botCentre = new Vector2(0.5f, 0f), botRight = new Vector2(1f, 0f), centre = new Vector2(0.5f, 0.5f);

            hudRoot = QRUi.Fill("HUD", c, 0f).gameObject;
            Transform h = hudRoot.transform;

            Image dp = QRUi.Panel("Day", h, topLeft, topLeft, new Vector2(30f, -30f), new Vector2(560f, 250f), panel);
            dayText = QRUi.TextBox("Day_Text", dp.transform, topLeft, topLeft, new Vector2(16f, -8f), new Vector2(530f, 64f), "", 46, Color.white, TextAnchor.MiddleLeft, true);
            statusText = QRUi.TextBox("Status_Text", dp.transform, topLeft, topLeft, new Vector2(16f, -78f), new Vector2(530f, 164f), "", 23, Color.white, TextAnchor.UpperLeft, false);

            Image tp = QRUi.Panel("Todo", h, topLeft, topLeft, new Vector2(30f, -295f), new Vector2(560f, 380f), panel);
            todoText = QRUi.Label(tp.transform, "", 22, Color.white, TextAnchor.UpperLeft, false);

            Image sp = QRUi.Panel("Stock", h, topRight, topRight, new Vector2(-30f, -30f), new Vector2(480f, 260f), panel);
            stockText = QRUi.Label(sp.transform, "", 23, Color.white, TextAnchor.UpperLeft, false);

            Image hp = QRUi.Panel("Hands", h, botLeft, botLeft, new Vector2(30f, 30f), new Vector2(660f, 70f), panel);
            handsText = QRUi.Label(hp.transform, "", 24, Warn, TextAnchor.MiddleLeft, true);

            Image kp = QRUi.Panel("Keys", h, botRight, botRight, new Vector2(-30f, 30f), new Vector2(1140f, 70f), panel);
            QRUi.Label(kp.transform, "Walk: W A S D or hold LEFT mouse   ·   Use / take / give: E, RIGHT mouse or click on it   ·   Pause: Esc",
                22, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter, false);

            Image pp = QRUi.Panel("Prompt", h, botCentre, botCentre, new Vector2(0f, 150f), new Vector2(1250f, 64f), new Color(0f, 0f, 0f, 0.7f));
            promptText = QRUi.Label(pp.transform, "", 27, Warn, TextAnchor.MiddleCenter, true);
            promptRoot = pp.gameObject;
            promptRoot.SetActive(false);

            Image op = QRUi.Panel("Toast", h, centre, centre, new Vector2(0f, -240f), new Vector2(1400f, 120f), new Color(0f, 0f, 0f, 0.7f));
            toastText = QRUi.Label(op.transform, "", 27, Color.white, TextAnchor.MiddleCenter, true);
            toastRoot = op.gameObject;
            toastRoot.SetActive(false);

            Image cross = QRUi.Panel("Crosshair", h, centre, centre, Vector2.zero, new Vector2(8f, 8f), new Color(1f, 1f, 1f, 0.8f));
            cross.sprite = QRUi.Circle;

            fade = QRUi.FullScreen("Fade", c, new Color(0f, 0f, 0f, 0f));

            // the night screen
            nightRoot = QRUi.Fill("Night", c, 0f).gameObject;
            Transform n = nightRoot.transform;
            QRUi.FullScreen("Background", n, new Color(0.03f, 0.04f, 0.06f, 1f));
            nightTitle = QRUi.TextBox("Title", n, centre, centre, new Vector2(0f, 370f), new Vector2(1600f, 100f), "", 68, Amber, TextAnchor.MiddleCenter, true);
            nightText = QRUi.TextBox("Text", n, centre, centre, new Vector2(0f, 10f), new Vector2(1400f, 560f), "", 29, Color.white, TextAnchor.MiddleCenter, false);
            nightButton = QRUi.Button(nightButtons, "Continue", n, centre, centre, new Vector2(0f, -410f), new Vector2(760f, 84f), "", 32, NightContinue);
            nightRoot.SetActive(false);

            // the question of the day
            Image cp = QRUi.Panel("Choice", c, centre, centre, Vector2.zero, new Vector2(1100f, 760f), new Color(0.07f, 0.09f, 0.12f, 0.97f));
            choiceRoot = cp.gameObject;
            Transform ct = cp.transform;
            choiceTitle = QRUi.TextBox("Title", ct, topCentre, topCentre, new Vector2(0f, -20f), new Vector2(1020f, 60f), "", 36, Amber, TextAnchor.MiddleLeft, true);
            choiceText = QRUi.TextBox("Text", ct, topCentre, topCentre, new Vector2(0f, -95f), new Vector2(1020f, 230f), "", 27, Color.white, TextAnchor.UpperLeft, false);
            for (int i = 0; i < optionButtons.Length; i++)
            {
                int index = i;
                optionButtons[i] = QRUi.Button(choiceButtons, "Option_" + i, ct, topCentre, topCentre, new Vector2(0f, -345f - i * 88f), new Vector2(1000f, 76f), "", 24, () => Choose(index));
            }
            okButton = QRUi.Button(choiceButtons, "OK", ct, botCentre, botCentre, new Vector2(0f, 30f), new Vector2(460f, 80f), "OK   (Enter)", 30, CloseChoice);
            choiceRoot.SetActive(false);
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

        string Status(Person p)
        {
            if (!p.alive) return "did not make it";
            string s = "";
            if (!p.drank)
            {
                if (p.thirst >= 2) s += "MUST DRINK TODAY  ";
                else if (p.thirst == 1) s += "thirsty  ";
            }
            if (!p.ate)
            {
                if (p.hunger >= 3) s += "MUST EAT TODAY  ";
                else if (p.hunger == 2) s += "hungry  ";
            }
            if (p.hurt) s += "HURT  ";
            if (p.sick) s += "SICK  ";
            return s.Length == 0 ? "OK" : s.Trim();
        }

        bool Critical(Person p)
        {
            return (!p.drank && p.thirst >= 2) || (!p.ate && p.hunger >= 3) || p.hurt || p.sick;
        }

        bool Weak(Person p) { return p.thirst >= 2 || p.hunger >= 3 || p.hurt || p.sick; }

        static string Job(string name, bool done) { return (done ? "  [x]  " : "  [  ]  ") + name + "\n"; }

        string SuppliesText()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("SUPPLIES\n");
            sb.Append("Water:  ").Append(water).Append(" drinks\n");
            sb.Append("Food:  ").Append(food).Append(" meals\n");
            sb.Append("First aid kits:  ").Append(stock[(int)QRItem.FirstAid]).Append("\nTools:  ");
            bool any = false;
            for (int i = (int)QRItem.Flashlight; i < QRItems.Count; i++)
            {
                if (stock[i] <= 0) continue;
                if (any) sb.Append(", ");
                sb.Append(QRItems.Name((QRItem)i));
                if (stock[i] > 1) sb.Append(" x").Append(stock[i]);
                any = true;
            }
            if (!any) sb.Append("none");
            return sb.ToString();
        }

        // rewrites every text on the screen, the name labels and the yellow "!"
        void Refresh()
        {
            if (dayText == null) return;
            dayText.text = "DAY " + day + "   under the school";

            var st = new System.Text.StringBuilder();
            st.Append("Energy:  ").Append(energy).Append(" / ").Append(energyPerDay);
            st.Append("        Hope:  ").Append(hope).Append(" / 10\n");
            st.Append("You:  ").Append(Status(people[0])).Append("\n");
            st.Append(knowsRescue ? "Rescue:  expected after day " + lastDay : "Rescue:  nobody knows when (about " + lastDay + " days)");
            if (blocked) st.Append("\nThe crack in the wall is blocked");
            else if (met) st.Append("\nUnderfolk:  ").Append(trust >= 3 ? "friends" : (trust >= 1 ? "friendly" : (trust == 0 ? "not sure about you" : "angry")));
            statusText.text = st.ToString();

            int alive = 0, drank = 0, ate = 0;
            for (int i = 0; i < people.Count; i++)
            {
                if (!people[i].alive) continue;
                alive++;
                if (people[i].drank) drank++;
                if (people[i].ate) ate++;
            }
            var td = new System.Text.StringBuilder();
            td.Append("TODAY\n");
            if (eventDone) td.Append("Event:  done\n");
            else td.Append("!   ").Append(evTitle).Append("  (go to the yellow  ! )\n");
            td.Append("Water given:  ").Append(drank).Append(" / ").Append(alive);
            td.Append("       Food given:  ").Append(ate).Append(" / ").Append(alive).Append("\n\n");
            td.Append("JOBS  (1 energy each)\n");
            td.Append(Job(fanBroken ? "Repair the air fan" : "Turn the air fan", fanDone && !fanBroken));
            td.Append(Job(pipeFound ? "Fill bottles at the pipe" : "Search for water at the pipe", pipeDone));
            td.Append(Job("Sit together at the lamp", lampDone));
            td.Append(Job("Search the stairs (risky)", doorDone));
            if (Thing(QRShelterThing.Kind.Radio) != null) td.Append(Job("Listen to the radio", radioDone));
            if (Folk) td.Append(Job("Gift for the Underfolk (1 meal, free)", giftDone));
            td.Append("\nThen SLEEP on your mat.");
            todoText.text = td.ToString();

            stockText.text = SuppliesText();

            var hs = new System.Text.StringBuilder();
            hs.Append("HANDS ").Append(carry.Count).Append("/").Append(MaxCarry).Append(":  ");
            if (carry.Count == 0) hs.Append("empty  (take water and food from the boxes)");
            for (int i = 0; i < carry.Count; i++)
            {
                if (i > 0) hs.Append(" · ");
                hs.Append(carry[i] == CarryWater ? "water" : (carry[i] == CarryFood ? "meal" : "first aid"));
            }
            handsText.text = hs.ToString();

            for (int i = 1; i < people.Count; i++)
            {
                Person p = people[i];
                if (!p.alive || p.body == null) continue;
                string s = Status(p);
                p.body.SetStatus(p.name + ":  " + s, Critical(p) ? Bad : (s == "OK" ? Good : Warn));
            }
            for (int i = 0; i < things.Count; i++)
                if (things[i] != null) things[i].SetMarker(mode != Mode.Night && mode != Mode.End && !eventDone && things[i].kind == evPlace);
        }

        // ------------------------------------------------------------------ the end
        void Finish(bool rescued, string lastNight)
        {
            mode = Mode.End;
            LockPlayer(true);
            hudRoot.SetActive(false);
            nightRoot.SetActive(false);
            choiceRoot.SetActive(false);
            Transform c = QRUi.Fill("End", canvas.transform, 0f);
            QRUi.FullScreen("Background", c, new Color(0.03f, 0.04f, 0.06f, 1f));
            Vector2 centre = new Vector2(0.5f, 0.5f);

            int alive = Alive(), healthy = 0;
            var ok = new System.Text.StringBuilder();
            var lost = new System.Text.StringBuilder();
            for (int i = 0; i < people.Count; i++)
            {
                Person p = people[i];
                var target = p.alive ? ok : lost;
                if (target.Length > 0) target.Append(", ");
                target.Append(p.name);
                if (p.alive && !Weak(p)) healthy++;
            }
            string title, body;
            if (rescued)
            {
                int score = alive * 300 + healthy * 100 + (water + food) * 10 + hope * 20 + Mathf.Max(0, trust) * 50;
                string grade = lostCount == 0 ? (people.Count >= 4 ? "A" : (people.Count >= 2 ? "B" : "C")) : (alive >= 2 ? "C" : "D");
                title = "RESCUED AFTER " + (day - 1) + " DAYS";
                body = "Light breaks through the rubble. \"We found them! They are alive!\"\n\n" +
                       "Survivors:  " + ok + "\n" +
                       (lost.Length > 0 ? "Did not make it:  " + lost + "\n" : "") +
                       "Healthy:  " + healthy + " / " + alive + "        Hope:  " + hope + " / 10\n" +
                       "Left over:  " + water + " drinks, " + food + " meals\n" +
                       (Folk && trust >= 3 ? "As you climb out, small grey hands wave from the dark. You wave back. Nobody will ever believe you.\n" : "") +
                       "\nSCORE  " + score + "     Grade " + grade + "\n\n" +
                       "A real emergency kit: water, food, flashlight, radio with batteries, whistle, first aid kit.";
                sfx.PlayOneShot(QRAudio.Ding);
            }
            else
            {
                title = "YOU DID NOT MAKE IT";
                body = lastNight + "\n\nThe rescue team reached the shelter after day " + lastDay + ".\n" +
                       "Next time bring more water and food, share them every day, and look after yourself too.";
                sfx.PlayOneShot(QRAudio.Hit);
            }
            QRUi.TextBox("Title", c, centre, centre, new Vector2(0f, 390f), new Vector2(1700f, 110f), title, 76,
                rescued ? Good : Bad, TextAnchor.MiddleCenter, true);
            QRUi.TextBox("Body", c, centre, centre, new Vector2(0f, 20f), new Vector2(1500f, 580f), body, 29, Color.white, TextAnchor.MiddleCenter, false);
            QRUi.Button(endButtons, "Again", c, centre, centre, new Vector2(-330f, -410f), new Vector2(600f, 84f), "Play Act 2 again  (R)", 32, () => QRFlow.Load(QRFlow.Shelter));
            QRUi.Button(endButtons, "Menu", c, centre, centre, new Vector2(330f, -410f), new Vector2(600f, 84f), "Main menu  (F1)", 32, () => QRFlow.Load(QRFlow.Menu));
            inputAfter = Time.unscaledTime + 0.6f;
        }

        void Update()
        {
            if (mode == Mode.Off) return;
            if (toastRoot != null && toastRoot.activeSelf && Time.time > toastUntil) toastRoot.SetActive(false);
            if (Time.unscaledTime < inputAfter) return;
            switch (mode)
            {
                case Mode.Choice:
                    if (QRUi.UpdateButtons(choiceButtons)) return;
                    if (okButton.rect.gameObject.activeSelf)
                    {
                        if (QRInput.SubmitDown() || QRInput.InteractDown()) CloseChoice();
                    }
                    else
                    {
                        int n = QRInput.NumberDown();
                        if (n >= 1 && n <= evOptions.Count) Choose(n - 1);
                    }
                    break;
                case Mode.Night:
                    if (!nightRoot.activeSelf) return;       // still fading out
                    if (QRUi.UpdateButtons(nightButtons)) return;
                    if (QRInput.SubmitDown() || QRInput.InteractDown()) NightContinue();
                    break;
                case Mode.End:
                    if (QRUi.UpdateButtons(endButtons)) return;
                    if (QRInput.RestartDown()) QRFlow.Load(QRFlow.Shelter);
                    break;
            }
        }
    }
}
