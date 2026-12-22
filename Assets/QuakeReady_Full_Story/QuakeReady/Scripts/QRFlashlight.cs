using UnityEngine;

namespace QuakeReady
{
    // Flashlight on the teacher's desk: pick it up after the power goes out
    public class QRFlashlight : QRInteractable
    {
        public override bool Available { get { return QRGame.Instance != null && QRGame.Instance.phase == QRGame.Phase.Evacuate; } }
        public override string Prompt() { return "[" + QRInput.Use + "] Take the flashlight"; }

        public override void Interact(QRPlayer player)
        {
            if (player == null || player.cam == null) return;
            var go = new GameObject("Flashlight_Light");
            go.transform.SetParent(player.cam, false);
            go.transform.localPosition = new Vector3(0.2f, -0.2f, 0.1f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = 16f;
            l.spotAngle = 55f;
            l.intensity = 4f;
            l.color = new Color(1f, 0.95f, 0.8f);
            l.shadows = LightShadows.Soft;
            AudioSource.PlayClipAtPoint(QRAudio.Ding, transform.position);
            if (QRGame.Instance != null) QRGame.Instance.TookFlashlight();
            gameObject.SetActive(false);
        }
    }
}
