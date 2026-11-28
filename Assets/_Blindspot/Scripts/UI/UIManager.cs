using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Blindspot
{
    /// <summary>
    /// HUD reativa: só escuta GameEvents (não conhece Player, Spawner etc. diretamente,
    /// exceto o WeaponSystem para nomear os slots). O retrovisor é controlado pelo RearViewCamera.
    /// Layout v2: barra de itens central (ícones das armas) + medidor em arco à direita (vida no arco, munição,
    /// modo de tiro e onda no centro) + pílula de status.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [Header("Vida")]
        [SerializeField] RectTransform hpFill;
        [SerializeField] Image hpFillImage;
        [SerializeField] Text hpText;
        [SerializeField] Color hpHighColor = Color.white;
        [SerializeField] Color hpLowColor = new Color(0.9f, 0.2f, 0.15f);
        [Tooltip("Fração do círculo ocupada pelo arco de vida (Image Filled/Radial360).")]
        [SerializeField] float ringArc = 0.62f;

        [Header("Status")]
        [SerializeField] Text scoreText;
        [SerializeField] Text killsText;
        [SerializeField] Text waveText;
        [SerializeField] Text streakText;

        [Header("Arma")]
        [SerializeField] WeaponSystem weaponSystem;
        [SerializeField] Text weaponText;
        [SerializeField] Text ammoText;
        [SerializeField] Text ammoMaxText;
        [SerializeField] Text fireModeText;
        [SerializeField] Image[] slotBackgrounds;
        [SerializeField] Text[] slotLabels;
        [SerializeField] Image[] slotIcons;
        [SerializeField] Image[] slotIndicators;

        [Header("Status")]
        [SerializeField] GameObject statusPill;
        [SerializeField] Text statusText;
        [SerializeField] Text barricadeText;

        [Header("Feedback")]
        [SerializeField] Text toastText;
        [SerializeField] Image damageFlash;
        [SerializeField, Range(0f, 1f)] float damageFlashAlpha = 0.35f;

        [Header("Game Over")]
        [SerializeField] GameObject gameOverPanel;
        [SerializeField] Text gameOverStatsText;
        [SerializeField] Button restartButton;
        [SerializeField] Button menuButton;

        static readonly Color SlotActive = new Color(0.13f, 0.42f, 0.47f, 0.92f);
        static readonly Color SlotUnlocked = new Color(0.05f, 0.06f, 0.07f, 0.62f);
        static readonly Color SlotLocked = new Color(0.05f, 0.06f, 0.07f, 0.35f);
        static readonly Color IndicatorOn = new Color(0.36f, 0.86f, 0.45f);

        Coroutine statusRoutine;
        bool reloadingShown;

        Coroutine toastRoutine;
        float flash, streakPunch;
        int currentSlot = -1;
        int lastStreak;

        void Awake()
        {
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);
            if (menuButton != null) menuButton.onClick.AddListener(() => { if (GameManager.Instance != null) GameManager.Instance.ReturnToMenu(); });
            if (toastText != null) toastText.text = string.Empty;
            if (streakText != null) streakText.text = string.Empty;
            if (damageFlash != null) SetAlpha(damageFlash, 0f);
            if (statusPill != null) statusPill.SetActive(false);
        }

        void OnEnable()
        {
            GameEvents.HealthChanged += OnHealthChanged;
            GameEvents.PlayerDamaged += OnPlayerDamaged;
            GameEvents.ScoreChanged += OnScoreChanged;
            GameEvents.StreakChanged += OnStreakChanged;
            GameEvents.WaveStarted += OnWaveStarted;
            GameEvents.WaveCleared += OnWaveCleared;
            GameEvents.WeaponChanged += OnWeaponChanged;
            GameEvents.WeaponUnlocked += OnWeaponUnlocked;
            GameEvents.AmmoChanged += OnAmmoChanged;
            GameEvents.BarricadesChanged += OnBarricadesChanged;
            GameEvents.GameOver += OnGameOver;
            GameEvents.PlaceableUnlocked += OnPlaceableUnlocked;
            GameEvents.HordeWave += OnHordeWave;
        }

        void OnDisable()
        {
            GameEvents.HealthChanged -= OnHealthChanged;
            GameEvents.PlayerDamaged -= OnPlayerDamaged;
            GameEvents.ScoreChanged -= OnScoreChanged;
            GameEvents.StreakChanged -= OnStreakChanged;
            GameEvents.WaveStarted -= OnWaveStarted;
            GameEvents.WaveCleared -= OnWaveCleared;
            GameEvents.WeaponChanged -= OnWeaponChanged;
            GameEvents.WeaponUnlocked -= OnWeaponUnlocked;
            GameEvents.AmmoChanged -= OnAmmoChanged;
            GameEvents.BarricadesChanged -= OnBarricadesChanged;
            GameEvents.GameOver -= OnGameOver;
            GameEvents.PlaceableUnlocked -= OnPlaceableUnlocked;
            GameEvents.HordeWave -= OnHordeWave;
        }

        void Start()
        {
            RefreshSlots();
            if (GameSession.FreeMode)
            {
                if (waveText != null) waveText.text = "MODO LIVRE";
                Status("MODO LIVRE  ·  [B] CONSTRUIR  ·  [Z] COLOCAR ZUMBIS", 6f, new Color(0.13f, 0.32f, 0.42f, 0.88f), new Color(0.75f, 0.95f, 1f));
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (flash > 0f && damageFlash != null)
            {
                flash = Mathf.MoveTowards(flash, 0f, dt * 2.5f);
                SetAlpha(damageFlash, flash * damageFlashAlpha);
            }

            if (streakPunch > 0f && streakText != null)
            {
                streakPunch = Mathf.MoveTowards(streakPunch, 0f, dt * 4f);
                streakText.rectTransform.localScale = Vector3.one * (1f + streakPunch * 0.35f);
            }
        }

        // ---------- Handlers ----------

        void OnHealthChanged(int current, int max)
        {
            float pct = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            if (hpFillImage != null && hpFillImage.type == Image.Type.Filled) hpFillImage.fillAmount = pct * ringArc;
            else if (hpFill != null) hpFill.localScale = new Vector3(pct, 1f, 1f);
            if (hpFillImage != null) hpFillImage.color = Color.Lerp(hpLowColor, hpHighColor, Mathf.InverseLerp(0.15f, 0.6f, pct));
            if (hpText != null) hpText.text = $"VIDA {Mathf.RoundToInt(pct * 100f)}%";
        }

        void OnPlayerDamaged() => flash = 1f;

        void OnScoreChanged(int score, int kills)
        {
            if (scoreText != null) scoreText.text = $"PONTOS  {score}";
            if (killsText != null) killsText.text = $"KILLS  {kills}";
        }

        void OnStreakChanged(int streak, int multiplier)
        {
            if (streakText == null) return;
            if (streak <= 0)
            {
                if (lastStreak >= 3) Toast("COMBO PERDIDO", 1f);
                streakText.text = string.Empty;
            }
            else
            {
                streakText.text = $"COMBO {streak}   x{multiplier}";
                streakText.color = Color.Lerp(Color.white, new Color(1f, 0.55f, 0.1f), (multiplier - 1) / 4f);
                streakPunch = 1f;
            }
            lastStreak = streak;
        }

        void OnWaveStarted(int wave, int count)
        {
            if (waveText != null) waveText.text = $"ONDA  {wave}";
            Toast($"ONDA {wave}", 2f);
            Status($"ONDA {wave}  ·  {count} ZUMBIS", 3.5f, new Color(0.38f, 0.1f, 0.08f, 0.85f), new Color(1f, 0.78f, 0.72f));
        }

        void OnWaveCleared(int wave) => Status("ONDA LIMPA  ·  ZONA SEGURA", 4f, new Color(0.09f, 0.33f, 0.18f, 0.85f), new Color(0.72f, 1f, 0.78f));

        void OnPlaceableUnlocked(PlaceableData data) =>
            Status($"NOVO ITEM: {data.displayName.ToUpperInvariant()}  ·  [B]", 4f, new Color(0.13f, 0.32f, 0.42f, 0.88f), new Color(0.75f, 0.95f, 1f));

        void OnHordeWave(int wave) => Toast($"HORDA!  ONDA {wave}", 2.6f);

        void OnWeaponChanged(WeaponData data, int slot)
        {
            currentSlot = slot;
            if (weaponText != null) weaponText.text = data.displayName.ToUpperInvariant();
            if (fireModeText != null) fireModeText.text = data.pelletsPerShot > 1 ? "PUMP" : data.fireMode == FireMode.FullAuto ? "AUTO" : "SEMI";
            RefreshSlots();
        }

        void OnWeaponUnlocked(WeaponData data, int slot)
        {
            Toast($"{data.displayName.ToUpperInvariant()} DESBLOQUEADA!", 2f);
            RefreshSlots();
        }

        void OnAmmoChanged(int inMag, int magSize, bool infinite, bool reloading)
        {
            if (ammoText == null) return;
            ammoText.text = infinite ? "∞" : inMag.ToString();
            ammoText.color = reloading ? new Color(1f, 1f, 1f, 0.35f) : inMag <= Mathf.Max(1, magSize / 4) && !infinite ? new Color(1f, 0.45f, 0.35f) : Color.white;
            if (ammoMaxText != null) ammoMaxText.text = infinite ? "" : $"| {magSize}";
            if (reloading && !reloadingShown) Status("RECARREGANDO", 30f, new Color(0.35f, 0.29f, 0.07f, 0.85f), new Color(1f, 0.9f, 0.55f));
            else if (!reloading && reloadingShown) HideStatus();
            reloadingShown = reloading;
        }

        void OnBarricadesChanged(int active, int max)
        {
            if (barricadeText != null) barricadeText.text = $"x{max - active}";
        }

        void OnGameOver(GameOverStats s)
        {
            if (gameOverPanel != null) gameOverPanel.SetActive(true);
            if (gameOverStatsText == null) return;
            int minutes = Mathf.FloorToInt(s.timeSurvived / 60f);
            int seconds = Mathf.FloorToInt(s.timeSurvived % 60f);
            gameOverStatsText.text =
                $"PONTOS  {s.score}\n" +
                $"KILLS  {s.kills}     ONDA  {s.wave}\n" +
                $"MAIOR COMBO  {s.bestStreak}     TEMPO  {minutes:00}:{seconds:00}";
        }

        void OnRestartClicked()
        {
            if (GameManager.Instance != null) GameManager.Instance.Restart();
        }

        // ---------- Helpers ----------

        void RefreshSlots()
        {
            if (slotLabels == null || weaponSystem == null || weaponSystem.SlotCount == 0) return;

            for (int i = 0; i < slotLabels.Length; i++)
            {
                bool exists = i < weaponSystem.SlotCount;
                if (slotLabels[i] != null) slotLabels[i].transform.parent.gameObject.SetActive(exists);
                if (!exists) continue;

                WeaponData d = weaponSystem.GetData(i);
                bool unlocked = weaponSystem.IsUnlocked(i);
                bool active = i == currentSlot;

                if (slotLabels[i] != null)
                {
                    slotLabels[i].text = unlocked ? $"{i + 1}" : $"{i + 1}  {d.unlockAtStreak}x";
                    slotLabels[i].color = unlocked ? Color.white : new Color(1f, 1f, 1f, 0.4f);
                }
                if (slotBackgrounds != null && i < slotBackgrounds.Length && slotBackgrounds[i] != null)
                    slotBackgrounds[i].color = active ? SlotActive : unlocked ? SlotUnlocked : SlotLocked;
                if (slotIcons != null && i < slotIcons.Length && slotIcons[i] != null && slotIcons[i].sprite != null)
                    slotIcons[i].color = unlocked ? Color.white : new Color(1f, 1f, 1f, 0.3f);
                if (slotIndicators != null && i < slotIndicators.Length && slotIndicators[i] != null)
                    slotIndicators[i].color = unlocked ? IndicatorOn : new Color(1f, 1f, 1f, 0f);
            }
        }

        void Status(string message, float duration, Color background, Color textColor)
        {
            if (statusPill == null || statusText == null) return;
            if (statusRoutine != null) StopCoroutine(statusRoutine);
            statusRoutine = StartCoroutine(StatusRoutine(message, duration, background, textColor));
        }

        void HideStatus()
        {
            if (statusRoutine != null) StopCoroutine(statusRoutine);
            if (statusPill != null) statusPill.SetActive(false);
        }

        IEnumerator StatusRoutine(string message, float duration, Color background, Color textColor)
        {
            statusPill.SetActive(true);
            var bg = statusPill.GetComponent<Image>();
            if (bg != null) bg.color = background;
            statusText.text = message;
            statusText.color = textColor;
            yield return new WaitForSecondsRealtime(duration);
            statusPill.SetActive(false);
        }

        void Toast(string message, float duration)
        {
            if (toastText == null) return;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(message, duration));
        }

        IEnumerator ToastRoutine(string message, float duration)
        {
            toastText.text = message;
            SetAlpha(toastText, 1f);
            yield return new WaitForSecondsRealtime(duration);
            for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime * 3f)
            {
                SetAlpha(toastText, t);
                yield return null;
            }
            toastText.text = string.Empty;
        }

        static void SetAlpha(Graphic g, float a)
        {
            Color c = g.color;
            c.a = a;
            g.color = c;
        }
    }
}
