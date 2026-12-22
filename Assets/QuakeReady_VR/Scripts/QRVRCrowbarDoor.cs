using UnityEngine;

namespace QuakeReady
{
    // The jammed fire door on the 2nd floor (IN309 Week 11: XR Socket). The crowbar from the locker snaps into the gap
    // next to the lock (only the crowbar fits). Then take the end of the crowbar with GRIP and work it like a lever:
    // the door gives way. That finishes the job "Force the door with the crowbar".
    public class QRVRCrowbarDoor : MonoBehaviour
    {
        public QRVRToolSocket socket;        // in the gap, accepts "crowbar"
        public QRTask task;
        public Transform barInDoor;          // the crowbar in the gap (hidden until it is put in)
        public Transform barEnd;             // where the hand takes it
        public Vector3 barTurn = new Vector3(0f, 0f, -35f);   // how far the bar is pressed at 100 %

        bool inDoor;
        Quaternion barRot0;
        float nextBuzz;

        public bool InDoor { get { return inDoor; } }

        void Start()
        {
            if (barInDoor != null) { barRot0 = barInDoor.localRotation; barInDoor.gameObject.SetActive(false); }
        }

        // the crowbar is in the gap (the socket took it, or the self test)
        public void PutIn(GameObject grabbed)
        {
            if (inDoor) return;
            inDoor = true;
            if (grabbed != null) Destroy(grabbed);                // the loose one goes, the one in the door appears
            if (barInDoor != null) barInDoor.gameObject.SetActive(true);
            if (socket != null) socket.gameObject.SetActive(false);
            AudioSource.PlayClipAtPoint(QRAudio.Door, transform.position, 0.7f);
            if (QRGame.Instance != null) QRGame.Instance.Warn("The crowbar is in the gap! Take its end (GRIP) and push it like a lever.");
        }

        void Update()
        {
            if (task != null && task.Finished) { enabled = false; return; }
            if (!inDoor)
            {
                if (socket != null && socket.hasSelection && socket.interactablesSelected.Count > 0)
                    PutIn(socket.interactablesSelected[0].transform.gameObject);
                return;
            }
            QRVRRig rig = QRVRRig.Instance;
            if (rig == null || task == null || barEnd == null) return;
            QRGame g = QRGame.Instance;
            if (g != null && g.Shaking) return;
            for (int i = 0; i < 2; i++)
            {
                QRVRHand h = rig.hands[i];
                if (h == null || !h.GripPressed || Vector3.Distance(h.Palm, barEnd.position) > 0.22f) continue;
                float effort = 0.45f + 0.55f * Mathf.Clamp01(h.Speed / 0.45f);
                task.VRWork(Time.deltaTime * effort);
                if (Time.time > nextBuzz) { nextBuzz = Time.time + 0.15f; rig.Haptic(i, 0.3f + 0.4f * effort, 0.06f); }
            }
            if (barInDoor != null) barInDoor.localRotation = barRot0 * Quaternion.Euler(barTurn * task.Progress01);
        }
    }
}
