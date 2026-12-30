using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Menu
{
    [DisallowMultipleComponent]
    public sealed class MenuSitPose : MonoBehaviour
    {
        private Transform chest, head;
        private Quaternion chestRest, headRest;

        private void Awake()
        {
            var idle = GetComponentInChildren<Animation>();
            if (!idle) { enabled = false; return; }
            idle.Stop();
            idle.enabled = false;

            var bones = new Dictionary<string, Transform>();
            foreach (Transform bone in idle.GetComponentsInChildren<Transform>(true))
                bones[bone.name.Replace("mixamorig:", "")] = bone;

            // The pelvis pivot sits above the hip joints, not on the seat fabric.
            bones["Hips"].position = transform.TransformPoint(0f, .646f, -.032f);
            SeatSide(bones, "Left", -1f);
            SeatSide(bones, "Right", 1f);
            chest = bones["Spine2"];
            head = bones["Head"];
            chestRest = chest.localRotation;
            headRest = head.localRotation;
        }

        private void SeatSide(Dictionary<string, Transform> bones, string side, float sign)
        {
            Transform Bone(string part) => bones[side + part];
            var thigh = Bone("UpLeg");
            var shin = Bone("Leg");
            var boot = Bone("Foot");
            var toe = transform.InverseTransformDirection(Bone("ToeBase").position - boot.position);
            var bootRotation = Quaternion.AngleAxis(sign * 13f - Mathf.Atan2(toe.x, toe.z) * Mathf.Rad2Deg, transform.up) * boot.rotation;

            var hip = transform.InverseTransformPoint(thigh.position);
            float kneeX = sign * .204f;
            float step = sign < 0f ? .092f : -.056f;
            float kneeY = .109f + RemainingLength(shin, boot, .022f, step);
            float kneeZ = hip.z + RemainingLength(thigh, shin, kneeX - hip.x, kneeY - hip.y);
            Aim(thigh, shin, new Vector3(kneeX, kneeY, kneeZ) - hip);
            Aim(shin, boot, new Vector3(sign * .022f, .109f - kneeY, step));
            boot.rotation = bootRotation;

            var arm = Bone("Arm");
            var forearm = Bone("ForeArm");
            var hand = Bone("Hand");
            Aim(Bone("Shoulder"), arm, new Vector3(sign * .112f, -.08f, .044f));
            var shoulder = transform.InverseTransformPoint(arm.position);
            float dx = sign * .305f - shoulder.x;
            float dz = -.087f - shoulder.z;
            Aim(arm, forearm, new Vector3(dx, -RemainingLength(arm, forearm, dx, dz), dz));
            float drop = .727f - transform.InverseTransformPoint(forearm.position).y;
            float inward = -sign * .012f;
            Aim(forearm, hand, new Vector3(inward, drop, RemainingLength(forearm, hand, inward, drop)));

            // Roll the forearm, not just the wrist, so each palm faces its armrest.
            var axis = hand.position - forearm.position;
            var across = Bone("HandIndex1").position - Bone("HandPinky1").position;
            var thumbSide = transform.TransformDirection(-sign, .45f, 0f);
            float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(across, axis), Vector3.ProjectOnPlane(thumbSide, axis), axis);
            forearm.rotation = Quaternion.AngleAxis(roll, axis) * forearm.rotation;
            Aim(hand, Bone("HandMiddle1"), new Vector3(-sign * .22f, -.46f, 1f));
            var curl = Quaternion.AngleAxis(16f, transform.right);
            foreach (string finger in new[] { "Index", "Middle", "Ring", "Pinky" })
            {
                var knuckle = Bone("Hand" + finger + "1");
                knuckle.rotation = curl * knuckle.rotation;
            }
        }

        private static float RemainingLength(Transform a, Transform b, float u, float v) =>
            Mathf.Sqrt(Mathf.Max(0f, (a.position - b.position).sqrMagnitude - u * u - v * v));

        private void Aim(Transform joint, Transform end, Vector3 direction)
        {
            joint.rotation = Quaternion.FromToRotation(end.position - joint.position, transform.TransformDirection(direction)) * joint.rotation;
        }

        private void LateUpdate()
        {
            float t = Time.unscaledTime;
            chest.localRotation = chestRest * Quaternion.AngleAxis(.55f * Mathf.Sin(t * 1.45f), Vector3.right);
            head.localRotation = headRest * Quaternion.Euler(3f + 1.6f * Mathf.Sin(t * .43f), 4f * Mathf.Sin(t * .32f), 0f);
        }
    }
}
