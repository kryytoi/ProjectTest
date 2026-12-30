using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectTest.Menu
{
    internal sealed class MenuStage : MonoBehaviour
    {
        private static readonly Vector3 Anchor = new(1264f, 25.7163f, 800f);
        private static readonly Vector3 Forward = new Vector3(-.96f, 0, -.28f).normalized;
        private Material boards, shade;
        private Texture2D falloff;
        private float closeup;
        public Camera View { get; private set; }
        public Transform Swivel { get; private set; }
        public GameObject Survivor { get; private set; }

        public void Build()
        {
            var village = new GameObject("Mirskoy Backdrop");
            village.transform.SetParent(transform.parent, false);
            MainMenuController.BuildBackdrop(village, Anchor, Forward);

            // Outfit fitting and skin calibration need the unrotated model at the origin.
            Swivel = new GameObject("Chair swivel").transform;
            Swivel.SetParent(transform, false);
            Survivor = AvatarFactory.Create(Swivel);
            Survivor.AddComponent<MenuSitPose>();
            Instantiate(Resources.Load<GameObject>("Menu/ComputerChair"), Swivel, false);
            Swivel.localPosition = Vector3.up * .09f;
            Swivel.localRotation = Quaternion.Euler(0, 225, 0);
            BuildDeck();gameObject.AddComponent<WinterStage>();
            transform.SetPositionAndRotation(Anchor, Quaternion.LookRotation(Forward));
            var cameraObject = new GameObject("Main Menu Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.transform.SetParent(transform, false);
            cameraObject.tag = "MainCamera";
            View = cameraObject.GetComponent<Camera>();
            View.nearClipPlane = .06f;
            View.cullingMask &= ~(1 << 5);
            View.clearFlags = CameraClearFlags.Skybox;
            Frame(false, Vector2.zero, 90);
            CoastalLight.Ensure().BindMenuNight(transform);
        }

        private void BuildDeck()
        {
            boards = MenuGeometry.Material("Weathered boards", new Color(.67f,.70f,.74f));
            boards.mainTexture = Resources.Load<Texture2D>("Coast/Surface/StoreBoards_Base");
            boards.mainTextureScale = new Vector2(2.15f, 1.7f);
            boards.SetFloat("_Smoothness", .23f);
            MenuGeometry.Part(transform, "Boardwalk", PrimitiveType.Cube, new Vector3(-.65f,-.01f,-.78f), new Vector3(4.3f,.2f,3.4f), boards);

            falloff = new Texture2D(64,64,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 4096; i++)
            {
                float r = new Vector2(i % 64 - 31.5f, i / 64 - 31.5f).magnitude / 31.5f;
                falloff.SetPixel(i % 64, i / 64, new Color(1,1,1,Mathf.SmoothStep(.86f,0,r)));
            }
            falloff.Apply(false,true);
            shade = new Material(UnityEngine.UI.Graphic.defaultGraphicMaterial) { mainTexture = falloff, color = Color.black };
            Contact(Swivel, Vector3.zero, 1.1f, .94f);
            Contact(transform, new Vector3(.72f,.09f,-.30f),.34f,.33f);
            foreach (Transform node in Survivor.GetComponentsInChildren<Transform>(true))
            {
                if (node.name.EndsWith("ToeBase"))
                {
                    Vector3 p = Swivel.InverseTransformPoint(node.position);
                    Contact(Swivel, new Vector3(p.x,0,p.z-.05f),.22f,.4f);
                }
                if (node.name != "Backpack" || !node.Find("Backpack body")) continue;
                // Set the pack beside the chair rather than pushing it through the backrest.
                node.SetParent(transform, true);
                node.localRotation = Quaternion.Euler(0, -18, 0);
                node.localPosition += new Vector3(-.88f,.285f,.06f) - transform.InverseTransformPoint(node.Find("Backpack body").position);
                Contact(node, node.Find("Backpack body").localPosition - Vector3.up * .195f, .60f,.43f);
            }
        }

        private void Contact(Transform parent, Vector3 point, float width, float length)
        {
            var patch = MenuGeometry.Part(parent,"Contact",PrimitiveType.Quad,point + Vector3.up * .002f,new Vector3(width,length,1),shade);
            patch.transform.localRotation = Quaternion.Euler(90,0,0);
            patch.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        public void Frame(bool gear, Vector2 offset, float fov)
        {
            closeup = Mathf.Lerp(closeup, gear ? 1f : 0f, 1 - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            float vertical = 35f + (fov - 90f) * .085f;
            float halfHeight = Mathf.Lerp(1.04f, .955f, closeup) + (fov - 90f) * .0015f;
            float distance = halfHeight / Mathf.Tan(vertical * Mathf.Deg2Rad * .5f);
            float shift = Mathf.Min(halfHeight * View.aspect * .39f, halfHeight * View.aspect - .92f);
            View.fieldOfView = vertical;
            var eye = new Vector3(-shift + .085f * offset.x,1.03f + .045f * offset.y,-distance);
            var aim = new Vector3(-shift + .024f * offset.x,.727f + .012f * closeup + .015f * offset.y,0);
            View.transform.localPosition = eye;
            View.transform.localRotation = Quaternion.LookRotation(aim - eye);
        }

        private void OnDestroy()
        {
            Destroy(boards);
            Destroy(shade);
            Destroy(falloff);
        }
    }
}
