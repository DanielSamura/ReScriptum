using System;
using System.Collections.Generic;
using UnityEngine;
using ReScriptum.Combat;
using ReScriptum.Core;
using ReScriptum.Enemies;
using ReScriptum.Menus;
using ReScriptum.Player;

namespace ReScriptum.Levels
{
    /// <summary>
    /// One level's progress: how long it took, how many enemies were defeated, how many times the player died.
    /// Put it on the root object of the level: every EnemyController inside that object (and its children)
    /// counts as an enemy of this level. Enemies elsewhere in the scene (for example the old test arena) are ignored.
    ///
    /// The level ends when LevelGoal calls Complete(). Then the LevelCompleteScreen is shown.
    /// A small temporary counter in the corner of the Game view shows the progress.
    /// </summary>
    public class LevelManager : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The screen shown when the level is completed. If empty, it is found in the scene.")]
        [SerializeField] private LevelCompleteScreen completeScreen;

        [Header("Debug")]
        [Tooltip("Show the enemy counter and the timer in the top-left corner of the Game view.")]
        [SerializeField] private bool showProgressLabel = true;

        public int EnemiesTotal { get; private set; }
        public int EnemiesDefeated => defeated.Count;
        public int PlayerDeaths { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public bool IsCompleted { get; private set; }
        public bool AllEnemiesDefeated => EnemiesDefeated >= EnemiesTotal;

        /// <summary>Raised once, when the level is completed.</summary>
        public event Action Completed;

        private readonly HashSet<Health> defeated = new HashSet<Health>();
        private readonly List<Health> enemyHealths = new List<Health>();
        private Health playerHealth;
        private string messageKey;
        private float messageUntil;

        private void Start()
        {
            foreach (EnemyController enemy in GetComponentsInChildren<EnemyController>(true))
            {
                Health health = enemy.GetComponent<Health>();
                if (health != null)
                {
                    enemyHealths.Add(health);
                    health.Died += () => OnEnemyDied(health);
                }
            }
            EnemiesTotal = enemyHealths.Count;

            var hurt = FindAnyObjectByType<PlayerHurt>();
            if (hurt != null)
            {
                playerHealth = hurt.GetComponent<Health>();
                playerHealth.Died += OnPlayerDied;
            }

            if (completeScreen == null)
            {
                completeScreen = FindAnyObjectByType<LevelCompleteScreen>();
            }

            if (completeScreen == null)
            {
                Debug.LogWarning($"[Level] {name}: no LevelCompleteScreen found in the scene, so nothing will be shown at the end.", this);
            }
        }

        private void OnDestroy()
        {
            if (playerHealth != null)
            {
                playerHealth.Died -= OnPlayerDied;
            }
        }

        private void Update()
        {
            if (!IsCompleted)
            {
                // Time.deltaTime is 0 while the game is paused, so the timer stops by itself.
                ElapsedSeconds += Time.deltaTime;
            }
        }

        private void OnEnemyDied(Health health)
        {
            defeated.Add(health);
        }

        private void OnPlayerDied()
        {
            if (!IsCompleted)
            {
                PlayerDeaths++;
            }
        }

        /// <summary>Ends the level and shows the result screen.</summary>
        public void Complete()
        {
            if (IsCompleted)
            {
                return;
            }

            IsCompleted = true;
            Completed?.Invoke();

            if (completeScreen != null)
            {
                completeScreen.Show(this);
            }
        }

        /// <summary>Shows a short message in the middle of the screen (for example "defeat all enemies first").</summary>
        public void ShowMessage(string localizationKey)
        {
            messageKey = localizationKey;
            messageUntil = Time.unscaledTime + 2.5f;
        }

        public static string FormatTime(float seconds)
        {
            int total = Mathf.FloorToInt(seconds);
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        private void OnGUI()
        {
            if (showProgressLabel && !IsCompleted)
            {
                string text = Localization.Get("level.hud.enemies") + ": " + EnemiesDefeated + "/" + EnemiesTotal
                              + "    " + Localization.Get("level.time") + ": " + FormatTime(ElapsedSeconds);
                GUI.Label(new Rect(10f, 200f, 500f, 24f), text);
            }

            if (messageKey != null && Time.unscaledTime < messageUntil)
            {
                var style = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.UpperCenter };
                style.normal.textColor = new Color(0.95f, 0.85f, 0.5f, 1f);
                GUI.Label(new Rect(0f, Screen.height * 0.18f, Screen.width, 50f), Localization.Get(messageKey), style);
            }
        }
    }
}
