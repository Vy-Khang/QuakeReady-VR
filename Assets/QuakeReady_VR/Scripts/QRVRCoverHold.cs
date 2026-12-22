using UnityEngine;

namespace QuakeReady
{
    // HOLD ON: a hand that grips a leg of this desk / table (GRIP) holds on. QRVRRig tells the game (QRPlayer.vrHoldingCover);
    // the result board counts it as "Held the desk leg".
    public class QRVRCoverHold : MonoBehaviour
    {
        public Transform[] legs;
        public float reach = 0.1f;

        static int heldFrame = -10;
        public static bool AnyHeld() { return heldFrame >= Time.frameCount - 1; }

        readonly bool[] was = new bool[2];

        void Update()
        {
            QRVRRig rig = QRVRRig.Instance;
            if (rig == null || legs == null) return;
            for (int i = 0; i < 2; i++)
            {
                QRVRHand h = rig.hands[i];
                bool on = false;
                if (h != null && h.GripPressed)
                    foreach (Transform leg in legs)
                    {
                        if (leg == null) continue;
                        float half = leg.lossyScale.y * 0.5f;
                        Vector3 a = leg.position - Vector3.up * half, b = leg.position + Vector3.up * half;
                        Vector3 p = h.Palm;
                        float k = Mathf.Clamp01(Vector3.Dot(p - a, b - a) / Mathf.Max(0.0001f, (b - a).sqrMagnitude));
                        if (Vector3.Distance(p, a + (b - a) * k) < reach) { on = true; break; }
                    }
                if (on)
                {
                    heldFrame = Time.frameCount;
                    if (!was[i]) rig.Haptic(i, 0.5f, 0.08f);
                }
                was[i] = on;
            }
        }
    }
}
