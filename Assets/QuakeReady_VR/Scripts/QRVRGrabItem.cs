using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace QuakeReady
{
    // A tool the player picks up with GRIP (XR Grab Interactable, IN309 Week 11): the flashlight, the crowbar, the first-aid kit.
    // The first time it is taken the game gets the item (QRGame.Give). A belt tool goes back to the belt when it is let go
    // and left behind, so it is never lost on the way down.
    [RequireComponent(typeof(XRGrabInteractable))]
    public class QRVRGrabItem : MonoBehaviour
    {
        public string item;                  // the game item ("crowbar", "first-aid kit"); empty: none
        [TextArea] public string takeText;   // shown when it is taken the first time
        public bool belt = true;             // fits in the belt (QRVRBelt)

        public XRGrabInteractable Grab { get; private set; }
        public bool Taken { get; private set; }
        public bool InHand
        {
            get
            {
                if (Grab == null || !Grab.isSelected) return false;
                foreach (var i in Grab.interactorsSelecting) if (!(i is XRSocketInteractor)) return true;
                return false;
            }
        }
        public bool InSocket
        {
            get
            {
                if (Grab == null || !Grab.isSelected) return false;
                foreach (var i in Grab.interactorsSelecting) if (i is XRSocketInteractor) return true;
                return false;
            }
        }
        public float LetGoTime { get; private set; } = -1f;

        void Awake()
        {
            Grab = GetComponent<XRGrabInteractable>();
            Grab.selectEntered.AddListener(OnGrab);
            Grab.selectExited.AddListener(OnLetGo);
        }

        void OnEnable() { QRVRRig.IgnoreBody(gameObject); }      // (the crowbar appears later: the body must not trip over it)

        void OnGrab(SelectEnterEventArgs a)
        {
            if (a.interactorObject is XRSocketInteractor) return;
            LetGoTime = -1f;
            if (Taken) return;
            Taken = true;
            QRGame g = QRGame.Instance;
            if (g != null && !string.IsNullOrEmpty(item) && !g.Has(item)) g.Give(item, takeText);
            else if (g != null && !string.IsNullOrEmpty(takeText)) g.Warn(takeText);
        }

        void OnLetGo(SelectExitEventArgs a)
        {
            if (!(a.interactorObject is XRSocketInteractor)) LetGoTime = Time.time;
        }
    }
}
