using UnityEngine;

namespace QuakeReady
{
    // First-person player: W A S D walk (or hold a mouse button), mouse look, Shift run, crouch with C or the scroll wheel.
    // The camera shakes while QRGame.shake or QRPlayer.extraShake > 0.
    [RequireComponent(typeof(CharacterController))]
    public class QRPlayer : MonoBehaviour
    {
        public static QRPlayer Instance { get; private set; }
        public static float extraShake;                    // camera shake asked for by Act 2 / Act 3
        public static bool Paused { get; private set; }    // Esc pause in the scenes without a QRGame
        public static System.Action<bool> PauseChanged;

        public Transform cam;
        public float walkSpeed = 3f, runSpeed = 5.5f, crouchSpeed = 1.4f;
        public float mouseSensitivity = 1f;
        public float gravity = -15f;
        public float standHeight = 1.8f, crouchHeight = 0.8f;
        public float standEye = 1.65f, crouchEye = 0.62f;
        public float speedScale = 1f;                      // slower while carrying somebody
        public float quakeSlow = 1f;                       // slower while the ground shakes and the player is not under cover
        public bool canJump;                               // Space jumps (Act 3)
        public float jumpSpeed = 6f;
        public bool allowPause = true;

        public bool IsCrouching { get; private set; }

        // ---- VR (QuakeReady_VR/Scripts/QRVRRig.cs drives these; all off in the keyboard + mouse game)
        public static bool vr;                      // the head of a headset is 'cam'; the body follows it
        public static Transform vrOrigin;           // the XR Origin under this object: moved so the head stays over the body
        public static bool vrHoldingCover;          // a hand grips a desk / table leg, or both hands cover the head
        public static float vrCrouchHead = 1.15f;   // the head lower than this above the feet = crouching
        public static float vrShake;                // how hard the ground shakes now (the rig turns it into a small bob + rumble)
        public bool vrCrouchButton;                 // B / Y on the controllers: crouch without bending down (seated play)
        public bool vrVirtualCrouch { get; private set; }   // the view is lowered (Duck, the crouch button)

        // In VR the controls are not keys: the hint texts say what to do with the hands
        public static string VRText(string s)
        {
            if (!vr || string.IsNullOrEmpty(s)) return s;
            return s.Replace("(walk to it, press E)", "(crouch down and get under it)")
                    .Replace("walk to the green mark, press E", "crouch on the green mark and cover your head with your hands")
                    .Replace("(green mark, press E)", "(crouch on the green mark, hands over your head)")
                    .Replace("walk to the table ahead and press E to get under it", "crouch down and get under the table ahead")
                    .Replace("Go to the table and press E to get under it", "Crouch down and get under the table")
                    .Replace("(hold E)", "(GRIP and work with your hands)")
                    .Replace("hold E", "GRIP")
                    .Replace("Hold E", "GRIP")
                    .Replace("press E", "use GRIP")
                    .Replace("(hold C)", "(crouch down for real, or press B)")
                    .Replace("hold C", "crouch down")
                    .Replace("Press R to play again", "Press A to play again")
                    .Replace("[Enter = skip]", "[A = skip]")
                    .Replace("  ·  F1 menu", "");
        }
        public bool Grounded { get { return cc != null && cc.isGrounded; } }
        public bool controlsLocked;

        CharacterController cc;
        float pitch, vy, eye;

        void Awake()
        {
            Instance = this;
            Paused = false;
            PauseChanged = null;
            extraShake = 0f;
            cc = GetComponent<CharacterController>();
            eye = standEye;
        }

        void Start()
        {
            if (vr) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void TogglePause()
        {
            Paused = !Paused;
            Time.timeScale = Paused ? 0f : 1f;
            if (PauseChanged != null) PauseChanged(Paused);
            if (vr) return;
            Cursor.lockState = Paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = Paused;
        }

        void Update()
        {
            QRGame game = QRGame.Instance;
            if (QRInput.PauseDown())
            {
                if (game != null) game.TogglePause();
                else if (allowPause && (!controlsLocked || Paused)) TogglePause();
            }
            if (Time.timeScale == 0f) return;
            if (vr) { VRUpdate(game, Time.deltaTime); return; }
            if (Cursor.lockState != CursorLockMode.Locked && QRInput.Click() && !controlsLocked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            float dt = Time.deltaTime;
            Vector2 move = controlsLocked ? Vector2.zero : QRInput.Move();
            if (!controlsLocked && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 look = QRInput.Look() * mouseSensitivity;
                transform.Rotate(0f, look.x, 0f);
                pitch = Mathf.Clamp(pitch - look.y, -80f, 80f);
            }

            // crouch (stay down while something is above the head)
            // (stayDown: the player went under a desk or took cover with the Use key and stays down without holding a key;
            //  walking, C or Space lets go of it once the ground is still)
            if (stayDown)
            {
                stayT += dt;
                bool shaking = game != null && game.shake > 0.005f;
                if (stayT > 0.6f && !shaking && (move.sqrMagnitude > 0.2f || QRInput.Crouch() || QRInput.JumpDown())) stayDown = false;
            }
            bool want = stayDown || (!controlsLocked && QRInput.Crouch());
            if (!want && IsCrouching)
            {
                Vector3 top = transform.position + Vector3.up * (cc.height - 0.05f);
                if (Physics.Raycast(top, Vector3.up, standHeight - cc.height + 0.1f, ~0, QueryTriggerInteraction.Ignore)) want = true;
            }
            IsCrouching = want;
            float targetH = IsCrouching ? crouchHeight : standHeight;
            cc.height = Mathf.MoveTowards(cc.height, targetH, 5f * dt);
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
            eye = Mathf.MoveTowards(eye, IsCrouching ? crouchEye : standEye, 4f * dt);

            // walk / run / crouch-walk / jump
            float speed = IsCrouching ? crouchSpeed : (QRInput.Run() ? runSpeed : walkSpeed);
            Vector3 dir = transform.right * move.x + transform.forward * move.y;
            if (cc.isGrounded && vy < 0f) vy = -2f;
            if (canJump && cc.isGrounded && !controlsLocked && !IsCrouching && QRInput.JumpDown()) vy = jumpSpeed;
            vy += gravity * dt;
            cc.Move((dir * (speed * speedScale * quakeSlow) + Vector3.up * vy) * dt);

            // camera + shake
            float s = (game != null ? game.shake : 0f) + extraShake;
            float t = Time.time * 18f;
            Vector3 off = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * s;
            float roll = (Mathf.PerlinNoise(t * 0.6f, 5f) - 0.5f) * s * 40f;
            if (cam != null)
            {
                cam.localPosition = new Vector3(off.x, eye + off.y, 0f);
                cam.localRotation = Quaternion.Euler(pitch, 0f, roll);
            }
        }

        public bool stayDown;       // crouched without holding the key (see Duck)
        float stayT;

        // VR: the headset moves the camera. Walking for real moves the body (walls stop it), the left stick walks,
        // bending down (or the crouch button) crouches. The game rules read the same IsCrouching as with the keyboard.
        void VRUpdate(QRGame game, float dt)
        {
            if (cam == null || !cc.enabled) return;
            Vector3 off = cam.position - transform.position;
            off.y = 0f;
            if (off.sqrMagnitude > 0.000001f)
            {
                cc.Move(off);
                if (vrOrigin != null) vrOrigin.position -= off;     // the head ends over the body, or is held back by the wall
            }

            Vector2 move = controlsLocked ? Vector2.zero : QRInput.Move();
            bool shaking = game != null && game.shake > 0.005f;
            if (stayDown)
            {
                stayT += dt;
                if (stayT > 0.6f && !shaking && (move.sqrMagnitude > 0.2f || vrCrouchButton || QRInput.Crouch())) { stayDown = false; vrCrouchButton = false; }
            }
            bool wantLow = stayDown || vrCrouchButton || (!controlsLocked && QRInput.Crouch());
            float headH = cam.position.y - transform.position.y;
            bool want = wantLow || headH < vrCrouchHead;
            bool blocked = false;
            if (!want && IsCrouching)
            {
                Vector3 top = transform.position + Vector3.up * (cc.height - 0.05f);
                blocked = Physics.Raycast(top, Vector3.up, standHeight - cc.height + 0.1f, ~0, QueryTriggerInteraction.Ignore);
                if (blocked) want = true;
            }
            vrVirtualCrouch = wantLow || (blocked && vrVirtualCrouch);
            IsCrouching = want;
            float targetH = IsCrouching ? crouchHeight : Mathf.Clamp(headH + 0.12f, crouchHeight, standHeight);
            cc.height = Mathf.MoveTowards(cc.height, targetH, 5f * dt);
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);

            Vector3 fwd = cam.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) { fwd = cam.up; fwd.y = 0f; }
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            float speed = IsCrouching ? crouchSpeed : walkSpeed;
            Vector3 dir = right * move.x + fwd * move.y;
            if (cc.isGrounded && vy < 0f) vy = -2f;
            vy += gravity * dt;
            cc.Move((dir * (speed * speedScale * quakeSlow) + Vector3.up * vy) * dt);
            vrShake = (game != null ? game.shake : 0f) + extraShake;
        }

        // VR: put the head over 'pos' (the body goes there) and keep the way the player looks
        void VRPlace(Vector3 pos)
        {
            transform.position = pos;
            if (vrOrigin == null || cam == null) return;
            Vector3 off = cam.position - transform.position;
            off.y = 0f;
            vrOrigin.position -= off;
        }

        // go down on the spot (or at 'pos': under a desk, next to a wall) and stay down
        public void Duck(Vector3 pos, Quaternion rot, bool move)
        {
            stayDown = true;
            stayT = 0f;
            IsCrouching = true;
            cc.enabled = false;
            if (move)
            {
                if (vr) VRPlace(pos);
                else transform.SetPositionAndRotation(pos, rot);
            }
            cc.height = crouchHeight;
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
            cc.enabled = true;
            eye = crouchEye;
            vy = 0f;
        }

        public void LookAt(float pitchAngle) { pitch = Mathf.Clamp(pitchAngle, -80f, 80f); }      // up (-) or down (+)

        public void Teleport(Vector3 pos, Quaternion rot)
        {
            cc.enabled = false;
            if (vr && vrOrigin != null && cam != null)
            {
                // turn the view so the player looks along 'rot', then put the head over 'pos'
                float turn = Mathf.DeltaAngle(cam.eulerAngles.y, rot.eulerAngles.y);
                vrOrigin.RotateAround(cam.position, Vector3.up, turn);
                VRPlace(pos);
            }
            else transform.SetPositionAndRotation(pos, rot);
            cc.enabled = true;
            vy = 0f;
        }

        // walking into a hazard (a falling object, broken glass ...) costs a heart
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            QRHazard hz = hit.collider.GetComponentInParent<QRHazard>();
            if (hz != null) hz.HitPlayer();
            Rigidbody rb = hit.collider.attachedRigidbody;
            if (rb != null && !rb.isKinematic && hit.normal.y < 0.7f)
            {
                Vector3 push = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
                rb.AddForce(push * 2f, ForceMode.VelocityChange);
            }
        }
    }
}
