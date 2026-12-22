using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace QuakeReady
{
    // In a headset a screen overlay is not seen. The HUD (hearts, timer, goal, hints, banner, result board) becomes a
    // panel in the world 1.5 m in front of the eyes. It follows the head when the player walks and turns after it a
    // little late (a panel glued to the face makes people sick), and it is drawn over the walls so it never hides in one.
    public class QRVRHud : MonoBehaviour
    {
        public float distance = 1.5f;
        public float scale = 0.0012f;       // big enough to read in a headset (the HUD is made narrower for VR)
        public Vector2 size = new Vector2(1300f, 900f);
        public float drop = 0.15f;          // a little below the eyes
        public float lag = 20f;             // degrees the head can turn before the panel follows

        Transform head;
        float yaw;
        bool turning, placed;

        void Start()
        {
            if (!QRPlayer.vr || QRVRRig.Instance == null) { enabled = false; return; }
            head = QRVRRig.Instance.head;
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = head != null ? head.GetComponent<Camera>() : null;
            var scaler = GetComponent<CanvasScaler>();
            if (scaler != null) scaler.dynamicPixelsPerUnit = 2.5f;          // sharper letters
            var rt = (RectTransform)transform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;                                               // the corner panels come closer to the middle
            foreach (RectTransform r in GetComponentsInChildren<RectTransform>(true))
                if (r.parent == transform && r.sizeDelta.x > size.x - 40f) r.sizeDelta = new Vector2(size.x - 60f, r.sizeDelta.y);
            rt.localScale = Vector3.one * scale;

            Transform cross = transform.Find("Crosshair");
            if (cross != null) cross.gameObject.SetActive(false);              // the hands and rays point now
            var flash = transform.Find("Red_Flash") as RectTransform;
            if (flash != null) { flash.offsetMin = new Vector2(-2600f, -2000f); flash.offsetMax = new Vector2(2600f, 2000f); }

            // drawn on top of everything (a world panel would go into the wall of a narrow corridor)
            var m = new Material(Shader.Find("UI/Default"));
            m.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            m.renderQueue = 4000;
            foreach (Graphic g in GetComponentsInChildren<Graphic>(true)) g.material = m;
        }

        void LateUpdate()
        {
            if (head == null) return;
            float headYaw = head.eulerAngles.y;
            if (!placed) { yaw = headYaw; placed = true; }
            float diff = Mathf.DeltaAngle(yaw, headYaw);
            if (Mathf.Abs(diff) > lag) turning = true;
            if (turning)
            {
                yaw = Mathf.MoveTowardsAngle(yaw, headYaw, Mathf.Max(60f, Mathf.Abs(diff) * 4f) * Time.unscaledDeltaTime);
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, headYaw)) < 2f) turning = false;
            }
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 pos = head.position + dir * distance + Vector3.down * drop;
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - head.position));
        }
    }
}
