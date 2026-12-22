using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace QuakeReady
{
    // A belt with two holsters (XR Socket Interactors) at the hips: put the flashlight or the crowbar there to have both
    // hands free. It turns with the body. A tool that was let go and left behind (more than 3 m away for 2 s) comes back
    // into a free holster by itself.
    [DefaultExecutionOrder(100)]
    public class QRVRBelt : MonoBehaviour
    {
        public QRVRToolSocket[] holsters = new QRVRToolSocket[2];
        public float hipBelowEyes = 0.62f, side = 0.2f, ahead = 0.08f;

        QRVRGrabItem[] tools;
        float nextLook;

        void Start() { tools = FindObjectsByType<QRVRGrabItem>(FindObjectsInactive.Include, FindObjectsSortMode.None); }

        void LateUpdate()
        {
            QRVRRig rig = QRVRRig.Instance;
            if (rig == null || rig.head == null) return;
            Transform head = rig.head;
            Vector3 fwd = head.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = head.up;
            fwd.y = 0f;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            float eyeAboveFeet = head.position.y - rig.transform.position.y;
            float hipY = head.position.y - Mathf.Min(hipBelowEyes, eyeAboveFeet * 0.45f);
            for (int i = 0; i < holsters.Length; i++)
            {
                if (holsters[i] == null) continue;
                Vector3 p = new Vector3(head.position.x, hipY, head.position.z) + right * (i == 0 ? -side : side) + fwd * ahead;
                holsters[i].transform.SetPositionAndRotation(p, Quaternion.LookRotation(fwd));
            }

            if (Time.time < nextLook || tools == null) return;
            nextLook = Time.time + 0.5f;
            foreach (QRVRGrabItem t in tools)
            {
                if (t == null || !t.belt || !t.Taken || !t.isActiveAndEnabled || t.InHand || t.InSocket || t.LetGoTime < 0f) continue;
                if (Time.time - t.LetGoTime < 2f || Vector3.Distance(t.transform.position, head.position) < 3f) continue;
                foreach (QRVRToolSocket h in holsters)
                {
                    if (h == null || h.hasSelection) continue;
                    t.transform.position = h.transform.position;
                    var rb = t.GetComponent<Rigidbody>();
#if UNITY_6000_0_OR_NEWER
                    if (rb != null && !rb.isKinematic) rb.linearVelocity = Vector3.zero;
#else
                    if (rb != null && !rb.isKinematic) rb.velocity = Vector3.zero;
#endif
                    if (h.interactionManager != null) h.interactionManager.SelectEnter((IXRSelectInteractor)h, (IXRSelectInteractable)t.Grab);
                    break;
                }
            }
        }
    }
}
