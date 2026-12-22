using UnityEngine;

namespace QuakeReady
{
    // A fridge, cupboard, box or bag in the school (Act 2). The supplies inside appear when the player opens it,
    // so the rooms must be searched instead of everything lying on a table.
    public class QRContainer : QRInteractable
    {
        public string label = "cupboard";
        public GameObject door;              // the door or lid: hidden when opened
        public GameObject[] contents;        // the supplies inside
        public bool opened;

        void Start()
        {
            if (!opened) ShowContents(false);
        }

        void ShowContents(bool on)
        {
            if (contents == null) return;
            for (int i = 0; i < contents.Length; i++)
                if (contents[i] != null) contents[i].SetActive(on);
        }

        public override bool Available
        {
            get
            {
                QRShelterGame g = QRShelterGame.Instance;
                return !opened && g != null && g.Scavenging;
            }
        }

        public override string Prompt() { return "[" + QRInput.Use + "] Open the " + label; }

        public override void Interact(QRPlayer player)
        {
            if (opened) return;
            opened = true;
            if (door != null) door.SetActive(false);
            ShowContents(true);
            AudioSource.PlayClipAtPoint(QRAudio.Door, transform.position, 0.7f);
        }
    }
}
