using UnityEngine;

namespace QuakeReady
{
    // Small self-destroying animation for effects: scale, colour fade, light fade, spin
    public class QRFxAnim : MonoBehaviour
    {
        public float life = 1f;
        public bool useScale;
        public Vector3 scaleFrom = Vector3.one, scaleTo = Vector3.one;
        public bool useColor;
        public Color colFrom = Color.white, colTo = Color.clear;
        public Material mat;            // material owned by this effect (destroyed with it)
        public Light lt;
        public float lightFrom;
        public Vector3 spin;            // degrees per second
        public bool easeOut = true;
        public bool destroyAtEnd = true;
        float t;

        void Update()
        {
            t += Time.deltaTime;
            float k = life > 0f ? Mathf.Clamp01(t / life) : 1f;
            float e = easeOut ? 1f - (1f - k) * (1f - k) : k;
            if (useScale) transform.localScale = Vector3.LerpUnclamped(scaleFrom, scaleTo, e);
            if (useColor && mat != null) QRFx.SetColor(mat, Color.Lerp(colFrom, colTo, k));
            if (lt != null) lt.intensity = lightFrom * (1f - k);
            if (spin != Vector3.zero) transform.Rotate(spin * Time.deltaTime, Space.Self);
            if (k >= 1f && destroyAtEnd) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }
}
