using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectTest.Mobile
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    [DefaultExecutionOrder(20)]
    public sealed class MobilePlayerController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MobileJoystick joystick;
        [SerializeField] private Transform cameraTransform;
        [Tooltip("A child containing the model. Its local rotation defines the model's forward direction.")]
        [SerializeField] private Transform visualRoot;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float moveSpeed = 4.5f;
        [SerializeField, Min(0f)] private float acceleration = 22f;
        [SerializeField, Min(0f)] private float turnSpeed = 720f;
        [SerializeField] private float gravity = -25f;
        [SerializeField, Min(1f)] private float terminalFallSpeed = 40f;
        [SerializeField, Min(.1f)] private float jumpHeight = 1.15f;
        [SerializeField, Range(.5f, .9f)] private float crouchHeightRatio = .73f;
        [SerializeField, Range(.1f, 1f)] private float crouchSpeedRatio = .45f;

        private CharacterController controller;
        private readonly Collider[] overhead = new Collider[16];
        private Vector3 standingCenter;
        private float standingHeight;
        private float jumpQueuedUntil = -1;
        private int jumpFrame = -2;
        private float lastGrounded = -1;
        private Quaternion modelRotationOffset;
        private Vector3 horizontalVelocity;
        private float verticalVelocity;
        public float VerticalSpeed=>verticalVelocity;
        private float faceViewUntil = -1;
        private Animation locomotion;
        StrideController stride;
        public string MotionState=>stride?.State??"";
        public bool IsDying {get; private set;}
        public bool Driving {get; set;}
        bool BindMotion(){
            if(stride!=null)return true;
            if(locomotion)return false;
            var player=VisualRoot.GetComponentInChildren<Animator>(true);
            if(!player || !player.runtimeAnimatorController || !player.isActiveAndEnabled){
                locomotion=VisualRoot.GetComponentInChildren<Animation>();
                return false;
            }
            stride=new StrideController(player);
            return true;
        }
        public void BeginDeath(){
            IsDying=true;
            ResetMotion();
            if(BindMotion())stride.Die();
        }
        public void FinishRespawn(){
            IsCrouching=false;
            controller.height=standingHeight;controller.center=standingCenter;
            IsDying=false;
            ResetMotion();
            if(BindMotion())stride.Reset();
        }
        private const int WaterLayerMask = 1 << 4;
        private const float SwimDraft = 1.22f;
        private float waterHeight;
        public bool Swimming { get; private set; }
        public bool InWater { get; private set; }
        public float PlanarSpeed { get; private set; }
        // The mount owns the displacement. Retain native joystick, keyboard,
        // camera-relative orientation and UI blocking even with no rider capsule.
        public Transform MountRoot {get;set;}
        public System.Action RideJump { get; set; }
        public System.Action<Vector3, float> RideInput { get; set; }

        public Transform VisualRoot => visualRoot != null ? visualRoot : transform;
        public Transform View => cameraTransform;
        public bool TrackingView => Time.time < faceViewUntil;
        public float FacingYaw => (VisualRoot.rotation * Quaternion.Inverse(modelRotationOffset)).eulerAngles.y;
        public static bool UIBlocked { get; set; }
        public static int UIEscapeConsumedFrame { get; set; } = -1;
        public bool IsCrouching { get; private set; }
        public float CrouchDepth => IsCrouching ? standingHeight - controller.height : 0f;
        public bool IsAirborne => !Swimming && controller != null && controller.enabled &&
            !controller.isGrounded && (verticalVelocity > .01f || lastGrounded < 0 || Time.time - lastGrounded > .09f);

        public void RequestJump()
        {
            if (IsDying || UIBlocked || Time.timeScale <= 0 || Swimming) return;
            if (RideInput != null) { RideJump?.Invoke(); return; }
            jumpQueuedUntil = Time.time + .14f;
            jumpFrame = Time.frameCount;
        }

        public bool ToggleCrouch()
        {
            if (IsDying || UIBlocked || Time.timeScale <= 0 || !controller.enabled || Swimming || RideInput != null) return false;
            return ChangeStance();
        }

        private bool ChangeStance()
        {
            if (IsCrouching)
            {
                // Sweep the top hemisphere through the space required to stand up.
                Vector3 center = transform.TransformPoint(standingCenter);
                float radius = controller.radius;
                Vector3 top = center + Vector3.up * (standingHeight * .5f - radius);
                int count = Physics.OverlapCapsuleNonAlloc(top - Vector3.up * CrouchDepth, top,
                    radius * .97f, overhead, ~WaterLayerMask, QueryTriggerInteraction.Ignore);
                if (count == overhead.Length) return false;
                for (int i = 0; i < count; i++)
                    if (!overhead[i].transform.IsChildOf(transform)) return false;
            }
            IsCrouching = !IsCrouching;
            controller.height = IsCrouching ? Mathf.Max(controller.radius * 2f, standingHeight * crouchHeightRatio) : standingHeight;
            controller.center = standingCenter - Vector3.up * CrouchDepth * .5f;
            return true;
        }

        public void FaceDirection(Vector3 direction)
        {
            direction.y = 0;
            if (direction.sqrMagnitude > .001f)
                VisualRoot.rotation = Quaternion.LookRotation(direction, Vector3.up) * modelRotationOffset;
        }

        // Keep the upper body facing the shot while the legs change direction.
        public void TrackView(float duration)
        {
            faceViewUntil = Time.time + duration;
            if (cameraTransform) FaceDirection(cameraTransform.forward);
        }

        public void Configure(MobileJoystick movementJoystick, Transform view, Transform model)
        {
            joystick = movementJoystick;
            cameraTransform = view;
            visualRoot = model;
        }

        private void Awake()
        {
#if !UNITY_ANDROID && !UNITY_EDITOR && !UNITY_STANDALONE_WIN
            enabled = false;
            return;
#endif
            controller = GetComponent<CharacterController>();
            // Keep the authored water meshes available for fishing, building
            // restrictions and surface queries, never as a floor for the player.
            controller.excludeLayers = controller.excludeLayers.value | WaterLayerMask;
            if (!GetComponent<PlayerWaterPose>()) gameObject.AddComponent<PlayerWaterPose>();
            // The original scene fitted the capsule to a 2.68 m OBJ. The animated body is 1.8 m.
            if (controller.height > 2.2f)
            {
                controller.height = PlayerIdleAnimation.StandardHeight;
                controller.radius = .28f;
                controller.center = Vector3.up * (controller.height * .5f);
                controller.stepOffset = .28f;
                controller.skinWidth = .045f;
            }
            standingCenter = controller.center;
            standingHeight = controller.height;
            modelRotationOffset = visualRoot != null ?
                Quaternion.Inverse(transform.rotation) * visualRoot.rotation : Quaternion.identity;
            if (joystick == null || cameraTransform == null)
            {
                Debug.LogError("MobilePlayerController: assign Joystick and Camera Transform.", this);
                enabled = false;
            }
        }

        private void ProbeWater()
        {
            var feet = transform.position;
            // The four rivers have sloping triangle meshes. Sample their actual
            // height instead of the bounding box or a single global sea level.
            if (!Physics.Raycast(feet + Vector3.up * 6f, Vector3.down, out var surface, 6.1f,
                    WaterLayerMask, QueryTriggerInteraction.Collide))
            {
                InWater = Swimming = false;
                return;
            }
            waterHeight = surface.point.y;
            float depth = waterHeight - feet.y;
            InWater = depth > .015f;
            if (IsCrouching && depth > .76f) ChangeStance();
            float draft = SwimDraft - CrouchDepth;
            Swimming = depth > draft - (Swimming ? .15f : .045f);
            if (!Swimming) return;
            jumpQueuedUntil = lastGrounded = -1;
            jumpFrame = -2;
        }

        private void Update()
        {
            if (IsDying || Time.timeScale <= 0f || (!controller.enabled && RideInput == null) || joystick == null || cameraTransform == null)
            {
                horizontalVelocity = Vector3.zero;
                return;
            }

            float dt = Time.deltaTime;
            Vector2 input = !UIBlocked && joystick.isActiveAndEnabled ? joystick.Value : Vector2.zero;
            if (!UIBlocked && Keyboard.current != null)
            {
                Keyboard keyboard = Keyboard.current;
                if (keyboard.spaceKey.wasPressedThisFrame) RequestJump();
                if (keyboard.cKey.wasPressedThisFrame || keyboard.leftCtrlKey.wasPressedThisFrame) ToggleCrouch();
                Vector2 keys = new Vector2((keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0) -
                    (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0),
                    (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0) -
                    (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0));
                if (keys.sqrMagnitude > 0) input = Vector2.ClampMagnitude(keys, 1);
            }
            if (UIBlocked) { joystick.ResetInput(); jumpQueuedUntil = -1; jumpFrame = -2; }
            // Yaw alone keeps speed constant even when the camera looks up or down.
            Quaternion yaw = Quaternion.Euler(0f, cameraTransform.eulerAngles.y, 0f);
            Vector3 direction = yaw * new Vector3(input.x, 0f, input.y);
            if (RideInput != null)
            {
                InWater = Swimming = false;
                horizontalVelocity = Vector3.zero;
                PlanarSpeed = verticalVelocity = 0f;
                jumpQueuedUntil = lastGrounded = -1f;
                jumpFrame = -2;
                if(BindMotion())stride.Tick(0,false,false,false,0,false,true,Driving,moveSpeed);
                else PlayerIdleAnimation.ApplyStride(locomotion, 0, moveSpeed, false);
                RideInput(direction, dt);
                return;
            }
            ProbeWater();
            float wade = InWater ? Mathf.Clamp01((waterHeight - transform.position.y) / SwimDraft) : 0;
            float speed = moveSpeed * (IsCrouching ? crouchSpeedRatio : 1f) * Mathf.Lerp(1f,.38f,wade);
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, direction * speed,
                acceleration * dt * (Swimming ? .52f : 1f));

            if (!Swimming && controller.isGrounded && verticalVelocity <= 0f)
            {
                lastGrounded = Time.time;
                verticalVelocity = -2f;
            }
            // A touch callback can run after Update. Keep it through the next physics step even
            // when loading a sector took longer than the ordinary input buffer.
            if ((jumpQueuedUntil >= Time.time || Time.frameCount <= jumpFrame + 1) &&
                (Time.time - lastGrounded <= .10f || (verticalVelocity<=0 &&
                Physics.SphereCast(transform.TransformPoint(controller.center),controller.radius*.9f,Vector3.down,out var ground,
                    controller.height*.5f-controller.radius*.9f+.105f,Physics.DefaultRaycastLayers & ~WaterLayerMask,QueryTriggerInteraction.Ignore) && ground.normal.y>.65f)))
            {
                jumpQueuedUntil = -1;
                jumpFrame = -2;
                if (!IsCrouching || ToggleCrouch())
                {
                    verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * jumpHeight);
                    lastGrounded = -1;
                }
            }
            // Integrate the arc using the mean velocity. A long render frame cannot erase the
            // upward displacement of the first jump step or skip the ceiling collision.
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / .05f),1,8);
            float step = dt / steps;
            var start = transform.position;
            for (int i = 0; i < steps; i++)
            {
                if (i > 0 && (InWater || verticalVelocity < -5f)) ProbeWater();
                if (Swimming)
                {
                    // Buoyancy approaches a stable chest-deep draft. Limit the
                    // incoming fall so a long frame can't punch through a river.
                    float target = waterHeight - SwimDraft + CrouchDepth;
                    float rise = Mathf.Clamp((target - transform.position.y) * 7f, -2f, 4f);
                    verticalVelocity = Mathf.Lerp(Mathf.Max(-3f,verticalVelocity),rise,1-Mathf.Exp(-18f*step));
                    var flags = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * step);
                    if ((flags & (CollisionFlags.Above | CollisionFlags.Below)) != 0) verticalVelocity = 0;
                    continue;
                }
                float previous = verticalVelocity;
                verticalVelocity = Mathf.Max(previous + gravity * step, -terminalFallSpeed);
                CollisionFlags collisions = controller.Move(
                    (horizontalVelocity + Vector3.up * ((previous + verticalVelocity) * .5f)) * step);
                if ((collisions & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;
                if ((collisions & CollisionFlags.Below) != 0 && verticalVelocity < 0f) verticalVelocity = -2f;
            }

            if (TrackingView) FaceDirection(cameraTransform.forward);
            else if (direction.sqrMagnitude > 0.0001f)
            {
                Transform model = visualRoot != null ? visualRoot : transform;
                Quaternion facing = Quaternion.LookRotation(direction, Vector3.up) * modelRotationOffset;
                model.rotation = Quaternion.RotateTowards(model.rotation, facing, turnSpeed * dt);
            }

            // Idle/walk/run follows the actual planar speed, blends included.
            var velocity = (transform.position - start) / Mathf.Max(.0001f,dt);
            velocity.y = 0;
            PlanarSpeed = velocity.magnitude;
            bool backingUp = TrackingView && Vector3.Dot(velocity, yaw * Vector3.forward) < -.2f;
            if(BindMotion())stride.Tick(PlanarSpeed,backingUp,IsCrouching,IsAirborne,verticalVelocity,Swimming,false,false,moveSpeed);
            else PlayerIdleAnimation.ApplyStride(locomotion, Swimming ? 0 : PlanarSpeed, moveSpeed * .56f, backingUp);
        }

        private void ResetMotion()
        {
            horizontalVelocity = Vector3.zero;
            InWater = Swimming = false;
            PlanarSpeed = 0;
            verticalVelocity = 0f;
            jumpQueuedUntil = lastGrounded = -1f;
            jumpFrame = -2;
            faceViewUntil = -1f;
            if (joystick != null)
                joystick.ResetInput();
        }

        private void OnDisable() => ResetMotion();
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) ResetMotion(); }
        private void OnApplicationPause(bool paused) { if (paused) ResetMotion(); }

        private void OnValidate()
        {
            gravity = -Mathf.Max(0.01f, Mathf.Abs(gravity));
        }
    }
}
