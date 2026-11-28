using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Blindspot
{
    /// <summary>
    /// Ondas progressivas com variantes de zumbi (Padrão, Corredor, Inchado, Tanque, Cuspidor) sorteadas por peso,
    /// liberadas a partir de certas ondas. Cada onda: mais zumbis, spawn mais rápido, mais rápidos/resistentes.
    /// A cada `hordeEvery` ondas vem uma HORDA (mais zumbis, chegando quase juntos).
    /// Spawn nas bordas (longe do player) com pool por variante (zero Instantiate em regime).
    /// </summary>
    public class WaveSpawner : MonoBehaviour
    {
        [Serializable]
        public class ZombieVariant
        {
            public ZombieAI prefab;
            [Min(0f)] public float weight = 1f;
            [Tooltip("Peso extra somado a cada onda depois da mínima (deixa a variante mais comum com o tempo).")]
            public float weightPerWave = 0f;
            [Min(1)] public int minWave = 1;
        }

        [Header("Referências")]
        [SerializeField] ZombieVariant[] variants;
        [SerializeField] Transform[] spawnPoints;
        [SerializeField] Transform player;

        [Header("Ondas")]
        [SerializeField] float firstWaveDelay = 2f;
        [SerializeField] int firstWaveCount = 8;
        [SerializeField] int extraPerWave = 5;
        [SerializeField] float quadraticGrowth = 0.55f;
        [SerializeField] int maxAlive = 60;
        [Tooltip("A cada N ondas, uma horda (0 = desligado).")]
        [SerializeField] int hordeEvery = 5;
        [SerializeField] float hordeCountMultiplier = 1.5f;
        [SerializeField] float hordeIntervalMultiplier = 0.55f;
        [SerializeField] float timeBetweenWaves = 4f;

        [Header("Ritmo de spawn")]
        [SerializeField] float spawnInterval = 0.9f;
        [SerializeField] float minSpawnInterval = 0.15f;
        [SerializeField, Range(0.5f, 1f)] float intervalDecayPerWave = 0.86f;

        [Header("Escalonamento por onda")]
        [SerializeField] float speedPerWave = 0.04f;
        [Tooltip("Teto do multiplicador de velocidade (evita zumbis impossíveis de fugir).")]
        [SerializeField] float maxSpeedMultiplier = 1.5f;
        [SerializeField] float healthPerWave = 0.15f;

        [Header("Posicionamento")]
        [SerializeField] float spawnRadius = 1.5f;
        [SerializeField] float minDistanceFromPlayer = 9f;

        readonly Dictionary<ZombieAI, Stack<ZombieAI>> pools = new Dictionary<ZombieAI, Stack<ZombieAI>>();
        Transform poolRoot;
        int alive;

        public static WaveSpawner Instance { get; private set; }
        public int CurrentWave { get; private set; }
        public int Alive => alive;

        void Awake()
        {
            Instance = this;
            poolRoot = new GameObject("[Zombies]").transform;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            if (!GameSession.FreeMode) StartCoroutine(RunWaves());      // modo livre: só zumbis colocados à mão
        }

        /// <summary>Coloca um zumbi da variante (índice em `variants`) num ponto da NavMesh; ele já vem caçando o jogador.</summary>
        public bool SpawnAt(int variant, Vector3 position, Quaternion facing)
        {
            if (variants == null || variant < 0 || variant >= variants.Length || variants[variant].prefab == null) return false;
            if (alive >= maxAlive) return false;
            if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) return false;
            Spawn(variants[variant].prefab, hit.position, facing, 0);
            return true;
        }

        IEnumerator RunWaves()
        {
            yield return new WaitForSeconds(firstWaveDelay);

            while (true)
            {
                CurrentWave++;
                int w = CurrentWave - 1;
                int count = Mathf.RoundToInt(firstWaveCount + extraPerWave * w + quadraticGrowth * w * w);
                float interval = Mathf.Max(minSpawnInterval, spawnInterval * Mathf.Pow(intervalDecayPerWave, w));
                bool horde = hordeEvery > 0 && CurrentWave % hordeEvery == 0;
                if (horde)
                {
                    count = Mathf.RoundToInt(count * hordeCountMultiplier);
                    interval = Mathf.Max(minSpawnInterval * 0.6f, interval * hordeIntervalMultiplier);
                }

                GameEvents.RaiseWaveStarted(CurrentWave, count);
                if (horde) GameEvents.RaiseHordeWave(CurrentWave);
                SoundManager.Play(SoundId.WaveStart);

                int remaining = count;
                while (remaining > 0)
                {
                    if (GameManager.IsGameplayActive && alive < maxAlive && TrySpawn(w)) remaining--;
                    yield return new WaitForSeconds(interval);
                }

                while (alive > 0) yield return null;

                GameEvents.RaiseWaveCleared(CurrentWave);
                yield return new WaitForSeconds(timeBetweenWaves);
            }
        }

        ZombieAI PickVariant()
        {
            float total = 0f;
            foreach (ZombieVariant v in variants)
                if (v.prefab != null && CurrentWave >= v.minWave) total += v.weight + v.weightPerWave * (CurrentWave - v.minWave);
            if (total <= 0f) return null;

            float roll = UnityEngine.Random.value * total;
            foreach (ZombieVariant v in variants)
            {
                if (v.prefab == null || CurrentWave < v.minWave) continue;
                roll -= v.weight + v.weightPerWave * (CurrentWave - v.minWave);
                if (roll <= 0f) return v.prefab;
            }
            return variants[0].prefab;
        }

        bool TrySpawn(int waveIndex)
        {
            if (spawnPoints == null || spawnPoints.Length == 0 || variants == null || variants.Length == 0) return false;

            Transform point = null;
            for (int attempt = 0; attempt < spawnPoints.Length; attempt++)
            {
                Transform candidate = spawnPoints[UnityEngine.Random.Range(0, spawnPoints.Length)];
                if (player == null || (candidate.position - player.position).sqrMagnitude >= minDistanceFromPlayer * minDistanceFromPlayer)
                {
                    point = candidate;
                    break;
                }
            }
            if (point == null) return false;

            Vector2 jitter = UnityEngine.Random.insideUnitCircle * spawnRadius;
            if (!NavMesh.SamplePosition(point.position + new Vector3(jitter.x, 0f, jitter.y), out NavMeshHit hit, 2f, NavMesh.AllAreas)) return false;

            ZombieAI prefab = PickVariant();
            if (prefab == null) return false;

            Vector3 toPlayer = player != null ? Vector3.ProjectOnPlane(player.position - hit.position, Vector3.up) : Vector3.forward;
            Quaternion facing = toPlayer.sqrMagnitude > 0.001f ? Quaternion.LookRotation(toPlayer) : Quaternion.identity;
            Spawn(prefab, hit.position, facing, waveIndex);
            return true;
        }

        void Spawn(ZombieAI prefab, Vector3 position, Quaternion facing, int waveIndex)
        {
            if (!pools.TryGetValue(prefab, out Stack<ZombieAI> stack)) pools[prefab] = stack = new Stack<ZombieAI>();

            ZombieAI zombie;
            if (stack.Count > 0)
            {
                zombie = stack.Pop();
                zombie.gameObject.SetActive(true);
            }
            else
            {
                zombie = Instantiate(prefab, position, facing, poolRoot);
                zombie.SourcePrefab = prefab;
            }

            zombie.PrepareSpawn(position, facing);
            zombie.Init(player, Mathf.Min(maxSpeedMultiplier, 1f + speedPerWave * waveIndex), 1f + healthPerWave * waveIndex, Despawn, OnKilled);
            alive++;
        }

        // A onda conta o zumbi como fora assim que morre (o corpo fica no chão ~90 s e só depois volta ao pool).
        void OnKilled(ZombieAI zombie) => alive = Mathf.Max(0, alive - 1);

        void Despawn(ZombieAI zombie)
        {
            zombie.gameObject.SetActive(false);
            if (zombie.SourcePrefab != null && pools.TryGetValue(zombie.SourcePrefab, out Stack<ZombieAI> stack)) stack.Push(zombie);
            else Destroy(zombie.gameObject);
        }

        void OnDrawGizmosSelected()
        {
            if (spawnPoints == null) return;
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.8f);
            foreach (Transform t in spawnPoints)
                if (t != null) Gizmos.DrawWireSphere(t.position, spawnRadius);
        }
    }
}
