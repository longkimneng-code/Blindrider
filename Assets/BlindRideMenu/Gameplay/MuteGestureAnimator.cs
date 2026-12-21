using BlindRide.Menu;
using UnityEngine;

namespace BlindRide.Gameplay
{
    public sealed class MuteGestureAnimator : MonoBehaviour
    {
        public Transform basis;
        public Transform leftUpper, leftLower, leftHand;
        public Transform rightUpper, rightLower, rightHand;

        private Transform[] bones;
        private Quaternion[] rest, target;
        public RideGesture CurrentGesture { get; private set; }

        private void Awake()
        {
            bones = new[] { leftUpper, leftLower, leftHand, rightUpper, rightLower, rightHand };
            rest = new Quaternion[bones.Length];
            target = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null) target[i] = rest[i] = bones[i].localRotation;
        }

        public void SetGesture(RideGesture gesture)
        {
            if (bones == null || CurrentGesture == gesture) return;
            CurrentGesture = gesture;
            var previous = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) return;
                previous[i] = bones[i].localRotation;
                bones[i].localRotation = rest[i];
            }

            // Each sign is a distinct pose of the existing humanoid skeleton.
            switch (gesture)
            {
                case RideGesture.Left:
                    Arm(leftUpper, leftLower, leftHand, new Vector3(-.9f,.18f,.35f), new Vector3(-.9f,.1f,.35f));
                    break;
                case RideGesture.Right:
                    Arm(rightUpper, rightLower, rightHand, new Vector3(.9f,.18f,.35f), new Vector3(.9f,.1f,.35f));
                    break;
                case RideGesture.Straight:
                    Arm(rightUpper, rightLower, rightHand, new Vector3(.28f,.35f,.8f), new Vector3(0,.22f,1));
                    break;
                case RideGesture.Stop:
                    Arm(leftUpper,leftLower,leftHand,new Vector3(-.45f,.1f,.75f),new Vector3(0,.95f,.2f));
                    Arm(rightUpper,rightLower,rightHand,new Vector3(.45f,.1f,.75f),new Vector3(0,.95f,.2f));
                    break;
                case RideGesture.Reverse:
                    Arm(rightUpper,rightLower,rightHand,new Vector3(.65f,.15f,.4f),new Vector3(.2f,.7f,-.65f));
                    break;
                case RideGesture.Park:
                    Arm(leftUpper,leftLower,leftHand,new Vector3(-.4f,.15f,.7f),new Vector3(.65f,.75f,.05f));
                    Arm(rightUpper,rightLower,rightHand,new Vector3(.4f,.15f,.7f),new Vector3(-.65f,.75f,.05f));
                    break;
            }

            for (int i = 0; i < bones.Length; i++)
            {
                target[i] = bones[i].localRotation;
                bones[i].localRotation = previous[i];
            }
        }

        private void Arm(Transform upper, Transform lower, Transform hand, Vector3 upperDirection, Vector3 lowerDirection)
        {
            Transform reference = basis != null ? basis : transform;
            Aim(upper,lower,reference.rotation * upperDirection);
            Aim(lower,hand,reference.rotation * lowerDirection);
            // Make the fingers point in the same direction as the forearm.
            Transform finger = hand.GetComponentInChildren<Transform>();
            foreach (Transform child in hand)
                if (child.name.EndsWith("HandIndex1")) { finger = child; break; }
            if (finger != hand) Aim(hand,finger,reference.rotation * lowerDirection);
        }

        private static void Aim(Transform joint, Transform child, Vector3 direction)
        {
            Vector3 current = child.position - joint.position;
            if (current.sqrMagnitude > .00001f && direction.sqrMagnitude > .00001f)
                joint.rotation = Quaternion.FromToRotation(current, direction) * joint.rotation;
        }

        private void LateUpdate()
        {
            if (bones == null) return;
            float blend = 1f - Mathf.Exp(-12f * Time.deltaTime);
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null) bones[i].localRotation = Quaternion.Slerp(bones[i].localRotation,target[i],blend);
        }
    }
}
