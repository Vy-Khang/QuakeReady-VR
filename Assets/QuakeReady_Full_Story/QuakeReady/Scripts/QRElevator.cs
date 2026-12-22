using UnityEngine;

namespace QuakeReady
{
    // The elevator call button: using it during an earthquake is a mistake
    public class QRElevator : QRInteractable
    {
        float next;
        public override string Prompt() { return "[" + QRInput.Use + "] Call the elevator"; }

        public override void Interact(QRPlayer player)
        {
            if (Time.time < next) return;
            next = Time.time + 2f;
            if (QRGame.Instance != null) QRGame.Instance.Damage("Never use the elevator in an earthquake! Take the stairs.");
        }
    }
}
