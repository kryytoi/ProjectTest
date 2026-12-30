using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectTest.Menu
{
    public static class AvatarFactory
    {
        public static GameObject Create(Transform parent)
        {
            var root = new GameObject("Player skin preview"); root.transform.SetParent(parent, false);
            Material skin = Resources.Load<Material>("GameMenu/PlayerSkin");
            root.AddComponent<PlayerOutfit>().Build();
            GameObject animated = ProjectTest.Mobile.PlayerIdleAnimation.TryBuild(root.transform);
            if (animated != null)
                root.GetComponent<PlayerOutfit>().FollowSkeleton(animated.transform);
            else
            {
                GameObject asset = Resources.Load<GameObject>("GameMenu/PlayerModel");
                if (asset != null)
                {
                    GameObject model = Object.Instantiate(asset, root.transform, false);
                    if (skin != null)
                        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
                        {
                            var materials = new Material[renderer.sharedMaterials.Length];
                            for (int i = 0; i < materials.Length; i++) materials[i] = skin;
                            renderer.sharedMaterials = materials;
                        }
                    model.AddComponent<ProjectTest.Mobile.MaleTextureClothing>().Bind(model.transform);
                }
                else Debug.LogError("Player model is missing from Resources/GameMenu/PlayerModel.");
            }
            root.GetComponent<PlayerOutfit>().Refresh();
            return root;
        }
    }

    public sealed class AvatarOrbitDrag : MonoBehaviour, IPointerDownHandler, IDragHandler, IInitializePotentialDragHandler
    {
        public Transform Target { get; set; }
        public void OnPointerDown(PointerEventData data) { }
        public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;
        public void OnDrag(PointerEventData data)
        {
            if (Target != null && data.button == PointerEventData.InputButton.Left)
                Target.Rotate(0, -data.delta.x * 0.45f, 0, Space.Self);
        }
    }
}
