using UnityEngine;

namespace QuakeReady
{
    // On a person that uses a Mixamo model: tells the Animator how fast the person is moving (parameter "Speed")
    public class QRModelAnim : MonoBehaviour
    {
        public Animator animator;
        public Transform model;                 // the Mixamo character (a child of the block body)
        public Vector3 fit = Vector3.one;       // its size when the block body is not squashed
        Vector3 last;
        float speed, cover;
        bool hasSpeed, hasCover;

        void Start()
        {
            last = transform.position;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null)
                foreach (AnimatorControllerParameter p in animator.parameters)
                {
                    if (p.name == "Speed" && p.type == AnimatorControllerParameterType.Float) hasSpeed = true;
                    if (p.name == "Cover" && p.type == AnimatorControllerParameterType.Bool) hasCover = true;
                }
            if (animator != null && animator.GetComponent<QRCoverPose>() == null) animator.gameObject.AddComponent<QRCoverPose>().owner = this;
        }

        // how much the person is taking cover (0-1): for the hands over the head (QRCoverPose)
        public float Cover { get { return cover; } }

        // the block body is squashed while somebody sits or hides: the character keeps its natural size and crouches instead
        void LateUpdate()
        {
            if (model == null || model.parent == null) return;
            Vector3 squash = model.parent.localScale;
            bool low = squash.y < 0.8f;
            cover = Mathf.MoveTowards(cover, low ? 1f : 0f, Time.deltaTime * 3f);
            if (animator != null && hasCover) animator.SetBool("Cover", low);
            model.localScale = new Vector3(fit.x / Mathf.Max(0.05f, squash.x), fit.y / Mathf.Max(0.05f, squash.y), fit.z / Mathf.Max(0.05f, squash.z));
        }

        void Update()
        {
            if (animator == null || !hasSpeed || Time.deltaTime <= 0f) return;
            Vector3 d = transform.position - last;
            d.y = 0f;
            last = transform.position;
            speed = Mathf.Lerp(speed, d.magnitude / Time.deltaTime, 10f * Time.deltaTime);
            animator.SetFloat("Speed", speed);
        }
    }

    // On the Mixamo character itself (next to its Animator): while the person takes cover, both hands go over the head.
    // (Drop, Cover, Hold On: protect your head and neck.) Needs "IK Pass" on the layer of the controller.
    public class QRCoverPose : MonoBehaviour
    {
        public QRModelAnim owner;
        Animator anim;

        void Awake() { anim = GetComponent<Animator>(); }

        void OnAnimatorIK(int layer)
        {
            if (anim == null || owner == null || !anim.isHuman) return;
            float w = owner.Cover;
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, w);
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, w);
            anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, w * 0.8f);
            anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, w * 0.8f);
            if (w <= 0.001f) return;
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head == null) return;
            // behind the top of the head, a hand on each side; the elbows point forward and out
            Vector3 up = Vector3.up, fwd = transform.forward, right = transform.right;
            Vector3 top = head.position + up * 0.13f - fwd * 0.05f;
            anim.SetIKPosition(AvatarIKGoal.LeftHand, top - right * 0.07f);
            anim.SetIKPosition(AvatarIKGoal.RightHand, top + right * 0.07f);
            anim.SetIKHintPosition(AvatarIKHint.LeftElbow, head.position - right * 0.3f + fwd * 0.25f - up * 0.05f);
            anim.SetIKHintPosition(AvatarIKHint.RightElbow, head.position + right * 0.3f + fwd * 0.25f - up * 0.05f);
            // the head goes down
            anim.SetLookAtWeight(w * 0.6f, 0.3f, 1f, 0f, 0.5f);
            anim.SetLookAtPosition(head.position + fwd * 0.6f - up * 0.7f);
        }
    }
}
