using UnityEngine;

namespace QuakeReady
{
    // Small sounds made in code (no audio files needed)
    public static class QRAudio
    {
        static AudioClip alarm, rumble, hit, ding, door;

        static AudioClip Make(string name, float seconds, System.Func<float, float> wave)
        {
            int rate = 22050, n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)rate), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // phone earthquake alert: loud two-tone beeps
        public static AudioClip Alarm
        {
            get
            {
                if (alarm == null) alarm = Make("QR_Alarm", 3f, t =>
                {
                    float beat = t % 0.5f;
                    float f = (Mathf.FloorToInt(t / 0.25f) % 2 == 0) ? 880f : 660f;
                    return beat < 0.4f ? 0.35f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) : 0f;
                });
                return alarm;
            }
        }

        // low rumble for the shaking (loops)
        public static AudioClip Rumble
        {
            get
            {
                if (rumble == null)
                {
                    var rnd = new System.Random(3);
                    float last = 0f;
                    rumble = Make("QR_Rumble", 2f, t =>
                    {
                        last = Mathf.Lerp(last, (float)rnd.NextDouble() * 2f - 1f, 0.02f);
                        return 0.9f * last + 0.15f * Mathf.Sin(2f * Mathf.PI * 38f * t);
                    });
                }
                return rumble;
            }
        }

        public static AudioClip Hit
        {
            get
            {
                if (hit == null) hit = Make("QR_Hit", 0.35f, t => 0.8f * Mathf.Sin(2f * Mathf.PI * (120f - 200f * t) * t) * Mathf.Exp(-9f * t));
                return hit;
            }
        }

        public static AudioClip Ding
        {
            get
            {
                if (ding == null) ding = Make("QR_Ding", 0.6f, t => 0.4f * (Mathf.Sin(2f * Mathf.PI * 988f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1318f * t)) * Mathf.Exp(-5f * t));
                return ding;
            }
        }

        public static AudioClip Door
        {
            get
            {
                if (door == null) door = Make("QR_Door", 0.8f, t => 0.3f * Mathf.Sin(2f * Mathf.PI * (180f + 60f * t) * t) * Mathf.Exp(-3f * t));
                return door;
            }
        }
    }
}
