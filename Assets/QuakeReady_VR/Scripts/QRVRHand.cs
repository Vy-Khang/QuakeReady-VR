using UnityEngine;
using UnityEngine.Rendering;

namespace QuakeReady
{
    // A hand instead of the controller model. It is made of simple shapes (no model files, like the rest of the game)
    // and follows the buttons: GRIP closes the middle, ring and little finger, TRIGGER bends the index finger,
    // holding something makes a fist. The other VR scripts ask a hand where its palm and index finger are and what it presses.
    [DefaultExecutionOrder(-150)]
    public class QRVRHand : MonoBehaviour
    {
        public int side;                     // 0 = left, 1 = right
        public Transform palm, indexTip;

        QRVRRig rig;
        Transform[][] joints;                // [finger][joint]: 0 thumb, 1 index, 2 middle, 3 ring, 4 little
        Quaternion[][] rest;
        readonly float[] curl = new float[5];
        float prevGrip;
        Vector3 lastLocal;
        bool hasLast;

        public Vector3 Palm { get { return palm.position; } }
        public Vector3 IndexTip { get { return indexTip.position; } }
        public float Grip { get { return rig != null ? rig.GripValue(side) : 0f; } }
        public float Trigger { get { return rig != null ? rig.TriggerValue(side) : 0f; } }
        public bool GripPressed { get { return Grip > 0.55f; } }
        public bool GripDown { get; private set; }          // pressed this frame
        public bool Holding { get { return rig != null && rig.Holding(side); } }
        public float Speed { get; private set; }            // how fast the hand moves (m/s), walking not counted

        static Material skinMat, gloveMat, accentMat, shirtMat;

        public static QRVRHand Create(QRVRRig rig, int side)
        {
            Transform ctrl = rig.controllers[side];
            // hide the controller model of the Starter Assets: the player sees a hand
            foreach (Transform t in ctrl.GetComponentsInChildren<Transform>(true))
                if (t != ctrl && t.name.Contains("Controller Visual")) t.gameObject.SetActive(false);

            var go = new GameObject(side == 0 ? "Hand_Left" : "Hand_Right");
            go.transform.SetParent(ctrl, false);
            float s = side == 1 ? 1f : -1f;
            go.transform.localPosition = new Vector3(rig.handOffset.x * s, rig.handOffset.y, rig.handOffset.z);
            float pitch = rig.Simulated ? rig.simulatedHandPitch : rig.handEuler.x;
            go.transform.localRotation = Quaternion.Euler(pitch, rig.handEuler.y * s, rig.handEuler.z * s);
            var h = go.AddComponent<QRVRHand>();
            h.rig = rig;
            h.side = side;
            h.Build(s);
            return h;
        }

        static Material Mat(Color c, float smooth)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            var m = new Material(sh);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        static Transform Shape(PrimitiveType type, string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material m)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            g.name = name;
            Collider c = g.GetComponent<Collider>();
            if (c != null) DestroyImmediate(c);           // the hand must not push things or block the rays
            g.layer = 2;                                  // Ignore Raycast
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = rot;
            g.transform.localScale = scale;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return g.transform;
        }

        // a finger bone: a joint (it turns) with a capsule pointing along +Z
        static Transform Bone(Transform parent, Vector3 pos, Quaternion rot, float len, float r, Material m)
        {
            var j = new GameObject("Joint").transform;
            j.SetParent(parent, false);
            j.localPosition = pos;
            j.localRotation = rot;
            Shape(PrimitiveType.Capsule, "Bone", j, new Vector3(0f, 0f, len * 0.5f), Quaternion.Euler(90f, 0f, 0f), new Vector3(2f * r, (len + r) * 0.5f, 2f * r), m);
            return j;
        }

        // The hand as it holds a controller: fingers along +Z, thumb up (+Y), palm toward -X (right hand) / +X (left hand).
        // A fingerless glove (dark, with a teal band and a V on the back of the hand), the forearm behind the wrist.
        void Build(float s)
        {
            if (skinMat == null) skinMat = Mat(new Color(0.93f, 0.74f, 0.6f), 0.35f);
            if (gloveMat == null) gloveMat = Mat(new Color(0.11f, 0.11f, 0.13f), 0.3f);
            if (accentMat == null) accentMat = Mat(new Color(0.16f, 0.78f, 0.82f), 0.5f);
            if (shirtMat == null) shirtMat = Mat(new Color(0.92f, 0.93f, 0.95f), 0.2f);
            palm = Shape(PrimitiveType.Sphere, "Palm", transform, Vector3.zero, Quaternion.identity, new Vector3(0.036f, 0.09f, 0.1f), gloveMat);
            Shape(PrimitiveType.Cube, "Knuckle_Pad", transform, new Vector3(0.016f * s, 0.004f, 0.02f), Quaternion.identity, new Vector3(0.01f, 0.072f, 0.05f), gloveMat);
            Shape(PrimitiveType.Cube, "V_A", transform, new Vector3(0.0215f * s, 0.012f, 0.018f), Quaternion.Euler(-28f, 0f, 0f), new Vector3(0.002f, 0.006f, 0.032f), accentMat);
            Shape(PrimitiveType.Cube, "V_B", transform, new Vector3(0.0215f * s, -0.004f, 0.018f), Quaternion.Euler(28f, 0f, 0f), new Vector3(0.002f, 0.006f, 0.032f), accentMat);
            Shape(PrimitiveType.Cylinder, "Glove_Cuff", transform, new Vector3(0f, -0.004f, -0.055f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.062f, 0.018f, 0.072f), gloveMat);
            Shape(PrimitiveType.Cylinder, "Cuff_Band", transform, new Vector3(0f, -0.004f, -0.072f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.064f, 0.005f, 0.074f), accentMat);
            Shape(PrimitiveType.Capsule, "Forearm", transform, new Vector3(0f, -0.006f, -0.2f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.058f, 0.14f, 0.066f), skinMat);
            Shape(PrimitiveType.Cylinder, "Shirt_Sleeve", transform, new Vector3(0f, -0.008f, -0.36f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.085f, 0.05f, 0.09f), shirtMat);

            joints = new Transform[5][];
            rest = new Quaternion[5][];
            float[] y = { 0f, 0.031f, 0.011f, -0.009f, -0.027f };
            float[] spread = { 0f, -7f, -2f, 4f, 10f };
            float[][] len = { new[] { 0.038f, 0.030f, 0.026f }, new[] { 0.041f, 0.026f, 0.022f }, new[] { 0.045f, 0.029f, 0.024f },
                              new[] { 0.042f, 0.027f, 0.022f }, new[] { 0.033f, 0.021f, 0.019f } };
            float[] rad = { 0.0118f, 0.0096f, 0.0099f, 0.0093f, 0.0083f };
            for (int f = 0; f < 5; f++)
            {
                joints[f] = new Transform[3];
                rest[f] = new Quaternion[3];
                Vector3 basePos;
                Quaternion baseRot;
                if (f == 0)
                {
                    basePos = new Vector3(-0.012f * s, 0.032f, -0.022f);
                    baseRot = Quaternion.LookRotation(new Vector3(-0.42f * s, 0.5f, 0.76f));
                }
                else
                {
                    basePos = new Vector3(-0.003f * s, y[f], f == 4 ? 0.038f : 0.046f);
                    baseRot = Quaternion.Euler(spread[f], 0f, 0f);
                }
                Transform parent = transform;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = k == 0 ? basePos : new Vector3(0f, 0f, len[f][k - 1]);
                    Quaternion q = k == 0 ? baseRot : Quaternion.identity;
                    joints[f][k] = Bone(parent, p, q, len[f][k], rad[f] * (1f - 0.08f * k), k == 0 ? gloveMat : skinMat);
                    rest[f][k] = q;
                    parent = joints[f][k];
                }
                if (f == 1)
                {
                    indexTip = new GameObject("Index_Tip").transform;
                    indexTip.SetParent(joints[1][2], false);
                    indexTip.localPosition = new Vector3(0f, 0f, len[1][2] + 0.008f);
                }
            }
        }

        static readonly float[][] maxAngle = { new[] { 25f, 40f, 45f }, new[] { 70f, 95f, 65f }, new[] { 70f, 95f, 65f }, new[] { 70f, 95f, 65f }, new[] { 70f, 95f, 65f } };

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float g = Grip, t = Trigger;
            GripDown = g > 0.55f && prevGrip <= 0.55f;
            prevGrip = g;
            bool hold = Holding;
            float gg = Mathf.Max(g, hold ? 1f : 0f), tt = Mathf.Max(t, hold ? 0.8f : 0f);
            float[] want =
            {
                0.2f + 0.65f * Mathf.Max(gg, tt * 0.6f),
                0.18f + 0.8f * tt,
                0.22f + 0.76f * gg,
                0.25f + 0.73f * gg,
                0.28f + 0.7f * gg
            };
            float s = side == 1 ? 1f : -1f;
            for (int f = 0; f < 5; f++)
            {
                curl[f] = Mathf.MoveTowards(curl[f], want[f], 8f * dt);
                for (int k = 0; k < 3; k++)
                    joints[f][k].localRotation = rest[f][k] * Quaternion.Euler(0f, -s * curl[f] * maxAngle[f][k], 0f);
            }

            // how fast the hand moves in the play area (walking with the stick does not count as work)
            if (rig != null && rig.xrOrigin != null && dt > 0f)
            {
                Vector3 local = rig.xrOrigin.InverseTransformPoint(palm.position);
                float v = hasLast ? (local - lastLocal).magnitude / dt : 0f;
                Speed = Mathf.Lerp(Speed, v, 1f - Mathf.Exp(-10f * dt));
                lastLocal = local;
                hasLast = true;
            }
        }
    }
}
