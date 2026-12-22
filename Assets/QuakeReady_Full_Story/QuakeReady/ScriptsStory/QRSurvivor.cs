using System.Collections.Generic;
using UnityEngine;

namespace QuakeReady
{
    // Somebody trapped in the school (Act 2). The player decides who to bring down to the shelter.
    // A follower walks along the exact path the player walked, so it never gets stuck on a corner.
    public class QRSurvivor : QRInteractable
    {
        public enum Who { Teacher, Amy, Wei, Janitor }
        public enum State { Waiting, Following, Saved }

        public Who who;
        public string displayName = "Amy";
        public string callLine = "Help me!";
        public string thanksLine = "Thank you!";
        public bool mustCarry;            // hurt: needs 3 hands and slows the player down
        public bool startsLow;            // sitting on the floor or hiding under a desk
        public TextMesh label;
        public Transform body;
        public int order;                 // place in the line of followers

        public State state { get; private set; }

        readonly List<Vector3> trail = new List<Vector3>();
        Transform leader;

        void Start()
        {
            if (label != null) label.text = displayName + ": " + callLine;
            if (body != null && startsLow) body.localScale = new Vector3(1f, 0.55f, 1f);
        }

        public override bool Available
        {
            get
            {
                if (state == State.Saved)
                {
                    // in the shelter (Act 2B): the player brings water and food, or talks
                    QRShelterDays d = QRShelterDays.Instance;
                    return d != null && d.Walking && d.Knows(this);
                }
                QRShelterGame g = QRShelterGame.Instance;
                return state == State.Waiting && g != null && g.Scavenging;
            }
        }

        public override string Prompt()
        {
            if (state == State.Saved)
            {
                QRShelterDays d = QRShelterDays.Instance;
                return d != null ? d.PersonPrompt(this) : null;
            }
            QRShelterGame g = QRShelterGame.Instance;
            if (mustCarry)
            {
                if (g != null && g.FreeHands < 3) return displayName + " cannot walk. You need 3 free hands to carry " + displayName;
                return "[" + QRInput.Use + "] Carry " + displayName + " (uses 3 hands, you walk slower)";
            }
            return "[" + QRInput.Use + "] Tell " + displayName + " to follow you";
        }

        public override void Interact(QRPlayer player)
        {
            if (state == State.Saved)
            {
                QRShelterDays d = QRShelterDays.Instance;
                if (d != null) d.PersonUse(this);
                return;
            }
            QRShelterGame g = QRShelterGame.Instance;
            if (g == null || player == null || !g.TryRescue(this)) return;
            state = State.Following;
            leader = player.transform;
            trail.Clear();
            if (body != null) body.localScale = mustCarry ? new Vector3(1f, 0.8f, 1f) : Vector3.one;
            if (label != null) label.text = displayName + ": " + thanksLine;
        }

        void Update()
        {
            if (state != State.Following || leader == null) return;
            Vector3 lp = leader.position;
            if (trail.Count == 0 || (lp - trail[trail.Count - 1]).sqrMagnitude > 0.09f) trail.Add(lp);

            // the trail has a point about every 0.3 m: stay 'gap' metres behind the leader
            float gap = mustCarry ? 0.8f : 1.4f + order * 0.9f;
            int keep = Mathf.CeilToInt(gap / 0.3f);
            if (trail.Count <= keep) return;
            float speed = trail.Count > keep + 25 ? 9f : 5.6f;
            float step = speed * Time.deltaTime;
            while (step > 0f && trail.Count > keep)
            {
                Vector3 to = trail[0] - transform.position;
                float d = to.magnitude;
                if (d <= step)
                {
                    transform.position = trail[0];
                    trail.RemoveAt(0);
                    step -= d;
                }
                else
                {
                    transform.position += to / d * step;
                    Vector3 flat = new Vector3(to.x, 0f, to.z);
                    if (flat.sqrMagnitude > 0.0001f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 10f * Time.deltaTime);
                    step = 0f;
                }
            }
        }

        // reached the shelter
        public void Saved(Transform spot)
        {
            state = State.Saved;
            leader = null;
            trail.Clear();
            if (spot != null) transform.SetPositionAndRotation(spot.position, spot.rotation);
            if (body != null) body.localScale = mustCarry ? new Vector3(1f, 0.55f, 1f) : Vector3.one;
            if (label != null) label.text = displayName;
        }

        // the name label shows how the person feels during the days in the shelter
        public void SetStatus(string text, Color color)
        {
            if (label == null) return;
            label.text = text;
            label.color = color;
        }
    }
}
