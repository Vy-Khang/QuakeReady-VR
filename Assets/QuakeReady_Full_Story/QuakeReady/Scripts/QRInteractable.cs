using System.Collections.Generic;
using UnityEngine;

namespace QuakeReady
{
    // Anything the player can use with E (flashlight, elevator button, Amy ...)
    public abstract class QRInteractable : MonoBehaviour
    {
        public static readonly List<QRInteractable> All = new List<QRInteractable>();
        public float range = 2.2f;

        protected virtual void OnEnable() { All.Add(this); }
        protected virtual void OnDisable() { All.Remove(this); }

        public virtual bool Available { get { return true; } }
        public abstract string Prompt();
        public abstract void Interact(QRPlayer player);
    }
}
