using System.Collections.Generic;
using UnityEngine;

namespace QuakeReady
{
    // Main menu: Story mode (Act 1 -> 2 -> 3) or jump straight into one game. Click a button or press its number.
    public class QRMenu : MonoBehaviour
    {
        readonly List<QRButton> buttons = new List<QRButton>();
        readonly List<string> scenes = new List<string>();

        void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Canvas canvas = QRUi.MakeCanvas("Menu_Canvas", 10);
            Transform c = canvas.transform;
            QRUi.FullScreen("Background", c, new Color(0.05f, 0.07f, 0.1f, 1f));
            QRUi.Panel("Stripe", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(1920f, 6f), new Color(0.93f, 0.52f, 0.14f));
            QRUi.TextBox("Title", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1600f, 110f),
                "QUAKEREADY", 96, Color.white, TextAnchor.MiddleCenter, true);
            QRUi.TextBox("Subtitle", c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(1600f, 60f),
                "Earthquake drill  ·  Shelter survival  ·  Another world", 34, new Color(1f, 0.85f, 0.45f), TextAnchor.MiddleCenter, false);

            Add(c, "1   STORY MODE  -  start in the classroom", QRFlow.Escape,
                "Act 1: escape the school in 10:00. Fail and the story goes on in the shelter (Act 2) or in another world (Act 3).");
            Add(c, "2   ACT 2  -  180 seconds to the shelter", QRFlow.Shelter,
                "Grab water, food and tools, rescue people, get underground before the building falls. Then survive until rescue.");
            Add(c, "3   ACT 3  -  Another world (mage)", QRFlow.Isekai,
                "Seven spells, a meadow to play in, then the Gate of Trials: slimes, the Quake Shards and the Quake Titan.");

            QRUi.TextBox("Footer", c, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1800f, 50f),
                "Yuan Ze University 元智大學  ·  IN309  ·  Group 17  ·  Click a button or press 1-3   ·   In any game: F1 menu, F2 Act 1, F3 Act 2, F4 Act 3",
                24, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleCenter, false);
        }

        void Add(Transform c, string title, string scene, string info)
        {
            int i = scenes.Count;
            float y = -300f - i * 165f;
            bool ready = QRFlow.CanLoad(scene);
            QRButton b = QRUi.Button(buttons, "Button_" + (i + 1), c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1100f, 84f),
                ready ? title : title + "   (not built yet)", 34, () => QRStart(scene));
            b.enabled = ready;
            QRUi.TextBox("Info_" + (i + 1), c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 90f), new Vector2(1500f, 60f),
                info, 24, new Color(1f, 1f, 1f, 0.7f), TextAnchor.UpperCenter, false);
            scenes.Add(scene);
        }

        void QRStart(string scene)
        {
            if (scene == QRFlow.Escape) { QRGame.skipTutorial = false; QRFlow.loops = 0; }
            if (scene == QRFlow.Shelter) QRFlow.failReason = null;
            QRFlow.Load(scene);
        }

        void Update()
        {
            QRFlow.Hotkeys();
            if (QRUi.UpdateButtons(buttons)) return;
            int n = QRInput.NumberDown();
            if (n >= 1 && n <= scenes.Count && QRFlow.CanLoad(scenes[n - 1])) QRStart(scenes[n - 1]);
        }
    }
}
