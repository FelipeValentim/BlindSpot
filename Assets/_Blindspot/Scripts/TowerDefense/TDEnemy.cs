using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Inimigo do modo Defesa: anda pela TDPath por distância (sem NavMesh), não ataca — se chegar ao fim, custa vidas.
    /// Propriedades estilo Bloons: blindado (só explosivo/fogo/energia/perfurante), camuflado (só torre com detecção
    /// mira), regenerador, fortificado (vida ×2) e chefes que soltam filhos ao morrer. Leva lentidão/atordoamento/queimadura
    /// das torres; tiros do jogador passam pelo Health (blindagem reduz para 20%) e acendem o marcador de acerto.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class TDEnemy : MonoBehaviour
    {
        /// <summary>Inimigos vivos andando na trilha (as torres escolhem alvo aqui).</summary>
        public static readonly List<TDEnemy> Active = new List<TDEnemy>();

        [SerializeField] Animator animator;
        [SerializeField] Ragdoll ragdoll;
        [SerializeField] Collider mainCollider;
        [SerializeField] Transform visualRoot;
        [SerializeField] Renderer[] renderers;
        [SerializeField] float corpseTime = 4f;
        [Tooltip("Tiro do jogador em inimigo blindado: fração do dano que passa.")]
        [SerializeField] float playerArmorFactor = 0.2f;
        [Tooltip("Regenerador: fração da vida máxima recuperada por segundo.")]
        [SerializeField] float regenPerSecond = 0.05f;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int MoveSpeedMulId = Animator.StringToHash("MoveSpeedMul");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        Health health;
        TDPath path;
        Action<TDEnemy> release;
        MaterialPropertyBlock block;
        Material[][] originalMaterials;
        Vector3 visualBase;
        float lateral, slowFactor = 1f, slowUntil, stunUntil, burnDps, burnUntil, burnTick, regenTick, flashUntil;
        bool dead, flashing, bloodyHit, camoApplied;

        public TDEnemyData Data { get; private set; }
        public TDModifiers Modifiers { get; private set; }
        public float Distance { get; private set; }
        public float CurrentSpeed { get; private set; }
        public bool Alive => !dead && isActiveAndEnabled;
        public bool IsCamo => (Modifiers & TDModifiers.Camo) != 0;
        public bool IsRegen => (Modifiers & TDModifiers.Regen) != 0;
        public bool IsFortified => (Modifiers & TDModifiers.Fortified) != 0;
        public bool IsArmored => Data != null && Data.armored;
        public bool IsBoss => Data != null && Data.boss;
        public float Hp => health.Current;
        public float MaxHp => health.Max;
        public float Height => 2.1f * (Data != null ? Data.scale : 1f);
        public Vector3 Center => transform.position + Vector3.up * (Height * 0.5f);
        public bool Stunned => Time.time < stunUntil;
        public bool Burning => Time.time < burnUntil;

        void Awake()
        {
            health = GetComponent<Health>();
            health.DamageModifier = ModifyIncomingDamage;
            block = new MaterialPropertyBlock();
            if (visualRoot != null) visualBase = visualRoot.localPosition;
            originalMaterials = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++) originalMaterials[i] = renderers[i].sharedMaterials;
        }

        void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
            Active.Remove(this);
        }

        public void Init(TDEnemyData data, TDPath trail, TDModifiers mods, float distance, float lateralOffset, Action<TDEnemy> onRelease)
        {
            Data = data; path = trail; Modifiers = mods; release = onRelease;
            Distance = distance; lateral = lateralOffset * data.scale;
            dead = false;
            transform.localScale = Vector3.one * data.scale;
            if (ragdoll != null) ragdoll.SetActive(false);
            if (mainCollider != null) mainCollider.enabled = true;
            if (visualRoot != null) visualRoot.localPosition = visualBase;

            health.SetMax(data.health * (IsFortified ? 2f : 1f));
            slowFactor = 1f; slowUntil = stunUntil = burnUntil = 0f; burnDps = 0f; regenTick = burnTick = 0f;
            ApplyCamo(IsCamo);
            ClearFlash();
            if (animator != null) { animator.speed = 1f; animator.SetFloat(SpeedId, 1f); }

            path.Sample(Distance, lateral, out Vector3 pos, out Vector3 fwd);
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd));
            Active.Add(this);
        }

        void Update()
        {
            if (dead) return;
            float dt = Time.deltaTime, now = Time.time;
            if (!GameManager.IsGameplayActive) { if (animator != null) animator.SetFloat(SpeedId, 0f); return; }

            float speed = now < stunUntil ? 0f : Data.speed * (now < slowUntil ? slowFactor : 1f);
            CurrentSpeed = speed;
            Distance += speed * dt;
            if (Distance >= path.Length) { Leak(); return; }

            path.Sample(Distance, lateral, out Vector3 pos, out Vector3 fwd);
            transform.position = pos;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(fwd), 1f - Mathf.Exp(-8f * dt));
            if (animator != null)
            {
                animator.SetFloat(SpeedId, speed > 0.05f ? 1f : 0f, 0.12f, dt);
                animator.SetFloat(MoveSpeedMulId, Mathf.Max(0.05f, speed) / Mathf.Max(0.1f, Data.animationReference * Data.scale));
            }

            if (now < burnUntil)
            {
                burnTick += dt;
                if (burnTick >= 0.25f)
                {
                    float dmg = burnDps * burnTick;
                    burnTick = 0f;
                    bloodyHit = false;
                    health.TakeDamage(dmg, Center, Vector3.zero);
                    if (dead) return;
                    Flash(new Color(1f, 0.55f, 0.15f), 0.06f);
                }
            }
            if (IsRegen && health.Current < health.Max)
            {
                regenTick += dt;
                if (regenTick >= 0.5f)
                {
                    health.Heal(health.Max * regenPerSecond * regenTick);
                    regenTick = 0f;
                    Flash(new Color(0.35f, 1f, 0.4f), 0.08f);
                }
            }
            if (flashing && now >= flashUntil) ClearFlash();
        }

        /// <summary>Onde o inimigo estará daqui a t segundos (mira de projéteis lentos).</summary>
        public Vector3 PredictPosition(float t)
        {
            path.Sample(Distance + CurrentSpeed * t, lateral, out Vector3 pos, out Vector3 _);
            return pos;
        }

        /// <summary>Blindado barra Bullet/Pierce sem perfurante (como o balão de chumbo contra dardos).</summary>
        public bool CanBeHurtBy(in TowerStats s, TDDamageType type) =>
            !(IsArmored && !s.armorPiercing && (type == TDDamageType.Bullet || type == TDDamageType.Pierce));

        /// <summary>Dano de torre: aplica blindagem, bônus contra chefe e efeitos (lentidão/atordoamento/queimadura).</summary>
        public float TowerHit(float amount, TDDamageType type, in TowerStats s, Vector3 from)
        {
            if (dead) return 0f;
            float now = Time.time;
            if (!CanBeHurtBy(s, type))
            {
                VFXManager.Play(VfxId.ImpactDust, Center, Quaternion.LookRotation((from - Center).normalized));   // ricochete na blindagem
                SoundManager.PlayAt(SoundId.Impact, Center);
                return 0f;
            }
            if (IsBoss) amount *= Mathf.Max(0.01f, s.bossMultiplier);
            if (s.burnDps > 0f && s.burnTime > 0f)
            {
                burnDps = now < burnUntil ? Mathf.Max(burnDps, s.burnDps) : s.burnDps;
                burnUntil = Mathf.Max(burnUntil, now + s.burnTime);
            }
            if (s.slow > 0f && s.slow < 1f && s.slowTime > 0f)
            {
                float f = IsBoss ? Mathf.Lerp(1f, s.slow, 0.5f) : s.slow;
                slowFactor = now < slowUntil ? Mathf.Min(slowFactor, f) : f;
                slowUntil = Mathf.Max(slowUntil, now + s.slowTime);
            }
            if (!IsBoss && s.stunChance > 0f && UnityEngine.Random.value < s.stunChance)
                stunUntil = Mathf.Max(stunUntil, now + s.stunTime);

            float before = health.Current;
            Vector3 dir = Center - from; dir.y = 0f;
            bloodyHit = type == TDDamageType.Bullet || type == TDDamageType.Pierce;
            health.TakeDamage(amount, Center, dir.sqrMagnitude > 1e-4f ? dir.normalized * 0.8f : Vector3.zero);
            return before - health.Current;
        }

        float ModifyIncomingDamage(float amount, Vector3 point) =>
            HitContext.Precise && IsArmored ? amount * playerArmorFactor : amount;

        void OnDamaged(float amount, Vector3 point, Vector3 direction)
        {
            if (dead) return;
            if (HitContext.Precise)
            {
                VFXManager.Blood(point, direction);
                SoundManager.PlayAt(IsArmored ? SoundId.Impact : SoundId.ZombieHit, point);
                GameEvents.RaiseEnemyHit(point, HitZone.Body, !health.IsAlive);
            }
            else if (bloodyHit && UnityEngine.Random.value < 0.35f) VFXManager.Blood(point, direction);
            Flash(new Color(1f, 0.95f, 0.9f), 0.05f);
        }

        void OnDied()
        {
            dead = true;
            Active.Remove(this);
            ClearFlash();
            if (mainCollider != null) mainCollider.enabled = false;
            GameEvents.RaiseZombieKilled(transform.position, Data.reward);
            if (TDGameManager.Instance != null) TDGameManager.Instance.OnEnemyKilled(this);
            SoundManager.PlayAt(SoundId.ZombieDeath, transform.position);
            VFXManager.Blood(Center, health.LastHitDirection, burst: true);
            if (IsBoss) VFXManager.Play(VfxId.Explosion, Center, Quaternion.identity, Data.scale * 0.8f);
            if (ragdoll != null)
            {
                ragdoll.SetActive(true);
                Vector3 d = health.LastHitDirection.sqrMagnitude > 1e-4f ? health.LastHitDirection.normalized : -transform.forward;
                ragdoll.AddImpulse(Center, (d + Vector3.up * 0.4f) * 6f * Data.scale);
            }
            StartCoroutine(CorpseRoutine());
        }

        IEnumerator CorpseRoutine()
        {
            yield return new WaitForSeconds(corpseTime);
            if (ragdoll != null) ragdoll.Freeze();
            if (visualRoot != null)
            {
                Vector3 start = visualRoot.localPosition;
                for (float t = 0f; t < 1f; t += Time.deltaTime)
                {
                    visualRoot.localPosition = start + Vector3.down * t;
                    yield return null;
                }
            }
            Release();
        }

        void Leak()
        {
            dead = true;
            Active.Remove(this);
            if (TDGameManager.Instance != null) TDGameManager.Instance.OnEnemyLeaked(this);
            Release();
        }

        void Release()
        {
            ApplyCamo(false);
            if (release != null) release(this);
            else gameObject.SetActive(false);
        }

        void ApplyCamo(bool on)
        {
            if (camoApplied == on) return;
            camoApplied = on;
            Material camo = TDGameManager.Instance != null ? TDGameManager.Instance.CamoMaterial : null;
            if (on && camo == null) { camoApplied = false; return; }
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!on) { renderers[i].sharedMaterials = originalMaterials[i]; continue; }
                var mats = new Material[originalMaterials[i].Length];
                for (int k = 0; k < mats.Length; k++) mats[k] = camo;
                renderers[i].sharedMaterials = mats;
            }
        }

        void Flash(Color c, float duration)
        {
            if (camoApplied) return;                     // camuflado continua translúcido (o flash revelaria a cor sólida)
            block.SetColor(BaseColorId, c);
            foreach (Renderer r in renderers) r.SetPropertyBlock(block);
            flashing = true;
            flashUntil = Time.time + duration;
        }

        void ClearFlash()
        {
            flashing = false;
            foreach (Renderer r in renderers) r.SetPropertyBlock(null);
        }
    }
}
