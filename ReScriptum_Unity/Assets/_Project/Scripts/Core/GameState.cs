using System;
using UnityEngine;

namespace ReScriptum.Core
{
    /// <summary>
    /// The single place that knows whether the game is paused.
    /// Pausing sets Time.timeScale to 0. Anything else that changes the time scale (for example hit-stop)
    /// must check IsPaused before it puts the time scale back, otherwise it would un-pause the game by accident.
    /// </summary>
    public static class GameState
    {
        public static bool IsPaused { get; private set; }

        /// <summary>Raised when the game is paused (true) or resumed (false).</summary>
        public static event Action<bool> PauseChanged;

        public static void SetPaused(bool paused)
        {
            if (IsPaused == paused)
            {
                return;
            }

            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            PauseChanged?.Invoke(paused);
        }

        // Static data survives between Play sessions when domain reload is switched off in the editor,
        // so every Play session starts from a clean, un-paused state.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            IsPaused = false;
            PauseChanged = null;
        }
    }
}
