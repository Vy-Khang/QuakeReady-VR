using UnityEngine;

namespace QuakeReady
{
    // Amy, the hurt classmate in the corridor. Press E to help her; then she follows the player.
    [RequireComponent(typeof(CharacterController))]
    public class QRAmy : QRInteractable
    {
        public TextMesh label;
        public Transform body;          // visual (scaled down while she sits)
        public bool helped;
        CharacterController cc;
        Transform target;

        void Awake() { cc = GetComponent<CharacterController>(); }

        public override bool Available { get { return !helped && QRGame.Instance != null && QRGame.Instance.phase == QRGame.Phase.Evacuate; } }
        public override string Prompt() { return "[" + QRInput.Use + "] Help Amy"; }

        public override void Interact(QRPlayer player)
        {
            helped = true;
            target = player.transform;
            if (label != null) label.text = "Amy: Thank you!";
            if (body != null) body.localScale = Vector3.one;
            AudioSource.PlayClipAtPoint(QRAudio.Ding, transform.position);
            if (QRGame.Instance != null) QRGame.Instance.HelpedAmy();
        }

        void Update()
        {
            if (!helped || target == null || cc == null || !cc.enabled) return;
            Vector3 to = target.position - transform.position;
            to.y = 0f;
            float d = to.magnitude;
            Vector3 v = d > 1.6f ? to / d * Mathf.Min(3.2f, d * 1.5f) : Vector3.zero;
            cc.SimpleMove(v);
            if (d > 0.1f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to / d), 6f * Time.deltaTime);
            if (d > 12f) { cc.enabled = false; transform.position = target.position - target.forward * 1.5f; cc.enabled = true; }   // never get lost
        }
    }
}
