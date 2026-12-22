using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace QuakeReady
{
    // An XR Socket Interactor (IN309 Week 11: the key snaps into the lock) that takes only the right tool:
    // 'accepts' = the item name ("crowbar"), or empty = any belt tool (the belt).
    public class QRVRToolSocket : XRSocketInteractor
    {
        public string accepts;

        bool Fits(IXRInteractable i)
        {
            if (i == null || i.transform == null) return false;
            var t = i.transform.GetComponent<QRVRGrabItem>();
            if (t == null) return false;
            return string.IsNullOrEmpty(accepts) ? t.belt : t.item == accepts;
        }

        public override bool CanHover(IXRHoverInteractable interactable) { return base.CanHover(interactable) && Fits(interactable); }
        public override bool CanSelect(IXRSelectInteractable interactable) { return base.CanSelect(interactable) && Fits(interactable); }
    }
}
