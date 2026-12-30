using System.Collections;
using ProjectTest.Mobile;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ProjectTest.Menu
{
    public sealed class GameSession : MonoBehaviour
    {
        private static GameSession instance;
        private bool loading;
        private bool inGame;
        private Canvas hud;
        private AsyncOperation sceneLoad;
        // Only a locally started Coast world belongs to the player.
        public static bool OwnsCoast {get;private set;}
        public static float LoadProgress => instance && instance.sceneLoad != null ? instance.sceneLoad.progress : 0f;

        public static void EnterGame(string sceneName)
        {
            if (instance == null)
            {
                var go = new GameObject("Project Test session");
                instance = go.AddComponent<GameSession>(); DontDestroyOnLoad(go);
            }
            if (!instance.loading) instance.StartCoroutine(instance.LoadGame(sceneName));
        }

        private IEnumerator LoadGame(string sceneName)
        {
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError("Add " + sceneName + " to the build Scene List before starting a local game.");
                MainMenuController menu = FindAnyObjectByType<MainMenuController>();
                LanRoom.Leave();
                if (menu != null) menu.ShowServers();
                yield break;
            }
            loading = true; PlayerPrefs.Save();
            OwnsCoast = sceneName=="Coast" && !LanRoom.IsGuest;
            sceneLoad = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            yield return sceneLoad;
            sceneLoad = null;
            yield return Resources.UnloadUnusedAssets();
            Time.timeScale = 1f; MenuUI.EnsureEventSystem();
            MobilePlayerController motor = FindAnyObjectByType<MobilePlayerController>();
            if (motor == null) motor = CreatePlayer();
            else
            {
                PlayerOutfit outfit = motor.VisualRoot.GetComponent<PlayerOutfit>();
                if (outfit == null) outfit = motor.VisualRoot.gameObject.AddComponent<PlayerOutfit>();
                outfit.Build(PlayerIdleAnimation.StandardHeight);
                outfit.Refresh();
                GameObject idle = PlayerIdleAnimation.ReplaceStaticVisual(motor.VisualRoot, PlayerIdleAnimation.StandardHeight);
                if (idle != null) outfit.FollowSkeleton(idle.transform);
                outfit.Refresh();
            }
            MobileThirdPersonCamera orbit = FindAnyObjectByType<MobileThirdPersonCamera>();
            if (orbit != null)
            {
                orbit.Sensitivity = GamePreferences.Sensitivity;
                var cam = orbit.GetComponent<Camera>();
                cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(GamePreferences.FieldOfView, cam.aspect);
            }
            if (sceneName != "Coast") BuildHud();
            loading = false; inGame = true;
        }

        private MobilePlayerController CreatePlayer()
        {
            var player = new GameObject("Player"); player.SetActive(false);
            GameObject visual = AvatarFactory.Create(player.transform); visual.name = "Visual";
            var character = player.AddComponent<CharacterController>();
            character.height = 1.8f; character.radius = 0.28f; character.center = Vector3.up * 0.9f;
            character.stepOffset = 0.28f; character.skinWidth = 0.045f; character.minMoveDistance = 0;
            BuildControls(out MobileJoystick joystick, out MobileLookArea look);
            Camera camera = Camera.main;
            if (camera == null)
            {
                var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                go.tag = "MainCamera"; camera = go.GetComponent<Camera>();
            }
            camera.gameObject.SetActive(false);
            MobileThirdPersonCamera orbit = camera.GetComponent<MobileThirdPersonCamera>();
            if (orbit == null) orbit = camera.gameObject.AddComponent<MobileThirdPersonCamera>();
            orbit.Configure(player.transform, look, 1.45f); orbit.Sensitivity = GamePreferences.Sensitivity;
            camera.nearClipPlane = 0.1f;
            var motor = player.AddComponent<MobilePlayerController>(); motor.Configure(joystick, camera.transform, visual.transform);
            if (!Physics.Raycast(Vector3.up * 0.1f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore))
            {
                GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Local test ground";
                floor.transform.position = new Vector3(0, -0.1f, 0); floor.transform.localScale = new Vector3(35, 0.2f, 35);
                floor.GetComponent<Renderer>().sharedMaterial = MenuGeometry.Material("Test ground", new Color(0.19f, 0.23f, 0.19f));
            }
            player.SetActive(true); camera.gameObject.SetActive(true);
            return motor;
        }

        private static void BuildControls(out MobileJoystick joystick, out MobileLookArea look)
        {
            Canvas canvas = MenuUI.Canvas("Mobile Controls", null, null, 10);
            RectTransform safeArea = MenuUI.Rect("Safe Area", canvas.transform, Vector2.zero, Vector2.one);
            RectTransform lookRect = MenuUI.Rect("Look Area", safeArea, new Vector2(0.5f, 0), Vector2.one);
            Image hit = lookRect.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            look = lookRect.gameObject.AddComponent<MobileLookArea>();
            var baseRect = MenuUI.Rect("Joystick", safeArea, Vector2.zero, Vector2.zero);
            baseRect.anchoredPosition = new Vector2(145, 145); baseRect.sizeDelta = new Vector2(190, 190);
            baseRect.gameObject.AddComponent<Image>(); joystick = baseRect.gameObject.AddComponent<MobileJoystick>();
            RectTransform handle = MenuUI.Rect("Handle", baseRect, Vector2.one * 0.5f, Vector2.one * 0.5f);
            handle.sizeDelta = new Vector2(114, 114); handle.gameObject.AddComponent<Image>().raycastTarget = false;
            joystick.Handle = handle; joystick.ApplyReferenceAppearance();
            canvas.gameObject.AddComponent<MobileControlsCanvas>().Configure(safeArea, joystick, look);
        }

        private void BuildHud()
        {
            if (hud != null) Destroy(hud.gameObject);
            hud = MenuUI.Canvas("Game menu button", transform, null, 30);
            MenuUI.Button("Return to menu", hud.transform, "Меню", new Vector2(0.84f, 0.89f), new Vector2(0.97f, 0.975f), ReturnToMenu);
        }

        public void ReturnToMenu()
        {
            if (loading || !inGame) return;
            OwnsCoast = false; inGame = false; Time.timeScale = 1f; PlayerPrefs.Save();
            if (hud != null) Destroy(hud.gameObject);
            StartCoroutine(LoadMenu());
        }

        private IEnumerator LoadMenu()
        {
            loading = true;
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
            LanRoom.Leave();
            yield return Resources.UnloadUnusedAssets();
            loading = false;
        }

        private void Update()
        {
            if (inGame && !MobilePlayerController.UIBlocked && MobilePlayerController.UIEscapeConsumedFrame != Time.frameCount && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ReturnToMenu();
        }

        private void OnApplicationQuit()=>LanRoom.Current?.Dispose();
        private void OnDestroy() { if (instance == this) { instance = null; LanRoom.Leave(); } }
    }
}
