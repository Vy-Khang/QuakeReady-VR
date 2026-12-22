using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace QuakeReady
{
    // The fire extinguisher on the 8th floor, used the real way: P-A-S-S.
    //   P  Pull the pin: take the yellow pin with the free hand (GRIP) and pull it out.
    //   A  Aim at the BASE of the fire: hold the extinguisher (GRIP), the other hand can take the horn to aim (two hands).
    //   S  Squeeze: TRIGGER sprays (not before the pin is out).
    //   S  Sweep: swing the horn from side to side, it puts the fire out faster.
    // The fire (QRVRFireTarget) gets smaller and goes out; that finishes the job "Put out the fire".
    [RequireComponent(typeof(XRGrabInteractable))]
    public class QRVRExtinguisher : MonoBehaviour
    {
        public Transform pin, nozzle;        // the nozzle sprays along its +Z
        public ParticleSystem spray;
        public AudioSource hiss;
        public float range = 4.5f;

        XRGrabInteractable grab;
        bool pinOut, taken;
        int pinHand = -1;
        Vector3 pinLocal;
        Transform pinParent;
        float nextNag, nextBuzz, lastYaw, sweep;

        public bool PinOut { get { return pinOut; } }
        public bool Spraying { get; private set; }
        public float Sweep { get { return sweep; } }
        public int HitFrames, MissFrames;       // for the self test
        public float LastHeight;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            grab.selectEntered.AddListener(OnGrab);
            if (pin != null) { pinParent = pin.parent; pinLocal = pin.localPosition; }
            if (spray != null) spray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (hiss != null) { hiss.loop = true; hiss.volume = 0f; hiss.clip = Noise(); hiss.Play(); }
        }

        void OnGrab(SelectEnterEventArgs a)
        {
            if (a.interactorObject is XRSocketInteractor || taken) return;
            taken = true;
            QRGame g = QRGame.Instance;
            if (g != null && !g.Has("extinguisher"))
                g.Give("extinguisher", "Fire extinguisher!  P-A-S-S:  Pull the pin  ·  Aim at the base  ·  Squeeze the trigger  ·  Sweep");
        }

        int Holder()
        {
            QRVRRig rig = QRVRRig.Instance;
            if (rig == null) return -1;
            for (int i = 0; i < 2; i++) if (rig.IsHolding(i, grab)) return i;
            return -1;
        }

        // P: the pin comes out (also called by the self test)
        public void PullPin()
        {
            if (pinOut) return;
            pinOut = true;
            pinHand = -1;
            if (pin != null)
            {
                pin.SetParent(null, true);
                var rb = pin.gameObject.AddComponent<Rigidbody>();
                rb.mass = 0.05f;
                pin.gameObject.AddComponent<SphereCollider>().radius = 0.02f;
                QRVRRig.IgnoreBody(pin.gameObject);              // the pin falls at the feet: it must not push the player
                Destroy(pin.gameObject, 8f);
            }
            AudioSource.PlayClipAtPoint(QRAudio.Ding, transform.position, 0.6f);
            if (QRGame.Instance != null) QRGame.Instance.Warn("P: the pin is out!  Now AIM at the BASE of the fire and SQUEEZE the trigger.");
        }

        void Update()
        {
            QRVRRig rig = QRVRRig.Instance;
            if (rig == null) return;
            float dt = Time.deltaTime;
            int holder = Holder();

            // P: pull the pin with a hand (GRIP on the pin, then pull it 10 cm away)
            if (!pinOut && pin != null)
            {
                if (pinHand < 0)
                {
                    for (int i = 0; i < 2; i++)
                    {
                        QRVRHand h = rig.hands[i];
                        if (h != null && h.GripDown && Vector3.Distance(h.Palm, pin.position) < 0.1f) { pinHand = i; rig.Haptic(i, 0.4f, 0.05f); break; }
                    }
                }
                else
                {
                    QRVRHand h = rig.hands[pinHand];
                    Vector3 seat = pinParent != null ? pinParent.TransformPoint(pinLocal) : pin.position;
                    if (h == null || !h.GripPressed) { pinHand = -1; pin.localPosition = pinLocal; }
                    else
                    {
                        pin.position = Vector3.Lerp(seat, h.Palm, 0.6f);
                        if (Vector3.Distance(h.Palm, seat) > 0.12f) { rig.Haptic(pinHand, 0.8f, 0.1f); PullPin(); }
                    }
                }
            }

            // S: squeeze
            bool squeeze = holder >= 0 && rig.TriggerValue(holder) > 0.5f;
            if (squeeze && !pinOut)
            {
                if (Time.time > nextNag && QRGame.Instance != null) { nextNag = Time.time + 3f; QRGame.Instance.Warn("It does not spray: PULL THE PIN first (the yellow ring)!"); }
                squeeze = false;
            }
            Spraying = squeeze;
            if (spray != null)
            {
                if (squeeze && !spray.isEmitting) spray.Play(true);
                else if (!squeeze && spray.isEmitting) spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (hiss != null) hiss.volume = Mathf.MoveTowards(hiss.volume, squeeze ? 0.55f : 0f, dt * 4f);
            if (!squeeze || nozzle == null) return;
            if (Time.time > nextBuzz) { nextBuzz = Time.time + 0.1f; rig.Haptic(holder, 0.3f, 0.08f); }

            // S: sweep (how fast the horn swings left and right)
            Vector3 d = nozzle.forward;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float yawSpeed = Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / Mathf.Max(dt, 0.001f);
            lastYaw = yaw;
            sweep = Mathf.MoveTowards(sweep, yawSpeed > 20f && yawSpeed < 400f ? 1f : 0f, dt * 2.5f);

            // A: what the spray hits first
            QRVRFireTarget fire;
            Vector3 point;
            if (Aim(out fire, out point)) { fire.Hit(dt * (1f + 0.6f * sweep), point); HitFrames++; LastHeight = point.y - fire.transform.position.y; }
            else MissFrames++;
        }

        public bool Aim(out QRVRFireTarget fire, out Vector3 point)
        {
            fire = null;
            point = Vector3.zero;
            Vector3 o = nozzle.position, d = nozzle.forward;
            float wall = range;
            RaycastHit wallHit;
            if (Physics.Raycast(o, d, out wallHit, range, ~0, QueryTriggerInteraction.Ignore)
                && wallHit.collider.GetComponentInParent<QRVRFireTarget>() == null && !wallHit.collider.transform.IsChildOf(transform)
                && wallHit.collider.GetComponentInParent<QRPlayer>() == null)
                wall = wallHit.distance;
            float best = float.MaxValue;
            foreach (RaycastHit hit in Physics.SphereCastAll(o, 0.22f, d, wall, ~0, QueryTriggerInteraction.Collide))
            {
                if (hit.distance <= 0f) continue;
                QRVRFireTarget t = hit.collider.GetComponentInParent<QRVRFireTarget>();
                if (t == null || t.Out || hit.distance >= best) continue;
                best = hit.distance;
                fire = t;
                // where the spray passes the middle of the fire: that height says if it hits the base
                float along = Mathf.Max(hit.distance, Vector3.Dot(t.transform.position - o, d));
                point = o + d * along;
            }
            return fire != null;
        }

        static AudioClip Noise()
        {
            int rate = 22050, n = rate;
            var data = new float[n];
            var rnd = new System.Random(3);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float w = (float)rnd.NextDouble() * 2f - 1f;
                lp += (w - lp) * 0.35f;                     // a soft hiss
                data[i] = lp * 0.6f;
            }
            AudioClip c = AudioClip.Create("QR_Hiss", n, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
