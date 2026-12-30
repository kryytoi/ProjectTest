using System.Collections.Generic;
using ProjectTest.Mobile;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    [DefaultExecutionOrder(300)]
    public sealed class PlayerEquipmentView : MonoBehaviour
    {
        internal sealed class Arm
        {
            private static readonly string[] FingerNames = { "Index", "Middle", "Ring", "Pinky" };

            public readonly bool IsRight;
            public readonly Transform Shoulder;
            public readonly Transform Upper;
            public readonly Transform Forearm;
            public readonly Transform Hand;
            public readonly Transform Index1;
            public readonly Transform Middle1;
            public readonly Transform Pinky1;
            private readonly Transform[] fingers = new Transform[12];
            private readonly Transform[] thumb = new Transform[3];

            public bool Valid => Upper != null && Forearm != null && Hand != null;

            public Arm(Dictionary<string, Transform> bones, bool isRight)
            {
                IsRight = isRight;
                string side = isRight ? "Right" : "Left";
                bones.TryGetValue(side + "Shoulder", out Shoulder);
                bones.TryGetValue(side + "Arm", out Upper);
                bones.TryGetValue(side + "ForeArm", out Forearm);
                bones.TryGetValue(side + "Hand", out Hand);
                bones.TryGetValue(side + "HandIndex1", out Index1);
                bones.TryGetValue(side + "HandMiddle1", out Middle1);
                bones.TryGetValue(side + "HandPinky1", out Pinky1);

                for (int f = 0; f < 4; f++)
                {
                    for (int p = 0; p < 3; p++)
                        bones.TryGetValue(side + "Hand" + FingerNames[f] + (p + 1), out fingers[f * 3 + p]);
                }

                for (int p = 0; p < 3; p++)
                    bones.TryGetValue(side + "HandThumb" + (p + 1), out thumb[p]);
            }

            public void SolveIK(Vector3 target, Vector3 poleDir, float weight, float shoulderPull = 0.16f)
            {
                if (!Valid || weight <= 0.001f) return;

                // Subtle clavicle pull prevents over-extension when reaching across the chest.
                if (Shoulder != null && shoulderPull > 0f)
                {
                    Vector3 curShoulderToUpper = Upper.position - Shoulder.position;
                    Vector3 desiredDir = target - Shoulder.position;
                    if (curShoulderToUpper.sqrMagnitude > 1e-5f && desiredDir.sqrMagnitude > 1e-5f)
                    {
                        Quaternion delta = Quaternion.FromToRotation(curShoulderToUpper.normalized, desiredDir.normalized);
                        delta.ToAngleAxis(out float angle, out Vector3 axis);
                        if (angle > 180f) angle -= 360f;
                        float clamped = Mathf.Clamp(angle * shoulderPull * weight, -16f, 16f);
                        if (Mathf.Abs(clamped) > 0.05f && axis.sqrMagnitude > 1e-4f)
                            Shoulder.rotation = Quaternion.AngleAxis(clamped, axis) * Shoulder.rotation;
                    }
                }

                Vector3 a = Upper.position;
                Vector3 b = Forearm.position;
                Vector3 c = Hand.position;
                float l1 = (b - a).magnitude;
                float l2 = (c - b).magnitude;
                if (l1 < 0.01f || l2 < 0.01f) return;

                Vector3 goal = Vector3.Lerp(c, target, Mathf.Clamp01(weight));
                Vector3 toGoal = goal - a;
                float rawDist = toGoal.magnitude;
                if (rawDist < 1e-4f) return;

                Vector3 axisDir = toGoal / rawDist;
                float dist = Mathf.Clamp(rawDist, Mathf.Abs(l1 - l2) + 0.005f, l1 + l2 - 0.002f);
                float run = (dist * dist + l1 * l1 - l2 * l2) / (2f * dist);
                float height = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - run * run));

                Vector3 blendedPole = Vector3.Lerp((b - a).normalized, poleDir.normalized, Mathf.Clamp01(weight));
                Vector3 bend = Vector3.ProjectOnPlane(blendedPole, axisDir);
                if (bend.sqrMagnitude < 1e-5f)
                    bend = Vector3.ProjectOnPlane(b - a, axisDir);
                if (bend.sqrMagnitude < 1e-5f)
                    bend = Vector3.Cross(axisDir, Vector3.up);
                bend.Normalize();

                Vector3 elbowTarget = a + axisDir * run + bend * height;
                Upper.rotation = Quaternion.FromToRotation(b - a, elbowTarget - a) * Upper.rotation;

                Vector3 b2 = Forearm.position;
                Vector3 c2 = Hand.position;
                Vector3 wristTarget = a + axisDir * dist;
                Forearm.rotation = Quaternion.FromToRotation(c2 - b2, wristTarget - b2) * Forearm.rotation;
            }

            public bool TryGetHandFrame(out Vector3 fingerDir, out Vector3 palmNormal)
            {
                fingerDir = Vector3.zero;
                palmNormal = Vector3.zero;
                if (Hand == null) return false;

                Transform tip = Middle1 != null ? Middle1 : Index1;
                if (tip == null) return false;

                Vector3 d = tip.position - Hand.position;
                if (d.sqrMagnitude < 1e-6f) return false;
                fingerDir = d.normalized;

                if (Index1 != null && Pinky1 != null)
                {
                    Vector3 radial = Index1.position - Pinky1.position;
                    if (radial.sqrMagnitude > 1e-6f)
                    {
                        Vector3 p = IsRight ? Vector3.Cross(fingerDir, radial) : Vector3.Cross(radial, fingerDir);
                        if (p.sqrMagnitude > 1e-6f)
                        {
                            palmNormal = p.normalized;
                            return true;
                        }
                    }
                }

                // Fallback palm normal if pinky/index bones are missing.
                Vector3 fallbackUp = Vector3.ProjectOnPlane(Vector3.up, fingerDir);
                palmNormal = fallbackUp.sqrMagnitude > 1e-5f ? -fallbackUp.normalized : Vector3.down;
                return true;
            }

            public void OrientHand(Vector3 targetForward, Vector3 targetPalm, float weight, bool shareRoll = false)
            {
                if (Hand == null || weight <= 0.001f) return;
                if (!TryGetHandFrame(out Vector3 curForward, out Vector3 curPalm)) return;
                if (targetForward.sqrMagnitude < 1e-5f || targetPalm.sqrMagnitude < 1e-5f) return;

                Vector3 tf = targetForward.normalized;
                Vector3 tp = Vector3.ProjectOnPlane(targetPalm, tf);
                if (tp.sqrMagnitude < 1e-5f) return;
                tp.Normalize();

                Vector3 cp = Vector3.ProjectOnPlane(curPalm, curForward);
                if (cp.sqrMagnitude < 1e-5f) return;
                cp.Normalize();

                Quaternion curBasis = Quaternion.LookRotation(curForward, -cp);
                Quaternion targetBasis = Quaternion.LookRotation(tf, -tp);
                Quaternion delta = targetBasis * Quaternion.Inverse(curBasis);
                Quaternion target = Quaternion.Slerp(Hand.rotation, delta * Hand.rotation, Mathf.Clamp01(weight));
                if (shareRoll && Forearm)
                {
                    // Share pronation with the forearm. Rotating about the elbow-wrist
                    // line preserves the IK contact and avoids pinching the wrist skin.
                    Vector3 axis = (Hand.position - Forearm.position).normalized;
                    float along = Vector3.Dot(new Vector3(delta.x,delta.y,delta.z), axis);
                    float twist = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(along, delta.w) * Mathf.Rad2Deg);
                    float roll = Mathf.Clamp(.52f*twist,-79f,79f) * weight;
                    Forearm.rotation = Quaternion.AngleAxis(roll,axis) * Forearm.rotation;
                }
                Hand.rotation = target;
            }

            public void CurlFingers(float amount, float indexOverride = -1f)
            {
                if (Hand == null || amount <= 0.001f) return;
                if (!TryGetHandFrame(out Vector3 fingerDir, out Vector3 palmNormal)) return;

                Vector3 curlAxis = Vector3.Cross(fingerDir, palmNormal);
                if (curlAxis.sqrMagnitude < 1e-5f) return;
                curlAxis.Normalize();

                for (int f = 0; f < 4; f++)
                {
                    float a = (f == 0 && indexOverride >= 0f) ? indexOverride : amount;
                    if (a <= 0.001f) continue;

                    Transform p1 = fingers[f * 3];
                    Transform p2 = fingers[f * 3 + 1];
                    Transform p3 = fingers[f * 3 + 2];
                    if (p1 != null) p1.rotation = Quaternion.AngleAxis(44f * a, curlAxis) * p1.rotation;
                    if (p2 != null) p2.rotation = Quaternion.AngleAxis(60f * a, curlAxis) * p2.rotation;
                    if (p3 != null) p3.rotation = Quaternion.AngleAxis(45f * a, curlAxis) * p3.rotation;
                }

                // Gently wrap the thumb across the grip.
                Vector3 thumbAxis = (IsRight ? 1f : -1f) * fingerDir;
                if (thumb[0] != null) thumb[0].rotation = Quaternion.AngleAxis(24f * amount, thumbAxis) * thumb[0].rotation;
                if (thumb[1] != null) thumb[1].rotation = Quaternion.AngleAxis(32f * amount, thumbAxis) * thumb[1].rotation;
                if (thumb[2] != null) thumb[2].rotation = Quaternion.AngleAxis(26f * amount, thumbAxis) * thumb[2].rotation;
            }

            // The Mixamo wrist-to-knuckle length is ~115 mm vs 87 mm in the chop.
            // Orient segments in the grip frame; never aim joints back through the palm.
            public float GripReach => Middle1 && Hand ? Vector3.Distance(Hand.position,Middle1.position)*.974f : .112f;
            public void Wrap(Vector3 shaft,Vector3 forward,Vector3 inward,float weight,
                Vector3 axisPoint=default,float clearance=0)
            {
                if(!Valid || weight<=.001f)return;
                void Guide(Transform joint,Transform child,Vector3 direction){
                    if(!joint || !child)return;
                    var delta=Quaternion.FromToRotation(child.position-joint.position,direction);
                    joint.rotation=Quaternion.Slerp(Quaternion.identity,delta,weight)*joint.rotation;
                }
                // Guide each segment toward the next contact on the grip.
                Vector3 Around(Transform joint,float x,float y,float gather)
                {
                    var target=axisPoint+clearance*(x*forward+y*inward);
                    return Vector3.ProjectOnPlane(target-joint.position,shaft).normalized+shaft*gather;
                }
                for(int f=0;f<4;f++){
                    var a=fingers[3*f];var b=fingers[3*f+1];var c=fingers[3*f+2];
                    if(!a || !b || !c)continue;
                    float rake=f==3?.31f:f==0?.62f:.38f;
                    float gather=(f-1.5f)*.08f;
                    if(clearance>0){
                        Guide(a,b,Around(a,1.07f,-.19f,gather));
                        Guide(b,c,Around(b,.74f,.85f,0));
                        if(c.childCount>0)Guide(c,c.GetChild(0),Around(c,-.14f,1.03f,0));
                        else c.rotation=Quaternion.AngleAxis(39f,Vector3.Cross(forward,inward))*c.rotation;
                        continue;
                    }
                    Guide(a,b,inward+forward*rake+shaft*gather);
                    Guide(b,c,-forward+inward*.76f);
                    if(c.childCount>0)Guide(c,c.GetChild(0),-forward-inward*.64f);
                }
                if(!thumb[0] || !thumb[1] || !thumb[2])return;
                if(clearance>0){
                    Guide(thumb[0],thumb[1],Around(thumb[0],-1.24f,.23f,.51f));
                    Guide(thumb[1],thumb[2],Around(thumb[1],-.74f,1.08f,-.18f));
                    if(thumb[2].childCount>0)Guide(thumb[2],thumb[2].GetChild(0),forward-inward*.08f-shaft*.45f);
                    return;
                }
                Guide(thumb[0],thumb[1],forward*.55f+inward+shaft*.84f);
                Guide(thumb[1],thumb[2],forward+inward*.70f-shaft*.17f);
                if(thumb[2].childCount>0)Guide(thumb[2],thumb[2].GetChild(0),forward*.82f-shaft+inward*.28f);
            }

            public void GripTool(Vector3 center, Vector3 shaft, Vector3 blade, Vector3 pole, float weight, float clearance=0)
            {
                if (!Valid || weight <= .001f) return;
                // Roll each palm around the handle toward its own elbow. A small
                // wrist deviation puts the short pinky and index on the same cylinder.
                Vector3 forward = Quaternion.AngleAxis(IsRight ? -36f : 48f, shaft) * blade;
                if(clearance>0)
                {
                    var toGrip=Vector3.ProjectOnPlane(center-Upper.position-pole.normalized*.15f,shaft);
                    if(toGrip.sqrMagnitude>.002f)
                        forward=Vector3.RotateTowards(forward,toGrip.normalized,.34f,0);
                }
                Vector3 inward = Vector3.Cross(shaft, forward) * (IsRight ? -1f : 1f);
                Vector3 knuckles = (forward + shaft * .34f).normalized;
                float offset=clearance>0 ? clearance+.004f : .03f;
                SolveIK(center - knuckles * GripReach - inward * offset, pole, weight, .17f);
                OrientHand(knuckles, inward, weight, true);
                Wrap(shaft, forward, inward, weight,PalmCenter(GripReach*.903f,offset),clearance);
            }

            public Vector3 PalmCenter(float forwardOffset = 0.045f, float palmOffset = 0.016f)
            {
                if (Hand == null) return Vector3.zero;
                if (TryGetHandFrame(out Vector3 fingerDir, out Vector3 palmNormal))
                    return Hand.position + fingerDir * forwardOffset + palmNormal * palmOffset;
                return Hand.position;
            }
        }

        private PlayerInventory inventory;
        private MobilePlayerController motor;
        private Animation locomotion;
        private Animator playerMotion;
        private float aimBlend;
        private float aimPitch;
        private Transform muzzle;
        private static readonly (string bone, string child)[] ArmorLimbPairs =
        {
            ("LeftArm", "LeftForeArm"),
            ("RightArm", "RightForeArm"),
            ("LeftForeArm", "LeftHand"),
            ("RightForeArm", "RightHand"),
            ("LeftUpLeg", "LeftLeg"),
            ("RightUpLeg", "RightLeg"),
            ("LeftLeg", "LeftFoot"),
            ("RightLeg", "RightFoot")
        };
        private static readonly string[] ArmorTorsoBones = { "Head", "Spine2", "Spine1", "Spine", "Hips" };

        private Transform visual, hand, chest;
        private readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        private readonly Dictionary<string,float> armorSpan=new Dictionary<string,float>();
        private readonly Dictionary<string, Quaternion> armorBoneOffsets = new Dictionary<string, Quaternion>();
        private readonly List<GameObject> wornHelmet = new List<GameObject>();
        private readonly List<GameObject> wornChest = new List<GameObject>();
        private readonly List<GameObject> wornLegs = new List<GameObject>();
        private GameObject held;
        private string currentWeapon, currentHelmet, currentChest, currentLegs;
        private float swingStarted = -10f, shotAt = -10f, impulse, reloadAt = -10f, reloadDuration = 1f;
        private bool pickStroke, preview;
        private PoseBuffer basePose;
        private void Update() => basePose?.Restore();
        private void OnDisable() { basePose?.Restore(); ReleaseFit(); }
        private Arm right, left;
        private Vector3 grip, support, butt;
        private bool verticalGrip;
        private float compactCarry;

        private Quaternion Facing => Quaternion.Euler(0f, motor ? motor.FacingYaw : (visual ? visual.eulerAngles.y : transform.eulerAngles.y), 0f);
        public static float ImpactTime(bool mining) => mining ? 0.41f : 0.35f;
        public bool Reloading;
        internal Transform HeldWeapon => held && muzzle ? held.transform : null;
        internal bool Sighted { get; set; }

        public Vector3 MuzzlePosition => muzzle != null
            ? muzzle.position
            : transform.position + Vector3.up * (1.3f - (motor ? motor.CrouchDepth : 0f)) + (visual ? visual.forward : transform.forward) * 0.5f;

        public void Bind(PlayerInventory value, Transform model)
        {
            inventory = value;
            motor = GetComponent<MobilePlayerController>();
            BindRig(model);
            inventory.Changed += Refresh;
            Refresh();
        }

        public static void Preview(GameObject avatar, string id)
        {
            var pose = avatar.AddComponent<PlayerEquipmentView>();
            pose.preview = true;
            pose.BindRig(avatar.transform);
            pose.Attach(id);
        }

        internal float npcPitch;
        bool remote,remoteDown,remoteAiming,remoteMounted;
        internal void Partner(Transform model){
            remote=true;preview=true;BindRig(model);basePose=new PoseBuffer(model);
        }
        internal void PartnerGear(PeerPose pose){
            bool changed=false;
            if(pose.weapon!=currentWeapon){Attach(pose.weapon);currentWeapon=pose.weapon;}
            if(pose.helmet!=currentHelmet){EquipArmorPiece(pose.helmet,wornHelmet);currentHelmet=pose.helmet;changed=true;}
            if(pose.chest!=currentChest){EquipArmorPiece(pose.chest,wornChest);currentChest=pose.chest;changed=true;}
            if(pose.legs!=currentLegs){EquipArmorPiece(pose.legs,wornLegs);currentLegs=pose.legs;changed=true;}
            if(changed)UpdateCoverage();
            npcPitch=pose.pitch;
            remoteAiming=pose.Has(32);
            remoteMounted=pose.Has(64)||pose.Has(128);
            if(remoteDown!=pose.Has(4)){remoteDown=pose.Has(4);DeathPose(remoteDown);}
            if(held && held.activeSelf==(remoteMounted||remoteDown))held.SetActive(!remoteDown && !remoteMounted);
        }
        internal void Guard(Transform model,string weapon,string armour){
            preview=true;BindRig(model);basePose=new PoseBuffer(model);
            if(armour!=null){
                EquipArmorPiece(armour+"_helmet",wornHelmet);
                EquipArmorPiece(armour+"_chest",wornChest);
                if(armour=="assault"||armour=="steel")EquipArmorPiece(armour+"_legs",wornLegs);
            }
            if(weapon!=null)Attach(weapon);
        }
        private void BindRig(Transform model)
        {
            visual = model;
            bones.Clear();
            locomotion = visual.GetComponentInChildren<Animation>();
            playerMotion=visual.GetComponentInChildren<Animator>();
            if(playerMotion && !preview)basePose=new PoseBuffer(playerMotion.transform);
            if(locomotion && !preview) {
                locomotion.cullingType=AnimationCullingType.AlwaysAnimate;
                basePose=new PoseBuffer(locomotion.transform);
            }
            foreach (Transform bone in visual.GetComponentsInChildren<Transform>(true))
            {
                string boneName = bone.name.Contains(":") ? bone.name.Substring(bone.name.IndexOf(':') + 1) : bone.name;
                if (!bones.ContainsKey(boneName)) bones.Add(boneName, bone);
            }

            bones.TryGetValue("RightHand", out hand);
            bones.TryGetValue("Spine2", out chest);
            right = new Arm(bones, true);
            left = new Arm(bones, false);
            CaptureArmorOffsets();
        }

        private void CaptureArmorOffsets()
        {
            armorBoneOffsets.Clear();armorSpan.Clear();
            Transform[] all = null;
            Vector3[] savedPos = null;
            Quaternion[] savedRot = null;
            var rigRoot=playerMotion?playerMotion.transform:locomotion?locomotion.transform:null;
            AnimationClip idleClip=locomotion?locomotion.GetClip(PlayerIdleAnimation.StateIdle):playerMotion?Resources.Load<AnimationClip>("Stride/Idle"):null;
            if (idleClip != null)
            {
                all = rigRoot.GetComponentsInChildren<Transform>(true);
                savedPos = new Vector3[all.Length];
                savedRot = new Quaternion[all.Length];
                for (int i = 0; i < all.Length; i++)
                {
                    savedPos[i] = all[i].localPosition;
                    savedRot[i] = all[i].localRotation;
                }
                idleClip.SampleAnimation(rigRoot.gameObject, 0f);
            }

            Quaternion neutral = visual.rotation;
            Vector3 neutralDown = neutral * Vector3.down;
            foreach (string name in ArmorTorsoBones)
            {
                if (bones.TryGetValue(name, out Transform b) && b != null)
                    armorBoneOffsets[name] = Quaternion.Inverse(b.rotation) * neutral;
            }
            foreach (var (boneName, childName) in ArmorLimbPairs)
            {
                if (bones.TryGetValue(boneName, out Transform b) && b != null &&
                    bones.TryGetValue(childName, out Transform c) && c != null)
                {
                    Vector3 delta = c.position - b.position;
                    Quaternion worldRot = delta.sqrMagnitude > 1e-6f
                        ? Quaternion.FromToRotation(neutralDown, delta.normalized) * neutral
                        : neutral;
                    armorBoneOffsets[boneName] = Quaternion.Inverse(b.rotation) * worldRot;
                    armorSpan[boneName]=delta.magnitude/Mathf.Max(.01f,visual.lossyScale.y);
                }
            }

            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    all[i].localPosition = savedPos[i];
                    all[i].localRotation = savedRot[i];
                }
            }
        }

        private void EquipArmorPiece(string itemId, List<GameObject> activeParts)
        {
            for (int i = 0; i < activeParts.Count; i++)
                if (activeParts[i] != null) Destroy(activeParts[i]);
            activeParts.Clear();
            if (string.IsNullOrEmpty(itemId) || visual == null) return;

            string id = ItemCatalog.CanonicalId(itemId);
            GameObject asset = Resources.Load<GameObject>("Survival/Armor/" + id);
            if (asset == null) return;

            Material mat = ItemModelFactory.ArmorMaterial();
            float targetScale = Mathf.Max(0.01f, visual.lossyScale.y);
            int layer = visual.gameObject.layer;

            foreach (MeshFilter mf in asset.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                string key = mf.gameObject.name;
                if (!bones.TryGetValue(key, out Transform bone))
                {
                    key = mf.sharedMesh.name;
                    if (!bones.TryGetValue(key, out bone))
                        continue;
                }

                var part = new GameObject(id + "_" + key) { layer = layer };
                part.transform.SetParent(bone, false);
                part.transform.localPosition = Vector3.zero;
                part.transform.localRotation = armorBoneOffsets.TryGetValue(key, out Quaternion off) ? off : Quaternion.identity;
                float boneScale = Mathf.Max(1e-4f, bone.lossyScale.y);
                // The FBX panels are cut in metres while each Mixamo limb has a
                // calibrated length. Scale along its true axis and overlap the cuff.
                bool leather=id.Contains("leather");
                var trim=Vector3.one;
                Vector3 bias=Vector3.zero;
                if(armorSpan.TryGetValue(key,out float span)){
                    float width,depth,length;
                    if(key.EndsWith("UpLeg")){
                        width=leather?1.066f:1.021f;
                        depth=leather?1.081f:1.027f;
                        length=span/(leather?.435f:.413f);
                        bias.y=leather?.014f:.018f;
                    }else if(key.EndsWith("Leg")){
                        width=leather?1.042f:.987f;depth=leather?1.061f:.988f;
                        length=span/(leather?.477f:.48f);
                        bias.y=.01f;
                    }else if(key.EndsWith("ForeArm")){
                        width=leather?1.03f:.939f;depth=leather?1.03f:.928f;
                        length=span/(leather?.234f:.22f);
                        bias.y=leather?.002f:.012f;
                    }else{
                        width=leather?1.04f:.965f;depth=leather?1.04f:.975f;
                        length=span/(leather?.225f:.207f);
                        bias.y=.007f;
                    }
                    trim=new Vector3(width,Mathf.Clamp(length,.93f,1.18f),depth);
                }else if(key=="Hips"){
                    trim=new Vector3(1.015f,1.10f,1.029f);
                    bias.y=.005f;
                }else if(key=="Spine2"){
                    trim=new Vector3(.993f,1.07f,.994f);
                    bias.y=.01f;
                }else if(key=="Spine" || key=="Spine1"){
                    trim=new Vector3(.99f,1.073f,.993f);
                }
                float scale=targetScale/boneScale;
                part.transform.localPosition=part.transform.localRotation*(bias*scale);
                part.transform.localScale=trim*scale;

                part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var mr = part.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;

                var lod = part.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.016f, new Renderer[] { mr }) });
                lod.RecalculateBounds();
                activeParts.Add(part);
            }
        }

        private void Attach(string id)
        {
            ReleaseFit();
            swingStarted = shotAt = -10f;
            Reloading = false;
            if (held != null) Destroy(held);
            held = id != null ? ItemModelFactory.Build(id, transform) : null;
            muzzle = held ? held.transform.Find("Muzzle") : null;
            if (!held) return;

            verticalGrip = id == "aug" || id == "mp7";
            grip = Anchor("RightGrip", new Vector3(0f, -0.045f, 0f));
            support = Anchor("LeftGrip", verticalGrip ? new Vector3(0f, -0.04f, 0.18f) : new Vector3(0f, 0.004f, 0.28f));
            butt = Anchor("Butt", new Vector3(0f, 0.025f, -0.30f));
        }

        private Vector3 Anchor(string id, Vector3 fallback)
        {
            Transform socket = held.transform.Find(id);
            return socket ? held.transform.InverseTransformPoint(socket.position) : fallback;
        }

        private void Refresh()
        {
            string weapon = inventory.Equipped?.uid;
            if (weapon != currentWeapon)
            {
                Attach(weapon != null ? inventory.Equipped.itemId : null);
                currentWeapon = weapon;
            }

            string helmetId = inventory.Helmet?.itemId;
            if (helmetId != currentHelmet)
            {
                EquipArmorPiece(helmetId, wornHelmet);
                currentHelmet = helmetId;
            }

            string chestId = inventory.Chestplate?.itemId;
            if (chestId != currentChest)
            {
                EquipArmorPiece(chestId, wornChest);
                currentChest = chestId;
            }

            string legsId = inventory.LegArmor?.itemId;
            if (legsId != currentLegs)
            {
                EquipArmorPiece(legsId, wornLegs);
                currentLegs = legsId;
            }

            UpdateCoverage();
        }

        string liningTop,liningBottom;
        void UpdateCoverage()
        {
            if(!visual)return;
            var outfit=visual.GetComponent<ProjectTest.Menu.PlayerOutfit>();
            if(!outfit)return;
            bool top=!string.IsNullOrEmpty(currentChest),lower=!string.IsNullOrEmpty(currentLegs);
            outfit.SetArmorCoverage(top,lower,!string.IsNullOrEmpty(currentHelmet));
            if(liningTop==currentChest && liningBottom==currentLegs)return;
            liningTop=currentChest;liningBottom=currentLegs;
            outfit.SetArmorLining(currentChest,currentLegs);
            if((top==bodyTop && lower==bodyLegs) || !BindBodyMesh())return;
            bodyTop=top;bodyLegs=lower;
            ReleaseFit();
            if(axeFit)Destroy(axeFit);
            if(pickFit)Destroy(pickFit);
            axeFit=null;pickFit=null;
            if(originalSkin && originalSkin!=plainSkin)Destroy(originalSkin);
            originalSkin=outfit.FittedSkin(plainSkin,top,lower);
            gripSkin.sharedMesh=originalSkin;
        }

        public void Swing(bool mining)
        {
            pickStroke = mining;
            swingStarted = Time.time;
        }

        public void BeginReload(float duration)
        {
            Reloading = true;
            reloadAt = Time.time;
            reloadDuration = Mathf.Max(0.1f, duration);
        }

        public void Recoil()
        {
            ItemDefinition item = inventory?.Equipped?.Definition;
            shotAt = Time.time;
            impulse = item?.Ammo == AmmoKind.Gauge12 ? 1.45f : item?.Ammo == AmmoKind.NineMM ? 0.62f : 1f;
        }

        public Vector3 PrepareShot()
        {
            if (visual != null && held != null)
            {
                ItemDefinition item = inventory?.Equipped?.Definition;
                if (item != null && item.Kind == ItemKind.Weapon)
                {
                    if(!preview && motor && (motor.IsDying || motor.Driving))return MuzzlePosition;
                    aimBlend = 1f;
                    basePose?.Restore();
                    basePose?.Capture();
                    PoseWeapon(true);
                    basePose?.Restore();
                }
            }
            return MuzzlePosition;
        }

        private void RotateBone(string boneName, float angle, Vector3 axis)
        {
            if (Mathf.Abs(angle) > 0.001f && bones.TryGetValue(boneName, out Transform bone))
                bone.rotation = Quaternion.AngleAxis(angle, axis) * bone.rotation;
        }

        private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        internal void DeathPose(bool dead){
            basePose?.Restore();
            if(held)held.SetActive(!dead);
            ReleaseFit();mountedPose=false;
            swingStarted=shotAt=reloadAt=-10;impulse=0;
            Reloading=Sighted=false;
        }

        private void PoseWeapon(bool instant)
        {
            Quaternion facing = Facing;
            Vector3 side = facing * Vector3.right;

            bool wantsAim = Sighted || (preview && (!remote || remoteAiming)) || (motor != null && motor.TrackingView) || (Time.time - shotAt < 0.55f);
            float dt = Time.deltaTime;
            aimBlend = instant || Sighted
                ? (wantsAim ? 1f : 0f)
                : Mathf.Lerp(aimBlend, wantsAim ? 1f : 0f, 1f - Mathf.Exp(-11f * dt));

            float targetPitch = preview?npcPitch:0f;
            if (!preview && motor != null && motor.TrackingView && Camera.main != null)
            {
                Vector3 camFwd = Camera.main.transform.forward;
                targetPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(camFwd.y, -0.95f, 0.95f)) * Mathf.Rad2Deg, -32f, 32f);
            }
            aimPitch = instant ? targetPitch : Mathf.Lerp(aimPitch, targetPitch, 1f - Mathf.Exp(-14f * dt));

            // Smooth damped recoil envelope: fast kick in 45ms, clean exponential recovery.
            float shotElapsed = Time.time - shotAt;
            float kick = (shotElapsed >= 0f && shotElapsed < 0.42f)
                ? impulse * Mathf.Sin(Mathf.Clamp01(shotElapsed / 0.045f) * Mathf.PI * 0.5f) * Mathf.Exp(-shotElapsed * 13.5f)
                : 0f;

            // Reload multi-phase curve.
            float reloadProgress = 0f;
            if (Reloading)
            {
                reloadProgress = (Time.time - reloadAt) / Mathf.Max(0.1f, reloadDuration);
                if (reloadProgress >= 1f)
                {
                    Reloading = false;
                    reloadProgress = 0f;
                }
            }

            float reloadTilt = 0f;
            if (Reloading)
            {
                float tiltIn = Ease(reloadProgress / 0.18f);
                float tiltOut = 1f - Ease((reloadProgress - 0.82f) / 0.18f);
                reloadTilt = tiltIn * tiltOut;
            }

            // Subtle tactical torso stance + recoil absorption before solving arm IK.
            float stanceTwist = -12f * aimBlend;
            RotateBone("Spine", stanceTwist * 0.45f, Vector3.up);
            RotateBone("Spine2", stanceTwist * 0.55f, Vector3.up);
            RotateBone("Spine2", aimPitch * 0.35f * aimBlend - 3.2f * kick, side);
            RotateBone("Neck", -stanceTwist * 0.85f, Vector3.up);
            RotateBone("RightShoulder", -4.5f * kick, side);

            Vector3 chestOrigin = chest != null ? chest.position : visual.position + Vector3.up * 1.32f;

            // Shoulder pocket position for weapon butt: tucked into shoulder when aiming, lower/relaxed when carrying.
            Vector3 readyPocket = new Vector3(0.155f, -0.025f, 0.135f);
            Vector3 aimPocket = new Vector3(0.138f, 0.082f, 0.088f);
            Vector3 pocket = Vector3.Lerp(readyPocket, aimPocket, aimBlend);
            if (Reloading)
                pocket += new Vector3(-0.025f, -0.03f, 0.045f) * reloadTilt;

            Quaternion readyRot = facing * Quaternion.Euler(15f, -22f, -7f);
            Quaternion aimRot = facing * Quaternion.Euler(aimPitch, 0f, 0f);
            Quaternion weaponRot = Quaternion.Slerp(readyRot, aimRot, aimBlend);
            if (Sighted && Camera.main) weaponRot=Camera.main.transform.rotation;

            if (Reloading)
                weaponRot *= Quaternion.Euler(-11f * reloadTilt, -16f * reloadTilt, 24f * reloadTilt);

            // Apply recoil kickback and muzzle rise to the weapon; both hands follow via IK.
            weaponRot *= Quaternion.Euler(-5.5f * kick, 0f, 0f);
            Vector3 weaponPos = (chestOrigin + facing * pocket) - weaponRot * butt;
            weaponPos += weaponRot * new Vector3(0f, 0.008f * kick, -0.042f * kick);
            held.transform.SetPositionAndRotation(weaponPos, weaponRot);

            // Right arm IK to pistol grip.
            Vector3 worldGrip = held.transform.TransformPoint(grip);
            Vector3 rightPole = facing * new Vector3(0.85f, -0.78f, -0.45f);
            Vector3 up=weaponRot*Vector3.up;
            Vector3 barrel=weaponRot*Vector3.forward;
            right.GripTool(worldGrip,up,Quaternion.AngleAxis(28f,up)*barrel,rightPole,1);

            // Left arm IK to fore-end support (or reload trajectory).
            Vector3 worldSupport = held.transform.TransformPoint(support);
            Vector3 leftTarget = worldSupport;
            float reloadGrip = verticalGrip ? 1f : 0f;

            if (Reloading)
            {
                Vector3 magWell = held.transform.TransformPoint(Vector3.Lerp(grip, support, 0.35f) + new Vector3(0f, -0.095f, 0f));
                Vector3 hipPouch = chestOrigin + facing * new Vector3(-0.22f, -0.27f, 0.09f);

                if (reloadProgress < 0.22f)
                {
                    leftTarget = Vector3.Lerp(worldSupport, magWell, Ease(reloadProgress / 0.22f));
                    reloadGrip = Mathf.Lerp(reloadGrip,1f,Ease(reloadProgress / .22f));
                }
                else if (reloadProgress < 0.52f)
                {
                    leftTarget = Vector3.Lerp(magWell, hipPouch, Ease((reloadProgress - 0.22f) / 0.30f));
                    reloadGrip = 1f;
                }
                else if (reloadProgress < 0.80f)
                {
                    leftTarget = Vector3.Lerp(hipPouch, magWell, Ease((reloadProgress - 0.52f) / 0.28f));
                    reloadGrip = 1f;
                }
                else
                {
                    leftTarget = Vector3.Lerp(magWell, worldSupport, Ease((reloadProgress - 0.80f) / 0.20f));
                    reloadGrip = Mathf.Lerp(1f,reloadGrip,Ease((reloadProgress-.8f)/.2f));
                }
            }

            Vector3 leftPole = facing * new Vector3(-0.78f, -0.88f, 0.18f);
            // Roll from cradling the stock to grasping the magazine, keeping
            // knuckles below the sight line even when looking down a scope.
            var supportAxis=Vector3.Slerp(barrel,up,reloadGrip);
            var across=Vector3.Slerp(weaponRot*Vector3.right,barrel,reloadGrip);
            across=Vector3.ProjectOnPlane(across,supportAxis).normalized;
            var handAxis=Quaternion.AngleAxis(Mathf.Lerp(-55,-33,reloadGrip),supportAxis)*across;
            left.GripTool(leftTarget,supportAxis,handAxis,leftPole,1);
        }

        private void PoseTool(bool mining)
        {
            Quaternion facing = Facing;
            Vector3 side = facing * Vector3.right;

            float t = Time.time - swingStarted;
            float impact = ImpactTime(mining);
            float windup = impact * 0.58f;
            float settleEnd = 0.66f;

            float back = t >= 0f ? Ease(t / windup) : 0f;
            float drive = t >= 0f ? Ease((t - windup) / (impact - windup)) : 0f;
            float settle = t >= 0f ? Ease((t - impact - 0.03f) / (settleEnd - impact - 0.03f)) : 0f;
            float load = back * (1f - drive);
            float hit = drive * (1f - settle);
            // Torso wind-up and strike follow-through.
            float twist = (mining ? -14f : -26f) * load + (mining ? 8f : 20f) * hit;
            RotateBone("Spine", twist * 0.45f, Vector3.up);
            RotateBone("Spine2", twist * 0.55f, Vector3.up);
            RotateBone("Spine2", hit * (mining ? 22f : 14f) - load * 10f, side);
            RotateBone("Neck", -twist * 0.65f, Vector3.up);

            Vector3 chestOrigin = chest != null ? chest.position : visual.position + Vector3.up * 1.32f;

            // Both tools follow the supplied two-hand chop, with a higher lift
            // and lower strike for the longer pickaxe.
            ChopPath.Sample(t,impact,out var path,out var direction,out var spacing);
            var gripLocal=path+new Vector3(-.055f,.025f,.13f+.1f*load);
            if(mining)gripLocal+=new Vector3(-.025f,.08f*load-.055f*hit,.022f);
            // A bent knee occupies the space where the lower hand rests when standing.
            // Keep both palms together on the handle and carry it above the thighs.
            if(!preview && motor){
                float target=motor.IsCrouching ? 1f : motor.IsAirborne ? .78f : 0f;
                compactCarry=Mathf.MoveTowards(compactCarry,target,Time.deltaTime*6.6f);
                float carry=compactCarry*(1-Mathf.Clamp01(load+hit));
                gripLocal=Vector3.Lerp(gripLocal,new Vector3(.123f,-.044f,.433f),carry);
                direction=Vector3.Slerp(direction,new Vector3(.52f,.39f,.76f).normalized,carry);
            }
            Vector3 rightGoal = chestOrigin + facing * gripLocal;

            Vector3 restPole = facing * new Vector3(0.85f, -0.65f, -0.55f);
            Vector3 raisedPole = facing * new Vector3(0.95f, -0.25f, -.55f);
            Vector3 rightPole = Vector3.Lerp(restPole, raisedPole, load);

            var axis=facing*direction;
            if(mining)axis=Quaternion.AngleAxis(10f*hit-6f*load,side)*axis;
            var swingRot=Quaternion.LookRotation(Vector3.Cross(side,axis),axis);
            Quaternion toolRot = swingRot * Quaternion.Euler(0f, 90f, 0f);

            Vector3 shaft = swingRot * Vector3.up;
            Vector3 bladeDir = swingRot * Vector3.forward;
            float reach=right.GripReach;
            float clearance=mining ? .039f : .0365f;
            right.GripTool(rightGoal,shaft,bladeDir,rightPole,1f,clearance);

            Vector3 gripPoint = right.Valid ? right.PalmCenter(reach,clearance+.004f) : rightGoal;
            float gripHeight = mining ? 0.26f : 0.23f;
            Vector3 bow=bladeDir*(mining ? .008f : .0065f);
            held.transform.SetPositionAndRotation(gripPoint - shaft * gripHeight + bow, toolRot);

            if (left.Valid)
            {
                Vector3 leftGoal = gripPoint - shaft * (mining?.145f:spacing)+bow;
                Vector3 leftPole = facing * new Vector3(-0.85f, -0.70f, 0.20f);
                left.GripTool(leftGoal,shaft,bladeDir,leftPole,1f,clearance);
            }
            if((!preview || remote) && !fitActive)FitGrip(mining);
        }

        // Finger pads on the imported body sit off the skeleton. Compute a
        // corrective shape once per tool, in the same space as the bind mesh.
        // The two hands stay on the haft throughout the stroke. No mesh baking,
        // material updates or vertex uploads are needed on subsequent frames.
        SkinnedMeshRenderer gripSkin;
        Mesh plainSkin,originalSkin,axeFit,pickFit;
        bool bodyTop,bodyLegs;
        bool BindBodyMesh(){
            if(!gripSkin && visual){
                foreach(var body in visual.GetComponentsInChildren<SkinnedMeshRenderer>()){
                    if(!body.sharedMesh || !body.sharedMesh.isReadable || !body.name.Contains("Body_Bodymesh"))continue;
                    gripSkin=body;plainSkin=originalSkin=body.sharedMesh;break;
                }
            }
            return gripSkin && originalSkin;
        }
        bool fitActive;
        void ReleaseFit(){
            if(gripSkin && (gripSkin.sharedMesh==axeFit || gripSkin.sharedMesh==pickFit))
                gripSkin.sharedMesh=originalSkin;
            fitActive=false;
        }
        void FitGrip(bool mining){
            fitActive=true;
            if(!BindBodyMesh())return;
            Mesh fit=mining?pickFit:axeFit;
            if(!fit){
                var rig=gripSkin.bones;
                var matrices=originalSkin.bindposes;
                var fingers=new bool[rig.Length];
                var relative=held.transform.worldToLocalMatrix;
                for(int i=0;i<rig.Length;i++){
                    if(!rig[i])continue;
                    matrices[i]=relative*rig[i].localToWorldMatrix*matrices[i];
                    fingers[i]=rig[i].name.Contains("Hand");
                }
                var positions=originalSkin.vertices;
                var weights=originalSkin.boneWeights;
                float scale=mining?1.178f:1.082f;
                for(int i=0;i<positions.Length;i++){
                    var w=weights[i];
                    if(!fingers[w.boneIndex0])continue;
                    var m=Matrix4x4.identity;
                    for(int row=0;row<3;row++)
                        m.SetRow(row,matrices[w.boneIndex0].GetRow(row)*w.weight0+
                            matrices[w.boneIndex1].GetRow(row)*w.weight1+
                            matrices[w.boneIndex2].GetRow(row)*w.weight2+
                            matrices[w.boneIndex3].GetRow(row)*w.weight3);
                    var p=m.MultiplyPoint3x4(positions[i]);
                    float h=p.y/scale;
                    if(h<0 || h>.38f)continue;
                    // Match the bent handle in Tools/Coast/quarry.py. Use the
                    // outer radius of the cord so the hand can roll at impact.
                    float centre=scale*(.019f*Mathf.Sin(5*h)-.011f*Mathf.Sin(9*h));
                    var outward=new Vector3(p.x-centre,0,p.z);
                    float radius=outward.magnitude;
                    if(radius<.0001f)continue;
                    float pad=scale*Mathf.SmoothStep(.0325f,.0295f,Mathf.InverseLerp(.237f,.258f,h));
                    float contact=pad-radius;
                    float shift=Mathf.Max(0,contact+.002f);
                    if(shift==0)continue;
                    var delta=m.inverse.MultiplyVector(outward*(shift/radius));
                    if(float.IsFinite(delta.sqrMagnitude))positions[i]+=delta;
                }
                fit=Instantiate(originalSkin);
                fit.vertices=positions;
                fit.RecalculateBounds();
                if(mining)pickFit=fit;else axeFit=fit;
            }
            gripSkin.sharedMesh=fit;
        }

        internal Vector3 ReinGrip(bool isRight){
            var arm=isRight?right:left;
            return arm.PalmCenter(arm.GripReach*.91f,.026f);
        }
        HorseRider rider;
        bool mountedPose;
        void InSaddle(Transform seat)
        {
            if (!bones.TryGetValue("Hips",out var hips))return;
            var rightAxis=seat.right;
            var forward=seat.forward;
            hips.position=seat.TransformPoint(0,.147f,-.042f);
            RotateBone("Spine",9,rightAxis);
            Leg("LeftUpLeg","LeftLeg","LeftFoot",-1);
            Leg("RightUpLeg","RightLeg","RightFoot",1);
            var hands=seat.TransformPoint(0,.30f,.416f);
            Rein(left,-1);Rein(right,1);
            void Rein(Arm arm,int sign){
                if(arm==null || !arm.Valid)return;
                var inside=-sign*rightAxis;
                var direction=(forward+inside*.18f+seat.up*.12f).normalized;
                var center=hands-inside*.155f;
                arm.SolveIK(center-direction*arm.GripReach-inside*.026f,-inside*.46f-Vector3.up,1);
                arm.OrientHand(direction,inside,1,true);
                arm.CurlFingers(.97f,.87f);
            }

            // Fix ankle at the stirrup and solve the knee on the outward side.
            void Leg(string upper,string lower,string boot,int sign)
            {
                if(!bones.TryGetValue(upper,out var thigh)||!bones.TryGetValue(lower,out var shin)||
                   !bones.TryGetValue(boot,out var foot))return;
                float a=Vector3.Distance(thigh.position,shin.position);
                float b=Vector3.Distance(foot.position,shin.position);
                var delta=seat.TransformPoint(sign*.425f,-.551f,.022f)-thigh.position;
                var axis=delta.normalized;
                var d=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
                var along=(d*d+a*a-b*b)/(2*d);
                var pole=Vector3.ProjectOnPlane(forward+sign*rightAxis*.83f,axis).normalized;
                var knee=axis*along+pole*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                var level=foot.rotation;
                thigh.rotation=Quaternion.FromToRotation(shin.position-thigh.position,knee)*thigh.rotation;
                shin.rotation=Quaternion.FromToRotation(foot.position-shin.position,delta-knee)*shin.rotation;
                foot.rotation=Quaternion.AngleAxis(sign*8,Vector3.up)*level;
            }
        }
        private void LateUpdate()
        {
            if (visual == null) return;
            if (!preview && inventory == null || remote && (remoteDown||remoteMounted)) return;

            if(!preview && motor && motor.IsDying)return;
            basePose?.Capture();
            if(!preview && motor && motor.Driving){
                if(held && held.activeSelf)held.SetActive(false);
                if(!mountedPose)ReleaseFit();
                mountedPose=true;return;
            }
            if(!preview && motor && motor.RideInput!=null){
                if(!rider)rider=GetComponent<HorseRider>();
                if(rider && rider.Mount){
                    if(held && held.activeSelf)held.SetActive(false);
                    if(!mountedPose)ReleaseFit();
                    mountedPose=true;InSaddle(rider.Mount.Seat);return;
                }
            }
            if(mountedPose){if(held)held.SetActive(true);mountedPose=false;}


            ItemDefinition item = preview ? null : inventory.Equipped?.Definition;

            if (held != null)
            {
                if (preview)
                {
                    if (muzzle != null) PoseWeapon(!remote);
                    else if(!remote || ItemCatalog.Get(currentWeapon)?.Kind==ItemKind.Tool)
                        PoseTool(remote?currentWeapon=="pickaxe":held.name.Contains("pick"));
                    else if(hand)held.transform.SetPositionAndRotation(hand.position,visual.rotation);
                }
                else if (item != null && item.Kind == ItemKind.Tool)
                {
                    PoseTool(item.Id == "pickaxe");
                }
                else if (item != null && item.Kind == ItemKind.Weapon)
                {
                    PoseWeapon(false);
                }
                else if (item != null)
                {
                    Vector3 pos = hand != null ? hand.position : visual.position + Vector3.up * 1.05f + visual.right * 0.28f;
                    held.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(visual.forward, Vector3.up));
                }
            }

        }

        private void OnDestroy()
        {
            ReleaseFit();
            if(axeFit)Destroy(axeFit);
            if(pickFit)Destroy(pickFit);
            if(gripSkin && plainSkin)gripSkin.sharedMesh=plainSkin;
            if(originalSkin && originalSkin!=plainSkin)Destroy(originalSkin);
            if (inventory != null) inventory.Changed -= Refresh;
            EquipArmorPiece(null, wornHelmet);
            EquipArmorPiece(null, wornChest);
            EquipArmorPiece(null, wornLegs);
        }
    }
}
