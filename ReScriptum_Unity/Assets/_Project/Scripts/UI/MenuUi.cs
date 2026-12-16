using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ReScriptum.Menus
{
    /// <summary>
    /// Small helpers and the shared colours for the menus that are built in code.
    /// The level-complete screen uses it. PauseMenu and InventoryMenu still have their own private copies
    /// of the same helpers; they will be moved onto this class when the real Heaven-style interface is made,
    /// so that the look of every menu is changed in one place.
    /// </summary>
    public static class MenuUi
    {
        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.65f);
        public static readonly Color Panel = new Color(0.06f, 0.08f, 0.13f, 0.96f);
        public static readonly Color Gold = new Color(0.85f, 0.72f, 0.38f, 1f);
        public static readonly Color Text = new Color(0.82f, 0.86f, 0.92f, 1f);
        public static readonly Color Info = new Color(0.62f, 0.67f, 0.76f, 1f);
        public static readonly Color SelectedText = Color.white;
        public static readonly Color Highlight = new Color(0.85f, 0.72f, 0.38f, 0.22f);
        public static readonly Color Hint = new Color(0.5f, 0.55f, 0.65f, 1f);

        public static Font LoadFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont("Arial", 32);
            }
            return font;
        }

        public static Image CreateImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Text CreateText(string name, Transform parent, Font font, int size, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>A button action with several bindings (keyboard, gamepad). It must be enabled before it reads input.</summary>
        public static InputAction CreateButton(string name, params string[] bindings)
        {
            var action = new InputAction(name, InputActionType.Button);
            foreach (string binding in bindings)
            {
                action.AddBinding(binding);
            }
            return action;
        }
    }
}
