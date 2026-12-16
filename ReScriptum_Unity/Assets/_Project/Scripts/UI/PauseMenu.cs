using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ReScriptum.Combat;
using ReScriptum.Core;
using ReScriptum.Player;

namespace ReScriptum.Menus
{
    /// <summary>
    /// The pause menu: Resume, Settings, Controls, Quit.
    /// Opens and closes with Esc (or Start on a gamepad). Works with keyboard, gamepad and mouse.
    ///
    /// The whole interface is built by this script when the game starts, so the scene only needs
    /// one empty object with this component. Every setting on the Settings page really changes
    /// something (see GameSettings), and every text comes from Localization.
    ///
    /// Controls inside the menu: W/S or Up/Down arrows (stick, d-pad) to choose, A/D or Left/Right to change a value,
    /// Enter / Space (gamepad A) to confirm, Esc / Backspace (gamepad B) to go back. With the mouse: move to choose,
    /// left click to confirm or change forward, right click to change backward.
    ///
    /// The look (colours, sizes) is deliberately simple. It can be replaced by the real Heaven-style UI later
    /// without changing how pausing and settings work.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        private enum Page
        {
            Root,
            Settings,
            Controls
        }

        private sealed class Row
        {
            public string LabelKey;
            public Func<string> Value;     // text of the value column; null = no value column
            public Action Submit;          // confirm / click (buttons)
            public Action<int> Adjust;     // left/right change (options); null = not adjustable
            public bool Selectable = true;

            public RectTransform Rect;
            public Image Highlight;
            public Text Label;
            public Text ValueText;
        }

        [Header("References")]
        [Tooltip("The player's input reader, used for the pause button. If empty, it is found in the scene.")]
        [SerializeField] private PlayerInputReader playerInput;

        // Layout
        private const float PanelWidth = 1000f;
        private const float RowsTop = 130f;
        private const float RowHeight = 64f;
        private const float RowPitch = 70f;
        private const float HintHeight = 90f;

        // Colours: dark graphite and navy, silver text, restrained gold
        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.65f);
        private static readonly Color PanelColor = new Color(0.06f, 0.08f, 0.13f, 0.96f);
        private static readonly Color GoldColor = new Color(0.85f, 0.72f, 0.38f, 1f);
        private static readonly Color TextColor = new Color(0.82f, 0.86f, 0.92f, 1f);
        private static readonly Color InfoColor = new Color(0.62f, 0.67f, 0.76f, 1f);
        private static readonly Color SelectedTextColor = Color.white;
        private static readonly Color HighlightColor = new Color(0.85f, 0.72f, 0.38f, 0.22f);
        private static readonly Color HintColor = new Color(0.5f, 0.55f, 0.65f, 1f);

        public bool IsOpen { get; private set; }

        private Health playerHealth;
        private bool subscribed;

        private GameObject canvasObject;
        private RectTransform panelRect;
        private RectTransform rowsRoot;
        private Text titleText;
        private Text hintText;
        private Font font;

        private Page currentPage = Page.Root;
        private List<Row> rows = new List<Row>();
        private int selectedIndex;
        private readonly Dictionary<Page, int> lastSelection = new Dictionary<Page, int>();

        private InputAction navUp;
        private InputAction navDown;
        private InputAction navLeft;
        private InputAction navRight;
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

            navUp = CreateButton("MenuUp", "<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");
            navDown = CreateButton("MenuDown", "<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down", "<Gamepad>/leftStick/down");
            navLeft = CreateButton("MenuLeft", "<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left", "<Gamepad>/leftStick/left");
            navRight = CreateButton("MenuRight", "<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right", "<Gamepad>/leftStick/right");
            navSubmit = CreateButton("MenuSubmit", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            navCancel = CreateButton("MenuCancel", "<Keyboard>/backspace", "<Gamepad>/buttonEast");

            BuildCanvas();
        }

        private void OnEnable()
        {
            if (playerInput == null)
            {
                playerInput = FindAnyObjectByType<PlayerInputReader>();
            }

            if (playerInput != null)
            {
                playerHealth = playerInput.GetComponent<Health>();
                playerInput.PausePressed += OnPausePressed;
                subscribed = true;
            }
            else
            {
                Debug.LogWarning($"[Pause] {name}: no PlayerInputReader found in the scene, so the pause button will not work.", this);
            }

            Localization.LanguageChanged += OnLanguageChanged;
        }

        private void OnDisable()
        {
            if (subscribed && playerInput != null)
            {
                playerInput.PausePressed -= OnPausePressed;
            }
            subscribed = false;

            Localization.LanguageChanged -= OnLanguageChanged;

            // Never leave the game paused if this object is switched off or destroyed while the menu is open.
            if (IsOpen)
            {
                Close();
            }
        }

        private void OnDestroy()
        {
            navUp?.Dispose();
            navDown?.Dispose();
            navLeft?.Dispose();
            navRight?.Dispose();
            navSubmit?.Dispose();
            navCancel?.Dispose();
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }

            HandleMouse();

            if (navUp.WasPressedThisFrame()) { MoveSelection(-1); }
            if (navDown.WasPressedThisFrame()) { MoveSelection(1); }
            if (navLeft.WasPressedThisFrame()) { AdjustSelected(-1); }
            if (navRight.WasPressedThisFrame()) { AdjustSelected(1); }
            if (navSubmit.WasPressedThisFrame()) { SubmitSelected(); }
            if (navCancel.WasPressedThisFrame()) { GoBack(); }
        }

        // ---------- Open, close, back ----------

        private void OnPausePressed()
        {
            if (!IsOpen)
            {
                // Another menu (the inventory) already has the game paused: it closes itself with Esc.
                if (!GameState.IsPaused)
                {
                    Open();
                }
            }
            else
            {
                // Esc: back from a sub-page, or resume from the main page.
                GoBack();
            }
        }

        private void Open()
        {
            if (IsOpen)
            {
                return;
            }

            IsOpen = true;
            GameState.SetPaused(true);
            SetNavigationEnabled(true);

            if (playerInput != null)
            {
                playerInput.SetGameplayInputEnabled(false);
            }

            canvasObject.SetActive(true);
            lastSelection.Clear();
            rows.Clear();
            ShowPage(Page.Root);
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

        private void GoBack()
        {
            if (currentPage != Page.Root)
            {
                ShowPage(Page.Root);
            }
            else
            {
                Close();
            }
        }

        private void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnLanguageChanged()
        {
            if (IsOpen)
            {
                RefreshAll();
            }
        }

        // ---------- Pages ----------

        private List<Row> CreateRows(Page page)
        {
            var list = new List<Row>();

            switch (page)
            {
                case Page.Root:
                    list.Add(MakeButton("pause.resume", Close));
                    list.Add(MakeButton("pause.settings", () => ShowPage(Page.Settings)));
                    list.Add(MakeButton("pause.controls", () => ShowPage(Page.Controls)));
                    list.Add(MakeButton("pause.quit", QuitGame));
                    break;

                case Page.Settings:
                    list.Add(MakeOption("settings.language",
                        () => Localization.NativeName(Localization.Current),
                        dir => GameSettings.CycleLanguage(dir)));

                    list.Add(MakeOption("settings.volume",
                        () => GameSettings.MasterVolumePercent + "%",
                        dir => GameSettings.ChangeVolume(dir * 10)));

                    list.Add(MakeOption("settings.screenmode",
                        () => Localization.Get(GameSettings.Fullscreen ? "screenmode.fullscreen" : "screenmode.windowed"),
                        dir => GameSettings.ToggleFullscreen()));

                    list.Add(MakeOption("settings.resolution",
                        () => GameSettings.ScreenResolution.x + " x " + GameSettings.ScreenResolution.y,
                        dir => GameSettings.CycleResolution(dir)));

                    list.Add(MakeOption("settings.vsync",
                        () => Localization.Get(GameSettings.VSync ? "common.on" : "common.off"),
                        dir => GameSettings.ToggleVSync()));

                    list.Add(MakeOption("settings.shake",
                        () => Localization.Get("shake." + GameSettings.Shake.ToString().ToLowerInvariant()),
                        dir => GameSettings.CycleShake(dir)));

                    list.Add(MakeOption("settings.hitstop",
                        () => Localization.Get(GameSettings.HitStopEnabled ? "common.on" : "common.off"),
                        dir => GameSettings.ToggleHitStop()));

                    list.Add(MakeButton("common.back", GoBack));
                    break;

                case Page.Controls:
                    list.Add(MakeInfo("controls.move", "keys.move"));
                    list.Add(MakeInfo("controls.jump", "keys.jump"));
                    list.Add(MakeInfo("controls.crouch", "keys.crouch"));
                    list.Add(MakeInfo("controls.dodge", "keys.dodge"));
                    list.Add(MakeInfo("controls.slide", "keys.slide"));
                    list.Add(MakeInfo("controls.attack", "keys.attack"));
                    list.Add(MakeInfo("controls.block", "keys.block"));
                    list.Add(MakeInfo("controls.weapon", "keys.weapon"));
                    list.Add(MakeInfo("controls.potion", "keys.potion"));
                    list.Add(MakeInfo("controls.inventory", "keys.inventory"));
                    list.Add(MakeInfo("controls.pause", "keys.pause"));
                    list.Add(MakeInfo("controls.gamepad", "keys.gamepad"));
                    list.Add(MakeButton("common.back", GoBack));
                    break;
            }

            return list;
        }

        private static string TitleKey(Page page)
        {
            switch (page)
            {
                case Page.Settings: return "settings.title";
                case Page.Controls: return "controls.title";
                default: return "pause.title";
            }
        }

        private void ShowPage(Page page)
        {
            // Remember where the selection was on the page we are leaving.
            if (rows.Count > 0)
            {
                lastSelection[currentPage] = selectedIndex;
            }

            currentPage = page;

            for (int i = rowsRoot.childCount - 1; i >= 0; i--)
            {
                GameObject child = rowsRoot.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }

            rows = CreateRows(page);

            float y = RowsTop;
            foreach (Row row in rows)
            {
                BuildRowUi(row, y);
                y += RowPitch;
            }

            panelRect.sizeDelta = new Vector2(PanelWidth, RowsTop + rows.Count * RowPitch + HintHeight);

            selectedIndex = FirstSelectable();
            if (lastSelection.TryGetValue(page, out int remembered)
                && remembered >= 0 && remembered < rows.Count && rows[remembered].Selectable)
            {
                selectedIndex = remembered;
            }

            RefreshAll();
        }

        private int FirstSelectable()
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Selectable)
                {
                    return i;
                }
            }
            return -1;
        }

        // ---------- Navigation ----------

        private void MoveSelection(int direction)
        {
            if (rows.Count == 0)
            {
                return;
            }

            int index = selectedIndex;
            for (int step = 0; step < rows.Count; step++)
            {
                index = (index + direction + rows.Count) % rows.Count;
                if (rows[index].Selectable)
                {
                    selectedIndex = index;
                    RefreshAll();
                    return;
                }
            }
        }

        private void AdjustSelected(int direction)
        {
            Row row = SelectedRow;
            if (row == null || row.Adjust == null)
            {
                return;
            }

            row.Adjust(direction);
            RefreshAll();
        }

        private void SubmitSelected()
        {
            Row row = SelectedRow;
            if (row == null)
            {
                return;
            }

            if (row.Submit != null)
            {
                row.Submit();
            }
            else if (row.Adjust != null)
            {
                row.Adjust(1);
                RefreshAll();
            }
        }

        private void HandleMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            Vector2 position = mouse.position.ReadValue();

            // Hover selects, but only when the mouse actually moved, so it does not fight the keyboard.
            if (mouse.delta.ReadValue().sqrMagnitude > 0.25f)
            {
                int hovered = RowUnderPoint(position);
                if (hovered >= 0 && hovered != selectedIndex)
                {
                    selectedIndex = hovered;
                    RefreshAll();
                }
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                int clicked = RowUnderPoint(position);
                if (clicked >= 0)
                {
                    selectedIndex = clicked;
                    SubmitSelected();
                    if (IsOpen)
                    {
                        RefreshAll();
                    }
                }
            }
            else if (mouse.rightButton.wasPressedThisFrame)
            {
                int clicked = RowUnderPoint(position);
                if (clicked >= 0)
                {
                    selectedIndex = clicked;
                    AdjustSelected(-1);
                }
            }
        }

        private int RowUnderPoint(Vector2 screenPoint)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                if (row.Selectable && row.Rect != null
                    && RectTransformUtility.RectangleContainsScreenPoint(row.Rect, screenPoint, null))
                {
                    return i;
                }
            }
            return -1;
        }

        private void SetNavigationEnabled(bool enabled)
        {
            InputAction[] all = { navUp, navDown, navLeft, navRight, navSubmit, navCancel };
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
            titleText.text = Localization.Get(TitleKey(currentPage));
            hintText.text = Localization.Get("hint");

            for (int i = 0; i < rows.Count; i++)
            {
                RefreshRow(rows[i], i == selectedIndex);
            }
        }

        private void RefreshRow(Row row, bool selected)
        {
            row.Label.text = Localization.Get(row.LabelKey);

            if (row.ValueText != null)
            {
                string value = row.Value();
                if (selected && row.Adjust != null)
                {
                    value = "<  " + value + "  >";
                }
                row.ValueText.text = value;
            }

            row.Highlight.color = selected ? HighlightColor : Color.clear;

            Color textColor = !row.Selectable ? InfoColor : (selected ? SelectedTextColor : TextColor);
            row.Label.color = textColor;
            if (row.ValueText != null)
            {
                row.ValueText.color = row.Selectable ? textColor : TextColor;
            }
        }

        // ---------- Building the interface ----------

        private static Row MakeButton(string labelKey, Action submit)
        {
            return new Row { LabelKey = labelKey, Submit = submit };
        }

        private static Row MakeOption(string labelKey, Func<string> value, Action<int> adjust)
        {
            return new Row { LabelKey = labelKey, Value = value, Adjust = adjust };
        }

        private static Row MakeInfo(string labelKey, string valueKey)
        {
            return new Row
            {
                LabelKey = labelKey,
                Value = () => Localization.Get(valueKey),
                Selectable = false
            };
        }

        private void BuildCanvas()
        {
            canvasObject = new GameObject("PauseMenuCanvas");
            canvasObject.transform.SetParent(transform, false);

            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Dim the game behind the menu.
            Image dim = CreateImage("Dim", canvasObject.transform, DimColor);
            Stretch(dim.rectTransform);

            // The panel (its height is set for every page).
            Image panel = CreateImage("Panel", canvasObject.transform, PanelColor);
            panelRect = panel.rectTransform;
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;

            // Title and the gold line under it.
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

            // Container for the rows.
            var rowsObject = new GameObject("Rows", typeof(RectTransform));
            rowsObject.transform.SetParent(panelRect, false);
            rowsRoot = rowsObject.GetComponent<RectTransform>();
            Stretch(rowsRoot);

            // Hint line at the bottom.
            hintText = CreateText("Hint", panelRect, 24, TextAnchor.MiddleCenter, HintColor);
            RectTransform hintRect = hintText.rectTransform;
            hintRect.anchorMin = new Vector2(0f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.anchoredPosition = new Vector2(0f, 22f);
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

            bool hasValue = row.Value != null;

            row.Label = CreateText("Label", row.Rect, 34, hasValue ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, TextColor);
            RectTransform labelRect = row.Label.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = hasValue ? new Vector2(0.55f, 1f) : new Vector2(1f, 1f);
            labelRect.offsetMin = new Vector2(28f, 0f);
            labelRect.offsetMax = new Vector2(hasValue ? 0f : -28f, 0f);

            if (hasValue)
            {
                row.ValueText = CreateText("Value", row.Rect, 32, TextAnchor.MiddleRight, TextColor);
                RectTransform valueRect = row.ValueText.rectTransform;
                valueRect.anchorMin = new Vector2(0.55f, 0f);
                valueRect.anchorMax = new Vector2(1f, 1f);
                valueRect.offsetMin = new Vector2(0f, 0f);
                valueRect.offsetMax = new Vector2(-28f, 0f);
            }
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
