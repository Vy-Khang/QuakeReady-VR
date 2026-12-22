using UnityEngine;

namespace QuakeReady
{
    // The things worth saving: a real earthquake emergency kit
    public enum QRItem { Water, Food, FirstAid, Flashlight, Radio, Batteries, Whistle, Blanket, Mask, Cards }

    public static class QRItems
    {
        public const int Count = 10;

        public static string Name(QRItem item)
        {
            switch (item)
            {
                case QRItem.Water: return "Water";
                case QRItem.Food: return "Canned food";
                case QRItem.FirstAid: return "First aid kit";
                case QRItem.Flashlight: return "Flashlight";
                case QRItem.Radio: return "Radio";
                case QRItem.Batteries: return "Batteries";
                case QRItem.Whistle: return "Whistle";
                case QRItem.Blanket: return "Blanket";
                case QRItem.Mask: return "Dust masks";
                default: return "Playing cards";
            }
        }

        public static Color Tint(QRItem item)
        {
            switch (item)
            {
                case QRItem.Water: return new Color(0.25f, 0.6f, 0.95f);
                case QRItem.Food: return new Color(0.8f, 0.3f, 0.2f);
                case QRItem.FirstAid: return new Color(0.95f, 0.95f, 0.95f);
                case QRItem.Flashlight: return new Color(0.96f, 0.8f, 0.2f);
                case QRItem.Radio: return new Color(0.25f, 0.27f, 0.3f);
                case QRItem.Batteries: return new Color(0.2f, 0.7f, 0.35f);
                case QRItem.Whistle: return new Color(0.95f, 0.5f, 0.15f);
                case QRItem.Blanket: return new Color(0.45f, 0.5f, 0.75f);
                case QRItem.Mask: return new Color(0.75f, 0.9f, 0.95f);
                default: return new Color(0.7f, 0.25f, 0.6f);
            }
        }
    }

    // A supply the player can carry down to the shelter (Act 2). One item uses one hand; the player has four.
    public class QRPickup : QRInteractable
    {
        public QRItem item;

        public override bool Available
        {
            get
            {
                QRShelterGame g = QRShelterGame.Instance;
                return g != null && g.Scavenging;
            }
        }

        public override string Prompt()
        {
            QRShelterGame g = QRShelterGame.Instance;
            if (g != null && g.FreeHands < 1) return "Your hands are full (" + g.HandsUsed + "/" + QRShelterGame.MaxHands + "). Drop everything in the shelter first";
            return "[" + QRInput.Use + "] Take: " + QRItems.Name(item);
        }

        public override void Interact(QRPlayer player)
        {
            QRShelterGame g = QRShelterGame.Instance;
            if (g != null && g.TryTake(this)) gameObject.SetActive(false);
        }
    }
}
