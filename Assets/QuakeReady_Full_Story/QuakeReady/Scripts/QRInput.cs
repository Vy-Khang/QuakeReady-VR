using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace QuakeReady
{
    // Keyboard + mouse input (works with the new Input System and with the old Input Manager).
    // Mouse-only play:  hold the walk button = walk forward,  use button = same as E,
    //                   scroll DOWN = crouch,  scroll UP = stand up.
    public static class QRInput
    {
        public static string Use { get { return QRPlayer.vr ? "GRIP" : "E / click"; } }

        // VR (set every frame by QRVRRig): the left stick, and the frame when A (submit / play again) or Menu (pause) was pressed
        public static Vector2 vrMove;
        public static int vrSubmitFrame = -1, vrPauseFrame = -1;
        static bool VRDown(int frame) { return frame == Time.frameCount; }

        public static int walkButton = 0;         // mouse button that walks forward: 0 = left, 1 = right, -1 = none
        public static int useButton = 1;          // mouse button that works like E: 1 = right, -1 = none
        public static bool scrollCrouch = true;   // the scroll wheel crouches / stands up
        public static bool clickUses = true;      // a LEFT click on something the player looks at also uses it (Act 1 and 2)
        static bool crouchLatch;
        static int latchFrame = -1;

        // a robot can hold the keys instead of the player (the self test walks the whole way out of the school with it)
        public static bool robot;
        public static Vector2 robotMove;
        public static bool robotUse, robotCrouch;
        public static int robotUseFrame = -1;

        // each game mode picks its own mouse buttons
        public static void SetScheme(int walk, int use, bool scrollToCrouch)
        {
            walkButton = walk;
            useButton = use;
            scrollCrouch = scrollToCrouch;
            clickUses = use >= 0;
            crouchLatch = false;
        }

        public static Vector2 Move()
        {
            if (robot) return Vector2.ClampMagnitude(robotMove, 1f);
            if (QRPlayer.vr) return Vector2.ClampMagnitude(vrMove, 1f);       // W A S D move the simulated headset instead
            Vector2 v = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
            }
#else
            v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
            if (walkButton >= 0 && MouseHeld(walkButton)) v.y += 1f;
            return Vector2.ClampMagnitude(v, 1f);
        }

        // mouse movement this frame, already scaled to "degrees"
        public static Vector2 Look()
        {
            if (robot) return Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            return m != null ? m.delta.ReadValue() * 0.1f : Vector2.zero;
#else
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 2f;
#endif
        }

        public static bool Crouch()
        {
            if (scrollCrouch && latchFrame != Time.frameCount)
            {
                latchFrame = Time.frameCount;
                float s = Scroll();
                if (s < -0.01f) crouchLatch = true;
                else if (s > 0.01f) crouchLatch = false;
            }
            if (robot) return robotCrouch;
            return CrouchKey() || (scrollCrouch && crouchLatch);
        }

        public static bool InteractDown() { return (robot && robotUseFrame == Time.frameCount) || UseKeyDown() || (useButton >= 0 && MouseDown(useButton)); }
        public static bool InteractHeld() { return (robot && robotUse) || UseKeyHeld() || (useButton >= 0 && MouseHeld(useButton)); }
        public static bool Click() { return !robot && MouseDown(0); }

#if ENABLE_INPUT_SYSTEM
        static readonly Key[] digitKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        static readonly Key[] padKeys = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };
        static readonly Key[] fnKeys = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6 };

        static bool Held(Key key) { var k = Keyboard.current; return k != null && k[key].isPressed; }
        static bool Down(Key key) { var k = Keyboard.current; return k != null && k[key].wasPressedThisFrame; }
        public static bool Run() { return Held(Key.LeftShift) || Held(Key.RightShift); }
        static bool CrouchKey() { return Held(Key.C) || Held(Key.LeftCtrl); }
        static bool UseKeyDown() { return Down(Key.E); }
        static bool UseKeyHeld() { return Held(Key.E); }
        public static bool PauseDown() { return Down(Key.Escape) || VRDown(vrPauseFrame); }
        public static bool RestartDown() { return Down(Key.R) || VRDown(vrSubmitFrame); }
        public static bool JumpDown() { return Down(Key.Space); }
        public static bool SubmitDown() { return Down(Key.Enter) || Down(Key.NumpadEnter) || VRDown(vrSubmitFrame); }

        public static bool MouseHeld(int button)
        {
            var m = Mouse.current;
            if (m == null) return false;
            if (button == 0) return m.leftButton.isPressed;
            if (button == 1) return m.rightButton.isPressed;
            return m.middleButton.isPressed;
        }

        public static bool MouseDown(int button)
        {
            var m = Mouse.current;
            if (m == null) return false;
            if (button == 0) return m.leftButton.wasPressedThisFrame;
            if (button == 1) return m.rightButton.wasPressedThisFrame;
            return m.middleButton.wasPressedThisFrame;
        }

        public static float Scroll() { var m = Mouse.current; return m != null ? m.scroll.ReadValue().y : 0f; }
        public static Vector2 MousePos() { var m = Mouse.current; return m != null ? m.position.ReadValue() : Vector2.zero; }

        // 1..9 when a number key was pressed this frame, else 0
        public static int NumberDown()
        {
            var k = Keyboard.current;
            if (k == null) return 0;
            for (int i = 0; i < digitKeys.Length; i++)
                if (k[digitKeys[i]].wasPressedThisFrame || k[padKeys[i]].wasPressedThisFrame) return i + 1;
            return 0;
        }

        // 1..6 when F1..F6 was pressed this frame, else 0
        public static int FnDown()
        {
            var k = Keyboard.current;
            if (k == null) return 0;
            for (int i = 0; i < fnKeys.Length; i++)
                if (k[fnKeys[i]].wasPressedThisFrame) return i + 1;
            return 0;
        }
#else
        public static bool Run() { return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); }
        static bool CrouchKey() { return Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl); }
        static bool UseKeyDown() { return Input.GetKeyDown(KeyCode.E); }
        static bool UseKeyHeld() { return Input.GetKey(KeyCode.E); }
        public static bool PauseDown() { return Input.GetKeyDown(KeyCode.Escape) || VRDown(vrPauseFrame); }
        public static bool RestartDown() { return Input.GetKeyDown(KeyCode.R) || VRDown(vrSubmitFrame); }
        public static bool JumpDown() { return Input.GetKeyDown(KeyCode.Space); }
        public static bool SubmitDown() { return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || VRDown(vrSubmitFrame); }
        public static bool MouseHeld(int button) { return Input.GetMouseButton(button); }
        public static bool MouseDown(int button) { return Input.GetMouseButtonDown(button); }
        public static float Scroll() { return Input.mouseScrollDelta.y; }
        public static Vector2 MousePos() { Vector3 p = Input.mousePosition; return new Vector2(p.x, p.y); }

        public static int NumberDown()
        {
            for (int i = 0; i < 9; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) return i + 1;
            return 0;
        }

        public static int FnDown()
        {
            for (int i = 0; i < 6; i++)
                if (Input.GetKeyDown(KeyCode.F1 + i)) return i + 1;
            return 0;
        }
#endif
    }
}
