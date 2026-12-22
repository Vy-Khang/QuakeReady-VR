using UnityEngine;

namespace QuakeReady
{
    // Ceiling lamp that swings while the room shakes
    public class QRLampSwing : MonoBehaviour
    {
        public float phase;
        float amount;

        void Update()
        {
            float target = QRGame.Instance != null ? QRGame.Instance.shake * 220f : 0f;
            amount = Mathf.Lerp(amount, target, 2f * Time.deltaTime);
            float t = Time.time * 2.6f + phase;
            transform.localRotation = Quaternion.Euler(Mathf.Sin(t) * amount, 0f, Mathf.Cos(t * 0.8f) * amount * 0.7f);
        }
    }
}
