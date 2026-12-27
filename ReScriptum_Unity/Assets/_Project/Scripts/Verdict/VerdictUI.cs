using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ReScriptum.Combat;
using ReScriptum.Core;
using ReScriptum.Menus;
using ReScriptum.Player;

namespace ReScriptum.Verdict
{
    /// <summary>
    /// Панель вибору Вироку. Будується кодом (як PauseMenu), префабів і EventSystem не потрібно.
    /// Це нижня смуга з варіантами в колонках, щоб ворога в центрі екрана було видно.
    /// Вибір: клік мишкою по колонці або клавіші 1-4 (також цифри на нумпаді).
    /// Під час вироку гра стоїть на паузі через GameState, а ввід гравця вимкнений.
    /// Ставте цей компонент на той самий кореневий об'єкт, що й VerdictManager.
    /// </summary>
    public class VerdictUI : MonoBehaviour
    {
        private const int MaxOptions = 4;
        private const float ColumnsBottom = 20f;
        private const float ColumnHeight = 190f;

        [Tooltip("Секунди після відкриття, коли ввід ігнорується. Захищає від випадкового вибору, якщо гравець ще клікає атакою.")]
        [SerializeField, Min(0f)] private float inputDelay = 0.4f;

        [SerializeField] private int sortingOrder = 250;

        private static readonly Key[] DigitKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
        private static readonly Key[] NumpadKeys = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4 };

        private class Row
        {
            public GameObject root;
            public RectTransform rect;
            public Image background;
            public Text keyText;
            public Text labelText;
            public Text descriptionText;
        }

        private readonly List<Row> rows = new List<Row>();

        private GameObject canvasObject;
        private Text titleText;
        private Text situationText;
        private Font font;

        private VerdictData currentVerdict;
        private PlayerInputReader playerInput;
        private int shownCount;
        private int hovered = -1;
        private float openedAt;
        private bool isOpen;
        private bool pausedByUs;

        private void Awake()
        {
            BuildCanvas();
        }

        private void Start()
        {
            if (VerdictManager.Instance == null)
            {
                Debug.LogError("[Verdict] VerdictUI: VerdictManager не знайдено. Поставте обидва компоненти на один кореневий об'єкт.", this);
                return;
            }

            VerdictManager.Instance.VerdictStarted += OnVerdictStarted;
            VerdictManager.Instance.VerdictResolved += OnVerdictResolved;
        }

        private void OnDestroy()
        {
            if (VerdictManager.Instance != null)
            {
                VerdictManager.Instance.VerdictStarted -= OnVerdictStarted;
                VerdictManager.Instance.VerdictResolved -= OnVerdictResolved;
            }

            if (isOpen && pausedByUs)
            {
                GameState.SetPaused(false);
            }
        }

        private void Update()
        {
            if (!isOpen)
            {
                return;
            }

            // Наведення мишки (працює і на паузі: Input System не залежить від timeScale)
            Mouse mouse = Mouse.current;
            int hover = -1;
            if (mouse != null)
            {
                Vector2 position = mouse.position.ReadValue();
                for (int i = 0; i < shownCount; i++)
                {
                    if (RectTransformUtility.RectangleContainsScreenPoint(rows[i].rect, position, null))
                    {
                        hover = i;
                        break;
                    }
                }
            }
            SetHover(hover);

            if (Time.unscaledTime - openedAt < inputDelay)
            {
                return;
            }

            if (mouse != null && hover >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                Choose(hover);
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            for (int i = 0; i < shownCount; i++)
            {
                if (keyboard[DigitKeys[i]].wasPressedThisFrame || keyboard[NumpadKeys[i]].wasPressedThisFrame)
                {
                    Choose(i);
                    return;
                }
            }
        }

        // ---------- Відкриття і закриття ----------

        private void OnVerdictStarted(VerdictData verdict)
        {
            currentVerdict = verdict;

            titleText.text = verdict.targetName;
            situationText.text = verdict.situationText;

            if (verdict.options.Count > MaxOptions)
            {
                Debug.LogWarning($"[Verdict] У вироку '{verdict.verdictId}' опцій більше за {MaxOptions}, зайві не показано.");
            }

            shownCount = Mathf.Min(verdict.options.Count, MaxOptions);
            LayoutColumns(shownCount);

            for (int i = 0; i < MaxOptions; i++)
            {
                Row row = rows[i];
                bool used = i < shownCount;
                row.root.SetActive(used);

                if (used)
                {
                    VerdictOption option = verdict.options[i];
                    row.keyText.text = (i + 1).ToString();
                    row.labelText.text = option.label;
                    row.descriptionText.text = option.description;
                }
            }

            SetHover(-1);

            // Пауза тільки через GameState, щоб не ламати hit-stop. Знімаємо її лише якщо поставили самі.
            pausedByUs = !GameState.IsPaused;
            GameState.SetPaused(true);

            if (playerInput == null)
            {
                playerInput = FindAnyObjectByType<PlayerInputReader>();
            }
            if (playerInput != null)
            {
                playerInput.SetGameplayInputEnabled(false);
            }

            openedAt = Time.unscaledTime;
            canvasObject.SetActive(true);
            isOpen = true;
        }

        private void OnVerdictResolved(VerdictData verdict, VerdictOption option)
        {
            Close();
        }

        private void Choose(int index)
        {
            if (!isOpen || currentVerdict == null)
            {
                return;
            }

            VerdictManager.Instance.Resolve(currentVerdict.options[index]);
        }

        private void Close()
        {
            isOpen = false;
            canvasObject.SetActive(false);
            currentVerdict = null;

            if (pausedByUs)
            {
                GameState.SetPaused(false);
            }

            // Мертвому гравцю ввід вмикає його власне відродження (як у PauseMenu).
            if (playerInput != null)
            {
                Health playerHealth = playerInput.GetComponent<Health>();
                bool playerDead = playerHealth != null && playerHealth.IsDead;
                if (!playerDead)
                {
                    playerInput.SetGameplayInputEnabled(true);
                }
            }
        }

        private void SetHover(int index)
        {
            if (index == hovered)
            {
                return;
            }

            hovered = index;
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].background.color = i == hovered ? MenuUi.Highlight : Color.clear;
            }
        }

        // ---------- Побудова інтерфейсу ----------

        private void BuildCanvas()
        {
            canvasObject = new GameObject("VerdictCanvas");
            canvasObject.transform.SetParent(transform, false);

            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            font = MenuUi.LoadFont();

            // Лише легке затемнення: ворога в центрі екрана має бути добре видно.
            Image dim = MenuUi.CreateImage("Dim", canvasObject.transform, new Color(0f, 0f, 0f, 0.25f));
            MenuUi.Stretch(dim.rectTransform);

            // Нижня смуга
            Image panel = MenuUi.CreateImage("Panel", canvasObject.transform, MenuUi.Panel);
            RectTransform panelRect = panel.rectTransform;
            panelRect.anchorMin = new Vector2(0.5f, 0f);
            panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 30f);
            panelRect.sizeDelta = new Vector2(1800f, 370f);

            titleText = MenuUi.CreateText("Title", panelRect, font, 40, TextAnchor.UpperLeft, MenuUi.Gold);
            SetTopStretch(titleText.rectTransform, 20f, 50f, 40f, 40f);

            situationText = MenuUi.CreateText("Situation", panelRect, font, 26, TextAnchor.UpperLeft, MenuUi.Text);
            situationText.horizontalOverflow = HorizontalWrapMode.Wrap;
            situationText.verticalOverflow = VerticalWrapMode.Truncate;
            SetTopStretch(situationText.rectTransform, 72f, 80f, 40f, 40f);

            for (int i = 0; i < MaxOptions; i++)
            {
                rows.Add(BuildRow(panelRect, i));
            }

            canvasObject.SetActive(false);
        }

        private Row BuildRow(RectTransform parent, int index)
        {
            var row = new Row();

            Image background = MenuUi.CreateImage("Option" + (index + 1), parent, Color.clear);
            row.background = background;
            row.rect = background.rectTransform;
            row.root = background.gameObject;

            row.keyText = MenuUi.CreateText("Key", row.rect, font, 44, TextAnchor.MiddleCenter, MenuUi.Gold);
            RectTransform keyRect = row.keyText.rectTransform;
            keyRect.anchorMin = new Vector2(0f, 1f);
            keyRect.anchorMax = new Vector2(0f, 1f);
            keyRect.pivot = new Vector2(0f, 1f);
            keyRect.sizeDelta = new Vector2(60f, 50f);
            keyRect.anchoredPosition = new Vector2(15f, -12f);

            row.labelText = MenuUi.CreateText("Label", row.rect, font, 30, TextAnchor.MiddleLeft, MenuUi.SelectedText);
            SetTopStretch(row.labelText.rectTransform, 12f, 50f, 80f, 10f);

            row.descriptionText = MenuUi.CreateText("Description", row.rect, font, 22, TextAnchor.UpperLeft, MenuUi.Info);
            row.descriptionText.horizontalOverflow = HorizontalWrapMode.Wrap;
            row.descriptionText.verticalOverflow = VerticalWrapMode.Truncate;
            SetTopStretch(row.descriptionText.rectTransform, 68f, 112f, 15f, 15f);

            return row;
        }

        /// <summary>Рівномірно ділить нижню смугу на колонки за кількістю варіантів.</summary>
        private void LayoutColumns(int count)
        {
            if (count <= 0)
            {
                return;
            }

            float width = 1f / count;
            for (int i = 0; i < count; i++)
            {
                RectTransform rect = rows[i].rect;
                rect.anchorMin = new Vector2(i * width, 0f);
                rect.anchorMax = new Vector2((i + 1) * width, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.offsetMin = new Vector2(10f, ColumnsBottom);
                rect.offsetMax = new Vector2(-10f, ColumnsBottom + ColumnHeight);
            }
        }

        /// <summary>Розтягує елемент по ширині батька і прив'язує до верху: відступ зверху, висота, відступи з боків.</summary>
        private static void SetTopStretch(RectTransform rect, float top, float height, float left, float right)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, -(top + height));
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
