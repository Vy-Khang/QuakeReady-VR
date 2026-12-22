using UnityEngine;
using UnityEngine.UI;

namespace QuakeReady
{
    // The screen overlay: hearts, 05:00 timer, goal, hints, the red earthquake banner, messages and the result board
    public class QRHud : MonoBehaviour
    {
        public static QRHud Instance { get; private set; }

        public Image[] hearts;
        public Text timer, goal, hint, prompt, banner, toast, resultText;
        public GameObject hintRoot, promptRoot, bannerRoot, toastRoot, resultRoot, pauseRoot;
        public Image redFlash;

        float toastUntil, flash;

        void Awake() { Instance = this; }

        public void SetHearts(int n)
        {
            for (int i = 0; i < hearts.Length; i++)
                if (hearts[i] != null) hearts[i].color = i < n ? Color.white : new Color(0.25f, 0.25f, 0.28f, 0.6f);
        }

        public void SetTime(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            if (timer != null)
            {
                timer.text = string.Format("{0:00}:{1:00}", s / 60, s % 60);
                timer.color = s <= 30 ? new Color(1f, 0.4f, 0.35f) : Color.white;
            }
        }

        public void SetGoal(string s) { s = QRPlayer.VRText(s); if (goal != null) goal.text = string.IsNullOrEmpty(s) ? "" : "Goal: " + s; }

        public void SetHint(string s)
        {
            s = QRPlayer.VRText(s);
            if (hint != null) hint.text = s ?? "";
            if (hintRoot != null) hintRoot.SetActive(!string.IsNullOrEmpty(s));
        }

        public void SetPrompt(string s)
        {
            s = QRPlayer.VRText(s);
            if (prompt != null) prompt.text = s ?? "";
            if (promptRoot != null) promptRoot.SetActive(!string.IsNullOrEmpty(s));
        }

        public void SetBanner(string s)
        {
            s = QRPlayer.VRText(s);
            if (banner != null) banner.text = s ?? "";
            if (bannerRoot != null) bannerRoot.SetActive(!string.IsNullOrEmpty(s));
        }

        public void Toast(string s, Color c, float seconds = 2.5f)
        {
            s = QRPlayer.VRText(s);
            if (toast != null) { toast.text = s; toast.color = c; }
            if (toastRoot != null) toastRoot.SetActive(true);
            toastUntil = Time.unscaledTime + seconds;
        }

        public void RedFlash() { flash = 0.45f; }

        public void ShowResult(string s)
        {
            s = QRPlayer.VRText(s);
            if (resultText != null) resultText.text = s;
            if (resultRoot != null) resultRoot.SetActive(true);
        }

        public void ShowPause(bool on) { if (pauseRoot != null) pauseRoot.SetActive(on); }

        void Update()
        {
            if (toastRoot != null && toastRoot.activeSelf && Time.unscaledTime > toastUntil) toastRoot.SetActive(false);
            if (redFlash != null)
            {
                flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime * 0.6f);
                redFlash.color = new Color(0.85f, 0.05f, 0.05f, flash);
                redFlash.enabled = flash > 0.001f;
            }
        }
    }
}
