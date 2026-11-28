using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Pool;

namespace Blindspot
{
    /// <summary>
    /// Inventário de armas, disparo com pooling de projéteis, recarga, troca (1/2/3/4 ou scroll)
    /// e desbloqueio por killstreak. A mira vem de um IAimProvider (PlayerController).
    /// Cada disparo publica GameEvents.WeaponFired (CameraJuice: shake/recuo) e gera o muzzle flash.
    /// </summary>
    public class WeaponSystem : MonoBehaviour
    {
        [SerializeField] WeaponData[] loadout;
        [SerializeField] Transform weaponSocket;
        [SerializeField] Projectile projectilePrefab;
        [SerializeField] LayerMask hitMask = ~0;
        [Tooltip("Componente que implementa IAimProvider (normalmente o PlayerController).")]
        [SerializeField] MonoBehaviour aimProvider;
        [Tooltip("Multiplicador de dispersão ao atirar para trás pelo retrovisor.")]
        [SerializeField, Min(1f)] float blindFireSpreadMultiplier = 1.75f;
        [SerializeField] float scrollThreshold = 0.1f;
        [Tooltip("Troca automaticamente para a arma recém-desbloqueada.")]
        [SerializeField] bool autoEquipOnUnlock = true;
        [Tooltip("Modo teste: todas as armas liberadas desde o início (ignora o killstreak).")]
        [SerializeField] bool unlockAllForTesting = true;

        class Slot
        {
            public WeaponData data;
            public bool unlocked;
            public int ammo;
            public GameObject model;
            public Transform muzzle;
            public Transform port;          // janela de ejeção (empty "Port" do modelo)
        }

        // som da cápsula batendo no chão, ~0,7 s depois do tiro (fila fixa, sem alocação)
        const int ShellSoundSlots = 16;
        readonly float[] shellSoundAt = new float[ShellSoundSlots];
        readonly Vector3[] shellSoundPos = new Vector3[ShellSoundSlots];
        readonly bool[] shellSoundHull = new bool[ShellSoundSlots];
        int shellSoundCount;
        CharacterController body;

        Slot[] slots;
        int current = -1;
        float nextFireTime;
        bool reloading;
        float reloadDoneAt, reloadDuration;
        int reloadRounds;
        IAimProvider aim;
        ObjectPool<Projectile> pool;
        Transform poolRoot;

        public int SlotCount => slots != null ? slots.Length : 0;
        public int CurrentIndex => current;
        public WeaponData Current => current >= 0 ? slots[current].data : null;
        public Transform CurrentModel => current >= 0 && slots[current].model != null ? slots[current].model.transform : null;
        public bool IsReloading => reloading;
        /// <summary>0..1 ao longo da recarga atual (usado pela coreografia do PlayerWeaponRig).</summary>
        public float ReloadProgress => reloading ? Mathf.Clamp01(1f - (reloadDoneAt - Time.time) / Mathf.Max(0.01f, reloadDuration)) : 0f;
        /// <summary>Cartuchos que faltavam ao começar a recarga (shotgun: quantos são inseridos).</summary>
        public int ReloadRounds => reloadRounds;
        public WeaponData GetData(int index) => slots[index].data;
        public bool IsUnlocked(int index) => slots[index].unlocked;

        void Awake()
        {
            aim = aimProvider as IAimProvider;
            if (aim == null) aim = GetComponent<IAimProvider>();
            body = GetComponent<CharacterController>();

            poolRoot = new GameObject("[Projectiles]").transform;
            pool = new ObjectPool<Projectile>(
                CreateProjectile,
                actionOnGet: null,
                actionOnRelease: p => p.gameObject.SetActive(false),
                actionOnDestroy: p => { if (p != null) Destroy(p.gameObject); },
                collectionCheck: false, defaultCapacity: 64, maxSize: 512);

            slots = new Slot[loadout != null ? loadout.Length : 0];
            for (int i = 0; i < slots.Length; i++)
                slots[i] = CreateSlot(loadout[i]);
        }

        Slot CreateSlot(WeaponData data)
        {
            var slot = new Slot { data = data, unlocked = unlockAllForTesting || GameSession.FreeMode || data.unlockAtStreak <= 0, ammo = data.magazineSize };
            Transform parent = weaponSocket != null ? weaponSocket : transform;

            if (data.modelPrefab != null)
            {
                slot.model = Instantiate(data.modelPrefab, parent);
                slot.model.transform.localPosition = Vector3.zero;
                slot.model.transform.localRotation = Quaternion.Euler(data.modelLocalEuler);
                // Pivô = palma da mão direita: o Grip_R do modelo fica na origem do soquete (holdOffset fica intuitivo).
                Transform grip = FindDeep(slot.model.transform, "Grip_R");
                if (grip != null)
                    slot.model.transform.localPosition = -(slot.model.transform.localRotation * slot.model.transform.InverseTransformPoint(grip.position));
                SetLayerRecursively(slot.model.transform, parent.gameObject.layer);
                slot.muzzle = FindDeep(slot.model.transform, "Muzzle") ?? slot.model.transform;
                slot.port = FindDeep(slot.model.transform, "Port") ?? slot.muzzle;
                slot.model.SetActive(false);
            }
            else slot.muzzle = slot.port = parent;
            return slot;
        }

        Projectile CreateProjectile()
        {
            Projectile p = Instantiate(projectilePrefab, poolRoot);
            p.gameObject.SetActive(false);
            return p;
        }

        void OnEnable() => GameEvents.StreakChanged += OnStreakChanged;
        void OnDisable() => GameEvents.StreakChanged -= OnStreakChanged;

        void OnDestroy()
        {
            pool?.Clear();
            if (poolRoot != null) Destroy(poolRoot.gameObject);
        }

        void Start()
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].unlocked) { Equip(i); break; }
        }

        void Update()
        {
            if (shellSoundCount > 0) PlayDueShellSounds();
            if (!GameManager.IsGameplayActive || current < 0) return;
            if (PlacementSystem.BuildModeActive || TDBuildSystem.Blocking) return;      // construindo (ou painel de torre aberto): números/roda/clique são do modo construção

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) TryEquip(0);
                if (kb.digit2Key.wasPressedThisFrame) TryEquip(1);
                if (kb.digit3Key.wasPressedThisFrame) TryEquip(2);
                if (kb.digit4Key.wasPressedThisFrame) TryEquip(3);
                if (kb.digit5Key.wasPressedThisFrame) TryEquip(4);       // metralhadora "Martelo"
                if (kb.rKey.wasPressedThisFrame) StartReload();
            }

            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > scrollThreshold) Cycle(1);
                else if (scroll < -scrollThreshold) Cycle(-1);
            }

            if (reloading && Time.time >= reloadDoneAt) FinishReload();

            if (mouse == null || Cursor.lockState != CursorLockMode.Locked) return;

            Slot slot = slots[current];
            bool trigger = slot.data.fireMode == FireMode.FullAuto
                ? mouse.leftButton.isPressed
                : mouse.leftButton.wasPressedThisFrame;

            if (!trigger || reloading || Time.time < nextFireTime) return;

            if (!slot.data.infiniteAmmo && slot.ammo <= 0)
            {
                SoundManager.Play(SoundId.EmptyClick);
                nextFireTime = Time.time + 0.25f;
                StartReload();
                return;
            }

            Fire(slot);
        }

        void Fire(Slot slot)
        {
            WeaponData d = slot.data;
            nextFireTime = Time.time + 1f / Mathf.Max(0.01f, d.fireRate);

            bool behind = aim != null && aim.IsAimingBehind && aim.RearFirePoint != null;
            Vector3 origin = behind ? aim.RearFirePoint.position : slot.muzzle.position;
            Vector3 target = aim != null ? aim.AimPoint : origin + transform.forward * 50f;

            Vector3 dir = target - origin;
            if (dir.sqrMagnitude < 0.25f) dir = behind ? -transform.forward : transform.forward;
            dir.Normalize();

            Quaternion baseRotation = Quaternion.LookRotation(dir);
            float spread = d.spreadAngle * (behind ? blindFireSpreadMultiplier : 1f) * (aim != null ? aim.SpreadMultiplier : 1f);
            int pellets = Mathf.Max(1, d.pelletsPerShot);

            for (int i = 0; i < pellets; i++)
            {
                float yawOffset, pitchOffset;
                if (pellets > 1)
                {
                    // Leque horizontal uniforme (estilo Boxhead) + leve aleatoriedade.
                    float t = i / (float)(pellets - 1);
                    yawOffset = Mathf.Lerp(-spread, spread, t) + Random.Range(-1f, 1f) * spread * 0.15f;
                    pitchOffset = Random.Range(-1f, 1f) * spread * 0.2f;
                }
                else
                {
                    yawOffset = Random.Range(-spread, spread);
                    pitchOffset = Random.Range(-spread, spread) * 0.6f;
                }

                Vector3 pelletDir = baseRotation * Quaternion.Euler(pitchOffset, yawOffset, 0f) * Vector3.forward;
                pool.Get().Launch(origin, pelletDir, d.projectileSpeed, d.damage, d.projectileLifetime, hitMask, d.knockback, pool.Release);
            }

            // Muzzle flash preso ao cano (no tiro às cegas, nas costas do player).
            Transform flashAnchor = behind ? aim.RearFirePoint : slot.muzzle;
            Quaternion flashRot = behind ? Quaternion.LookRotation(dir) : slot.muzzle.rotation;
            VFXManager.Play(VfxId.MuzzleFlash, flashAnchor.position, flashRot, d.muzzleFlashScale, flashAnchor);
            if (!behind && d.shellKind != ShellKind.None) EjectShell(slot, dir);

            if (!d.infiniteAmmo) slot.ammo--;
            SoundManager.PlayAt(d.shootSound, origin);
            aim?.AddRecoil(d.recoil);
            aim?.NotifyFired();
            GameEvents.RaiseWeaponFired(d, slot.model != null ? slot.model.transform : null, origin);
            RaiseAmmo();

            if (!d.infiniteAmmo && slot.ammo <= 0) StartReload();
        }

        /// <summary>Cápsula para a direita e para cima (herda a velocidade do jogador) + agenda o tilintar no chão.</summary>
        void EjectShell(Slot slot, Vector3 dir)
        {
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 carry = body != null ? Vector3.ProjectOnPlane(body.velocity, Vector3.up) : Vector3.zero;
            Vector3 v = right * Random.Range(1.5f, 2.3f) + Vector3.up * Random.Range(1.3f, 2.0f) - dir * Random.Range(0f, 0.5f) + carry;
            Vector3 port = slot.port.position;
            VFXManager.EjectShell(slot.data.shellKind, port, v);

            if (shellSoundCount >= ShellSoundSlots) return;
            int i = shellSoundCount++;
            shellSoundAt[i] = Time.time + Random.Range(0.6f, 0.8f);
            Vector3 land = port + right * 1.1f + carry * 0.7f;
            land.y = transform.position.y;
            shellSoundPos[i] = land;
            shellSoundHull[i] = slot.data.shellKind == ShellKind.ShotgunHull;
        }

        void PlayDueShellSounds()
        {
            for (int i = shellSoundCount - 1; i >= 0; i--)
            {
                if (Time.time < shellSoundAt[i]) continue;
                SoundManager.PlayAt(shellSoundHull[i] ? SoundId.ShellDropShotgun : SoundId.ShellDrop, shellSoundPos[i]);
                int last = --shellSoundCount;                    // remove trocando com o último
                shellSoundAt[i] = shellSoundAt[last]; shellSoundPos[i] = shellSoundPos[last]; shellSoundHull[i] = shellSoundHull[last];
            }
        }

        void StartReload()
        {
            if (current < 0 || reloading) return;
            Slot slot = slots[current];
            if (slot.data.infiniteAmmo || slot.ammo >= slot.data.magazineSize) return;

            reloading = true;
            reloadRounds = slot.data.magazineSize - slot.ammo;
            reloadDuration = slot.data.reloadStyle == ReloadStyle.Shells
                ? 0.45f + slot.data.reloadTime * reloadRounds
                : slot.data.reloadTime;
            reloadDoneAt = Time.time + reloadDuration;
            // Os sons (pente saindo/entrando, ferrolho, cartuchos) saem sincronizados da coreografia do PlayerWeaponRig.
            RaiseAmmo();
        }

        void FinishReload()
        {
            reloading = false;
            slots[current].ammo = slots[current].data.magazineSize;
            RaiseAmmo();
        }

        public bool TryEquip(int index)
        {
            if (index < 0 || index >= slots.Length || !slots[index].unlocked || index == current) return false;
            Equip(index);
            return true;
        }

        void Equip(int index)
        {
            if (current >= 0 && slots[current].model != null) slots[current].model.SetActive(false);
            reloading = false;
            current = index;
            if (slots[index].model != null) slots[index].model.SetActive(true);
            nextFireTime = Time.time + 0.15f;
            GameEvents.RaiseWeaponChanged(slots[index].data, index);
            RaiseAmmo();
        }

        void Cycle(int direction)
        {
            int n = slots.Length;
            for (int k = 1; k <= n; k++)
            {
                int i = ((current + direction * k) % n + n) % n;
                if (slots[i].unlocked) { TryEquip(i); return; }
            }
        }

        void OnStreakChanged(int streak, int multiplier)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].unlocked || streak < slots[i].data.unlockAtStreak) continue;
                slots[i].unlocked = true;
                GameEvents.RaiseWeaponUnlocked(slots[i].data, i);
                SoundManager.Play(SoundId.WeaponUnlock);
                if (autoEquipOnUnlock) Equip(i);
            }
        }

        void RaiseAmmo()
        {
            if (current < 0) return;
            Slot s = slots[current];
            GameEvents.RaiseAmmoChanged(s.ammo, s.data.magazineSize, s.data.infiniteAmmo, reloading);
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        static void SetLayerRecursively(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursively(t.GetChild(i), layer);
        }
    }
}
