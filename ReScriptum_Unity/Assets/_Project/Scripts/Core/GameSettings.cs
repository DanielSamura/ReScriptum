using System.Collections.Generic;
using UnityEngine;

namespace ReScriptum.Core
{
    public enum ShakeLevel
    {
        Off = 0,
        Low = 1,
        Normal = 2,
        High = 3
    }

    /// <summary>
    /// Every option the player can change: language, volume, screen mode, resolution, VSync,
    /// screen shake and hit-stop. Each option is applied for real, and saved with PlayerPrefs,
    /// so it is remembered the next time the game starts.
    ///
    /// Settings are loaded and applied automatically when the game starts (no object in the scene needed).
    /// Other scripts only READ the values they care about, for example:
    ///   CameraFollow2D multiplies the shake by GameSettings.ScreenShakeScale,
    ///   PlayerCombatFeedback checks GameSettings.HitStopEnabled.
    ///
    /// Screen mode, resolution and VSync only show an effect in a built game, not in the editor's Game view.
    /// </summary>
    public static class GameSettings
    {
        private const string KeyLanguage = "rs.language";
        private const string KeyVolume = "rs.volume";
        private const string KeyFullscreen = "rs.fullscreen";
        private const string KeyResolutionWidth = "rs.res.w";
        private const string KeyResolutionHeight = "rs.res.h";
        private const string KeyVSync = "rs.vsync";
        private const string KeyShake = "rs.shake";
        private const string KeyHitStop = "rs.hitstop";

        public static int MasterVolumePercent { get; private set; } = 100;
        public static bool Fullscreen { get; private set; } = true;
        public static Vector2Int ScreenResolution { get; private set; } = new Vector2Int(1920, 1080);
        public static bool VSync { get; private set; } = true;
        public static ShakeLevel Shake { get; private set; } = ShakeLevel.Normal;
        public static bool HitStopEnabled { get; private set; } = true;

        /// <summary>Multiplier for the screen shake strength: 0, 0.5, 1 or 1.5.</summary>
        public static float ScreenShakeScale
        {
            get
            {
                switch (Shake)
                {
                    case ShakeLevel.Off: return 0f;
                    case ShakeLevel.Low: return 0.5f;
                    case ShakeLevel.High: return 1.5f;
                    default: return 1f;
                }
            }
        }

        private static readonly List<Vector2Int> resolutions = new List<Vector2Int>();

        /// <summary>Screen sizes the player can pick from (the sizes the monitor supports).</summary>
        public static IReadOnlyList<Vector2Int> AvailableResolutions => resolutions;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            Load();
        }

        /// <summary>Reads the saved values (or sensible defaults on the first start) and applies them.</summary>
        public static void Load()
        {
            BuildResolutionList();

            Language defaultLanguage = Application.systemLanguage == SystemLanguage.Ukrainian
                ? Language.Ukrainian
                : Language.English;
            int savedLanguage = PlayerPrefs.GetInt(KeyLanguage, (int)defaultLanguage);
            Localization.SetLanguage((Language)Mathf.Clamp(savedLanguage, 0, Localization.LanguageCount - 1));

            MasterVolumePercent = Mathf.Clamp(PlayerPrefs.GetInt(KeyVolume, 100), 0, 100);
            VSync = PlayerPrefs.HasKey(KeyVSync) ? PlayerPrefs.GetInt(KeyVSync) == 1 : QualitySettings.vSyncCount > 0;
            Shake = (ShakeLevel)Mathf.Clamp(PlayerPrefs.GetInt(KeyShake, (int)ShakeLevel.Normal), 0, 3);
            HitStopEnabled = PlayerPrefs.GetInt(KeyHitStop, 1) == 1;

            Fullscreen = PlayerPrefs.HasKey(KeyFullscreen)
                ? PlayerPrefs.GetInt(KeyFullscreen) == 1
                : Screen.fullScreenMode != FullScreenMode.Windowed;

            ScreenResolution = PlayerPrefs.HasKey(KeyResolutionWidth)
                ? new Vector2Int(PlayerPrefs.GetInt(KeyResolutionWidth), PlayerPrefs.GetInt(KeyResolutionHeight))
                : new Vector2Int(Screen.width, Screen.height);

            ApplyAudio();
            ApplyVSync();

            // Do not touch the window on the very first start: keep what Unity chose.
            if (PlayerPrefs.HasKey(KeyFullscreen) || PlayerPrefs.HasKey(KeyResolutionWidth))
            {
                ApplyDisplay();
            }
        }

        // ---------- Changing options (each one applies and saves at once) ----------

        public static void CycleLanguage(int direction)
        {
            int next = ((int)Localization.Current + direction + Localization.LanguageCount) % Localization.LanguageCount;
            Localization.SetLanguage((Language)next);
            PlayerPrefs.SetInt(KeyLanguage, next);
            PlayerPrefs.Save();
        }

        public static void ChangeVolume(int deltaPercent)
        {
            MasterVolumePercent = Mathf.Clamp(MasterVolumePercent + deltaPercent, 0, 100);
            ApplyAudio();
            PlayerPrefs.SetInt(KeyVolume, MasterVolumePercent);
            PlayerPrefs.Save();
        }

        public static void ToggleFullscreen()
        {
            Fullscreen = !Fullscreen;
            ApplyDisplay();
            PlayerPrefs.SetInt(KeyFullscreen, Fullscreen ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void CycleResolution(int direction)
        {
            if (resolutions.Count == 0)
            {
                return;
            }

            int index = resolutions.IndexOf(ScreenResolution);
            if (index < 0)
            {
                index = 0;
            }

            index = (index + direction + resolutions.Count) % resolutions.Count;
            ScreenResolution = resolutions[index];
            ApplyDisplay();
            PlayerPrefs.SetInt(KeyResolutionWidth, ScreenResolution.x);
            PlayerPrefs.SetInt(KeyResolutionHeight, ScreenResolution.y);
            PlayerPrefs.Save();
        }

        public static void ToggleVSync()
        {
            VSync = !VSync;
            ApplyVSync();
            PlayerPrefs.SetInt(KeyVSync, VSync ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void CycleShake(int direction)
        {
            int next = ((int)Shake + direction + 4) % 4;
            Shake = (ShakeLevel)next;
            PlayerPrefs.SetInt(KeyShake, next);
            PlayerPrefs.Save();
        }

        public static void ToggleHitStop()
        {
            HitStopEnabled = !HitStopEnabled;
            PlayerPrefs.SetInt(KeyHitStop, HitStopEnabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        // ---------- Applying ----------

        private static void ApplyAudio()
        {
            AudioListener.volume = MasterVolumePercent / 100f;
        }

        private static void ApplyVSync()
        {
            QualitySettings.vSyncCount = VSync ? 1 : 0;
        }

        private static void ApplyDisplay()
        {
            FullScreenMode mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            Screen.SetResolution(ScreenResolution.x, ScreenResolution.y, mode);
        }

        private static void BuildResolutionList()
        {
            resolutions.Clear();

            foreach (Resolution r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (r.height >= 600 && !resolutions.Contains(size))
                {
                    resolutions.Add(size);
                }
            }

            var current = new Vector2Int(Screen.width, Screen.height);
            if (!resolutions.Contains(current))
            {
                resolutions.Add(current);
            }

            resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        }
    }
}
