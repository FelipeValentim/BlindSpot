using System.Collections.Generic;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Vento e passagem da vegetação (cenário v2): escreve os globais lidos por Shaders/BSWind.hlsl (shader Blindspot/Foliage).
    ///  - _BSWind (direção XZ, força, velocidade) e _BSWindGust (rajada lenta por ruído, sem saltos);
    ///  - _BSInteractors[8]: quem empurra a grama/samambaia/arbusto ao passar — o player, o carro mais perto e os zumbis
    ///    mais próximos do player (raio por tipo). Só visual (cada cliente calcula o seu).
    /// Roda no editor também (o vento aparece nas capturas); a passagem só no Play.
    /// </summary>
    [ExecuteAlways]
    public class FoliageWind : MonoBehaviour
    {
        [Header("Vento")]
        [Tooltip("Direção no plano XZ do mundo")] public Vector2 direction = new Vector2(1f, 0.35f);
        [Range(0f, 2f)] public float strength = 0.6f;
        [Range(0.1f, 3f)] public float speed = 1f;
        [Range(0f, 1f)] public float gustAmount = 0.6f;
        [Tooltip("Segundos entre rajadas (aprox.)")] public float gustPeriod = 8f;

        [Header("Passagem")]
        public float playerRadius = 0.9f;
        public float zombieRadius = 0.8f;
        public float vehicleRadius = 2.4f;
        [Tooltip("Zumbis só contam até esta distância do player")] public float zombieRange = 25f;

        const int Max = 8;
        static readonly int WindId = Shader.PropertyToID("_BSWind");
        static readonly int GustId = Shader.PropertyToID("_BSWindGust");
        static readonly int InterId = Shader.PropertyToID("_BSInteractors");
        readonly Vector4[] slots = new Vector4[Max];
        readonly List<Transform> zombies = new List<Transform>();
        readonly List<Transform> vehicles = new List<Transform>();
        Transform player;
        float nextScan;

        void OnEnable() { Clear(); Apply(); }
        void OnValidate() => Apply();
        void OnDisable() => Clear();

        void Update()
        {
            Apply();
            if (Application.isPlaying) Interactors();
        }

        void Apply()
        {
            var d = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector2.right;
            float t = Application.isPlaying ? Time.time : Time.realtimeSinceStartup;
            float gust = Mathf.PerlinNoise(t / Mathf.Max(0.5f, gustPeriod), 0.37f) * gustAmount;
            Shader.SetGlobalVector(WindId, new Vector4(d.x, d.y, strength, speed));
            Shader.SetGlobalVector(GustId, new Vector4(gust, 0f, 0f, 0f));
        }

        void Clear()
        {
            for (int i = 0; i < Max; i++) slots[i] = Vector4.zero;
            Shader.SetGlobalVectorArray(InterId, slots);
        }

        void Interactors()
        {
            if (Time.time >= nextScan)           // lista de zumbis/carros renovada 2×/s (achar todo quadro custaria CPU)
            {
                nextScan = Time.time + 0.5f;
                if (player == null) { var pc = FindAnyObjectByType<PlayerController>(); if (pc != null) player = pc.transform; }
                zombies.Clear();
                foreach (var z in FindObjectsByType<ZombieAI>(FindObjectsSortMode.None)) if (z.isActiveAndEnabled) zombies.Add(z.transform);
                vehicles.Clear();
                foreach (var v in FindObjectsByType<VehicleController>(FindObjectsSortMode.None)) vehicles.Add(v.transform);
            }
            int n = 0;
            Vector3 center = player != null ? player.position : Vector3.zero;
            if (player != null && player.gameObject.activeInHierarchy) slots[n++] = Pos(player.position, playerRadius);
            Transform car = null; float best = 900f;
            foreach (var v in vehicles)
            {
                if (v == null) continue;
                float d2 = (v.position - center).sqrMagnitude;
                if (d2 < best) { best = d2; car = v; }
            }
            if (car != null) slots[n++] = Pos(car.position, vehicleRadius);
            // zumbis mais próximos do player (ordenação parcial simples: poucos itens)
            float range2 = zombieRange * zombieRange;
            while (n < Max)
            {
                Transform pick = null; float pd = range2;
                foreach (var z in zombies)
                {
                    if (z == null) continue;
                    float d2 = (z.position - center).sqrMagnitude;
                    if (d2 < pd && !Taken(z.position, n)) { pd = d2; pick = z; }
                }
                if (pick == null) break;
                slots[n++] = Pos(pick.position, zombieRadius);
            }
            for (int i = n; i < Max; i++) slots[i] = Vector4.zero;
            Shader.SetGlobalVectorArray(InterId, slots);
        }

        bool Taken(Vector3 p, int n)
        {
            for (int i = 0; i < n; i++) if ((new Vector3(slots[i].x, slots[i].y, slots[i].z) - p).sqrMagnitude < 0.0001f) return true;
            return false;
        }

        static Vector4 Pos(Vector3 p, float r) => new Vector4(p.x, p.y, p.z, r);
    }
}
