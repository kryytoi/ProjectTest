using UnityEngine;

namespace ProjectTest.Mobile
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class MobileThirdPersonCamera : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform target;
        [SerializeField] private MobileLookArea lookArea;

        [Header("Orbit")]
        [SerializeField, Min(0f)] private float targetHeight = 1.48f;
        [SerializeField, Min(0.2f)] private float distance = 2.75f;
        [SerializeField, Range(0, .8f)] private float shoulder = .42f;
        [Tooltip("Degrees of rotation per swipe across the shorter screen dimension.")]
        [SerializeField, Min(1f)] private float sensitivity = 180f;
        [SerializeField] private bool invertY;
        [SerializeField, Range(-85f, 85f)] private float startingPitch = 12f;
        [SerializeField, Range(-85f, 0f)] private float minimumPitch = -30f;
        [SerializeField, Range(0f, 85f)] private float maximumPitch = 65f;

        [Header("Wall avoidance")]
        [SerializeField] private LayerMask collisionMask = ~0;
        [SerializeField, Min(0.05f)] private float collisionRadius = 0.25f;
        [SerializeField, Min(0f)] private float collisionPadding = 0.05f;
        [SerializeField, Min(0.1f)] private float returnSpeed = 8f;

        private readonly RaycastHit[] hits = new RaycastHit[32];
        private float yaw;
        private float pitch;
        private float smoothYaw;
        private float smoothPitch;
        private float currentDistance;
        private MobilePlayerController motor;
        private float pivotY, focus;
        private bool firstFrame = true;

        public float Sensitivity { get => sensitivity; set => sensitivity = Mathf.Max(1f, value); }
        public float AimSensitivity { get; set; } = 1f;

        public void Configure(Transform player, MobileLookArea swipeArea, float pivotHeight)
        {
            target = player;
            lookArea = swipeArea;
            targetHeight = pivotHeight;
        }

#if UNITY_EDITOR
        public void ReviewAngle(float heading,float tilt)
        {
            yaw=smoothYaw=heading;
            pitch=smoothPitch=tilt;
            firstFrame=true;
        }
#endif
        private void Awake()
        {
#if !UNITY_ANDROID && !UNITY_EDITOR && !UNITY_STANDALONE_WIN
            enabled = false;
            return;
#endif
            if (target == null || lookArea == null)
            {
                Debug.LogError("MobileThirdPersonCamera: assign Target and Look Area.", this);
                enabled = false;
                return;
            }

            yaw = target.eulerAngles.y;
            motor = target.GetComponent<MobilePlayerController>();
            if (motor != null && targetHeight > 1.9f)
            {
                targetHeight = 1.48f;
                distance = 2.75f;
            }
            pitch = Mathf.Clamp(startingPitch, minimumPitch, maximumPitch);
            smoothYaw = yaw;
            smoothPitch = pitch;
            currentDistance = distance;
        }

        private void LateUpdate()
        {
            if (target == null || lookArea == null)
                return;

            Vector2 swipe = lookArea.ConsumeDelta();
            if (Time.timeScale <= 0f || MobilePlayerController.UIBlocked)
                return;

            // A swipe is a displacement; multiplying it by deltaTime would make sensitivity depend on FPS.
            float degreesPerPixel = sensitivity * AimSensitivity / Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height));
            yaw = Mathf.Repeat(yaw + swipe.x * degreesPerPixel, 360f);
            pitch = Mathf.Clamp(pitch + swipe.y * degreesPerPixel * (invertY ? 1f : -1f),
                minimumPitch, maximumPitch);

            float dt = Time.deltaTime;
            if (firstFrame)
            {
                smoothYaw = yaw;
                smoothPitch = pitch;
            }
            else
            {
                float lookLerp = 1f - Mathf.Exp(-28f * dt);
                smoothYaw = Mathf.Repeat(Mathf.LerpAngle(smoothYaw, yaw, lookLerp), 360f);
                smoothPitch = Mathf.Lerp(smoothPitch, pitch, lookLerp);
            }

            Quaternion rotation = Quaternion.Euler(smoothPitch, smoothYaw, 0f);
            float height = target.position.y + targetHeight - (motor ? motor.CrouchDepth : 0f);
            // Dampen the vertical response to stairs without introducing horizontal aiming lag.
            if (firstFrame || Mathf.Abs(height - pivotY) > 1.25f) pivotY = height;
            pivotY = Mathf.Lerp(pivotY, height, 1f - Mathf.Exp(-14f * dt));
            focus = Mathf.Lerp(focus, motor && motor.TrackingView ? 1f : 0f, 1f - Mathf.Exp(-9f * dt));
            Vector3 pivot = target.position;
            pivot.y = pivotY + focus * 0.04f;
            // Cast all the way from the centre of the capsule, including the shoulder offset.
            Vector3 boom = rotation * new Vector3(shoulder + focus * 0.08f, 0f, -distance * (1f - focus * 0.14f));
            float allowedDistance = boom.magnitude;
            Vector3 backward = boom / allowedDistance;
            int count = Physics.SphereCastNonAlloc(pivot, collisionRadius, backward, hits,
                allowedDistance, collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                // Ignore the player capsule and any colliders on its model.
                if (hits[i].collider.transform.IsChildOf(target) || motor && motor.MountRoot && hits[i].collider.transform.IsChildOf(motor.MountRoot))
                    continue;
                allowedDistance = Mathf.Min(allowedDistance, Mathf.Max(0f, hits[i].distance - collisionPadding));
            }

            currentDistance = firstFrame || allowedDistance < currentDistance ? allowedDistance :
                Mathf.Lerp(currentDistance, allowedDistance, 1 - Mathf.Exp(-returnSpeed * dt));
            firstFrame = false;
            transform.SetPositionAndRotation(pivot + backward * currentDistance, rotation);
        }

        private void OnDisable()
        {
            firstFrame = true;
            if (lookArea != null)
                lookArea.ResetInput();
        }
    }
}
