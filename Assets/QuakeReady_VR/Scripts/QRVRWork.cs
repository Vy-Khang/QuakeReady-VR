using UnityEngine;

namespace QuakeReady
{
    // Every job and thing that has no VR part of its own is done with the hands:
    //   a job (QRTask: rubble, the locker on Kai, the jammed door, the bandage ...): put a hand on it, keep GRIP pressed
    //     and work - moving the hand (digging, lifting, pushing) goes about twice as fast as only holding;
    //   a desk / table / wall mark (QRCoverSpot): reach under it and press GRIP: you get under it;
    //   anything else (Amy, the elevator button ...): put a hand on it and press GRIP, or touch a button with the finger.
    [DefaultExecutionOrder(-50)]
    public class QRVRWork : MonoBehaviour
    {
        public QRInteractable target;
        public float reach = 0.22f;          // how close the palm must be to the thing (m)
        public bool poke;                    // a button: touching it with the index finger is enough
        public Transform lift;               // turned / lifted while the job goes on (the locker on Kai)
        public Vector3 liftMove, liftTurn;   // at 100 %

        Bounds bounds;
        Vector3 liftPos0;
        Quaternion liftRot0;
        float nextWarn, nextBuzz;
        readonly bool[] poked = new bool[2];

        void Start()
        {
            if (target == null) target = GetComponent<QRInteractable>();
            if (target == null) { enabled = false; return; }
            bounds = Measure(target);
            if (lift != null) { liftPos0 = lift.localPosition; liftRot0 = lift.localRotation; }
        }

        // the space the thing takes (its shapes; a job with nothing to see gets a box where it is)
        public static Bounds Measure(Component c)
        {
            bool any = false;
            Bounds b = new Bounds(c.transform.position, Vector3.zero);
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r.GetComponent<TextMesh>() != null) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any || b.size.magnitude > 6f) b = new Bounds(c.transform.position + Vector3.up * 0.8f, new Vector3(1.2f, 1.6f, 1.2f));
            else if (b.size.y < 0.3f) b = new Bounds(b.center + Vector3.up * 0.8f, new Vector3(Mathf.Max(b.size.x, 0.8f), 1.6f, Mathf.Max(b.size.z, 0.8f)));
            return b;
        }

        void Update()
        {
            QRVRRig rig = QRVRRig.Instance;
            QRPlayer p = QRPlayer.Instance;
            if (rig == null || p == null || target == null || !target.isActiveAndEnabled || p.controlsLocked) return;
            if (!target.Available) return;
            QRGame g = QRGame.Instance;
            QRTask task = target as QRTask;
            QRCoverSpot cover = target as QRCoverSpot;
            float dt = Time.deltaTime;
            for (int i = 0; i < 2; i++)
            {
                QRVRHand h = rig.hands[i];
                if (h == null) continue;
                bool near = bounds.SqrDistance(h.Palm) <= reach * reach;
                if (task != null)
                {
                    if (!near || !h.GripPressed) continue;
                    if (!task.HasTool)
                    {
                        if (h.GripDown && g != null && Time.time > nextWarn) { nextWarn = Time.time + 3f; g.Warn(task.needText); }
                        continue;
                    }
                    if (task.seconds <= 0.05f) { if (h.GripDown) { task.Interact(p); rig.Haptic(i, 0.6f, 0.1f); } continue; }
                    float effort = 0.45f + 0.55f * Mathf.Clamp01(h.Speed / 0.45f);
                    task.VRWork(dt * effort);
                    if (Time.time > nextBuzz) { nextBuzz = Time.time + 0.18f; rig.Haptic(i, 0.15f + 0.35f * effort, 0.06f); }
                }
                else if (cover != null)
                {
                    // reach UNDER the desk (or grab a leg) and press GRIP: down you go (Drop, Cover)
                    if (p.IsCrouching || !h.GripDown || !near || h.Palm.y > bounds.max.y - 0.12f) continue;
                    target.Interact(p);
                    rig.Haptic(i, 0.6f, 0.15f);
                }
                else
                {
                    bool touch = poke && bounds.SqrDistance(h.IndexTip) <= 0.0004f;
                    if ((near && h.GripDown) || (touch && !poked[i]))
                    {
                        target.Interact(p);
                        rig.Haptic(i, 0.6f, 0.1f);
                    }
                    poked[i] = touch;
                }
            }
            if (lift != null && task != null)
            {
                float k = task.Progress01;
                lift.localPosition = liftPos0 + liftMove * k;
                lift.localRotation = liftRot0 * Quaternion.Euler(liftTurn * k);
            }
        }
    }
}
