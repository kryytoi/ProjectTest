using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ProjectTest.Mobile.Editor
{
    public static class MobileControlsSetup
    {
        private const string MenuPath = "Tools/Project Test/Setup Android Controls";

        [MenuItem(MenuPath)]
        public static void Setup()
        {
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var existing = root.GetComponentInChildren<MobilePlayerController>(true);
                if (existing == null) continue;
                RefreshJoystickAppearance(scene);
                Selection.activeGameObject = existing.gameObject;
                Debug.Log("Controls are already set up. Updated the joystick appearance. Save the scene.", existing);
                return;
            }

            GameObject model = FindModel(scene);
            GameObject modelAsset = model == null ? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/male.obj") : null;
            if (model == null && modelAsset == null)
            {
                Debug.LogError("Select the player model in Hierarchy, then run Tools > Project Test > Setup Android Controls.");
                return;
            }

            // Start from an ordinary model: a second movement/physics system needs manual integration.
            if (model != null && (model.GetComponentInChildren<Rigidbody>(true) != null ||
                model.GetComponentInChildren<CharacterController>(true) != null))
            {
                Debug.LogError("The selected model already has Rigidbody or CharacterController. Use the manual setup in MOBILE_CONTROLS.md.", model);
                return;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Android controls");

            // The saved prototype scene can be empty while the model only exists in Assets.
            if (model == null)
            {
                model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, scene);
                Undo.RegisterCreatedObjectUndo(model, "Create player model");
                Renderer[] importedRenderers = model.GetComponentsInChildren<Renderer>(true);
                if (importedRenderers.Length == 0)
                {
                    Undo.RevertAllDownToGroup(undoGroup);
                    Debug.LogError("The model has no renderers. Select a visible player model in Hierarchy.");
                    return;
                }

                Bounds importedBounds = importedRenderers[0].bounds;
                foreach (Renderer renderer in importedRenderers) importedBounds.Encapsulate(renderer.bounds);
                // Normalize only the new instance; retain the scale of any model selected by the user.
                Undo.RecordObject(model.transform, "Set player model scale");
                model.transform.localScale *= 1.8f / Mathf.Max(0.001f, importedBounds.size.y);
            }

            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                Debug.LogError("The model has no active renderers. Enable it before setting up controls.");
                return;
            }
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float height = Mathf.Max(0.5f, bounds.size.y);

            var player = CreateObject("Player", scene);
            player.transform.position = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            // Preserve the model's world position, material, prefab connection and scale.
            var visual = CreateObject("Visual", scene);
            visual.transform.SetParent(player.transform, false);
            visual.transform.localRotation = Quaternion.Euler(0f, model.transform.eulerAngles.y, 0f);
            Undo.SetTransformParent(model.transform, visual.transform, "Attach player model");

            var character = Undo.AddComponent<CharacterController>(player);
            character.height = height;
            character.radius = height * 0.18f;
            character.center = Vector3.up * (height * 0.5f);
            character.stepOffset = height * 0.16f;
            character.skinWidth = height * 0.025f;
            character.slopeLimit = 45f;
            character.minMoveDistance = 0f;

            Camera camera = FindCamera(scene);
            if (camera == null)
            {
                var cameraObject = CreateObject("Main Camera", scene);
                cameraObject.tag = "MainCamera";
                camera = Undo.AddComponent<Camera>(cameraObject);
                Undo.AddComponent<AudioListener>(cameraObject);
            }
            Undo.RecordObject(camera, "Configure player camera");
            camera.nearClipPlane = 0.1f;
            camera.fieldOfView = 60f;
            camera.enabled = true;
            if (camera.transform.parent != null)
                Undo.SetTransformParent(camera.transform, null, "Detach player camera");

            CreateUI(scene, out MobileJoystick joystick, out MobileLookArea lookArea);
            EnsureEventSystem(scene);

            var motor = Undo.AddComponent<MobilePlayerController>(player);
            motor.Configure(joystick, camera.transform, visual.transform);
            var orbit = camera.GetComponent<MobileThirdPersonCamera>();
            if (orbit == null) orbit = Undo.AddComponent<MobileThirdPersonCamera>(camera.gameObject);
            Undo.RecordObject(orbit, "Configure camera orbit");
            orbit.Configure(player.transform, lookArea, height * 0.8f);
            var orbitProperties = new SerializedObject(orbit);
            orbitProperties.FindProperty("distance").floatValue = height * 1.95f;
            orbitProperties.ApplyModifiedProperties();
            Undo.RecordObject(camera.transform, "Position player camera");
            Quaternion initialRotation = Quaternion.Euler(15f, player.transform.eulerAngles.y, 0f);
            camera.transform.SetPositionAndRotation(player.transform.position + Vector3.up * height * 0.8f
                + initialRotation * Vector3.back * height * 1.95f, initialRotation);

            // The current prototype has no animation clips; translation works with a static model too.
            foreach (Animator animator in model.GetComponentsInChildren<Animator>())
            {
                Undo.RecordObject(animator, "Use controller movement");
                animator.applyRootMotion = false;
            }

            EditorUtility.SetDirty(motor);
            EditorUtility.SetDirty(orbit);
            Undo.RecordObjects(Resources.FindObjectsOfTypeAll<PlayerSettings>(),
                "Set Android landscape orientation");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = player;
            Undo.CollapseUndoOperations(undoGroup);
            Debug.Log($"Android controls ready. Player height: {height:F2} m. Save the scene and press Play. " +
                "Left joystick moves; drag the right half to look. Both accept independent touch pointers.", player);
        }

        [MenuItem(MenuPath, true)]
        private static bool CanSetup() => !EditorApplication.isPlayingOrWillChangePlaymode;

        private static GameObject FindModel(Scene scene)
        {
            GameObject selected = Selection.activeGameObject;
            if (selected != null && selected.scene == scene && selected.GetComponentInChildren<Renderer>() != null)
                return PrefabUtility.GetOutermostPrefabInstanceRoot(selected) ?? selected;

            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name.ToLowerInvariant().Contains("male") && root.GetComponentInChildren<Renderer>() != null)
                    return root;

            return null;
        }

        private static Camera FindCamera(Scene scene)
        {
            if (Camera.main != null && Camera.main.gameObject.scene == scene) return Camera.main;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var camera = root.GetComponentInChildren<Camera>();
                if (camera != null) return camera;
            }
            return null;
        }

        private static void CreateUI(Scene scene, out MobileJoystick joystick, out MobileLookArea lookArea)
        {
            GameObject canvasObject = CreateObject("Mobile Controls", scene, typeof(RectTransform));
            var canvas = Undo.AddComponent<Canvas>(canvasObject);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = Undo.AddComponent<CanvasScaler>(canvasObject);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            Undo.AddComponent<GraphicRaycaster>(canvasObject);

            RectTransform safeArea = CreateRect("Safe Area", canvasObject.transform);
            Stretch(safeArea, Vector2.zero, Vector2.one);

            RectTransform lookRect = CreateRect("Look Area (right half)", safeArea);
            Stretch(lookRect, new Vector2(0.5f, 0f), Vector2.one);
            var lookImage = Undo.AddComponent<Image>(lookRect.gameObject);
            lookImage.color = Color.clear;
            lookImage.raycastTarget = true;
            lookArea = Undo.AddComponent<MobileLookArea>(lookRect.gameObject);

            Sprite circle = GetCircleSprite();
            RectTransform joystickRect = CreateRect("Joystick", safeArea);
            joystickRect.anchorMin = joystickRect.anchorMax = Vector2.zero;
            joystickRect.anchoredPosition = new Vector2(145f, 145f);
            joystickRect.sizeDelta = new Vector2(190f, 190f);
            var baseImage = Undo.AddComponent<Image>(joystickRect.gameObject);
            baseImage.sprite = circle;
            baseImage.color = new Color(0.8f, 0.9f, 1f, 0.25f);
            baseImage.raycastTarget = true;
            joystick = Undo.AddComponent<MobileJoystick>(joystickRect.gameObject);

            RectTransform handle = CreateRect("Handle", joystickRect);
            handle.anchorMin = handle.anchorMax = new Vector2(0.5f, 0.5f);
            handle.anchoredPosition = Vector2.zero;
            handle.sizeDelta = new Vector2(114f, 114f);
            var handleImage = Undo.AddComponent<Image>(handle.gameObject);
            handleImage.sprite = circle;
            handleImage.color = new Color(0.9f, 0.95f, 1f, 0.8f);
            handleImage.raycastTarget = false;
            joystick.Handle = handle;
            joystick.ApplyReferenceAppearance();

            var mobileCanvas = Undo.AddComponent<MobileControlsCanvas>(canvasObject);
            mobileCanvas.Configure(safeArea, joystick, lookArea);
            EditorUtility.SetDirty(joystick);
            EditorUtility.SetDirty(mobileCanvas);
        }

        [MenuItem("Tools/Project Test/Update Joystick Appearance")]
        public static void UpdateJoystickAppearance()
        {
            RefreshJoystickAppearance(SceneManager.GetActiveScene());
        }

        [MenuItem("Tools/Project Test/Update Joystick Appearance", true)]
        private static bool CanUpdateJoystickAppearance() => !EditorApplication.isPlayingOrWillChangePlaymode;

        private static void RefreshJoystickAppearance(Scene scene)
        {
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Update joystick appearance");
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (MobileJoystick joystick in root.GetComponentsInChildren<MobileJoystick>(true))
            {
                Undo.RecordObject(joystick, "Update joystick appearance");
                Image baseImage = joystick.GetComponent<Image>();
                if (baseImage != null) Undo.RecordObject(baseImage, "Update joystick base");
                if (joystick.Handle != null)
                {
                    Undo.RecordObject(joystick.Handle, "Update joystick handle size");
                    Image handleImage = joystick.Handle.GetComponent<Image>();
                    if (handleImage != null) Undo.RecordObject(handleImage, "Update joystick handle");
                }
                joystick.ApplyReferenceAppearance();
                EditorUtility.SetDirty(joystick);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undoGroup);
        }

        private static void EnsureEventSystem(Scene scene)
        {
            EventSystem eventSystem = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                eventSystem = root.GetComponentInChildren<EventSystem>();
                if (eventSystem != null) break;
            }
            if (eventSystem == null)
            {
                var eventObject = CreateObject("EventSystem", scene);
                eventSystem = Undo.AddComponent<EventSystem>(eventObject);
            }

            foreach (BaseInputModule module in eventSystem.GetComponents<BaseInputModule>())
            {
                if (module is InputSystemUIInputModule) continue;
                Undo.RecordObject(module, "Use new Input System");
                module.enabled = false;
            }
            var input = eventSystem.GetComponent<InputSystemUIInputModule>();
            if (input == null) input = Undo.AddComponent<InputSystemUIInputModule>(eventSystem.gameObject);
            Undo.RecordObject(input, "Configure multitouch UI");
            input.AssignDefaultActions();
            input.pointerBehavior = UIPointerBehavior.SingleMouseOrPenButMultiTouchAndTrack;
            input.enabled = true;
            EditorUtility.SetDirty(input);
        }

        private static GameObject CreateObject(string name, Scene scene, params System.Type[] components)
        {
            var gameObject = new GameObject(name, components);
            SceneManager.MoveGameObjectToScene(gameObject, scene);
            Undo.RegisterCreatedObjectUndo(gameObject, "Create " + name);
            return gameObject;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject gameObject = CreateObject(name, parent.gameObject.scene, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            return (RectTransform)gameObject.transform;
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Sprite GetCircleSprite()
        {
            const string folder = "Assets/Art/Mobile";
            const string path = folder + "/JoystickCircle.png";
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;

            Directory.CreateDirectory(folder);
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float radius = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * size * 0.5f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(size * 0.5f - 1f - radius));
            }
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
