using System;
using UnityEngine;

namespace Blindspot
{
    public enum GameState { Playing, GameOver }

    /// <summary>Região do corpo atingida por um tiro do jogador.</summary>
    public enum HitZone { Body, Head, Leg }

    public struct GameOverStats
    {
        public int score;
        public int kills;
        public int wave;
        public int bestStreak;
        public float timeSurvived;
    }

    /// <summary>
    /// Barramento de eventos estático. Os sistemas (Player, Armas, IA, UI, Som, VFX, Câmera) se comunicam
    /// por aqui, sem referências diretas entre si (baixo acoplamento).
    /// Regra: assine em OnEnable e cancele em OnDisable.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<int, int> HealthChanged;              // atual, máximo
        public static event Action PlayerDamaged;
        public static event Action PlayerDied;
        public static event Action<Vector3, int> ZombieKilled;           // posição, pontos base
        public static event Action<int, int> ScoreChanged;               // pontos, kills
        public static event Action<int, int> StreakChanged;              // combo, multiplicador
        public static event Action<int, int> WaveStarted;                // onda, total de zumbis
        public static event Action<int> WaveCleared;
        public static event Action<WeaponData, int> WeaponChanged;       // arma, slot
        public static event Action<WeaponData, int> WeaponUnlocked;
        public static event Action<int, int, bool, bool> AmmoChanged;    // pente, capacidade, infinita, recarregando
        public static event Action<bool> MirrorFocusChanged;
        public static event Action<int, int> BarricadesChanged;          // ativas, máximo
        public static event Action<GameOverStats> GameOver;
        public static event Action<WeaponData, Transform, Vector3> WeaponFired;   // arma, modelo visual, origem
        public static event Action<Vector3, float, float> Explosion;              // posição, raio, intensidade (0..1+)
        public static event Action<PlaceableData> PlaceableUnlocked;
        public static event Action<bool> BuildModeChanged;
        public static event Action<int> HordeWave;
        public static event Action<Vector3, HitZone, bool> EnemyHit;
        public static event Action<Vector3> PlayerHitFrom;                           // direção (mundo) do player para quem causou o dano                // ponto, zona, matou (tiros do jogador)

        public static void RaiseHealthChanged(int current, int max) => HealthChanged?.Invoke(current, max);
        public static void RaisePlayerDamaged() => PlayerDamaged?.Invoke();
        public static void RaisePlayerDied() => PlayerDied?.Invoke();
        public static void RaiseZombieKilled(Vector3 position, int baseScore) => ZombieKilled?.Invoke(position, baseScore);
        public static void RaiseScoreChanged(int score, int kills) => ScoreChanged?.Invoke(score, kills);
        public static void RaiseStreakChanged(int streak, int multiplier) => StreakChanged?.Invoke(streak, multiplier);
        public static void RaiseWaveStarted(int wave, int count) => WaveStarted?.Invoke(wave, count);
        public static void RaiseWaveCleared(int wave) => WaveCleared?.Invoke(wave);
        public static void RaiseWeaponChanged(WeaponData data, int slot) => WeaponChanged?.Invoke(data, slot);
        public static void RaiseWeaponUnlocked(WeaponData data, int slot) => WeaponUnlocked?.Invoke(data, slot);
        public static void RaiseAmmoChanged(int inMag, int magSize, bool infinite, bool reloading) => AmmoChanged?.Invoke(inMag, magSize, infinite, reloading);
        public static void RaiseMirrorFocusChanged(bool focused) => MirrorFocusChanged?.Invoke(focused);
        public static void RaiseBarricadesChanged(int active, int max) => BarricadesChanged?.Invoke(active, max);
        public static void RaiseGameOver(GameOverStats stats) => GameOver?.Invoke(stats);
        public static void RaiseWeaponFired(WeaponData data, Transform model, Vector3 origin) => WeaponFired?.Invoke(data, model, origin);
        public static void RaiseExplosion(Vector3 position, float radius, float intensity) => Explosion?.Invoke(position, radius, intensity);
        public static void RaisePlaceableUnlocked(PlaceableData data) => PlaceableUnlocked?.Invoke(data);
        public static void RaiseBuildModeChanged(bool active) => BuildModeChanged?.Invoke(active);
        public static void RaiseHordeWave(int wave) => HordeWave?.Invoke(wave);
        public static void RaisePlayerHitFrom(Vector3 direction) => PlayerHitFrom?.Invoke(direction);
        public static void RaiseEnemyHit(Vector3 point, HitZone zone, bool killed) => EnemyHit?.Invoke(point, zone, killed);

        // Garante estado limpo mesmo com "Enter Play Mode Options" (domain reload desligado).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            HealthChanged = null; PlayerDamaged = null; PlayerDied = null; ZombieKilled = null;
            ScoreChanged = null; StreakChanged = null; WaveStarted = null; WaveCleared = null;
            WeaponChanged = null; WeaponUnlocked = null; AmmoChanged = null; MirrorFocusChanged = null;
            BarricadesChanged = null; GameOver = null; WeaponFired = null; Explosion = null;
            PlaceableUnlocked = null; BuildModeChanged = null; HordeWave = null; EnemyHit = null; PlayerHitFrom = null;
        }
    }
}
