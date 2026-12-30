using ProjectTest.Menu;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectTest.Gameplay
{
    // One texture and one cached sprite per glyph, shared by all gameplay canvases.
    internal static class TouchHud
    {
        internal enum Glyph
        {
            Disc, Primary, Menu, Backpack, Admin, Expand,
            Hammer, Hand, Jump, Crouch, Stand, Reload,
            Axe, Pickaxe, Fire, Charge, Crate, Place,
            Rotate, Cancel, Crosshair, Wrench, Heart, Food
        }

        static readonly Sprite[] sprites = new Sprite[24];
        static Texture2D atlas;
        internal static readonly Color Ice = new Color32(152, 212, 210, 255);
        internal static readonly Vector2 BottomRight = new Vector2(1, 0);
        internal static readonly Vector2 TopLeft = new Vector2(0, 1);

        internal static Sprite Symbol(Glyph glyph)
        {
            int id = (int)glyph;
            if (sprites[id]) return sprites[id];
            if (!atlas) atlas = Resources.Load<Texture2D>("MobileControls/TouchIcons");
            float size = atlas.width / 6f;
            var cell = new Rect(id % 6 * size, (3 - id / 6) * size, size, size);
            var sprite = Sprite.Create(atlas, cell, Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
            sprite.name = glyph.ToString();
            return sprites[id] = sprite;
        }

        // Fixed canvas units keep all tap targets square on wide screens and tablets.
        internal static RectTransform At(string name, Transform parent, Vector2 anchor,
            float x, float y, float width, float height)
        {
            var rect = MenuUI.Rect(name, parent, anchor, anchor);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        internal static Image Draw(RectTransform rect, Glyph glyph)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Symbol(glyph);
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        internal static Button Control(string name, Transform parent, Vector2 anchor,
            float x, float y, float diameter, Glyph glyph, UnityAction click, bool primary = false)
        {
            var rect = At(name, parent, anchor, x, y, diameter, diameter);
            var background = Draw(rect, primary ? Glyph.Primary : Glyph.Disc);
            background.raycastTarget = true;
            background.color = primary ? new Color(0.95f, 0.89f, 0.80f, 0.86f) : new Color(0.86f, 0.90f, 0.91f, 0.74f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.88f, 0.72f, 0.48f, 0.88f);
            colors.fadeDuration = .06f;
            button.colors = colors;
            if (click != null) button.onClick.AddListener(click);
            rect.gameObject.AddComponent<TouchPressScale>();
            var inset = Vector2.one * .20f;
            var icon = Draw(MenuUI.Rect("Glyph", rect, inset, Vector2.one - inset), glyph);
            icon.color = new Color(0.94f, 0.93f, 0.89f, 0.95f);
            return button;
        }

        internal static Image Face(Button button) => button.transform.Find("Glyph").GetComponent<Image>();

        internal static Glyph Attack(InventoryEntry item)
        {
            if (item == null) return Glyph.Hand;
            if (item.Definition.Kind == ItemKind.Weapon) return Glyph.Fire;
            if (item.Definition.Kind == ItemKind.Explosive) return Glyph.Charge;
            return item.itemId == "pickaxe" ? Glyph.Pickaxe : Glyph.Axe;
        }

        private sealed class TouchPressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            private Vector3 targetScale = Vector3.one;

            public void OnPointerDown(PointerEventData e) => targetScale = Vector3.one * 0.92f;
            public void OnPointerUp(PointerEventData e) => targetScale = Vector3.one;
            public void OnPointerExit(PointerEventData e) => targetScale = Vector3.one;
            private void OnDisable() { targetScale = Vector3.one; transform.localScale = Vector3.one; }

            private void Update()
            {
                if ((transform.localScale - targetScale).sqrMagnitude < 0.0001f)
                {
                    transform.localScale = targetScale;
                    return;
                }
                transform.localScale = Vector3.Lerp(transform.localScale, targetScale, 1f - Mathf.Exp(-24f * Time.unscaledDeltaTime));
            }
        }
    }
}
