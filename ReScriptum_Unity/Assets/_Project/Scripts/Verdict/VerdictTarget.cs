using UnityEngine;
using ReScriptum.Cameras;
using ReScriptum.Combat;
using ReScriptum.Core;

namespace ReScriptum.Verdict
{
    public enum VerdictTrigger
    {
        OnLethalHit, // вирок відкривається одразу на смертельному ударі
        AfterDowned  // ворог падає, Елеанор підходить і тисне E (ще не реалізовано)
    }

    /// <summary>
    /// Ставиться на ворога, якого потрібно судити. Слухає Health.Died і запускає вирок.
    /// EnemyController і Health змінювати не потрібно: коли гра стає на паузу, корутина смерті
    /// ворога (WaitForSeconds) завмирає, тож він лишається видимим, поки гравець обирає.
    ///
    /// Поки вирок відкритий, ворог пульсує кольором і тремтить, а камера робить один короткий поштовх,
    /// щоб було видно, що саме цього ворога зараз судять. Усе працює в реальному часі (пауза не заважає).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class VerdictTarget : MonoBehaviour
    {
        [Header("Вирок")]
        [Tooltip("Вирок, який відкриється, коли цього ворога переможено.")]
        [SerializeField] private VerdictData verdict;

        [SerializeField] private VerdictTrigger trigger = VerdictTrigger.OnLethalHit;

        [Tooltip("Шанс, що смертельний удар лише ВИРУБАЄ ворога (тоді відкривається вирок). Інакше він просто гине без вироку. 1 = завжди вирок, 0 = ніколи.")]
        [SerializeField, Range(0f, 1f)] private float knockoutChance = 0.5f;

        [Tooltip("Писати в Console результат кидка: вирубано чи вбито. Для тестування.")]
        [SerializeField] private bool logRoll = true;

        [Header("Повторна зустріч")]
        [Tooltip("Увімкніть для ворога, який має ПОВЕРНУТИСЬ після пощади. Він з'явиться, лише якщо попередній вирок призначив повернення на цю місію.")]
        [SerializeField] private bool returnEncounter;

        [Tooltip("Id цієї місії. Порівнюється з Return Mission Id у вибраній опції.")]
        [SerializeField] private string missionId;

        [Header("Ефект під час вироку")]
        [SerializeField] private bool verdictEffect = true;

        [Tooltip("Спрайт, який пульсує. Якщо порожньо, береться перший SpriteRenderer у дітях.")]
        [SerializeField] private SpriteRenderer sprite;

        [SerializeField] private Color pulseColor = new Color(1f, 0.85f, 0.35f, 1f);

        [Tooltip("Скільки разів на секунду ворог мигає.")]
        [SerializeField, Min(0.5f)] private float pulsesPerSecond = 3f;

        [Tooltip("Сила тремтіння спрайта у світових одиницях. 0 = без тремтіння. Враховує налаштування Screen shake.")]
        [SerializeField, Min(0f)] private float shakeAmplitude = 0.05f;

        [Tooltip("Один короткий поштовх камери на початку вироку. 0 = без поштовху.")]
        [SerializeField, Min(0f)] private float cameraShakeAmplitude = 0.1f;
        [SerializeField, Min(0f)] private float cameraShakeTime = 0.12f;

        private Health health;
        private bool subscribed;

        private bool effectActive;
        private bool captured;
        private bool canShakeVisual;
        private Color baseColor;
        private Vector3 baseLocalPosition;

        private void Awake()
        {
            health = GetComponent<Health>();

            if (sprite == null)
            {
                sprite = GetComponentInChildren<SpriteRenderer>();
            }
        }

        private void Start()
        {
            if (verdict == null)
            {
                Debug.LogWarning($"[Verdict] {name}: не призначено Verdict.", this);
                return;
            }

            if (trigger == VerdictTrigger.AfterDowned)
            {
                Debug.LogWarning($"[Verdict] {name}: AfterDowned ще не реалізовано, працює як OnLethalHit.", this);
            }

            if (returnEncounter && VerdictManager.Instance != null)
            {
                bool shouldAppear = VerdictManager.Instance.ShouldAppearInMission(verdict.targetId, missionId);
                if (!shouldAppear)
                {
                    // Увага: LevelManager рахує й вимкнених ворогів. Це треба врахувати перед першою місією з поверненням.
                    gameObject.SetActive(false);
                    return;
                }
            }

            if (VerdictManager.Instance != null)
            {
                VerdictManager.Instance.VerdictStarted += OnVerdictStarted;
                VerdictManager.Instance.VerdictResolved += OnVerdictResolved;
                subscribed = true;
            }
        }

        private void OnEnable()
        {
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            health.Died -= OnDied;
        }

        private void OnDestroy()
        {
            if (subscribed && VerdictManager.Instance != null)
            {
                VerdictManager.Instance.VerdictStarted -= OnVerdictStarted;
                VerdictManager.Instance.VerdictResolved -= OnVerdictResolved;
            }

            StopEffect();
        }

        private void OnDied()
        {
            if (verdict == null)
            {
                return;
            }

            if (VerdictManager.Instance == null)
            {
                Debug.LogWarning($"[Verdict] {name}: у сцені немає VerdictManager, ворог гине без вироку.", this);
                return;
            }

            // Кидок: вирубати (вирок) чи вбити наповал (без вироку).
            bool knockedOut = knockoutChance >= 1f || Random.value < knockoutChance;
            if (logRoll)
            {
                Debug.Log($"[Verdict] {name}: {(knockedOut ? "вирубано, відкривається вирок" : "вбито наповал, без вироку")} (шанс вирубати {knockoutChance:P0})", this);
            }

            if (!knockedOut)
            {
                return;
            }

            // Поверне false, якщо цей вирок уже ухвалено раніше або інший відкритий: тоді ворог просто гине.
            VerdictManager.Instance.StartVerdict(verdict);
        }

        // ---------- Ефект ----------

        private void OnVerdictStarted(VerdictData started)
        {
            if (started == verdict)
            {
                StartEffect();
            }
        }

        private void OnVerdictResolved(VerdictData resolved, VerdictOption option)
        {
            if (resolved == verdict)
            {
                StopEffect();
            }
        }

        private void StartEffect()
        {
            if (!verdictEffect || sprite == null)
            {
                return;
            }

            effectActive = true;
            captured = false;
            canShakeVisual = sprite.transform != transform; // корінь із Rigidbody не рухаємо

            if (cameraShakeAmplitude > 0f)
            {
                CameraFollow2D cameraFollow = FindAnyObjectByType<CameraFollow2D>();
                if (cameraFollow != null)
                {
                    cameraFollow.Shake(cameraShakeAmplitude, cameraShakeTime);
                }
            }
        }

        private void StopEffect()
        {
            if (captured && sprite != null)
            {
                sprite.color = baseColor;
                if (canShakeVisual)
                {
                    sprite.transform.localPosition = baseLocalPosition;
                }
            }

            effectActive = false;
            captured = false;
        }

        private void Update()
        {
            if (!effectActive || sprite == null)
            {
                return;
            }

            // Початковий колір і позицію беремо вже після того, як EnemyController виставив свій колір смерті.
            if (!captured)
            {
                baseColor = sprite.color;
                baseLocalPosition = sprite.transform.localPosition;
                captured = true;
            }

            // Реальний час: на паузі (timeScale = 0) ефект продовжує працювати.
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulsesPerSecond * Mathf.PI * 2f);
            sprite.color = Color.Lerp(baseColor, pulseColor, pulse);

            if (canShakeVisual && shakeAmplitude > 0f)
            {
                Vector2 offset = Random.insideUnitCircle * (shakeAmplitude * GameSettings.ScreenShakeScale);
                sprite.transform.localPosition = baseLocalPosition + (Vector3)offset;
            }
        }
    }
}
