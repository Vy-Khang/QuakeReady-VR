using UnityEngine;

namespace QuakeReady
{
    // A text in the world (name label, sign).
    // Labels turn to the camera. Every text is hidden when the player cannot really see it:
    // too far away, behind a wall, or (signs) seen from the back. The built-in 3D text draws through walls,
    // so this script switches the text off instead.
    public class QRBillboard : MonoBehaviour
    {
        public bool faceCamera = true;      // false = a sign fixed on a wall
        public float maxDistance = 12f;

        Renderer rend;
        float nextCheck;
        bool blocked;

        void Awake()
        {
            rend = GetComponent<Renderer>();
            nextCheck = Random.value * 0.2f;
        }

        void LateUpdate()
        {
            Camera c = Camera.main;
            if (c == null) return;
            Vector3 camPos = c.transform.position;
            Vector3 to = transform.position - camPos;
            float dist = to.magnitude;
            if (faceCamera && dist > 0.01f) transform.rotation = Quaternion.LookRotation(to);
            if (rend == null) return;

            bool show = dist <= maxDistance;
            if (show && !faceCamera) show = Vector3.Dot(to, transform.forward) > 0f;
            if (show && QRPlayer.Instance != null && dist > 0.9f)
            {
                if (Time.unscaledTime >= nextCheck)
                {
                    nextCheck = Time.unscaledTime + 0.15f;
                    RaycastHit hit;
                    // something solid between the eyes and the text (not the shelf or box the text itself sits in)
                    blocked = Physics.Linecast(camPos, transform.position, out hit, ~0, QueryTriggerInteraction.Ignore) && hit.distance < dist - 0.7f;
                }
                if (blocked) show = false;
            }
            if (rend.enabled != show) rend.enabled = show;
        }
    }
}
