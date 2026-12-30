using UnityEngine;

namespace ProjectTest.Mobile
{
    /// <summary>Keeps controls inside the Android display's safe area.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Canvas))]
    public sealed class MobileControlsCanvas : MonoBehaviour
    {
        [SerializeField] private RectTransform safeArea;
        [SerializeField] private MobileJoystick joystick;
        [SerializeField] private MobileLookArea lookArea;
        private Rect lastSafeArea;
        private Vector2Int lastResolution;

        public void Configure(RectTransform safeAreaRect, MobileJoystick movement, MobileLookArea look)
        {
            safeArea = safeAreaRect;
            joystick = movement;
            lookArea = look;
        }

        private void Awake()
        {
#if !UNITY_ANDROID && !UNITY_EDITOR && !UNITY_STANDALONE_WIN
            gameObject.SetActive(false);
#endif
        }

        private void Update()
        {
            if (safeArea == null || Screen.width <= 0 || Screen.height <= 0)
                return;

            Rect area = Screen.safeArea;
            var resolution = new Vector2Int(Screen.width, Screen.height);
            if (area == lastSafeArea && resolution == lastResolution)
                return;

            lastSafeArea = area;
            lastResolution = resolution;
            safeArea.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safeArea.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            safeArea.offsetMin = Vector2.zero;
            safeArea.offsetMax = Vector2.zero;
            if (joystick != null) joystick.ResetInput();
            if (lookArea != null) lookArea.ResetInput();
        }
    }
}
