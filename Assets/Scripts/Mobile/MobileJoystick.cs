using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectTest.Mobile
{
    /// <summary>A fixed, analog joystick. One pointer owns it until released.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class MobileJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler,
        IPointerUpHandler, IInitializePotentialDragHandler
    {
        private const int NoPointer = int.MinValue;

        [SerializeField] private RectTransform handle;
        [SerializeField, Range(0f, 0.5f)] private float deadZone = 0.12f;
        [SerializeField, Range(0.2f, 1f)] private float handleTravel = 0.65f;

        [Header("Appearance")]
        [Tooltip("Use the dark ring and gray handle from the reference image, including on existing joysticks.")]
        [SerializeField] private bool useReferenceAppearance = true;

        private int pointerId = NoPointer;
        private RectTransform background;

        public Vector2 Value { get; private set; }
        public RectTransform Handle { get => handle; set => handle = value; }

        private void Awake()
        {
            background = (RectTransform)transform;
            if (useReferenceAppearance)
                ApplyReferenceAppearance();
        }

        [ContextMenu("Apply Reference Appearance")]
        public void ApplyReferenceAppearance()
        {
            var baseImage = GetComponent<Image>();
            var handleImage = handle != null ? handle.GetComponent<Image>() : null;
            Sprite baseSprite = Resources.Load<Sprite>("MobileControls/JoystickBase");
            Sprite handleSprite = Resources.Load<Sprite>("MobileControls/JoystickHandle");
            if (baseImage == null || handleImage == null || baseSprite == null || handleSprite == null)
                return;

            baseImage.sprite = baseSprite;
            baseImage.color = Color.white;
            baseImage.type = Image.Type.Simple;
            baseImage.preserveAspect = true;
            baseImage.raycastTarget = true;

            handleImage.sprite = handleSprite;
            handleImage.color = Color.white;
            handleImage.type = Image.Type.Simple;
            handleImage.preserveAspect = true;
            handleImage.raycastTarget = false;

            var rect = (RectTransform)transform;
            float diameter = Mathf.Min(rect.rect.width, rect.rect.height) * 0.6f;
            handle.anchorMin = handle.anchorMax = new Vector2(0.5f, 0.5f);
            handle.pivot = new Vector2(0.5f, 0.5f);
            handle.sizeDelta = Vector2.one * diameter;
            ResetInput();
        }

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            eventData.useDragThreshold = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!isActiveAndEnabled || Time.timeScale <= 0f || pointerId != NoPointer ||
                eventData.button != PointerEventData.InputButton.Left)
                return;

            pointerId = eventData.pointerId;
            UpdateValue(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == pointerId)
                UpdateValue(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == pointerId)
                ResetInput();
        }

        private void UpdateValue(PointerEventData eventData)
        {
            if (background == null)
                background = (RectTransform)transform;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(background,
                    eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
                return;

            float radius = Mathf.Max(1f, Mathf.Min(background.rect.width, background.rect.height)
                * 0.5f * handleTravel);
            Vector2 raw = Vector2.ClampMagnitude((localPoint - background.rect.center) / radius, 1f);
            float magnitude = raw.magnitude;
            Value = magnitude <= deadZone ? Vector2.zero :
                raw.normalized * Mathf.InverseLerp(deadZone, 1f, magnitude);

            if (handle != null)
                handle.anchoredPosition = raw * radius;
        }

        public void ResetInput()
        {
            pointerId = NoPointer;
            Value = Vector2.zero;
            if (handle != null)
                handle.anchoredPosition = Vector2.zero;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f)
                ResetInput();
        }

        private void OnDisable() => ResetInput();
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) ResetInput(); }
        private void OnApplicationPause(bool paused) { if (paused) ResetInput(); }
    }
}
