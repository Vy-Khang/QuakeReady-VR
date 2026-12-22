using UnityEngine;

namespace QuakeReady
{
    // Simple characters: classmates hide under their desks, then everybody goes to the sports field
    public class QRNPC : MonoBehaviour
    {
        public enum Role { Teacher, Classmate, Officer }
        public Role role;
        public Vector3 coverPos;
        public Vector3 fieldPos;
        public Vector3 fieldLook;
        public TextMesh label;

        public void OnQuake()
        {
            if (role == Role.Officer) return;
            transform.position = coverPos;
            transform.localScale = new Vector3(1f, 0.5f, 1f);
            if (label != null && role == Role.Teacher) label.text = "Mr. Lin: Get under the desks!";
        }

        public void OnEvacuate()
        {
            if (role == Role.Officer) return;
            transform.localScale = Vector3.one;
            transform.position = fieldPos;
            Vector3 d = fieldLook - fieldPos;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
            if (label != null && role == Role.Teacher) label.text = "Mr. Lin";
        }

        public void OnDone()
        {
            if (label != null && role == Role.Officer) label.text = "Officer: Everyone is safe. Well done!";
        }
    }
}
