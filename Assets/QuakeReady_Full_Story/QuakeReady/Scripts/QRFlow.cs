using UnityEngine;
using UnityEngine.SceneManagement;

namespace QuakeReady
{
    // The story joins three games:
    //   Act 1  QuakeReady           escape the school (10:00)
    //   Act 2  QuakeReady_Shelter   lose Act 1 -> 3:00 to bring supplies and people to the shelter, then survive
    //   Act 3  QuakeReady_Isekai    not in the shelter in time -> reborn as a mage in another world
    // F1 menu, F2 Act 1, F3 Act 2, F4 Act 3. (The 360 version is its own project now: QuakeReady360.)
    public static class QRFlow
    {
        public const string Menu = "QuakeReady_Menu";
        public const string EscapePC = "QuakeReady";
        public const string EscapeVR = "QuakeReady_VR";
        public static string Escape { get { return CanLoad(EscapeVR) ? EscapeVR : EscapePC; } }   // Act 1: the VR version when it is built
        public const string Shelter = "QuakeReady_Shelter";
        public const string Isekai = "QuakeReady_Isekai";
        public const string Tour = "QuakeReady360";

        public static string failReason;    // why Act 1 was lost (shown at the start of Act 2)
        public static int loops;            // how many times the player came back from the other world

        public static bool CanLoad(string scene) { return Application.CanStreamedLevelBeLoaded(scene); }

        public static bool Load(string scene)
        {
            if (!CanLoad(scene))
            {
                Debug.LogWarning("[QuakeReady] Scene '" + scene + "' is not in the Build Settings. Use Tools > QuakeReady > Build Full Game first.");
                return false;
            }
            Time.timeScale = 1f;
            QRPlayer.extraShake = 0f;
            SceneManager.LoadScene(scene);
            return true;
        }

        // The 3D escape and the 360 lesson show the same building: which 360 room belongs to the place where the player stands?
        // (null = the classroom on the 10th floor, the beginning of the lesson)
        static string Station()
        {
            if (SceneManager.GetActiveScene().name != Escape || QRPlayer.Instance == null) return null;
            Vector3 p = QRPlayer.Instance.transform.position;
            int floor = Mathf.Clamp(10 + Mathf.RoundToInt((p.y - 0.05f) / 3f), 1, 10);     // every floor is 3 m high, the 10th is at y = 0
            if (floor >= 10) return null;
            if (floor == 1 && p.x > 16.4f) return p.x > 22.5f ? "Assembly" : "Field";      // outside the door of the last stairs
            return "F" + floor;
        }

        public static void Hotkeys()
        {
            int f = QRInput.FnDown();
            if (f == 0) return;
            if (f == 1) Load(Menu);
            else if (f == 2) { QRGame.skipTutorial = false; Load(Escape); }
            else if (f == 3) { failReason = null; Load(Shelter); }
            else if (f == 4) Load(Isekai);
        }
    }
}
