using UnityEngine;

namespace QuakeReady
{
    // The fire on the 8th floor, as the extinguisher sees it. The spray that hits LOW (the base of the flames) works fully,
    // high in the flames only a little. The flames get smaller; at 0 the job "Put out the fire" is done (QRTask.Complete).
    public class QRVRFireTarget : MonoBehaviour
    {
        public QRTask task;                  // "Put out the fire with the extinguisher"
        public QRFire fire;
        public float health = 6f;            // seconds of good spraying
        public float baseHeight = 1.0f;      // below this (above the floor) = the base of the fire

        float max;
        Transform[] flames;
        Vector3[] sizes;
        float nextHint;

        public bool Out { get { return health <= 0f; } }
        public float Health { get { return health; } }
        public float Left01 { get { return max > 0f ? Mathf.Clamp01(health / max) : 0f; } }

        void Start() { max = health; }

        public void Hit(float amount, Vector3 point)
        {
            if (Out) return;
            bool low = point.y - transform.position.y < baseHeight;
            if (!low && Time.time > nextHint && QRGame.Instance != null)
            {
                nextHint = Time.time + 3f;
                QRGame.Instance.Warn("Aim LOWER: spray the BASE of the fire, not the flames!");
            }
            amount *= low ? 1f : 0.35f;
            health -= amount;
            if (task != null && !task.Finished) task.VRWork(amount / max * task.seconds);      // the bar in the prompt
            Shrink();
            if (health <= 0f)
            {
                if (task != null) task.Complete();
                AudioSource.PlayClipAtPoint(QRAudio.Ding, transform.position);
            }
        }

        void Shrink()
        {
            float k = Left01;
            if (fire != null) fire.strength = 0.1f + 0.9f * k;
            if (flames == null)
            {
                var list = GetComponentsInChildren<QRFlame>(true);
                flames = new Transform[list.Length];
                sizes = new Vector3[list.Length];
                for (int i = 0; i < list.Length; i++) { flames[i] = list[i].transform; sizes[i] = flames[i].localScale; }
            }
            for (int i = 0; i < flames.Length; i++)
                if (flames[i] != null) flames[i].localScale = sizes[i] * (0.2f + 0.8f * k);
        }
    }
}
