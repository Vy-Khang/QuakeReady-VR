using UnityEngine;

namespace QuakeReady
{
    // A safe place in an earthquake: under a desk or a sturdy table, or low beside an inner wall.
    // The Use key (E / right mouse) puts the player there, crouched, without holding a key.
    public class QRCoverSpot : QRInteractable
    {
        public string what = "desk";            // "[E] Take cover under the desk"
        public Vector3 spot;                    // where the player goes (local to this object)
        public bool beside;                     // true: "beside the wall" instead of "under the ..."

        public override bool Available
        {
            get
            {
                QRGame g = QRGame.Instance;
                QRPlayer p = QRPlayer.Instance;
                if (g == null || p == null || p.stayDown) return false;
                return g.phase == QRGame.Phase.Tutorial || g.phase == QRGame.Phase.Alarm || g.Shaking;
            }
        }

        public override string Prompt()
        {
            return "[" + QRInput.Use + "] Take cover " + (beside ? "beside the " : "under the ") + what + "  (Drop, Cover, Hold On)";
        }

        public override void Interact(QRPlayer player)
        {
            Vector3 at = transform.TransformPoint(spot);
            player.Duck(at, player.transform.rotation, true);
        }
    }
}
