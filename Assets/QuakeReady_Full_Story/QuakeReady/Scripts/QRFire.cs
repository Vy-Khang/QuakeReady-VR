using UnityEngine;

namespace QuakeReady
{
    // a fire of flames with a body (the Tongue shader of the spells), a flickering light and smoke; gone when the object is switched off
    public class QRFire : MonoBehaviour
    {
        public Material tongue;         // material with the shader QuakeReady/Tongue (optional)
        public float tall = 2f, wide = 1.4f;
        public int count = 3;
        public float strength = 1f;     // 1 = burning, 0 = out (VR: the extinguisher lowers it)
        public float spread = 1.2f;
        Light lamp;
        float seed;

        void Start()
        {
            seed = Random.value * 10f;
            if (tongue != null && QRMagic.tongueBase == null) QRMagic.tongueBase = tongue;
            for (int i = 0; i < count; i++)
            {
                float k = count > 1 ? i / (count - 1f) - 0.5f : 0f;
                QRFlame f = QRMagic.Flames(transform.position + transform.right * (k * spread * 2f), tall * Random.Range(0.8f, 1.1f), wide, 0f);
                if (f != null) f.transform.SetParent(transform, true);
            }
            lamp = gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.55f, 0.2f);
            lamp.range = 9f;
            lamp.intensity = 2.5f;
            lamp.shadows = LightShadows.None;
        }

        void Update()
        {
            if (lamp != null) lamp.intensity = (2.2f + Mathf.PerlinNoise(Time.time * 7f, seed) * 1.6f) * strength;
        }
    }
}
