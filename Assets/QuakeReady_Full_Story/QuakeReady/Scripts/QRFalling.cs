using System.Collections.Generic;
using UnityEngine;

namespace QuakeReady
{
    // Held in place (kinematic) until the earthquake drops it
    [RequireComponent(typeof(Rigidbody))]
    public class QRFalling : MonoBehaviour
    {
        public float releaseTime = 5f;   // seconds after the shaking starts
        public bool released;
        public int wave;                 // 0: the first earthquake; 1, 2 ...: the aftershock with that number
        public static readonly List<QRFalling> All = new List<QRFalling>();

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public void Release()
        {
            if (released) return;
            released = true;
            var rb = GetComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.AddTorque(Random.insideUnitSphere * 2f, ForceMode.VelocityChange);
            rb.AddForce(new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f)), ForceMode.VelocityChange);
        }
    }
}
