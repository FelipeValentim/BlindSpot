using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Blindspot
{
    /// <summary>
    /// Partida do modo Defesa: dinheiro, vidas, ondas (TDWaveSet) e pools de inimigos. G inicia a próxima onda,
    /// H liga o início automático, T alterna velocidade 1×/2×. Vence ao limpar a última onda; perde com 0 vidas.
    /// Fala com o resto do jogo pelo GameEvents (WaveStarted/Cleared para o banner, PlayerDamaged quando vaza inimigo).
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class TDGameManager : MonoBehaviour
    {
        public static TDGameManager Instance { get; private set; }

        [SerializeField] TDPath path;
        [SerializeField] TDWaveSet waveSet;
        [SerializeField] Material camoMaterial;
        [SerializeField, Range(0f, 1f)] float sellRatio = 0.7f;
        [SerializeField] float autoStartDelay = 3f;
        [Tooltip("Espalha os inimigos lado a lado na trilha (m).")]
        [SerializeField] float lateralSpread = 0.7f;

        /// <summary>Dinheiro, vidas, onda ou estado mudaram (HUD).</summary>
        public event Action Changed;
        /// <summary>Fim de jogo: true = vitória.</summary>
        public event Action<bool> Ended;

        public TDPath Path => path;
        public Material CamoMaterial => camoMaterial;
        public float SellRatio => sellRatio;
        public int Money { get; private set; }
        public int Lives { get; private set; }
        public int WaveNumber { get; private set; }
        public int TotalWaves => waveSet != null ? waveSet.waves.Length : 0;
        public bool WaveRunning { get; private set; }
        public bool AutoStart { get; private set; }
        public bool FastForward { get; private set; }
        public bool Finished { get; private set; }
        public int Kills { get; private set; }
        public int Leaked { get; private set; }

        readonly Dictionary<TDEnemy, Stack<TDEnemy>> pools = new Dictionary<TDEnemy, Stack<TDEnemy>>();
        readonly Dictionary<TDEnemy, TDEnemy> sourceOf = new Dictionary<TDEnemy, TDEnemy>();
        Transform poolRoot;
        int spawningGroups;
        float autoStartAt = -1f;

        void Awake()
        {
            Instance = this;
            poolRoot = new GameObject("[TD Enemies]").transform;
            Money = waveSet != null ? waveSet.startMoney : 650;
            Lives = waveSet != null ? waveSet.startLives : 100;
            TDEnemy.Active.Clear();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void Start() => Changed?.Invoke();

        void Update()
        {
            if (Finished || !GameManager.IsGameplayActive) return;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.gKey.wasPressedThisFrame && !WaveRunning) StartNextWave();
                if (kb.hKey.wasPressedThisFrame) { AutoStart = !AutoStart; if (AutoStart && !WaveRunning) autoStartAt = Time.time + 0.5f; Changed?.Invoke(); }
                if (kb.tKey.wasPressedThisFrame) { FastForward = !FastForward; Time.timeScale = FastForward ? 2f : 1f; Changed?.Invoke(); }
            }
            if (WaveRunning && spawningGroups == 0 && TDEnemy.Active.Count == 0) WaveCleared();
            if (!WaveRunning && AutoStart && autoStartAt > 0f && Time.time >= autoStartAt) StartNextWave();
        }

        public void StartNextWave()
        {
            if (Finished || WaveRunning || WaveNumber >= TotalWaves) return;
            WaveNumber++;
            WaveRunning = true;
            autoStartAt = -1f;
            TDWave wave = waveSet.waves[WaveNumber - 1];
            int count = 0;
            foreach (TDWaveGroup g in wave.groups)
            {
                if (g.enemy == null || g.count <= 0) continue;
                count += g.count;
                StartCoroutine(SpawnGroup(g));
            }
            GameEvents.RaiseWaveStarted(WaveNumber, count);
            SoundManager.Play(SoundId.WaveStart);
            Changed?.Invoke();
        }

        IEnumerator SpawnGroup(TDWaveGroup g)
        {
            spawningGroups++;
            if (g.delay > 0f) yield return new WaitForSeconds(g.delay);
            for (int i = 0; i < g.count && !Finished; i++)
            {
                Spawn(g.enemy, g.modifiers, 0f, UnityEngine.Random.Range(-lateralSpread, lateralSpread));
                if (i < g.count - 1) yield return new WaitForSeconds(g.interval);
            }
            spawningGroups--;
        }

        public TDEnemy Spawn(TDEnemyData data, TDModifiers mods, float distance, float lateral)
        {
            if (data == null || data.prefab == null) return null;
            if (!pools.TryGetValue(data.prefab, out Stack<TDEnemy> pool)) pools[data.prefab] = pool = new Stack<TDEnemy>();
            TDEnemy e = pool.Count > 0 ? pool.Pop() : Instantiate(data.prefab, poolRoot);
            sourceOf[e] = data.prefab;
            e.gameObject.SetActive(true);
            e.Init(data, path, mods, distance, lateral, Release);
            return e;
        }

        void Release(TDEnemy e)
        {
            e.gameObject.SetActive(false);
            if (sourceOf.TryGetValue(e, out TDEnemy prefab)) pools[prefab].Push(e);
            else Destroy(e.gameObject);
        }

        public void OnEnemyKilled(TDEnemy e)
        {
            Kills++;
            Money += e.Data.reward;
            TDEnemyData child = e.Data.child;
            if (child != null && e.Data.childCount > 0)
            {
                // filhos herdam camuflagem/regeneração (não a fortificação), espalhados um pouco para trás na trilha
                TDModifiers inherit = e.Modifiers & (TDModifiers.Camo | TDModifiers.Regen);
                for (int i = 0; i < e.Data.childCount; i++)
                    Spawn(child, inherit, Mathf.Max(0f, e.Distance - i * 0.9f * child.scale), UnityEngine.Random.Range(-lateralSpread, lateralSpread));
            }
            Changed?.Invoke();
        }

        public void OnEnemyLeaked(TDEnemy e)
        {
            if (Finished) return;
            Leaked++;
            Lives = Mathf.Max(0, Lives - e.Data.TotalLives());
            GameEvents.RaisePlayerDamaged();                       // flash vermelho na tela
            SoundManager.Play(SoundId.PlayerHurt);
            Changed?.Invoke();
            if (Lives <= 0) End(false);
        }

        void WaveCleared()
        {
            WaveRunning = false;
            int bonus = waveSet.waveBonusBase + waveSet.waveBonusPerWave * WaveNumber;
            Money += bonus;
            GameEvents.RaiseWaveCleared(WaveNumber);
            if (WaveNumber >= TotalWaves) { End(true); return; }
            if (AutoStart) autoStartAt = Time.time + autoStartDelay;
            Changed?.Invoke();
        }

        public int LastWaveBonus => waveSet != null ? waveSet.waveBonusBase + waveSet.waveBonusPerWave * WaveNumber : 0;

        public bool TrySpend(int amount)
        {
            if (amount > Money) return false;
            Money -= amount;
            Changed?.Invoke();
            return true;
        }

        public void Refund(int amount)
        {
            Money += amount;
            Changed?.Invoke();
        }

        void End(bool victory)
        {
            if (Finished) return;
            Finished = true;
            FastForward = false;
            Time.timeScale = 1f;
            StopAllCoroutines();
            if (GameManager.Instance != null) GameManager.Instance.EndMatch();
            SoundManager.Play(victory ? SoundId.WeaponUnlock : SoundId.PlayerHurt);
            Changed?.Invoke();
            Ended?.Invoke(victory);
        }

#if UNITY_EDITOR
        /// <summary>Simulação/testes no editor.</summary>
        public void DebugAddMoney(int amount) { Money += amount; Changed?.Invoke(); }
#endif
    }
}
