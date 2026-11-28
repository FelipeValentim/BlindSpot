using System.Collections.Generic;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Torre do modo Defesa. Atributos = base do TowerData + upgrades comprados (3 caminhos × 4 níveis, regra do
    /// Bloons TD 6). Mira por prioridade (primeiro/último/forte/perto), respeita camuflagem e blindagem e dispara
    /// conforme o tipo: metralhadora/sniper (tiro direto, N alvos), canhão/morteiro (granada em arco com área),
    /// lança-chamas (cone contínuo + queimadura) e tesla (raio que salta entre inimigos).
    /// </summary>
    public class Tower : MonoBehaviour
    {
        public static readonly List<Tower> All = new List<Tower>();

        [SerializeField] TowerData data;
        [SerializeField] Transform head;
        [SerializeField] Transform muzzle;
        [Tooltip("Bobina da tesla (gira devagar).")]
        [SerializeField] Transform coil;
        [SerializeField] ParticleSystem flame;
        [Tooltip("Indicadores de nível: 4 por caminho (caminho × 4 + nível).")]
        [SerializeField] Renderer[] pips = System.Array.Empty<Renderer>();
        [SerializeField] Material pipOff;
        [Tooltip("Cor acesa de cada caminho.")]
        [SerializeField] Material[] pipOn = System.Array.Empty<Material>();
        [SerializeField] float turnSpeed = 420f;
        [Tooltip("Cone do lança-chamas (graus, meio-ângulo).")]
        [SerializeField] float flameCone = 32f;
        [Tooltip("Distância máxima de um salto do raio da tesla (m).")]
        [SerializeField] float chainJump = 6f;

        static readonly List<TDEnemy> Hits = new List<TDEnemy>(64);
        static readonly List<TDEnemy> Picks = new List<TDEnemy>(16);

        public TowerData Data => data;
        public TowerStats Stats { get; private set; }
        public int[] Tiers { get; } = new int[TowerData.Paths];
        public int Spent { get; private set; }
        public TargetMode Mode { get; set; }
        public float DamageDealt { get; private set; }
        public int TotalTier => Tiers[0] + Tiers[1] + Tiers[2];

        TDEnemy target;
        float nextScan, nextShot, nextFlameSound;
        Vector3 headBaseScale = Vector3.one;

        void Awake()
        {
            if (head != null) headBaseScale = head.localScale;
            if (data != null) Recalculate();
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void Init(TowerData d, int cost)
        {
            data = d;
            Spent = cost;
            Recalculate();
        }

        public void Recalculate()
        {
            TowerStats s = data.baseStats;
            for (int p = 0; p < TowerData.Paths && p < data.paths.Length; p++)
                for (int t = 0; t < Tiers[p] && t < data.paths[p].tiers.Length; t++)
                    data.paths[p].tiers[t].mod.Apply(ref s);
            Stats = s;
            for (int i = 0; i < pips.Length; i++)
            {
                int p = i / TowerData.MaxTier, t = i % TowerData.MaxTier;
                if (pips[i] != null) pips[i].sharedMaterial = t < Tiers[p] && pipOn.Length > 0 ? pipOn[Mathf.Min(p, pipOn.Length - 1)] : pipOff;
            }
            if (head != null) head.localScale = headBaseScale * (1f + 0.035f * TotalTier);   // cresce um pouco a cada upgrade
        }

        public UpgradeTier NextTier(int p) =>
            p >= 0 && p < data.paths.Length && Tiers[p] < data.paths[p].tiers.Length ? data.paths[p].tiers[Tiers[p]] : null;

        /// <summary>Regra do Bloons TD 6: só 2 caminhos com upgrade, e apenas um deles além do nível 2.</summary>
        public bool IsPathLocked(int p)
        {
            if (NextTier(p) == null) return true;
            int others = 0;
            bool otherBeyondCap = false;
            for (int q = 0; q < TowerData.Paths; q++)
            {
                if (q == p) continue;
                if (Tiers[q] > 0) others++;
                if (Tiers[q] > TowerData.SecondaryCap) otherBeyondCap = true;
            }
            if (Tiers[p] == 0 && others >= 2) return true;
            return Tiers[p] + 1 > TowerData.SecondaryCap && otherBeyondCap;
        }

        public void ApplyUpgrade(int p)
        {
            UpgradeTier t = NextTier(p);
            if (t == null) return;
            Spent += t.cost;
            Tiers[p]++;
            Recalculate();
            VFXManager.Play(VfxId.ImpactDust, transform.position + Vector3.up * 0.8f, Quaternion.LookRotation(Vector3.up), 1.6f);
            SoundManager.PlayAt(SoundId.WeaponUnlock, transform.position);
        }

        public int SellValue(float ratio) => Mathf.RoundToInt(Spent * ratio);

        // ------------------------------------------------------------------------------------------ combate

        void Update()
        {
            if (data == null) return;
            float dt = Time.deltaTime, now = Time.time;
            if (coil != null) coil.Rotate(Vector3.up, 90f * dt, Space.World);
            if (!GameManager.IsGameplayActive) { SetFlame(false); return; }

            if (now >= nextScan)
            {
                nextScan = now + 0.1f;
                target = PickTarget(null);
            }
            bool has = target != null && target.Alive && InRange(target, Stats.range);
            SetFlame(has && data.kind == TowerKind.Flamethrower);
            if (!has) { target = null; return; }

            bool aligned = true;
            if (head != null && data.kind != TowerKind.Tesla)
            {
                Vector3 flat = target.Center - head.position; flat.y = 0f;
                if (flat.sqrMagnitude > 0.01f)
                {
                    Quaternion want = Quaternion.LookRotation(flat);
                    head.rotation = Quaternion.RotateTowards(head.rotation, want, turnSpeed * dt);
                    aligned = Quaternion.Angle(head.rotation, want) < (data.kind == TowerKind.Mortar ? 25f : 10f);
                }
            }
            if (aligned && now >= nextShot)
            {
                nextShot = now + 1f / Mathf.Max(0.05f, Stats.fireRate);
                Fire();
            }
        }

        bool InRange(TDEnemy e, float range)
        {
            Vector3 d = e.transform.position - transform.position; d.y = 0f;
            return d.sqrMagnitude <= range * range;
        }

        bool CanSee(TDEnemy e) => e.Alive && (!e.IsCamo || Stats.camoDetection);

        /// <summary>Melhor alvo pela prioridade, ignorando os já escolhidos.</summary>
        TDEnemy PickTarget(List<TDEnemy> exclude)
        {
            TDEnemy best = null;
            float bestScore = float.MinValue;
            float r2 = Stats.range * Stats.range;
            Vector3 me = transform.position;
            foreach (TDEnemy e in TDEnemy.Active)
            {
                if (!CanSee(e) || (exclude != null && exclude.Contains(e))) continue;
                Vector3 d = e.transform.position - me; d.y = 0f;
                float d2 = d.sqrMagnitude;
                if (d2 > r2) continue;
                float score;
                switch (Mode)
                {
                    case TargetMode.Last: score = -e.Distance; break;
                    case TargetMode.Strong: score = e.MaxHp * 1000f + e.Distance; break;
                    case TargetMode.Close: score = -d2; break;
                    default: score = e.Distance; break;
                }
                if (score > bestScore) { bestScore = score; best = e; }
            }
            return best;
        }

        Vector3 MuzzlePos => muzzle != null ? muzzle.position : transform.position + Vector3.up * 1.2f;

        void Fire()
        {
            TowerStats s = Stats;
            switch (data.kind)
            {
                case TowerKind.MachineGun:
                case TowerKind.Sniper:
                    DirectFire(s);
                    break;
                case TowerKind.Cannon:
                case TowerKind.Mortar:
                    LobFire(s);
                    break;
                case TowerKind.Flamethrower:
                    FlameFire(s);
                    break;
                case TowerKind.Tesla:
                    ChainFire(s);
                    break;
            }
        }

        void DirectFire(TowerStats s)
        {
            Picks.Clear();
            Picks.Add(target);
            for (int i = 1; i < Mathf.Max(1, s.targets); i++)
            {
                TDEnemy extra = PickTarget(Picks);
                if (extra == null) break;
                Picks.Add(extra);
            }
            Vector3 from = MuzzlePos;
            bool sniper = data.kind == TowerKind.Sniper;
            for (int i = 0; i < Picks.Count; i++)
            {
                TDEnemy e = Picks[i];
                Vector3 to = e.Center;
                DamageDealt += e.TowerHit(s.damage, s.damageType, s, from);
                TDEffects.Tracer(from, to, sniper ? new Color(1f, 0.95f, 0.8f, 1f) : new Color(1f, 0.78f, 0.4f, 1f), sniper ? 0.07f : 0.04f, sniper ? 0.09f : 0.045f);
            }
            if (muzzle != null) VFXManager.Play(VfxId.MuzzleFlash, from, muzzle.rotation, sniper ? 1.1f : 0.8f, muzzle);
            SoundManager.PlayAt(data.fireSound, from);
        }

        void LobFire(TowerStats s)
        {
            Vector3 from = MuzzlePos;
            bool mortar = data.kind == TowerKind.Mortar;
            float speed = Mathf.Max(4f, s.projectileSpeed);
            float flight = Vector3.Distance(from, target.Center) / speed;
            Vector3 aim = target.PredictPosition(flight) + Vector3.up * 0.4f;
            if (data.inaccuracy > 0f)
            {
                Vector2 off = Random.insideUnitCircle * data.inaccuracy;
                aim += new Vector3(off.x, 0f, off.y);
            }
            float arc = mortar ? 5f + flight * 3f : 0.4f + flight * 0.8f;
            TDEffects.Lob(from, aim, speed, arc, mortar ? 0.2f : 0.24f, p => Splash(p, s));
            if (muzzle != null) VFXManager.Play(VfxId.MuzzleFlash, from, muzzle.rotation, mortar ? 1.2f : 1.4f, muzzle);
            SoundManager.PlayAt(data.fireSound, from);
        }

        void Splash(Vector3 point, TowerStats s)
        {
            VFXManager.Play(VfxId.Explosion, point, Quaternion.identity, Mathf.Clamp(s.splash / 3f, 0.35f, 1.3f));
            VFXManager.Decal(point - Vector3.up * 0.3f, Mathf.Clamp(s.splash / 2.5f, 0.5f, 1.6f));
            SoundManager.PlayAt(SoundId.Explosion, point);
            Gather(point, s.splash, Mathf.Max(1, s.targets), null, 0f, ignoreCamo: true);
            bool towerGone = this == null;                        // vendida com a granada no ar: o dano vale, só não soma nela
            for (int i = 0; i < Hits.Count; i++)
            {
                float dealt = Hits[i].TowerHit(s.damage, s.damageType, s, point);
                if (!towerGone) DamageDealt += dealt;
            }
        }

        void FlameFire(TowerStats s)
        {
            Vector3 from = MuzzlePos;
            Vector3 fwd = head != null ? head.forward : transform.forward; fwd.y = 0f; fwd.Normalize();
            Gather(transform.position, s.range, Mathf.Max(1, s.targets), fwd, flameCone, ignoreCamo: false);
            for (int i = 0; i < Hits.Count; i++) DamageDealt += Hits[i].TowerHit(s.damage, s.damageType, s, from);
            if (Time.time >= nextFlameSound)
            {
                nextFlameSound = Time.time + 0.4f;
                SoundManager.PlayAt(data.fireSound, from);
            }
        }

        void ChainFire(TowerStats s)
        {
            Vector3 from = MuzzlePos;
            TDEnemy current = target;
            float dmg = s.damage;
            Picks.Clear();
            int jumps = Mathf.Max(1, s.targets);
            for (int j = 0; j < jumps && current != null; j++)
            {
                Picks.Add(current);
                Vector3 to = current.Center;
                TDEffects.Lightning(from, to, new Color(0.55f, 0.9f, 1f, 1f), j == 0 ? 0.11f : 0.07f);
                DamageDealt += current.TowerHit(dmg, s.damageType, s, from);
                from = to;
                dmg *= 0.9f;
                current = Nearest(to, chainJump, Picks);
            }
            SoundManager.PlayAt(data.fireSound, MuzzlePos);
        }

        TDEnemy Nearest(Vector3 p, float radius, List<TDEnemy> exclude)
        {
            TDEnemy best = null;
            float bestD = radius * radius;
            foreach (TDEnemy e in TDEnemy.Active)
            {
                if (!CanSee(e) || exclude.Contains(e)) continue;
                float d = (e.Center - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        /// <summary>Copia (para não mudar a lista enquanto mata) os inimigos no raio — opcionalmente num cone — mais próximos primeiro.</summary>
        void Gather(Vector3 center, float radius, int max, Vector3? coneDir, float coneAngle, bool ignoreCamo)
        {
            Hits.Clear();
            float r2 = radius * radius;
            foreach (TDEnemy e in TDEnemy.Active)
            {
                if (!e.Alive || (!ignoreCamo && e.IsCamo && !Stats.camoDetection)) continue;
                Vector3 d = e.transform.position - center; d.y = 0f;
                if (d.sqrMagnitude > r2) continue;
                if (coneDir.HasValue && d.sqrMagnitude > 0.5f && Vector3.Angle(coneDir.Value, d) > coneAngle) continue;
                Hits.Add(e);
            }
            Hits.Sort((a, b) => (a.transform.position - center).sqrMagnitude.CompareTo((b.transform.position - center).sqrMagnitude));
            if (Hits.Count > max) Hits.RemoveRange(max, Hits.Count - max);
        }

        void SetFlame(bool on)
        {
            if (flame == null) return;
            if (on && !flame.isEmitting) flame.Play(true);
            else if (!on && flame.isEmitting) flame.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
