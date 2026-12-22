using UnityEngine;

namespace QuakeReady
{
    // A falling object (or anything dangerous): hitting the player costs a heart, at most once per 1.5 s.
    public class QRHazard : MonoBehaviour
    {
        public string reason = "You were hit by a falling object!";
        public float minSpeed = 1.2f;   // a book lying on the floor does not hurt
        float lastHit = -999f;
        Rigidbody rb;

        void Awake() { rb = GetComponent<Rigidbody>(); }

        bool Moving()
        {
            if (rb == null) return true;
#if UNITY_6000_0_OR_NEWER
            return !rb.isKinematic && rb.linearVelocity.magnitude > minSpeed;
#else
            return !rb.isKinematic && rb.velocity.magnitude > minSpeed;
#endif
        }

        void OnCollisionEnter(Collision c)
        {
            if (c.collider.GetComponentInParent<QRPlayer>() != null && c.relativeVelocity.magnitude > minSpeed) Hurt();
        }

        public void HitPlayer() { if (Moving()) Hurt(); }

        void Hurt()
        {
            if (Time.time < lastHit + 1.5f || QRGame.Instance == null) return;
            lastHit = Time.time;
            AudioSource.PlayClipAtPoint(QRAudio.Hit, transform.position);
            QRGame.Instance.Damage(reason);
        }
    }
}
