using UnityEngine;

namespace ProjectTest.Mobile
{
    // Works on the real Idle skeleton after clip sampling and before equipment
    // IK (300), so aiming and two-handed grips use the submerged torso.
    [DisallowMultipleComponent, DefaultExecutionOrder(290)]
    public sealed class PlayerWaterPose : MonoBehaviour
    {
        private MobilePlayerController motor;
        private Transform hips, spine, neck;
        private readonly Transform[] limbs = new Transform[10];
        private float blend, phase;

        private void Awake() => motor = GetComponent<MobilePlayerController>();

        private bool Bind()
        {
            Component animation = motor.VisualRoot.GetComponentInChildren<Animator>();
            if(!animation)animation=motor.VisualRoot.GetComponentInChildren<Animation>();
            if (!animation) return false;
            hips = animation.transform.Find("mixamorig:Hips");
            if (!hips) return false;
            spine = hips.Find("mixamorig:Spine");
            var chest = spine ? spine.Find("mixamorig:Spine1/mixamorig:Spine2") : null;
            if (chest) neck = chest.Find("mixamorig:Neck");
            for (int i = 0; i < 2; ++i)
            {
                int j = i * 5;
                string side = i == 0 ? "mixamorig:Left" : "mixamorig:Right";
                limbs[j] = hips.Find(side + "UpLeg");
                if (limbs[j]) limbs[j+1] = limbs[j].Find(side + "Leg");
                if (limbs[j+1]) limbs[j+2] = limbs[j+1].Find(side + "Foot");
                if (chest) limbs[j+3] = chest.Find(side + "Shoulder/" + side + "Arm");
                if (limbs[j+3]) limbs[j+4] = limbs[j+3].Find(side + "ForeArm");
            }
            return true;
        }

        private void LateUpdate()
        {
            if (!motor || motor.IsDying || !motor.isActiveAndEnabled || motor.RideInput != null)
            {
                blend = 0;
                return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            blend = Mathf.MoveTowards(blend, motor.Swimming ? 1 : 0, dt * 4f);
            if (blend <= 0 || (!hips && !Bind())) return;
            float pace = Mathf.Clamp01(motor.PlanarSpeed / 1.7f);
            phase = Mathf.Repeat(phase + dt * (4f + 3.5f * pace), Mathf.PI * 2);
            float weight = Mathf.SmoothStep(0, 1, blend);
            var facing = Quaternion.Euler(0, motor.FacingYaw, 0);
            var across = facing * Vector3.right;
            void Bend(Transform bone, float degrees)
            {
                if (bone) bone.rotation = Quaternion.AngleAxis(degrees * weight, across) * bone.rotation;
            }

            // Tread water at rest. Lean into a flutter kick while moving.
            float lean = 8f + 22f * pace;
            Bend(spine, lean);
            Bend(neck, -lean * .87f);
            for (int j = 0; j < limbs.Length; j += 5)
            {
                float swing = Mathf.Sin(phase) * (j == 0 ? 1 : -1);
                float fold = Mathf.Max(0, Mathf.Cos(phase) * (j == 0 ? 1 : -1));
                Bend(limbs[j], -20 + 45 * pace + 19 * swing);
                Bend(limbs[j+1], 15 + fold * 35);
                Bend(limbs[j+2], 18 - fold * 12);
                Bend(limbs[j+3], -58 - lean + 24 * swing);
                Bend(limbs[j+4], -21 - 20 * fold);
            }
        }
    }
}
