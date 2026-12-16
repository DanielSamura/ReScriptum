using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ReScriptum.Combat;
using ReScriptum.Core;
using ReScriptum.Levels;
using ReScriptum.Player;

namespace ReScriptum.Menus
{
    /// <summary>
    /// The screen shown when a level is completed: time, defeated enemies, deaths,
    /// and two choices: play the level again, or quit.
    /// The game is paused while it is shown. Like the other menus, it is built in code, so the scene only needs
    /// one empty object with this component. Keys: W/S to choose, Enter / Space (gamepad A) to confirm, or the mouse.
    ///
    /// "Play again" reloads the scene. For that, the scene must be added to the build list once:
    /// File > Build Profiles > Scene List > Add Open Scenes. Without it, a message tells the player what to do.
    /// </summary>
    public class LevelCompleteScreen : MonoBehaviour
    {
        private sealed class Row
        {
            public string LabelKey;
            public Func<string> Value;   // value column; null = none
            public Action Submit;        // buttons only
            public bool Selectable;

            public RectTransform Rect;
            public Image Highlight;
            public Text Label;
            public Text ValueText;
        }

        private const float PanelWidth = 900f;
        private const float RowsTop = 130f;
        private const float RowHeight = 64f;
        private const float RowPitch = 70f;
        private const float MessageHeight = 60f;
        private const float HintHeight = 80f;

        public bool IsOpen { get; private set; }

        private LevelManager level;
        private PlayerInputReader playerInput;
        private Health playerHealth;

        private GameObject canvasObject;
        private RectTransform panelRect;
        private RectTransform rowsRoot;
        private Text titleText;
        private Text messageText;
        private Text hintText;
        private Font font;

        private List<Row> rows = new List<Row>();
        private int selectedIndex;
        private string messageKey;
        private int shownFrame = -1;

        private InputAction navUp;
        private InputAction navDown;
        private InputAction navSubmit;

        private Row SelectedRow => selectedIndex >= 0 && selectedIndex < rows.Count ? rows[selectedIndex] : null;

        private void Awake()
        {
            font = MenuUi.LoadFont();

            navUp = MenuUi.CreateButton("EndUp", "<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");
            navDown = MenuUi.CreateButton("EndDown", "<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down", "<Gamepad>/leftStick/down");
            navSubmit = MenuUi.CreateButton("EndSubmit", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space", "<Gamepad>/buttonSouth");

            BuildCanvas();
        }

        private void OnEnable()
        {
            Localization.LanguageChanged += OnLanguageChanged;
        }

        private void OnDisable()
        {
            Localization.LanguageChanged -= OnLanguageChanged;

            // Never leave the game paused if this object is switched off or destroyed while the screen is open.
            if (IsOpen)
            {
                Hide();
            }
        }

        private void OnDestroy()
        {
            navUp?.Dispose();
            navDown?.Dispose();
            navSubmit?.Dispose();
        }

        private void Update()
        {
            if (!IsOpen || Time.frameCount == shownFrame)
            {
                return;
            }

            HandleMouse();

            if (navUp.WasPressedThisFrame()) { MoveSelection(-1); }
            if (navDown.WasPressedThisFrame()) { MoveSelection(1); }
            if (navSubmit.WasPressedThisFrame()) { SubmitSelected(); }
        }

        /// <summary>Shows the result of the level and pauses the game.</summary>
        public void Show(LevelManager completedLevel)
        {
            if (IsOpen)
            {
                return;
            }

            level = completedLevel;
            IsOpen = true;
            shownFrame = Time.frameCount;
            messageKey = null;

            playerInput = FindAnyObjectByType<PlayerInputReader>();
            playerHealth = playerInput != null ? playerInput.GetComponent<Health>() : null;

            GameState.SetPaused(true);
            navUp.Enable();
            navDown.Enable();
            navSubmit.Enable();

            if (playerInput != null)
            {
                playerInput.SetGameplayInputEnabled(false);
            }

            canvasObject.SetActive(true);
            BuildRows();
        }

        private void Hide()
        {
            IsOpen = false;
            navUp.Disable();
            navDown.Disable();
            navSubmit.Disable();
            canvasObject.SetActive(false);
            GameState.SetPaused(false);

            bool playerDead = playerHealth != null && playerHealth.IsDead;
            if (playerInput != null && !playerDead)
            {
                playerInput.SetGameplayInputEnabled(true);
            }
        }

        // ---------- Actions ----------

        private void Restart()
        {
            int index = SceneManager.GetActiveScene().buildIndex;
            if (index < 0)
            {
                // The scene is not in the build list, so it cannot be loaded.
                messageKey = "level.needbuild";
                RefreshAll();
                return;
            }

            GameState.SetPaused(false);
            SceneManager.LoadScene(index);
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

        // ---------- Rows ----------

        private void BuildRows()
        {
            for (int i = rowsRoot.childCount - 1; i >= 0; i--)
            {
                GameObject child = rowsRoot.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }

            rows = new List<Row>
            {
                new Row { LabelKey = "level.time", Value = () => LevelManager.FormatTime(level.ElapsedSeconds) },
                new Row { LabelKey = "level.enemies", Value = () => level.EnemiesDefeated + " / " + level.EnemiesTotal },
                new Row { LabelKey = "level.deaths", Value = () => level.PlayerDeaths.ToString() },
                new Row { LabelKey = "level.restart", Submit = Restart, Selectable = true },
                new Row { LabelKey = "pause.quit", Submit = QuitGame, Selectable = true }
            };

            float y = RowsTop;
            foreach (Row row in rows)
            {
                BuildRowUi(row, y);
                y += RowPitch;
            }

            panelRect.sizeDelta = new Vector2(PanelWidth, RowsTop + rows.Count * RowPitch + MessageHeight + HintHeight);

            // Start on the first button ("Play again"), not on the statistics.
            selectedIndex = rows.FindIndex(r => r.Selectable);
            RefreshAll();
        }

        private void MoveSelection(int direction)
        {
            for (int step = 0; step < rows.Count; step++)
            {
                int index = (selectedIndex + direction * (step + 1) + rows.Count * (step + 2)) % rows.Count;
                if (rows[index].Selectable)
                {
                    selectedIndex = index;
                    RefreshAll();
                    return;
                }
            }
        }

        private void SubmitSelected()
        {
            Row row = SelectedRow;
            if (row != null && row.Submit != null)
            {
                row.Submit();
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

        // ---------- Showing the state ----------

        private void RefreshAll()
        {
            titleText.text = Localization.Get("level.complete");
            hintText.text = Localization.Get("level.hint");
            messageText.text = messageKey != null ? Localization.Get(messageKey) : string.Empty;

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
                row.ValueText.text = row.Value();
            }

            row.Highlight.color = selected ? MenuUi.Highlight : Color.clear;

            Color textColor = !row.Selectable ? MenuUi.Info : (selected ? MenuUi.SelectedText : MenuUi.Text);
            row.Label.color = textColor;
            if (row.ValueText != null)
            {
                row.ValueText.color = MenuUi.Gold;
            }
        }

        // ---------- Building the interface ----------

        private void BuildCanvas()
        {
            canvasObject = new GameObject("LevelCompleteCanvas");
            canvasObject.transform.SetParent(transform, false);

            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Image dim = MenuUi.CreateImage("Dim", canvasObject.transform, MenuUi.Dim);
            MenuUi.Stretch(dim.rectTransform);

            Image panel = MenuUi.CreateImage("Panel", canvasObject.transform, MenuUi.Panel);
            panelRect = panel.rectTransform;
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;

            titleText = MenuUi.CreateText("Title", panelRect, font, 56, TextAnchor.MiddleCenter, MenuUi.Gold);
            RectTransform titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0.5f, 1f);
            titleRect.anchorMax = new Vector2(0.5f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -26f);
            titleRect.sizeDelta = new Vector2(PanelWidth - 80f, 72f);

            Image line = MenuUi.CreateImage("TitleLine", panelRect, new Color(MenuUi.Gold.r, MenuUi.Gold.g, MenuUi.Gold.b, 0.7f));
            RectTransform lineRect = line.rectTransform;
            lineRect.anchorMin = new Vector2(0.5f, 1f);
            lineRect.anchorMax = new Vector2(0.5f, 1f);
            lineRect.pivot = new Vector2(0.5f, 1f);
            lineRect.anchoredPosition = new Vector2(0f, -104f);
            lineRect.sizeDelta = new Vector2(PanelWidth - 160f, 3f);

            var rowsObject = new GameObject("Rows", typeof(RectTransform));
            rowsObject.transform.SetParent(panelRect, false);
            rowsRoot = rowsObject.GetComponent<RectTransform>();
            MenuUi.Stretch(rowsRoot);

            // A message line (for example "add the scene to Build Profiles"), just above the hint.
            messageText = MenuUi.CreateText("Message", panelRect, font, 26, TextAnchor.MiddleCenter, MenuUi.Gold);
            messageText.horizontalOverflow = HorizontalWrapMode.Wrap;
            messageText.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform messageRect = messageText.rectTransform;
            messageRect.anchorMin = new Vector2(0.5f, 0f);
            messageRect.anchorMax = new Vector2(0.5f, 0f);
            messageRect.pivot = new Vector2(0.5f, 0f);
            messageRect.anchoredPosition = new Vector2(0f, HintHeight);
            messageRect.sizeDelta = new Vector2(PanelWidth - 100f, MessageHeight);

            hintText = MenuUi.CreateText("Hint", panelRect, font, 24, TextAnchor.MiddleCenter, MenuUi.Hint);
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

            row.Highlight = MenuUi.CreateImage("Highlight", row.Rect, Color.clear);
            MenuUi.Stretch(row.Highlight.rectTransform);

            bool hasValue = row.Value != null;

            row.Label = MenuUi.CreateText("Label", row.Rect, font, 34, hasValue ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, MenuUi.Text);
            RectTransform labelRect = row.Label.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = hasValue ? new Vector2(0.65f, 1f) : new Vector2(1f, 1f);
            labelRect.offsetMin = new Vector2(28f, 0f);
            labelRect.offsetMax = new Vector2(hasValue ? 0f : -28f, 0f);

            if (hasValue)
            {
                row.ValueText = MenuUi.CreateText("Value", row.Rect, font, 34, TextAnchor.MiddleRight, MenuUi.Gold);
                RectTransform valueRect = row.ValueText.rectTransform;
                valueRect.anchorMin = new Vector2(0.65f, 0f);
                valueRect.anchorMax = new Vector2(1f, 1f);
                valueRect.offsetMin = new Vector2(0f, 0f);
                valueRect.offsetMax = new Vector2(-28f, 0f);
            }
        }
    }
}
