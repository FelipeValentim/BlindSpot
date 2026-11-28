using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Blindspot
{
    /// <summary>
    /// Estado da partida, pontuação e Killstreak (estilo Boxhead):
    /// cada kill seguido SEM tomar dano aumenta o combo; o combo define o multiplicador
    /// de pontos e desbloqueia armas (ver WeaponData.unlockAtStreak).
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }
        public static bool IsGameplayActive => Instance == null || Instance.State == GameState.Playing;

        [Header("Killstreak")]
        [Tooltip("Combo mínimo para cada multiplicador. Índice 0 = x1, 1 = x2, 2 = x3...")]
        [SerializeField] int[] multiplierThresholds = { 0, 5, 12, 22, 35 };

        [Header("Game Over")]
        [SerializeField] float slowMotionDuration = 1.2f;
        [SerializeField, Range(0.05f, 1f)] float slowMotionScale = 0.25f;

        public GameState State { get; private set; } = GameState.Playing;
        public int Score { get; private set; }
        public int Kills { get; private set; }
        public int Streak { get; private set; }
        public int BestStreak { get; private set; }
        public int Multiplier { get; private set; } = 1;
        public int Wave { get; private set; }

        float startTime;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Time.timeScale = 1f;
            CursorFree = false;
            startTime = Time.time;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            GameEvents.ZombieKilled += OnZombieKilled;
            GameEvents.PlayerDamaged += OnPlayerDamaged;
            GameEvents.PlayerDied += OnPlayerDied;
            GameEvents.WaveStarted += OnWaveStarted;
        }

        void OnDisable()
        {
            GameEvents.ZombieKilled -= OnZombieKilled;
            GameEvents.PlayerDamaged -= OnPlayerDamaged;
            GameEvents.PlayerDied -= OnPlayerDied;
            GameEvents.WaveStarted -= OnWaveStarted;
        }

        void Start()
        {
            GameEvents.RaiseScoreChanged(Score, Kills);
            GameEvents.RaiseStreakChanged(Streak, Multiplier);
        }

        /// <summary>Painel com cursor livre aberto (ex.: upgrade de torre): o clique não trava o mouse e ESC é do painel.</summary>
        public static bool CursorFree;

        /// <summary>Fim de partida sem morte do jogador (modo Defesa: vitória ou vidas esgotadas) — congela o gameplay.</summary>
        public void EndMatch()
        {
            if (State == GameState.GameOver) return;
            State = GameState.GameOver;
            CursorFree = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Update()
        {
            if (State != GameState.Playing || CursorFree) return;

            // ESC libera o mouse; clique trava de novo.
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (mouse != null && Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else if (kb != null && Cursor.lockState != CursorLockMode.Locked && kb.mKey.wasPressedThisFrame)
                ReturnToMenu();   // ESC solta o mouse; M volta ao menu de mapas
        }

        int ComputeMultiplier(int streak)
        {
            int m = 1;
            for (int i = 0; i < multiplierThresholds.Length; i++)
                if (streak >= multiplierThresholds[i]) m = i + 1;
            return m;
        }

        void OnZombieKilled(Vector3 position, int baseScore)
        {
            if (State != GameState.Playing) return;
            Kills++;
            Streak++;
            if (Streak > BestStreak) BestStreak = Streak;
            Multiplier = ComputeMultiplier(Streak);
            Score += baseScore * Multiplier;
            GameEvents.RaiseScoreChanged(Score, Kills);
            GameEvents.RaiseStreakChanged(Streak, Multiplier);
        }

        void OnPlayerDamaged()
        {
            if (Streak == 0) return;
            Streak = 0;
            Multiplier = 1;
            GameEvents.RaiseStreakChanged(Streak, Multiplier);
        }

        void OnWaveStarted(int wave, int count) => Wave = wave;

        void OnPlayerDied()
        {
            if (State == GameState.GameOver) return;
            State = GameState.GameOver;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            GameEvents.RaiseGameOver(new GameOverStats
            {
                score = Score,
                kills = Kills,
                wave = Wave,
                bestStreak = BestStreak,
                timeSurvived = Time.time - startTime
            });
            StartCoroutine(SlowMotionThenFreeze());
        }

        IEnumerator SlowMotionThenFreeze()
        {
            Time.timeScale = slowMotionScale;
            yield return new WaitForSecondsRealtime(slowMotionDuration);
            Time.timeScale = 0f;
        }

        public const string MenuScene = "Scene_MainMenu";

        /// <summary>Volta ao menu principal (seleção de mapas), se ele estiver no Build Settings.</summary>
        public void ReturnToMenu()
        {
            if (!Application.CanStreamedLevelBeLoaded(MenuScene))
            {
                Debug.LogWarning("[Blindspot] Scene_MainMenu não está no Build Settings. Rode Blindspot > Build ALL.");
                return;
            }
            Time.timeScale = 1f;
            CursorFree = false;
            SceneManager.LoadScene(MenuScene);
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            CursorFree = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
