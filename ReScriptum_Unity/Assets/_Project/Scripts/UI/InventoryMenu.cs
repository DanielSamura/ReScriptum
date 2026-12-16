using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ReScriptum.Combat;
using ReScriptum.Core;
using ReScriptum.Items;
using ReScriptum.Player;

namespace ReScriptum.Menus
{
    /// <summary>
    /// The inventory screen. Opens with I (gamepad: Select / Back) and pauses the game while it is open.
    /// It lists everything in PlayerInventory with a short description of the selected item.
    ///  - Confirm on a weapon: equips it.
    ///  - Confirm on a healing potion: drinks it (not when health is full).
    ///
    /// Like PauseMenu, the whole interface is built by this script when the game starts, so the scene only needs
    /// one empty object with this component. Keys inside: W/S (or arrows, stick, d-pad) to choose,
    /// Enter / Space (gamepad A) to use, I / Esc / Backspace (gamepad B or Select) to close.
    /// With the mouse: move to choose, left click to use.
    ///
    /// The look is deliberately simple and mirrors the pause menu. The two will share one UI toolkit
    /// when the real Heaven-style interface is made.
    /// </summary>
    public class InventoryMenu : MonoBehaviour
    {
        private sealed class Row
        {
            public ItemInfo Item;
            public int Count;

            public RectTransform Rect;
            public Image Highlight;
            public Text Label;
            public Text ValueText;
        }

        [Header("References (found automatically if empty)")]
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private PlayerWeapons weapons;
        [SerializeField] private PlayerInputReader playerInput;

        // Layout
        private const float PanelWidth = 1000f;
        private const float RowsTop = 130f;
        private const float RowHeight = 64f;
        private const float RowPitch = 70f;
        private const float DescriptionHeight = 120f;
        private const float HintHeight = 80f;

        // Colours (the same as the pause menu)
        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.65f);
        private static readonly Color PanelColor = new Color(0.06f, 0.08f, 0.13f, 0.96f);
        private static readonly Color GoldColor = new Color(0.85f, 0.72f, 0.38f, 1f);
        private static readonly Color TextColor = new Color(0.82f, 0.86f, 0.92f, 1f);
        private static readonly Color SelectedTextColor = Color.white;
        private static readonly Color HighlightColor = new Color(0.85f, 0.72f, 0.38f, 0.22f);
        private static readonly Color HintColor = new Color(0.5f, 0.55f, 0.65f, 1f);

        public bool IsOpen { get; private set; }

        private Health playerHealth;
        private bool subscribed;
        private int openedFrame = -1;

        private GameObject canvasObject;
        private RectTransform panelRect;
        private RectTransform rowsRoot;
        private Text titleText;
        private Text descriptionText;
        private Text hintText;
        private Font font;

        private List<Row> rows = new List<Row>();
        private int selectedIndex;
        private string messageKey;

        private InputAction navUp;
        private InputAction navDown;
        private InputAction navSubmit;
        private InputAction navCancel;

        private Row SelectedRow => selectedIndex >= 0 && selectedIndex < rows.Count ? rows[selectedIndex] : null;

        // ---------- Unity lifecycle ----------

        private void Awake()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont("Arial", 32);
            }

            navUp = CreateButton("InvUp", "<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");
            navDown = CreateButton("InvDown", "<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down", "<Gamepad>/leftStick/down");
            navSubmit = CreateButton("InvSubmit", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            navCancel = CreateButton("InvCancel", "<Keyboard>/i", "<Keyboard>/escape", "<Keyboard>/backspace", "<Gamepad>/buttonEast", "<Gamepad>/select");

            BuildCanvas();
        }

        private void OnEnable()
        {
            if (playerInput == null)
            {
                playerInput = FindAnyObjectByType<PlayerInputReader>();
            }
            if (inventory == null)
            {
                inventory = FindAnyObjectByType<PlayerInventory>();
            }
            if (weapons == null)
            {
                weapons = FindAnyObjectByType<PlayerWeapons>();
            }

            if (playerInput != null)
            {
                playerHealth = playerInput.GetComponent<Health>();
                playerInput.InventoryPressed += OnInventoryPressed;
                subscribed = true;
            }
            else
            {
                Debug.LogWarning($"[Inventory] {name}: no PlayerInputReader found in the scene, so the inventory key will not work.", this);
            }

            if (inventory != null)
            {
                inventory.Changed += OnInventoryChanged;
            }
            else
            {
                Debug.LogWarning($"[Inventory] {name}: no PlayerInventory found in the scene. Add the PlayerInventory component to Eleanor.", this);
            }

            Localization.LanguageChanged += OnLanguageChanged;
        }

        private void OnDisable()
        {
            if (subscribed && playerInput != null)
            {
                playerInput.InventoryPressed -= OnInventoryPressed;
            }
            subscribed = false;

            if (inventory != null)
            {
                inventory.Changed -= OnInventoryChanged;
            }

            Localization.LanguageChanged -= OnLanguageChanged;

            // Never leave the game paused if this object is switched off or destroyed while the inventory is open.
            if (IsOpen)
            {
                Close();
            }
        }

        private void OnDestroy()
        {
            navUp?.Dispose();
            navDown?.Dispose();
            navSubmit?.Dispose();
            navCancel?.Dispose();
        }

        private void Update()
        {
            // The key that opened the inventory must not close it in the same frame.
            if (!IsOpen || Time.frameCount == openedFrame)
            {
                return;
            }

            HandleMouse();

            if (navUp.WasPressedThisFrame()) { MoveSelection(-1); }
            if (navDown.WasPressedThisFrame()) { MoveSelection(1); }
            if (navSubmit.WasPressedThisFrame()) { ActivateSelected(); }
            if (navCancel.WasPressedThisFrame()) { Close(); }
        }

        // ---------- Open and close ----------

        private void OnInventoryPressed()
        {
            // Another menu (the pause menu) already has the game paused: do not open on top of it.
            if (!IsOpen && !GameState.IsPaused)
            {
                Open();
            }
        }

        private void Open()
        {
            if (IsOpen || inventory == null)
            {
                return;
            }

            IsOpen = true;
            openedFrame = Time.frameCount;
            GameState.SetPaused(true);
            SetNavigationEnabled(true);

            if (playerInput != null)
            {
                playerInput.SetGameplayInputEnabled(false);
            }

            canvasObject.SetActive(true);
            selectedIndex = 0;
            messageKey = null;
            Rebuild();
        }

        private void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            SetNavigationEnabled(false);
            canvasObject.SetActive(false);
            GameState.SetPaused(false);

            // A dead player's input is switched on again by her own respawn, so do not do it here.
            bool playerDead = playerHealth != null && playerHealth.IsDead;
            if (playerInput != null && !playerDead)
            {
                playerInput.SetGameplayInputEnabled(true);
            }
        }

        private void OnInventoryChanged()
        {
            if (IsOpen)
            {
                Rebuild();
            }
        }

        private void OnLanguageChanged()
        {
            if (IsOpen)
            {
                RefreshAll();
            }
        }

        // ---------- Content ----------

        /// <summary>Builds the rows again from the inventory (when the screen opens or the contents change).</summary>
        private void Rebuild()
        {
            int previous = selectedIndex;

            for (int i = rowsRoot.childCount - 1; i >= 0; i--)
            {
                GameObject child = rowsRoot.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }

            rows = new List<Row>();
            foreach (PlayerInventory.Slot slot in inventory.Slots)
            {
                if (ItemCatalog.TryGet(slot.itemId, out ItemInfo info))
                {
                    rows.Add(new Row { Item = info, Count = slot.count });
                }
            }

            float y = RowsTop;
            foreach (Row row in rows)
            {
                BuildRowUi(row, y);
                y += RowPitch;
            }

            float listHeight = Mathf.Max(rows.Count, 1) * RowPitch;
            panelRect.sizeDelta = new Vector2(PanelWidth, RowsTop + listHeight + DescriptionHeight + HintHeight + 10f);

            selectedIndex = rows.Count == 0 ? -1 : Mathf.Clamp(previous, 0, rows.Count - 1);
            RefreshAll();
        }

        private void ActivateSelected()
        {
            Row row = SelectedRow;
            if (row == null)
            {
                return;
            }

            messageKey = null;

            if (row.Item.Type == ItemType.Weapon)
            {
                if (weapons != null)
                {
                    weapons.EquipByKey(row.Item.Id);
                }
            }
            else
            {
                switch (inventory.TryUse(row.Item.Id))
                {
                    case UseResult.HealthFull:
                        messageKey = "inventory.healthfull";
                        break;
                    case UseResult.TooSoon:
                        messageKey = "inventory.toosoon";
                        break;
                }
            }

            // Using a potion changes the inventory, which rebuilds the rows by itself; equipping does not.
            RefreshAll();
        }

        // ---------- Navigation ----------

        private void MoveSelection(int direction)
        {
            if (rows.Count == 0)
            {
                return;
            }

            selectedIndex = (selectedIndex + direction + rows.Count) % rows.Count;
            messageKey = null;
            RefreshAll();
        }

        private void HandleMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            Vector2 position = mouse.position.ReadValue();

            if (mouse.delta.ReadValue().sqrMagnitude > 0.25f)
            {
                int hovered = RowUnderPoint(position);
                if (hovered >= 0 && hovered != selectedIndex)
                {
                    selectedIndex = hovered;
                    messageKey = null;
                    RefreshAll();
                }
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                int clicked = RowUnderPoint(position);
                if (clicked >= 0)
                {
                    selectedIndex = clicked;
                    ActivateSelected();
                }
            }
        }

        private int RowUnderPoint(Vector2 screenPoint)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                if (row.Rect != null && RectTransformUtility.RectangleContainsScreenPoint(row.Rect, screenPoint, null))
                {
                    return i;
                }
            }
            return -1;
        }

        private void SetNavigationEnabled(bool enabled)
        {
            InputAction[] all = { navUp, navDown, navSubmit, navCancel };
            foreach (InputAction action in all)
            {
                if (enabled)
                {
                    action.Enable();
                }
                else
                {
                    action.Disable();
                }
            }
        }

        // ---------- Showing the current state ----------

        private void RefreshAll()
        {
            titleText.text = Localization.Get("inventory.title");
            hintText.text = Localization.Get("inventory.hint");

            for (int i = 0; i < rows.Count; i++)
            {
                RefreshRow(rows[i], i == selectedIndex);
            }

            descriptionText.text = DescriptionFor(SelectedRow);
        }

        private string DescriptionFor(Row row)
        {
            if (messageKey != null)
            {
                return Localization.Get(messageKey);
            }

            if (row == null)
            {
                return Localization.Get("inventory.empty");
            }

            string text = Localization.Get(row.Item.DescriptionKey);
            return row.Item.HealAmount > 0 ? string.Format(text, row.Item.HealAmount) : text;
        }

        private void RefreshRow(Row row, bool selected)
        {
            row.Label.text = Localization.Get(row.Item.NameKey);

            bool equipped = row.Item.Type == ItemType.Weapon
                            && weapons != null
                            && weapons.IsEquipped(row.Item.Id);

            if (row.Item.Type == ItemType.Weapon)
            {
                row.ValueText.text = equipped ? Localization.Get("inventory.equipped") : string.Empty;
            }
            else
            {
                row.ValueText.text = "x" + row.Count;
            }

            row.Highlight.color = selected ? HighlightColor : Color.clear;

            Color textColor = selected ? SelectedTextColor : TextColor;
            row.Label.color = textColor;
            row.ValueText.color = equipped ? GoldColor : textColor;
        }

        // ---------- Building the interface ----------

        private void BuildCanvas()
        {
            canvasObject = new GameObject("InventoryMenuCanvas");
            canvasObject.transform.SetParent(transform, false);

            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Image dim = CreateImage("Dim", canvasObject.transform, DimColor);
            Stretch(dim.rectTransform);

            Image panel = CreateImage("Panel", canvasObject.transform, PanelColor);
            panelRect = panel.rectTransform;
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;

            titleText = CreateText("Title", panelRect, 56, TextAnchor.MiddleCenter, GoldColor);
            RectTransform titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0.5f, 1f);
            titleRect.anchorMax = new Vector2(0.5f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -26f);
            titleRect.sizeDelta = new Vector2(PanelWidth - 80f, 72f);

            Image line = CreateImage("TitleLine", panelRect, new Color(GoldColor.r, GoldColor.g, GoldColor.b, 0.7f));
            RectTransform lineRect = line.rectTransform;
            lineRect.anchorMin = new Vector2(0.5f, 1f);
            lineRect.anchorMax = new Vector2(0.5f, 1f);
            lineRect.pivot = new Vector2(0.5f, 1f);
            lineRect.anchoredPosition = new Vector2(0f, -104f);
            lineRect.sizeDelta = new Vector2(PanelWidth - 160f, 3f);

            var rowsObject = new GameObject("Rows", typeof(RectTransform));
            rowsObject.transform.SetParent(panelRect, false);
            rowsRoot = rowsObject.GetComponent<RectTransform>();
            Stretch(rowsRoot);

            // Thin line above the description, then the description itself (wraps onto several lines).
            Image descLine = CreateImage("DescriptionLine", panelRect, new Color(GoldColor.r, GoldColor.g, GoldColor.b, 0.35f));
            RectTransform descLineRect = descLine.rectTransform;
            descLineRect.anchorMin = new Vector2(0.5f, 0f);
            descLineRect.anchorMax = new Vector2(0.5f, 0f);
            descLineRect.pivot = new Vector2(0.5f, 0f);
            descLineRect.anchoredPosition = new Vector2(0f, HintHeight + DescriptionHeight);
            descLineRect.sizeDelta = new Vector2(PanelWidth - 160f, 2f);

            descriptionText = CreateText("Description", panelRect, 28, TextAnchor.UpperLeft, TextColor);
            descriptionText.horizontalOverflow = HorizontalWrapMode.Wrap;
            descriptionText.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform descRect = descriptionText.rectTransform;
            descRect.anchorMin = new Vector2(0.5f, 0f);
            descRect.anchorMax = new Vector2(0.5f, 0f);
            descRect.pivot = new Vector2(0.5f, 0f);
            descRect.anchoredPosition = new Vector2(0f, HintHeight);
            descRect.sizeDelta = new Vector2(PanelWidth - 100f, DescriptionHeight - 10f);

            hintText = CreateText("Hint", panelRect, 24, TextAnchor.MiddleCenter, HintColor);
            RectTransform hintRect = hintText.rectTransform;
            hintRect.anchorMin = new Vector2(0f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.anchoredPosition = new Vector2(0f, 20f);
            hintRect.sizeDelta = new Vector2(-60f, 40f);

            canvasObject.SetActive(false);
        }

        private void BuildRowUi(Row row, float y)
        {
            var rowObject = new GameObject("Row", typeof(RectTransform));
            rowObject.transform.SetParent(rowsRoot, false);

            row.Rect = rowObject.GetComponent<RectTransform>();
            row.Rect.anchorMin = new Vector2(0f, 1f);
            row.Rect.anchorMax = new Vector2(1f, 1f);
            row.Rect.pivot = new Vector2(0.5f, 1f);
            row.Rect.anchoredPosition = new Vector2(0f, -y);
            row.Rect.sizeDelta = new Vector2(-80f, RowHeight);

            row.Highlight = CreateImage("Highlight", row.Rect, Color.clear);
            Stretch(row.Highlight.rectTransform);

            row.Label = CreateText("Label", row.Rect, 34, TextAnchor.MiddleLeft, TextColor);
            RectTransform labelRect = row.Label.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(0.65f, 1f);
            labelRect.offsetMin = new Vector2(28f, 0f);
            labelRect.offsetMax = new Vector2(0f, 0f);

            row.ValueText = CreateText("Value", row.Rect, 32, TextAnchor.MiddleRight, TextColor);
            RectTransform valueRect = row.ValueText.rectTransform;
            valueRect.anchorMin = new Vector2(0.65f, 0f);
            valueRect.anchorMax = new Vector2(1f, 1f);
            valueRect.offsetMin = new Vector2(0f, 0f);
            valueRect.offsetMax = new Vector2(-28f, 0f);
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text CreateText(string name, Transform parent, int size, TextAnchor anchor, Color color)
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

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static InputAction CreateButton(string name, params string[] bindings)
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
