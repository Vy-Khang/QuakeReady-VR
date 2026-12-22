using UnityEngine;

namespace QuakeReady
{
    // A lever on a hinge (IN309 Week 11: Lever + Hinge): the main breaker on the 7th floor.
    // Take the knob with GRIP and pull it DOWN. The handle turns around the hinge (the X axis of 'pivot') and follows the hand;
    // past 'doneAngle' the power is off and the job is done. (Driven by the script, so it never flies away or shakes
    // like the physics lever of the Week 11 Fix Guide.)
    public class QRVRLever : MonoBehaviour
    {
        public Transform pivot;              // turns around its local X axis; the handle points along its +Z
        public Transform knob;               // where the hand takes it
        public float startAngle = 40f, endAngle = -40f, doneAngle = -28f;
        public QRTask task;
        public float reach = 0.12f;

        float angle;
        int hand = -1;
        bool done;
        float lastBuzz;

        public bool Done { get { return done; } }

        void Start() { angle = startAngle; Apply(); }

        void Apply() { if (pivot != null) pivot.localRotation = Quaternion.Euler(-angle, 0f, 0f); }

        public void Finish()
        {
            if (done) return;
            done = true;
            hand = -1;
            angle = endAngle;
            Apply();
            AudioSource.PlayClipAtPoint(QRAudio.Hit, transform.position, 0.8f);
            if (task != null) task.Complete();
        }

        void Update()
        {
            QRVRRig rig = QRVRRig.Instance;
            if (done || rig == null || pivot == null || knob == null) return;
            if (task != null && task.Finished) { done = true; return; }
            if (hand < 0)
            {
                if (task != null && !task.Available) return;
                for (int i = 0; i < 2; i++)
                {
                    QRVRHand h = rig.hands[i];
                    if (h != null && h.GripDown && Vector3.Distance(h.Palm, knob.position) < reach) { hand = i; rig.Haptic(i, 0.4f, 0.05f); break; }
                }
                return;
            }
            QRVRHand hh = rig.hands[hand];
            if (hh == null || !hh.GripPressed) { hand = -1; return; }
            // the angle of the hand around the hinge, in the frame of the hinge's parent
            Vector3 local = pivot.parent.InverseTransformPoint(hh.Palm) - pivot.localPosition;
            float a = Mathf.Atan2(local.y, Mathf.Max(0.01f, local.z)) * Mathf.Rad2Deg;
            float lo = Mathf.Min(startAngle, endAngle), hi = Mathf.Max(startAngle, endAngle);
            float before = angle;
            angle = Mathf.MoveTowards(angle, Mathf.Clamp(a, lo, hi), 360f * Time.deltaTime);
            Apply();
            if (Mathf.Abs(angle - before) > 0.5f && Time.time > lastBuzz + 0.06f) { lastBuzz = Time.time; rig.Haptic(hand, 0.2f, 0.04f); }
            bool past = endAngle < startAngle ? angle <= doneAngle : angle >= doneAngle;
            if (past) { rig.Haptic(hand, 0.9f, 0.15f); Finish(); }
        }
    }
}
