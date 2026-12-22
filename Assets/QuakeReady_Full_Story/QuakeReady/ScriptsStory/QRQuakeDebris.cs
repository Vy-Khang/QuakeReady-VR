using System.Collections;
using UnityEngine;

namespace QuakeReady
{
    // What the earthquake breaks inside the school (the builder makes it all under 'hidden': heaps of broken
    // concrete, holes in the ceiling with hanging panels and cables, cracks, fallen plaster, puddles).
    // Act 1: nothing is broken at the start; when the shaking starts the damage appears piece by piece.
    public class QRQuakeDebris : MonoBehaviour
    {
        public GameObject hidden;          // everything that breaks
        public float spread = 14f;         // seconds from the first crack to the last heap

        bool started;

        void Start()
        {
            if (hidden == null) return;
            hidden.SetActive(true);
            foreach (Transform child in hidden.transform) child.gameObject.SetActive(false);
        }

        void Update()
        {
            if (started || hidden == null) return;
            QRGame g = QRGame.Instance;
            if (g == null) return;
            if (g.phase == QRGame.Phase.Quake) { started = true; StartCoroutine(Reveal(spread)); }
            else if (g.phase == QRGame.Phase.Evacuate || g.phase == QRGame.Phase.Done) ShowAll();
        }

        // everything at once (also used by the self test)
        public void ShowAll()
        {
            started = true;
            StopAllCoroutines();
            if (hidden == null) return;
            foreach (Transform child in hidden.transform) child.gameObject.SetActive(true);
        }

        IEnumerator Reveal(float seconds)
        {
            int n = hidden.transform.childCount;
            for (int i = 0; i < n; i++)
            {
                hidden.transform.GetChild(i).gameObject.SetActive(true);
                yield return new WaitForSeconds(seconds / Mathf.Max(1, n) * Random.Range(0.5f, 1.5f));
            }
        }
    }
}
