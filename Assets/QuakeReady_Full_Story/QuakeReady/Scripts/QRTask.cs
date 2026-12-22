using UnityEngine;

namespace QuakeReady
{
    // (Every component that is saved in a scene has a file of its own, named like the class: Unity loses the others when the scene is opened.)
    // A job: clear rubble, force a door, put out a fire, free somebody, take a tool.
    // Press Use to begin and keep it held until the bar is full (seconds = 0: done at once).
    public class QRTask : QRInteractable
    {
        public string title = "Clear the rubble";   // "[E] Clear the rubble (hold)"
        public string doing = "Clearing the rubble";
        public string done = "The way is free!";
        public float seconds = 6f;
        public string need;                         // the tool it takes (see QRGame.Give); empty: none
        public string needText = "You need a tool for this.";
        public string gives;                        // the tool the player has afterwards; empty: none
        public bool rescue;                         // somebody is freed (counts for the score)
        public GameObject[] remove;                 // gone when the job is done (the rubble, the fire, the door)
        public GameObject[] reveal;                 // appear when the job is done
        public string goalAfter;                    // the goal shown afterwards; empty: unchanged

        float progress;
        bool working, finished;
        float vrTime = -1f;

        public float Progress01 { get { return Mathf.Clamp01(progress / Mathf.Max(0.01f, seconds)); } }
        public bool Finished { get { return finished; } }
        public bool HasTool { get { return Ready(); } }

        // VR: the hands do the job (QRVRWork, the extinguisher, the lever ...): 'amount' seconds of work
        public void VRWork(float amount)
        {
            if (finished || !Ready()) return;
            working = true;
            vrTime = Time.time;
            progress += amount;
            if (progress >= seconds) Finish();
        }

        // VR: done at once (the fire is out, the lever is down)
        public void Complete() { if (!finished) Finish(); }

        public override bool Available
        {
            get
            {
                QRGame g = QRGame.Instance;
                return !finished && g != null && g.phase == QRGame.Phase.Evacuate && !g.Shaking;
            }
        }

        bool Ready() { return string.IsNullOrEmpty(need) || (QRGame.Instance != null && QRGame.Instance.Has(need)); }

        public override string Prompt()
        {
            if (!Ready()) return needText;
            if (working) return doing + "  " + Bar(progress / Mathf.Max(0.01f, seconds)) + "   (keep holding " + QRInput.Use + ")";
            return "[" + QRInput.Use + "] " + title + (seconds > 0.5f ? "  (hold)" : "");
        }

        static string Bar(float k)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(k * 12f), 0, 12);
            return "[" + new string('#', n) + new string('-', 12 - n) + "] " + Mathf.RoundToInt(Mathf.Clamp01(k) * 100f) + "%";
        }

        public override void Interact(QRPlayer player)
        {
            QRGame g = QRGame.Instance;
            if (g == null || finished) return;
            if (!Ready()) { g.Warn(needText); return; }
            if (seconds <= 0.05f) { Finish(); return; }
            working = true;
        }

        void Update()
        {
            if (!working || finished) return;
            if (vrTime >= 0f && Time.time - vrTime < 0.3f) return;            // the hands are on it (VR)
            QRGame g = QRGame.Instance;
            QRPlayer p = QRPlayer.Instance;
            if (g == null || p == null) return;
            Vector3 d = p.transform.position - transform.position;
            bool sameFloor = Mathf.Abs(d.y) < 2.2f;
            d.y = 0f;
            bool near = sameFloor && d.magnitude < range + 0.8f;
            if (near && !g.Shaking && QRInput.InteractHeld()) progress += Time.deltaTime;
            else
            {
                progress = Mathf.Max(0f, progress - Time.deltaTime * 1.5f);     // letting go: the work is lost little by little
                if (progress <= 0f || !near) { working = false; progress = near ? progress : 0f; }
            }
            if (progress >= seconds) Finish();
        }

        void Finish()
        {
            finished = true;
            working = false;
            QRGame g = QRGame.Instance;
            if (remove != null) foreach (GameObject o in remove) if (o != null) o.SetActive(false);
            if (reveal != null) foreach (GameObject o in reveal) if (o != null) o.SetActive(true);
            if (g == null) return;
            if (!string.IsNullOrEmpty(gives)) g.Give(gives, done);
            else g.TaskDone(done, rescue);
            if (!string.IsNullOrEmpty(goalAfter)) g.SetGoal(goalAfter);
        }
    }
}
