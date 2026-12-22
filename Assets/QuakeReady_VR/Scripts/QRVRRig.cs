using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace QuakeReady
{
    // The VR player (IN309 Week 11: XR Origin (XR Rig) from the XR Interaction Toolkit Starter Assets).
    // Player (QRPlayer + CharacterController: the body, stairs, gravity, the game rules)
    //   VR_Body        lowered by the crouch button, bobs a little while the ground shakes
    //     XR Origin (XR Rig)   head (Main Camera), Left / Right Controller with the Near-Far and Poke interactors
    // This script adds: hands instead of controller models, the left stick and the A / B / Y / Menu buttons,
    // rumble while the ground shakes, and the XR Interaction Simulator when no headset is connected (PC, Week 14).
    [DefaultExecutionOrder(-200)]
    public class QRVRRig : MonoBehaviour
    {
        public static QRVRRig Instance { get; private set; }

        public Transform body;               // VR_Body
        public Transform xrOrigin;           // XR Origin (XR Rig)
        public Transform head;               // Main Camera
        public Transform[] controllers = new Transform[2];          // 0 = left, 1 = right
        public NearFarInteractor[] interactors = new NearFarInteractor[2];
        public HapticImpulsePlayer[] haptics = new HapticImpulsePlayer[2];
        public GameObject simulatorPrefab;   // XR Interaction Simulator (keyboard + mouse), used only without a headset
        public Vector3 handOffset = new Vector3(0.03f, 0.032f, -0.032f);   // the hand on the controller (right hand; mirrored for the left)
        public Vector3 handEuler = new Vector3(35f, 0f, 0f);
        // the simulator (PC) holds the controllers where real hands would be: low, at the sides, palms a little down
        public Vector3 simulatedHandPos = new Vector3(0.19f, -0.15f, 0.42f);
        public Vector3 simulatedHandEuler = new Vector3(0f, -6f, 38f);
        public float simulatedHandPitch = -12f;      // in the simulator the controller is held level: the hand points a little up
        public float seatedEyeHeight = 1.6f;                     // a seated player (or the simulator) sees from this height

        public QRVRHand[] hands = new QRVRHand[2];
        public bool Simulated { get; private set; }
        public float BaseLift { get { return baseLift; } }

        // test hooks (QRVRSelfTest): a value >= 0 replaces what the controller reads
        public readonly float[] testGrip = { -1f, -1f }, testTrigger = { -1f, -1f };

        InputAction stick, aButton, bButton, yButton, menuButton;
        QRPlayer player;
        float crouchDrop, baseLift, calibrateT, nextRumble;
        bool calibrated;

        void Awake()
        {
            Instance = this;
            QRPlayer.vr = true;
            QRPlayer.vrOrigin = xrOrigin;
            player = GetComponent<QRPlayer>();
            stick = Make("<XRController>{LeftHand}/{Primary2DAxis}", InputActionType.PassThrough);
            aButton = Make("<XRController>{RightHand}/{PrimaryButton}", InputActionType.Button);
            bButton = Make("<XRController>{RightHand}/{SecondaryButton}", InputActionType.Button);
            yButton = Make("<XRController>{LeftHand}/{SecondaryButton}", InputActionType.Button);
            menuButton = Make("<XRController>{LeftHand}/{MenuButton}", InputActionType.Button);
            if (!XRRunning() && simulatorPrefab != null)
            {
                Instantiate(simulatorPrefab);
                Simulated = true;
            }
            for (int i = 0; i < 2; i++)
                if (controllers[i] != null && hands[i] == null) hands[i] = QRVRHand.Create(this, i);
        }

        // The tools (flashlight, extinguisher, crowbar, first-aid kit) never touch the body (the CharacterController):
        // one lying at the feet or held against the body would push the player away through the corridor.
        void Start()
        {
            var cc = GetComponent<CharacterController>();
            foreach (XRGrabInteractable g in FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                IgnoreBody(g.gameObject);
            for (int i = 0; i < 2; i++)
                if (interactors[i] != null) interactors[i].selectEntered.AddListener(a => { if (a.interactableObject != null) IgnoreBody(a.interactableObject.transform.gameObject); });
        }

        public static void IgnoreBody(GameObject thing)
        {
            QRPlayer p = QRPlayer.Instance;
            if (thing == null || p == null) return;
            var cc = p.GetComponent<CharacterController>();
            if (cc == null) return;
            foreach (Collider c in thing.GetComponentsInChildren<Collider>(true))
                if (c != null && !c.isTrigger) Physics.IgnoreCollision(cc, c, true);
        }

        void OnDestroy()
        {
            foreach (var a in new[] { stick, aButton, bButton, yButton, menuButton }) if (a != null) a.Dispose();
            if (Instance != this) return;
            Instance = null;
            QRPlayer.vr = false;
            QRPlayer.vrOrigin = null;
            QRPlayer.vrHoldingCover = false;
        }

        // XR Interaction Simulator: move its two controllers from in front of the face to where hands hang (PC only)
        void PlaceSimulatedControllers()
        {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                System.Type t = mb.GetType();
                if (t.Name != "XRInteractionSimulator") continue;
                FieldInfo hmd = t.GetField("m_HMDState", F);
                if (hmd == null) return;
                object hs = hmd.GetValue(mb);
                FieldInfo hp = hs.GetType().GetField("devicePosition"), hr = hs.GetType().GetField("deviceRotation");
                if (hp == null || hr == null) return;
                Vector3 headPos = (Vector3)hp.GetValue(hs);
                Quaternion headRot = Quaternion.Euler(0f, ((Quaternion)hr.GetValue(hs)).eulerAngles.y, 0f);
                for (int i = 0; i < 2; i++)
                {
                    float sgn = i == 1 ? 1f : -1f;
                    string side = i == 1 ? "Right" : "Left";
                    FieldInfo st = t.GetField("m_" + side + "ControllerState", F), eu = t.GetField("m_" + side + "ControllerEuler", F);
                    if (st == null) continue;
                    object cs = st.GetValue(mb);
                    FieldInfo cp = cs.GetType().GetField("devicePosition"), cr = cs.GetType().GetField("deviceRotation");
                    if (cp == null || cr == null) continue;
                    Quaternion rot = headRot * Quaternion.Euler(simulatedHandEuler.x, simulatedHandEuler.y * sgn, simulatedHandEuler.z * sgn);
                    cp.SetValue(cs, headPos + headRot * new Vector3(simulatedHandPos.x * sgn, simulatedHandPos.y, simulatedHandPos.z));
                    cr.SetValue(cs, rot);
                    st.SetValue(mb, cs);
                    if (eu != null) eu.SetValue(mb, rot.eulerAngles);
                }
                return;
            }
        }

        static InputAction Make(string path, InputActionType type)
        {
            var a = new InputAction(type: type, binding: path);
            a.Enable();
            return a;
        }

        public static bool XRRunning()
        {
            var list = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(list);
            foreach (var d in list) if (d != null && d.running) return true;
            return false;
        }

        // ------------------------------------------------------------ controllers
        public float GripValue(int h)
        {
            if (testGrip[h] >= 0f) return testGrip[h];
            var nf = interactors[h];
            return nf != null && nf.selectInput != null ? nf.selectInput.ReadValue() : 0f;
        }

        public float TriggerValue(int h)
        {
            if (testTrigger[h] >= 0f) return testTrigger[h];
            var nf = interactors[h];
            return nf != null && nf.activateInput != null ? nf.activateInput.ReadValue() : 0f;
        }

        public bool Holding(int h) { return interactors[h] != null && interactors[h].hasSelection; }

        public bool IsHolding(int h, IXRSelectInteractable thing) { return interactors[h] != null && thing != null && interactors[h].IsSelecting(thing); }

        public void Haptic(int h, float amplitude, float seconds)
        {
            if (h < 0 || h > 1 || haptics[h] == null) return;
            haptics[h].SendHapticImpulse(Mathf.Clamp01(amplitude), seconds);
        }

        // ------------------------------------------------------------ every frame (before the player and the game)
        void Update()
        {
            QRInput.vrMove = stick.ReadValue<Vector2>();
            if (aButton.WasPressedThisFrame()) QRInput.vrSubmitFrame = Time.frameCount;
            if (menuButton.WasPressedThisFrame()) QRInput.vrPauseFrame = Time.frameCount;
            if (player != null && (bButton.WasPressedThisFrame() || yButton.WasPressedThisFrame()))
                player.vrCrouchButton = !player.vrCrouchButton;
            QRPlayer.vrHoldingCover = HoldingCover();
        }

        // Drop, Cover, HOLD ON: a hand on a desk / table leg, or both hands over the head (beside a wall)
        public bool HoldingCover()
        {
            if (QRVRCoverHold.AnyHeld()) return true;
            if (head == null) return false;
            int n = 0;
            for (int i = 0; i < 2; i++)
            {
                if (hands[i] == null) continue;
                Vector3 p = hands[i].Palm;
                if (Vector3.Distance(p, head.position) < 0.32f && p.y > head.position.y - 0.08f) n++;
            }
            return n == 2;
        }

        void LateUpdate()
        {
            if (body == null || head == null || xrOrigin == null) return;
            float dt = Time.unscaledDeltaTime;
            float physical = head.position.y - xrOrigin.position.y;           // what the headset measures above the floor
            if (!calibrated)
            {
                calibrateT += dt;
                if (calibrateT > 1f)
                {
                    calibrated = true;
                    baseLift = physical < 1.45f ? seatedEyeHeight - physical : 0f;    // seated, or the simulator: lift the view
                    if (Simulated) PlaceSimulatedControllers();
                }
            }
            bool low = player != null && player.vrVirtualCrouch;
            float wantDrop = low ? Mathf.Max(0f, physical + baseLift - 0.8f) : 0f;
            crouchDrop = Mathf.MoveTowards(crouchDrop, wantDrop, 2.5f * dt);
            float s = Time.timeScale > 0f ? QRPlayer.vrShake : 0f;
            float bob = s > 0.001f ? (Mathf.PerlinNoise(Time.time * 9f, 0.5f) - 0.5f) * s * 0.35f : 0f;   // small: shaking the view makes people sick
            body.localPosition = new Vector3(0f, baseLift - crouchDrop + bob, 0f);
            if (s > 0.004f && Time.time >= nextRumble)
            {
                nextRumble = Time.time + 0.1f;
                float amp = Mathf.Clamp01(s * 9f);
                Haptic(0, amp, 0.12f);
                Haptic(1, amp, 0.12f);
            }
        }
    }
}
