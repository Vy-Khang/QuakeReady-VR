using UnityEngine;

namespace QuakeReady
{
    // Something in the shelter the player can walk to and use during the 14 days (Act 2B):
    // the water / food / first aid crates, the player's mat, the radio, the door, the pipe,
    // the crack in the wall (the Underfolk), the fan crank and the lamp everybody sits around.
    public class QRShelterThing : QRInteractable
    {
        public enum Kind { Water, Food, FirstAid, Mat, Radio, Door, Pipe, Crack, Vent, Lamp }

        public Kind kind;
        public GameObject marker;      // the yellow "!" shown while today's event waits here

        public override bool Available
        {
            get
            {
                QRShelterDays d = QRShelterDays.Instance;
                return d != null && d.Walking;
            }
        }

        public override string Prompt()
        {
            QRShelterDays d = QRShelterDays.Instance;
            return d != null ? d.ThingPrompt(this) : null;
        }

        public override void Interact(QRPlayer player)
        {
            QRShelterDays d = QRShelterDays.Instance;
            if (d != null) d.ThingUse(this);
        }

        public void SetMarker(bool on)
        {
            if (marker != null && marker.activeSelf != on) marker.SetActive(on);
        }
    }
}
