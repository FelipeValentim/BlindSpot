using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Blindspot
{
    /// <summary>
    /// Zumbi (Padrão / Corredor / Tanque — mesmos scripts, valores por prefab).
    /// • Perseguição por NavMeshAgent (repath em intervalo, escalonado) + Animator (Speed/Attack/Hit).
    /// • Ataque com "windup": o dano sai no golpe da animação, não no início.
    /// • Hit feedback: sangue no ponto exato do raycast, flash branco, micro hit-stun (congela a animação),
    ///   knockback e reação animada (com cooldown para não "travar" com a Uzi).
    /// • Morte: ragdoll com impulso na direção/força do último tiro; depois afunda e volta ao pool.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public class ZombieAI : MonoBehaviour
    {
        [Header("Tipo")]
        [SerializeField] string variantName = "Padrão";

        [Header("Locomoção")]
        [SerializeField] float baseSpeed = 3f;
        [SerializeField] float speedVariance = 0.5f;
        [Tooltip("Velocidade em que a animação de locomoção roda a 1x (evita 'patinar').")]
        [SerializeField] float animationReferenceSpeed = 3f;
        [SerializeField] float repathInterval = 0.25f;
        [SerializeField] float knockbackDamping = 10f;
        [SerializeField] float maxKnockback = 4f;
        [Tooltip("Rapidez da curva (o agente não gira sozinho: evita viradas bruscas a cada repath/desvio).")]
        [SerializeField] float turnSharpness = 6f;
        [Tooltip("Suavização do parâmetro Speed do Animator (s).")]
        [SerializeField] float speedDamp = 0.25f;

        [Header("Ataque")]
        [SerializeField] float attackRange = 1.25f;
        [SerializeField] float attackDamage = 10f;
        [SerializeField] float attackCooldown = 0.9f;
        [Tooltip("Tempo entre iniciar o golpe e o dano acontecer (sincroniza com a animação).")]
        [SerializeField] float attackWindup = 0.28f;
        [SerializeField] LayerMask barricadeMask;

        [Header("Pontuação")]
        [SerializeField] int scoreValue = 10;

        [Header("Áudio 3D")]
        [SerializeField] AudioSource voice;
        [SerializeField] Vector2 growlInterval = new Vector2(2.5f, 7f);

        [Header("Visual / Física")]
        [SerializeField] Animator animator;
        [SerializeField] Ragdoll ragdoll;
        [SerializeField] Transform visualRoot;
        [SerializeField] Renderer[] renderers;
        [SerializeField] Collider mainCollider;

        [Header("Hit Feedback")]
        [SerializeField] float hitStun = 0.08f;
        [SerializeField] float hitFreeze = 0.05f;
        [SerializeField] float hitFlashDuration = 0.06f;
        [SerializeField] float hitReactionCooldown = 0.35f;
        [SerializeField] Color hitFlashColor = new Color(1f, 0.95f, 0.9f);

        [Header("Zonas de acerto (só tiros do jogador)")]
        [Tooltip("Multiplicador de dano na cabeça.")]
        [SerializeField] float headMultiplier = 2.5f;
        [Tooltip("Multiplicador de dano na perna (abaixo do joelho + folga).")]
        [SerializeField] float legMultiplier = 0.75f;
        [Tooltip("Tiro na perna: velocidade × fator por alguns segundos (manca).")]
        [SerializeField] float legSlowFactor = 0.45f;
        [SerializeField] float legSlowDuration = 1.6f;

        [Header("Morte")]
        [SerializeField] float deathImpulse = 7f;
        [Tooltip("Quanto tempo o corpo fica no cenário (s).")]
        [SerializeField] float corpseLifetime = 90f;
        [Tooltip("Tempo para o ragdoll assentar antes de congelar a pose (economiza física).")]
        [SerializeField] float ragdollSettleTime = 4f;
        [Tooltip("Máximo de corpos no mapa: acima disso o mais antigo é removido (fora da tela).")]
        [SerializeField] int maxCorpses = 30;
        [SerializeField] float sinkDuration = 1.5f;

        static readonly LinkedList<ZombieAI> Corpses = new LinkedList<ZombieAI>();
        LinkedListNode<ZombieAI> corpseNode;
        bool expireCorpse;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int MoveSpeedMulId = Animator.StringToHash("MoveSpeedMul");
        static readonly int AttackId = Animator.StringToHash("Attack");
        static readonly int HitId = Animator.StringToHash("Hit");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Collider[] OverlapBuffer = new Collider[4];

        NavMeshAgent agent;
        Health health;
        Transform target;
        IDamageable targetDamageable;
        Action<ZombieAI> despawn;
        Action<ZombieAI> killed;
        MaterialPropertyBlock flashBlock;
        Vector3 knockback, visualBasePosition;
        float baseMaxHealth, nextRepath, nextAttack, nextGrowl, stunUntil, freezeUntil, flashUntil, nextHitReaction, pendingAttackAt = -1f;
        bool dead, flashing;
        IDamageable pendingAttackTarget;
        Transform headBone, neckBone, kneeL, kneeR;
        HitZone lastZone;
        bool lastPrecise;

        ZombieBehaviour[] behaviours;
        float baseAgentSpeed, slowUntil, slowFactor = 1f;

        public NavMeshAgent Agent => agent;
        public Animator Animator => animator;
        public bool IsDead => dead;
        public Health Health => health;
        /// <summary>Alvo atual (player ou uma isca sonora próxima).</summary>
        public Transform Goal { get; private set; }
        public string VariantName => variantName;
        /// <summary>Prefab de origem (usado pelo WaveSpawner para devolver ao pool certo).</summary>
        public ZombieAI SourcePrefab { get; set; }

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.updateRotation = false;                  // a rotação é suavizada em FaceMovement
            behaviours = GetComponents<ZombieBehaviour>();
            health = GetComponent<Health>();
            baseMaxHealth = health.Max;
            flashBlock = new MaterialPropertyBlock();
            if (visualRoot != null) visualBasePosition = visualRoot.localPosition;
            Transform rig = animator != null ? animator.transform : transform;
            foreach (Transform t in rig.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Head") headBone = t;
                else if (t.name == "Neck") neckBone = t;
                else if (t.name == "LowerLeg_L") kneeL = t;
                else if (t.name == "LowerLeg_R") kneeR = t;
            }
            health.DamageModifier = ModifyDamage;
        }

        /// <summary>
        /// Zona pela altura do impacto em relação aos ossos (o collider é uma cápsula só): acima do pescoço = cabeça,
        /// abaixo do joelho (+ folga) = perna. Funciona com o zumbi curvado porque usa a pose animada do frame.
        /// </summary>
        float ModifyDamage(float amount, Vector3 point)
        {
            lastPrecise = HitContext.Precise;
            lastZone = HitZone.Body;
            if (!lastPrecise) return amount;
            if (neckBone != null && headBone != null)
            {
                Vector3 h = headBone.position; Vector3 off = point - h; off.y = 0f;
                if (point.y >= neckBone.position.y - 0.03f && off.sqrMagnitude < 0.45f * 0.45f) { lastZone = HitZone.Head; return amount * headMultiplier; }
            }
            if (kneeL != null && kneeR != null && point.y <= Mathf.Max(kneeL.position.y, kneeR.position.y) + 0.12f)
            {
                lastZone = HitZone.Leg; return amount * legMultiplier;
            }
            return amount;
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
            RemoveCorpseNode();
        }

        /// <summary>Posiciona e religa o agente (chamado pelo spawner antes de Init).</summary>
        public void PrepareSpawn(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            if (!agent.enabled) agent.enabled = true;
            agent.Warp(position);
        }

        /// <param name="onDespawn">Corpo sumiu (volta ao pool).</param>
        /// <param name="onKilled">Morreu agora — a onda conta por aqui (o corpo ainda fica no chão por um tempo).</param>
        public void Init(Transform newTarget, float speedMultiplier, float healthMultiplier, Action<ZombieAI> onDespawn, Action<ZombieAI> onKilled = null)
        {
            killed = onKilled;
            target = newTarget;
            targetDamageable = newTarget != null ? newTarget.GetComponentInParent<IDamageable>() : null;
            despawn = onDespawn;
            dead = false;

            if (ragdoll != null) ragdoll.SetActive(false);
            if (visualRoot != null) visualRoot.localPosition = visualBasePosition;
            if (mainCollider != null) mainCollider.enabled = true;
            ClearFlash();

            health.SetMax(baseMaxHealth * healthMultiplier);
            agent.speed = Mathf.Max(0.5f, (baseSpeed + UnityEngine.Random.Range(-speedVariance, speedVariance)) * speedMultiplier);
            baseAgentSpeed = agent.speed;
            slowUntil = 0f; slowFactor = 1f;
            foreach (ZombieBehaviour b in behaviours) b.OnSpawned();
            agent.avoidancePriority = UnityEngine.Random.Range(30, 70);
            if (agent.isOnNavMesh) agent.isStopped = false;

            if (animator != null)
            {
                animator.speed = 1f;
                animator.SetFloat(MoveSpeedMulId, agent.speed / Mathf.Max(0.1f, animationReferenceSpeed));
            }

            knockback = Vector3.zero;
            nextAttack = 0f;
            pendingAttackAt = -1f;
            stunUntil = freezeUntil = 0f;
            nextRepath = Time.time + UnityEngine.Random.value * repathInterval;   // espalha o custo entre frames
            nextGrowl = Time.time + UnityEngine.Random.Range(0.3f, growlInterval.y);
        }

        void Update()
        {
            if (dead || target == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh) return;

            float now = Time.time;
            float dt = Time.deltaTime;

            if (!GameManager.IsGameplayActive)
            {
                agent.isStopped = true;
                if (animator != null) animator.SetFloat(SpeedId, 0f);
                return;
            }

            if (flashing && now >= flashUntil) ClearFlash();
            if (animator != null) animator.speed = now < freezeUntil ? 0f : 1f;

            // isca sonora próxima tem prioridade sobre o player
            Transform decoy = Decoy.FindNearest(transform.position);
            Transform goal = decoy != null ? decoy : target;
            if (goal != Goal) nextRepath = 0f;
            Goal = goal;
            Vector3 toGoal = goal.position - transform.position; toGoal.y = 0f;
            float goalDistance = toGoal.magnitude;

            agent.speed = baseAgentSpeed * (now < slowUntil ? slowFactor : 1f);
            bool hold = false;
            foreach (ZombieBehaviour b in behaviours) hold |= b.HoldPosition(goal, goalDistance);
            bool stunned = now < stunUntil;
            agent.isStopped = stunned || hold;

            if (!stunned && now >= nextRepath)
            {
                agent.SetDestination(goal.position);
                nextRepath = now + repathInterval;
            }

            if (knockback.sqrMagnitude > 0.0001f)
            {
                agent.Move(knockback * dt);
                knockback = Vector3.MoveTowards(knockback, Vector3.zero, knockbackDamping * dt);
            }

            if (animator != null)
                animator.SetFloat(SpeedId, Mathf.Clamp01(agent.velocity.magnitude / Mathf.Max(0.1f, agent.speed)), speedDamp, dt);
            FaceMovement(dt);

            bool handled = false;
            foreach (ZombieBehaviour b in behaviours) handled |= b.TryAttack(goal, goalDistance, now);
            if (!handled) UpdateAttack(now);

            if (now >= nextGrowl)
            {
                SoundManager.PlayOn(SoundId.ZombieGrowl, voice);
                nextGrowl = now + UnityEngine.Random.Range(growlInterval.x, growlInterval.y);
            }
        }

        /// <summary>Gira o corpo suavemente para onde está indo (ou para o alvo, de perto) — curvas em arco, sem estalos.</summary>
        void FaceMovement(float dt)
        {
            Vector3 face = agent.velocity;
            Vector3 toTarget = (Goal != null ? Goal.position : target.position) - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < attackRange * attackRange * 2.5f || face.sqrMagnitude < 0.04f) face = toTarget;
            face.y = 0f;
            if (face.sqrMagnitude < 1e-4f) return;
            float k = 1f - Mathf.Exp(-turnSharpness * dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), k);
        }

        void UpdateAttack(float now)
        {
            // Golpe em andamento: aplica o dano no "frame de impacto" se o alvo ainda estiver ao alcance.
            if (pendingAttackAt > 0f && now >= pendingAttackAt)
            {
                pendingAttackAt = -1f;
                if (pendingAttackTarget != null && pendingAttackTarget.IsAlive)
                {
                    bool isPlayer = pendingAttackTarget == targetDamageable;
                    Vector3 to = (Goal != null ? Goal.position : target.position) - transform.position;
                    to.y = 0f;
                    if (!isPlayer || to.sqrMagnitude <= attackRange * attackRange * 1.6f)
                        pendingAttackTarget.TakeDamage(attackDamage, transform.position + transform.forward * 0.6f + Vector3.up, to.normalized * 4f);
                }
                return;
            }

            if (now < nextAttack || now < stunUntil) return;

            Transform goal = Goal != null ? Goal : target;
            Vector3 toTarget = goal.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude <= attackRange * attackRange)
            {
                BeginAttack(now, goal == target ? targetDamageable : goal.GetComponentInParent<IDamageable>());
                return;
            }

            // Travado (velocidade ~0)? Procura barricada à frente e ataca.
            if (barricadeMask.value == 0 || agent.velocity.sqrMagnitude > 0.25f) return;
            Vector3 probe = transform.position + transform.forward * 0.6f + Vector3.up * 0.8f;
            int count = Physics.OverlapSphereNonAlloc(probe, 0.9f, OverlapBuffer, barricadeMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                IDamageable barricade = OverlapBuffer[i].GetComponentInParent<IDamageable>();
                if (barricade == null || !barricade.IsAlive) continue;
                BeginAttack(now, barricade);
                break;
            }
        }

        /// <summary>Lentidão externa (arame farpado): multiplica a velocidade até 'duration' segundos a partir de agora.</summary>
        public void ApplySlow(float factor, float duration)
        {
            slowFactor = Mathf.Min(slowUntil > Time.time ? slowFactor : 1f, factor);
            slowUntil = Mathf.Max(slowUntil, Time.time + duration);
        }

        /// <summary>Atordoa/prende o zumbi (armadilha de espinhos).</summary>
        public void Stun(float duration) => stunUntil = Mathf.Max(stunUntil, Time.time + duration);

        /// <summary>Usado por comportamentos (cuspidor): toca a animação de ataque sem golpe corpo a corpo.</summary>
        public void PlayAttackAnimation()
        {
            if (animator != null) animator.SetTrigger(AttackId);
        }

        void BeginAttack(float now, IDamageable victim)
        {
            pendingAttackTarget = victim;
            pendingAttackAt = now + attackWindup;
            nextAttack = now + attackCooldown;
            if (animator != null) animator.SetTrigger(AttackId);
        }

        void OnDamaged(float amount, Vector3 point, Vector3 direction)
        {
            if (dead) return;
            float now = Time.time;

            VFXManager.Blood(point, direction);
            SoundManager.PlayAt(SoundId.ZombieHit, point);
            if (lastPrecise)
            {
                if (lastZone == HitZone.Head) VFXManager.Play(VfxId.BloodBurst, point, Quaternion.LookRotation(direction.sqrMagnitude > 1e-4f ? direction : -transform.forward), 0.8f);
                else if (lastZone == HitZone.Leg) ApplySlow(legSlowFactor, legSlowDuration);
                GameEvents.RaiseEnemyHit(point, lastZone, !health.IsAlive);
                lastPrecise = false;
            }

            Vector3 push = direction;
            push.y = 0f;
            knockback = Vector3.ClampMagnitude(knockback + push, maxKnockback);
            stunUntil = Mathf.Max(stunUntil, now + hitStun);
            freezeUntil = now + hitFreeze;
            Flash(now);

            if (animator != null && now >= nextHitReaction)
            {
                nextHitReaction = now + hitReactionCooldown;
                animator.SetTrigger(HitId);
            }
        }

        void Flash(float now)
        {
            if (renderers == null) return;
            flashBlock.SetColor(BaseColorId, hitFlashColor);
            foreach (Renderer r in renderers) r.SetPropertyBlock(flashBlock);
            flashUntil = now + hitFlashDuration;
            flashing = true;
        }

        void ClearFlash()
        {
            flashing = false;
            if (renderers == null) return;
            foreach (Renderer r in renderers) r.SetPropertyBlock(null);
        }

        void OnDied()
        {
            dead = true;
            ClearFlash();
            pendingAttackAt = -1f;
            if (agent.isOnNavMesh) agent.ResetPath();
            agent.enabled = false;
            if (mainCollider != null) mainCollider.enabled = false;

            Vector3 point = health.LastHitPoint;
            Vector3 dir = health.LastHitDirection;
            if (point == Vector3.zero) point = transform.position + Vector3.up;

            GameEvents.RaiseZombieKilled(transform.position, scoreValue);
            killed?.Invoke(this);
            SoundManager.PlayAt(SoundId.ZombieDeath, transform.position);
            VFXManager.Blood(point, dir, burst: true);

            if (ragdoll != null)
            {
                ragdoll.SetActive(true);
                Vector3 flat = dir.sqrMagnitude > 0.0001f ? dir : -transform.forward;
                float strength = deathImpulse * (1f + flat.magnitude * 0.35f);
                ragdoll.AddImpulse(point, flat.normalized * strength + Vector3.up * strength * 0.35f);
            }
            expireCorpse = false;
            corpseNode = Corpses.AddLast(this);
            while (Corpses.Count > maxCorpses) { ZombieAI oldest = Corpses.First.Value; Corpses.RemoveFirst(); oldest.corpseNode = null; oldest.expireCorpse = true; }
            StartCoroutine(DespawnRoutine());
        }

        /// <summary>Some com o corpo (fila de corpos / reaproveitamento pelo pool).</summary>
        void RemoveCorpseNode()
        {
            if (corpseNode != null && corpseNode.List != null) Corpses.Remove(corpseNode);
            corpseNode = null;
        }

        bool AnyRendererVisible()
        {
            if (renderers == null) return false;
            foreach (Renderer r in renderers) if (r != null && r.isVisible) return true;
            return false;
        }

        IEnumerator DespawnRoutine()
        {
            // 1) ragdoll cai e assenta; depois congela na pose (fica no chão, sem custo de física)
            float t0 = Time.time;
            while (Time.time - t0 < ragdollSettleTime && !expireCorpse) yield return null;
            if (ragdoll != null) ragdoll.Freeze();

            // 2) o corpo permanece no cenário
            while (Time.time - t0 < corpseLifetime && !expireCorpse) yield return null;

            // 3) só some quando ninguém está olhando (até 30 s extras; depois afunda devagar)
            float waitHidden = Time.time + 30f;
            while (AnyRendererVisible() && Time.time < waitHidden) yield return null;
            if (AnyRendererVisible() && visualRoot != null)
            {
                Vector3 start = visualRoot.localPosition;
                for (float t = 0f; t < 1f; t += Time.deltaTime / sinkDuration)
                {
                    visualRoot.localPosition = start + Vector3.down * (t * 0.9f);
                    yield return null;
                }
            }

            RemoveCorpseNode();
            if (despawn != null) despawn(this);
            else gameObject.SetActive(false);
        }
    }
}
