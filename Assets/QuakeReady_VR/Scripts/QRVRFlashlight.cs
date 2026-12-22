using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace QuakeReady
{
    // The flashlight on the teacher's desk: take it with GRIP (it turns on), TRIGGER switches it on and off.
    // After the earthquake, having it is the first goal ("Take the flashlight").
    [RequireComponent(typeof(XRGrabInteractable))]
    public class QRVRFlashlight : MonoBehaviour
    {
        public Light lamp;
        XRGrabInteractable grab;
        bool everTaken, reported, switched;

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            grab.activated.AddListener(OnTrigger);
            grab.selectEntered.AddListener(OnGrab);
            if (lamp != null) lamp.enabled = false;
        }

        void OnGrab(SelectEnterEventArgs a)
        {
            if (a.interactorObject is XRSocketInteractor) return;
            everTaken = true;
            if (!switched && lamp != null) { lamp.enabled = true; switched = true; }
        }

        void OnTrigger(ActivateEventArgs a)
        {
            if (lamp == null) return;
            lamp.enabled = !lamp.enabled;
            switched = true;
            AudioSource.PlayClipAtPoint(QRAudio.Hit, transform.position, 0.25f);
        }

        void Update()
        {
            QRGame g = QRGame.Instance;
            if (reported || !everTaken || g == null || g.phase != QRGame.Phase.Evacuate) return;
            reported = true;
            g.TookFlashlight();
            AudioSource.PlayClipAtPoint(QRAudio.Ding, transform.position);
        }
    }
}
