using UnityEngine;

namespace QuakeReady
{
    // On the player: finds the thing to use (near, and looked at) and shows "[E / click] ..."
    public class QRInteractor : MonoBehaviour
    {
        public static System.Action<string> PromptSink;   // used when the scene has no QRHud (Act 2)
        QRPlayer player;

        void Awake() { player = GetComponent<QRPlayer>(); }

        void Update()
        {
            if (Time.timeScale == 0f) return;
            Camera cam = Camera.main;
            Vector3 me = transform.position;
            Vector3 look = cam != null ? cam.transform.forward : transform.forward;
            look.y = 0f;

            // the best target: in range, and the one the player looks at most directly
            QRInteractable best = null;
            float bestScore = float.MaxValue, bestAngle = 180f;
            foreach (var it in QRInteractable.All)
            {
                if (it == null || !it.isActiveAndEnabled || !it.Available) continue;
                Vector3 d = it.transform.position - me;
                if (d.y < -1.2f || d.y > 2.2f) continue;        // on another floor of the building
                d.y = 0f;
                float dist = d.magnitude;
                if (dist >= it.range) continue;
                float angle = dist < 0.35f ? 0f : Vector3.Angle(look, d);
                float score = angle + dist * 8f;
                if (score < bestScore) { best = it; bestScore = score; bestAngle = angle; }
            }
            QRHud hud = QRHud.Instance;
            bool locked = player != null && player.controlsLocked;
            string text = best != null && !locked ? best.Prompt() : null;
            if (hud != null) hud.SetPrompt(text);
            else if (PromptSink != null) PromptSink(text);
            if (best == null || locked || QRPlayer.vr) return;
            bool use = QRInput.InteractDown() || (QRInput.clickUses && bestAngle < 28f && QRInput.MouseDown(0));
            if (use) best.Interact(player);
        }
    }
}
