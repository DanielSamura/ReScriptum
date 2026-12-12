using System;
using System.Collections.Generic;

namespace ReScriptum.Core
{
    public enum Language
    {
        Ukrainian = 0,
        English = 1
    }

    /// <summary>
    /// Interface texts in every supported language.
    /// Usage: Localization.Get("pause.resume") returns the text in the current language.
    /// To add a text, add a line to the table below: key, Ukrainian, English.
    /// To add a language, add it to the Language enum and add one more text to every line.
    ///
    /// This table is meant for short interface texts. Long story texts and dialogue will need
    /// their own data files later.
    /// </summary>
    public static class Localization
    {
        public const int LanguageCount = 2;

        public static Language Current { get; private set; } = Language.Ukrainian;

        /// <summary>Raised after the language changed. Screens that show text must refresh themselves.</summary>
        public static event Action LanguageChanged;

        public static void SetLanguage(Language language)
        {
            if (language == Current)
            {
                return;
            }

            Current = language;
            LanguageChanged?.Invoke();
        }

        /// <summary>The language's name in that language itself, so it can always be recognised.</summary>
        public static string NativeName(Language language)
        {
            switch (language)
            {
                case Language.Ukrainian:
                    return "Українська";
                default:
                    return "English";
            }
        }

        /// <summary>Returns the text for the key, or [key] when the key is missing (so a gap is easy to spot).</summary>
        public static string Get(string key)
        {
            if (table.TryGetValue(key, out string[] texts))
            {
                int index = (int)Current;
                if (index < texts.Length)
                {
                    return texts[index];
                }
            }

            return "[" + key + "]";
        }

        // key -> { Ukrainian, English }
        private static readonly Dictionary<string, string[]> table = new Dictionary<string, string[]>
        {
            // Common
            { "common.back", new[] { "Назад", "Back" } },
            { "common.on", new[] { "Увімкнено", "On" } },
            { "common.off", new[] { "Вимкнено", "Off" } },
            { "hint", new[] { "W/S - вибір    A/D - змінити    Enter - підтвердити    Esc - назад",
                              "W/S - select    A/D - change    Enter - confirm    Esc - back" } },

            // Pause menu
            { "pause.title", new[] { "ПАУЗА", "PAUSED" } },
            { "pause.resume", new[] { "Продовжити", "Resume" } },
            { "pause.settings", new[] { "Налаштування", "Settings" } },
            { "pause.controls", new[] { "Керування", "Controls" } },
            { "pause.quit", new[] { "Вийти з гри", "Quit game" } },

            // Settings
            { "settings.title", new[] { "НАЛАШТУВАННЯ", "SETTINGS" } },
            { "settings.language", new[] { "Мова", "Language" } },
            { "settings.volume", new[] { "Гучність", "Master volume" } },
            { "settings.screenmode", new[] { "Режим екрана", "Screen mode" } },
            { "settings.resolution", new[] { "Роздільність", "Resolution" } },
            { "settings.vsync", new[] { "Вертикальна синхронізація", "VSync" } },
            { "settings.shake", new[] { "Тряска екрана", "Screen shake" } },
            { "settings.hitstop", new[] { "Зупинка кадру при ударі", "Hit-stop" } },

            { "screenmode.fullscreen", new[] { "На весь екран", "Fullscreen" } },
            { "screenmode.windowed", new[] { "У вікні", "Windowed" } },

            { "shake.off", new[] { "Вимкнено", "Off" } },
            { "shake.low", new[] { "Слабка", "Low" } },
            { "shake.normal", new[] { "Звичайна", "Normal" } },
            { "shake.high", new[] { "Сильна", "High" } },

            // Controls screen: label key, then keys text
            { "controls.title", new[] { "КЕРУВАННЯ", "CONTROLS" } },
            { "controls.move", new[] { "Рух", "Move" } },
            { "keys.move", new[] { "A / D, стрілки", "A / D, arrow keys" } },
            { "controls.jump", new[] { "Стрибок", "Jump" } },
            { "keys.jump", new[] { "Пробіл", "Space" } },
            { "controls.crouch", new[] { "Присісти", "Crouch" } },
            { "keys.crouch", new[] { "S (утримувати)", "S (hold)" } },
            { "controls.dodge", new[] { "Ухил", "Dodge" } },
            { "keys.dodge", new[] { "Shift", "Shift" } },
            { "controls.slide", new[] { "Ковзання", "Slide" } },
            { "keys.slide", new[] { "Shift + S", "Shift + S" } },
            { "controls.attack", new[] { "Атака (3 удари - комбо)", "Attack (3 hits - combo)" } },
            { "keys.attack", new[] { "ЛКМ", "Left mouse button" } },
            { "controls.block", new[] { "Блок (вчасно - парирування)", "Block (timed - parry)" } },
            { "keys.block", new[] { "ПКМ", "Right mouse button" } },
            { "controls.gamepad", new[] { "Геймпад", "Gamepad" } },
            { "keys.gamepad", new[] { "стік, A, B, X, LT, Start", "stick, A, B, X, LT, Start" } },
            { "controls.pause", new[] { "Пауза", "Pause" } },
            { "keys.pause", new[] { "Esc", "Esc" } },
        };
    }
}
