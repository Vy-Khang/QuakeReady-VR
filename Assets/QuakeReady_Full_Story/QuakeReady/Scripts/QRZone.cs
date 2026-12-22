using UnityEngine;

namespace QuakeReady
{
    // Invisible trigger boxes: under a desk (cover), broken glass, aftershock on the stairs,
    // the assembly point, and goal updates
    public class QRZone : MonoBehaviour
    {
        public enum Kind { Cover, Glass, Aftershock, Assembly, Goal, Smoke, Fire, BigShock, Note }
        public Kind kind;
        [TextArea] public string text;
        public float seconds = 14f;     // BigShock: how long the ground shakes
        public int wave = 1;            // BigShock: the things with this number fall (QRFalling.wave)
        bool used;
        float nextGlass, inSmoke;

        static bool IsPlayer(Collider c) { return c.GetComponentInParent<QRPlayer>() != null; }

        void OnTriggerEnter(Collider other)
        {
            QRGame g = QRGame.Instance;
            if (g == null || !IsPlayer(other)) return;
            switch (kind)
            {
                case Kind.Cover: g.EnterCover(1); break;
                case Kind.Glass:
                    if (g.phase == QRGame.Phase.Evacuate && Time.time > nextGlass)
                    {
                        nextGlass = Time.time + 2f;
                        g.Damage(string.IsNullOrEmpty(text) ? "Broken glass! Walk around it." : text);
                    }
                    break;
                case Kind.Aftershock:
                    if (!used && g.phase == QRGame.Phase.Evacuate) { used = true; g.Aftershock(); }
                    break;
                case Kind.Assembly: g.ReachAssembly(); break;
                case Kind.BigShock:
                    if (!used && g.phase == QRGame.Phase.Evacuate) { used = true; g.BigAftershock(seconds, wave, text); }
                    break;
                case Kind.Smoke:
                    inSmoke = 1.3f;
                    if (g.phase == QRGame.Phase.Evacuate) g.Warn(string.IsNullOrEmpty(text) ? "Smoke! Get down low and crawl under it (hold C)." : text);
                    break;
                case Kind.Fire:
                    if (g.phase == QRGame.Phase.Evacuate && Time.time > nextGlass)
                    {
                        nextGlass = Time.time + 2f;
                        g.Damage(string.IsNullOrEmpty(text) ? "Fire! Do not walk through it." : text);
                    }
                    break;
                case Kind.Goal:
                    if (!used && g.phase == QRGame.Phase.Evacuate) { used = true; g.SetGoal(text); }
                    break;
                case Kind.Note:
                    if (g.phase == QRGame.Phase.Evacuate && Time.time > nextGlass) { nextGlass = Time.time + 6f; g.Warn(text); }
                    break;
            }
        }

        // smoke: breathing it standing up costs a heart every few seconds; low down the air is clear
        void OnTriggerStay(Collider other)
        {
            if (kind != Kind.Smoke) return;
            QRGame g = QRGame.Instance;
            if (g == null || g.phase != QRGame.Phase.Evacuate || !IsPlayer(other)) return;
            QRPlayer p = QRPlayer.Instance;
            if (p == null || p.IsCrouching) { inSmoke = Mathf.Max(0f, inSmoke - Time.deltaTime); return; }
            inSmoke += Time.deltaTime;
            if (inSmoke > 2.5f)
            {
                inSmoke = 0f;
                g.Damage("You breathed smoke! Stay low: crouch and crawl.");
            }
        }

        void OnTriggerExit(Collider other)
        {
            if (kind == Kind.Cover && QRGame.Instance != null && IsPlayer(other)) QRGame.Instance.EnterCover(-1);
        }
    }
}
