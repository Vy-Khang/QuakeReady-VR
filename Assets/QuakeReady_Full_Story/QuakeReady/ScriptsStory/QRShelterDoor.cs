using UnityEngine;

namespace QuakeReady
{
    // The door wheel inside the shelter: closing the door ends the supply run early (press twice)
    public class QRShelterDoor : QRInteractable
    {
        float armedUntil;

        public override bool Available
        {
            get
            {
                QRShelterGame g = QRShelterGame.Instance;
                return g != null && g.Scavenging && g.PlayerInShelter;
            }
        }

        public override string Prompt()
        {
            if (Time.time < armedUntil) return "[" + QRInput.Use + "] Press again to CLOSE the door (you cannot go back out!)";
            return "[" + QRInput.Use + "] Close the shelter door and wait for rescue";
        }

        public override void Interact(QRPlayer player)
        {
            if (Time.time < armedUntil)
            {
                QRShelterGame g = QRShelterGame.Instance;
                if (g != null) g.CloseDoorEarly();
            }
            else armedUntil = Time.time + 4f;
        }
    }
}
