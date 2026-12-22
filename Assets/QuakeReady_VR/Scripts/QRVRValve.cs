using UnityEngine;

namespace QuakeReady
{
    // The red gas valve on the 6th floor: take the rim of the wheel with GRIP and turn it, like a real valve,
    // three quarters of a turn (let go and take it again if you need to). Every 30 degrees it clicks.
    public class QRVRValve : MonoBehaviour
    {
        public Transform wheel;              // turns around its local Y axis (the wheel lies flat against the wall)
        public float radius = 0.17f;
        public float turnsNeeded = 270f;     // degrees
        public QRTask task;

        int hand = -1;
        float lastA, turned, nextClick = 30f;
        bool done;
        Vector3 refDir;

        public float Turned { get { return turned; } }

        void Start()
        {
            Vector3 axis = wheel.up;
            refDir = Vector3.ProjectOnPlane(Vector3.up, axis);
            if (refDir.sqrMagnitude < 0.001f) refDir = Vector3.ProjectOnPlane(Vector3.forward, axis);
            refDir.Normalize();
        }

        float AngleOf(Vector3 p)
        {
            Vector3 axis = wheel.up;
            return Vector3.SignedAngle(refDir, Vector3.ProjectOnPlane(p - wheel.position, axis), axis);
        }

        public int HandIndex { get { return hand; } }

        public bool OnRim(Vector3 p)
        {
            Vector3 axis = wheel.up, d = p - wheel.position;
            float along = Mathf.Abs(Vector3.Dot(d, axis));
            float across = Vector3.ProjectOnPlane(d, axis).magnitude;
            return along < 0.12f && across < radius + 0.09f;
        }

        // turn the wheel by 'degrees' (the hand, or the self test)
        public void Turn(float degrees)
        {
            if (done) return;
            wheel.Rotate(Vector3.up, degrees, Space.Self);
            turned += Mathf.Abs(degrees);
            if (task != null) task.VRWork(Mathf.Abs(degrees) / turnsNeeded * task.seconds);     // the bar in the prompt
            if (turned >= nextClick)
            {
                nextClick += 30f;
                AudioSource.PlayClipAtPoint(QRAudio.Hit, wheel.position, 0.2f);
                if (QRVRRig.Instance != null && hand >= 0) QRVRRig.Instance.Haptic(hand, 0.5f, 0.05f);
            }
            if (turned >= turnsNeeded || (task != null && task.Finished))
            {
                done = true;
                hand = -1;
                if (task != null) task.Complete();
            }
        }

        void Update()
        {
            QRVRRig rig = QRVRRig.Instance;
            if (done || rig == null || wheel == null) return;
            if (task != null && task.Finished) { done = true; return; }
            if (hand < 0)
            {
                if (task != null && !task.Available) return;
                for (int i = 0; i < 2; i++)
                {
                    QRVRHand h = rig.hands[i];
                    if (h != null && h.GripDown && OnRim(h.Palm)) { hand = i; lastA = AngleOf(h.Palm); rig.Haptic(i, 0.4f, 0.05f); break; }
                }
                return;
            }
            QRVRHand hh = rig.hands[hand];
            if (hh == null || !hh.GripPressed) { hand = -1; return; }
            float a = AngleOf(hh.Palm);
            float d = Mathf.DeltaAngle(lastA, a);
            lastA = a;
            if (Mathf.Abs(d) > 0.05f && Mathf.Abs(d) < 60f) Turn(d);
        }
    }
}
