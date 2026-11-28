using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace Blindspot
{
    /// <summary>
    /// Modo construção (tecla B): escolhe um dos itens liberados (1–0 ou roda do mouse), mostra um "fantasma"
    /// verde/vermelho no ponto mirado e coloca com o clique esquerdo. E gira 45°; B ou botão direito saem.
    /// Itens são liberados pelas ondas (PlaceableData.unlockWave) e têm limite no mapa + cooldown.
    /// Modo LIVRE (GameSession.FreeMode): tudo liberado, sem limite/espera, e uma 2ª página com os zumbis
    /// (tecla Z abre direto; TAB troca de página) — o zumbi colocado vem do pool do WaveSpawner e já caça o jogador.
    /// Enquanto construindo, o WeaponSystem não atira nem troca de arma.
    /// </summary>
    public class PlacementSystem : MonoBehaviour
    {
        public static PlacementSystem Instance { get; private set; }
        public static bool BuildModeActive => Instance != null && Instance.buildMode;

        [SerializeField] PlaceableData[] items = Array.Empty<PlaceableData>();
        [Tooltip("Página de zumbis (só no modo livre): PlaceableData com zombieVariant ≥ 0.")]
        [SerializeField] PlaceableData[] zombieItems = Array.Empty<PlaceableData>();
        [SerializeField] PlayerController controller;
        [SerializeField] float maxRange = 7f;
        [SerializeField] float minRange = 1.3f;
        [SerializeField] LayerMask blockingMask;
        [Tooltip("Camadas que bloqueiam até armadilhas rasteiras (estruturas/cenário).")]
        [SerializeField] LayerMask flatBlockingMask;
        [SerializeField] Material ghostValid;
        [SerializeField] Material ghostInvalid;
        [Tooltip("Libera todos os itens desde a onda 1 (testes).")]
        [SerializeField] bool unlockAllForTesting;
        [Tooltip("Modo livre: espera mínima entre duas colocações (s).")]
        [SerializeField] float freeModeCooldown = 0.15f;

        /// <summary>Qualquer mudança (seleção, contagem, desbloqueio, modo) — para a UI.</summary>
        public event Action Changed;

        /// <summary>Itens da página atual (0 = construções, 1 = zumbis).</summary>
        public IReadOnlyList<PlaceableData> Items => Cur;
        public int Selected { get; private set; }
        public bool IsBuilding => buildMode;
        public int HighestWave { get; private set; }
        public bool IsZombiePage => page == 1;
        public bool FreeMode => GameSession.FreeMode;

        PlaceableData[] Cur => page == 1 ? zombieItems : items;

        readonly List<PlacedObject>[] active = new List<PlacedObject>[10];
        float[] nextPlace;
        bool buildMode, valid;
        int page;
        GameObject ghost;
        PlaceableData ghostData;
        float yawOffset;
        Vector3 ghostPos;
        Quaternion ghostRot;

        void Awake()
        {
            Instance = this;
            nextPlace = new float[Mathf.Max(items.Length, zombieItems.Length, 10)];
            for (int i = 0; i < active.Length; i++) active[i] = new List<PlacedObject>();
            if (controller == null) controller = GetComponent<PlayerController>();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnEnable() => GameEvents.WaveStarted += OnWaveStarted;
        void OnDisable() => GameEvents.WaveStarted -= OnWaveStarted;

        void Start()
        {
            HighestWave = unlockAllForTesting || FreeMode ? 999 : 1;
            Changed?.Invoke();
        }

        void OnWaveStarted(int wave, int count)
        {
            int before = HighestWave;
            HighestWave = Mathf.Max(HighestWave, wave);
            foreach (PlaceableData d in items)
                if (d != null && d.unlockWave > before && d.unlockWave <= HighestWave && d.unlockWave > 1)
                {
                    GameEvents.RaisePlaceableUnlocked(d);
                    SoundManager.Play(SoundId.WeaponUnlock);
                }
            Changed?.Invoke();
        }

        public bool IsUnlocked(int i) => i >= 0 && i < Cur.Length && Cur[i] != null && (page == 1 ? FreeMode : Cur[i].unlockWave <= HighestWave);
        public int ActiveCount(int i) => page == 0 && i >= 0 && i < active.Length ? active[i].Count : 0;
        public float CooldownLeft(int i) => i >= 0 && i < nextPlace.Length ? Mathf.Max(0f, nextPlace[i] - Time.time) : 0f;
        /// <summary>Limite no mapa (modo livre: sem limite prático).</summary>
        public int MaxActive(int i) => FreeMode ? 99 : i >= 0 && i < Cur.Length && Cur[i] != null ? Cur[i].maxActive : 0;

        void Update()
        {
            if (!GameManager.IsGameplayActive) { if (buildMode) SetBuildMode(false); return; }
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.bKey.wasPressedThisFrame) Toggle(0);
            if (kb != null && FreeMode && zombieItems.Length > 0 && kb.zKey.wasPressedThisFrame) Toggle(1);
            if (!buildMode) return;

            if (kb != null)
            {
                Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0 };
                for (int i = 0; i < keys.Length && i < Cur.Length; i++)
                    if (kb[keys[i]].wasPressedThisFrame) Select(i);
                if (kb.eKey.wasPressedThisFrame) yawOffset += 45f;
                if (kb.tabKey.wasPressedThisFrame && FreeMode && zombieItems.Length > 0) SetPage(1 - page);
                if (kb.escapeKey.wasPressedThisFrame) SetBuildMode(false);
            }
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.1f) Cycle(1); else if (scroll < -0.1f) Cycle(-1);
                if (mouse.rightButton.wasPressedThisFrame) { SetBuildMode(false); return; }
            }

            UpdateGhost();
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked) TryPlace();
        }

        /// <summary>B (página 0) / Z (página 1): abre nessa página; se já está nela, fecha; se está na outra, troca.</summary>
        void Toggle(int wantPage)
        {
            if (buildMode && page == wantPage) { SetBuildMode(false); return; }
            SetPage(wantPage);
            SetBuildMode(true);
        }

        void SetPage(int p)
        {
            if (page == p) return;
            page = p;
            Selected = 0;
            DestroyGhost();
            if (!IsUnlocked(Selected)) Cycle(1);
            Changed?.Invoke();
        }

        void SetBuildMode(bool on)
        {
            if (buildMode == on) return;
            buildMode = on;
            if (on && !IsUnlocked(Selected)) Select(0);
            if (!on) DestroyGhost();
            GameEvents.RaiseBuildModeChanged(on);
            Changed?.Invoke();
        }

        void Select(int i)
        {
            if (i < 0 || i >= Cur.Length) return;
            Selected = i;
            DestroyGhost();
            Changed?.Invoke();
        }

        void Cycle(int dir)
        {
            int n = Cur.Length;
            for (int k = 1; k <= n; k++)
            {
                int i = ((Selected + dir * k) % n + n) % n;
                if (IsUnlocked(i)) { Select(i); return; }
            }
        }

        void UpdateGhost()
        {
            if (Selected >= Cur.Length) return;
            PlaceableData d = Cur[Selected];
            if (d == null || d.prefab == null) return;
            if (ghost == null || ghostData != d) BuildGhost(d);

            // ponto mirado, limitado ao alcance de construção e projetado na NavMesh
            Vector3 origin = transform.position;
            Vector3 aim = controller != null ? controller.AimPoint : origin + transform.forward * 3f;
            Vector3 flat = Vector3.ProjectOnPlane(aim - origin, Vector3.up);
            float range = d.placeRange > 0f ? d.placeRange : maxRange;
            float dist = Mathf.Clamp(flat.magnitude, minRange, range);
            Vector3 dir = flat.sqrMagnitude > 0.01f ? flat.normalized : transform.forward;
            Vector3 want = origin + dir * dist;
            // zumbi: no chão sob o ponto mirado (a mira pode estar numa árvore/parede/céu) — raio de cima para baixo
            if (d.zombieVariant >= 0 && Physics.Raycast(new Vector3(want.x, Mathf.Max(origin.y, aim.y) + 6f, want.z), Vector3.down,
                    out RaycastHit ground, 40f, flatBlockingMask, QueryTriggerInteraction.Ignore))
                want = ground.point;

            valid = NavMesh.SamplePosition(want, out NavMeshHit hit, d.zombieVariant >= 0 ? 2.5f : 1.2f, NavMesh.AllAreas);
            ghostPos = valid ? hit.position : want;
            // zumbi nasce olhando para o jogador; construções seguem a direção da mira
            ghostRot = d.zombieVariant >= 0
                ? Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? -dir : Vector3.forward) * Quaternion.Euler(0f, yawOffset, 0f)
                : Quaternion.LookRotation(dir) * Quaternion.Euler(0f, yawOffset, 0f);
            if (valid)
            {
                LayerMask mask = d.flat ? flatBlockingMask : blockingMask;
                valid = !Physics.CheckBox(ghostPos + Vector3.up * (d.footprint.y + 0.05f), d.footprint, ghostRot, mask, QueryTriggerInteraction.Ignore);
            }
            valid &= IsUnlocked(Selected) && ActiveCount(Selected) < MaxActive(Selected) && Time.time >= nextPlace[Selected];

            ghost.transform.SetPositionAndRotation(ghostPos, ghostRot);
            Material m = valid ? ghostValid : ghostInvalid;
            foreach (Renderer r in ghost.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                if (mats.Length > 0 && mats[0] == m) continue;
                for (int k = 0; k < mats.Length; k++) mats[k] = m;
                r.sharedMaterials = mats;
            }
        }

        void TryPlace()
        {
            PlaceableData d = Selected < Cur.Length ? Cur[Selected] : null;
            if (!valid || d == null || d.prefab == null)
            {
                SoundManager.Play(SoundId.EmptyClick);
                return;
            }
            float cooldown = FreeMode ? freeModeCooldown : d.cooldown;
            if (d.zombieVariant >= 0)
            {
                if (WaveSpawner.Instance == null || !WaveSpawner.Instance.SpawnAt(d.zombieVariant, ghostPos, ghostRot))
                {
                    SoundManager.Play(SoundId.EmptyClick);
                    return;
                }
                nextPlace[Selected] = Time.time + cooldown;
                SoundManager.PlayAt(d.placeSound, ghostPos);
                Changed?.Invoke();
                return;
            }
            GameObject go = Instantiate(d.prefab, ghostPos, ghostRot);
            var placed = go.AddComponent<PlacedObject>();
            placed.Owner = this;
            placed.Index = Selected;
            active[Selected].Add(placed);
            nextPlace[Selected] = Time.time + cooldown;
            SoundManager.PlayAt(d.placeSound, ghostPos);
            Changed?.Invoke();
        }

        public void Release(PlacedObject p)
        {
            if (p.Index >= 0 && p.Index < active.Length && active[p.Index].Remove(p)) Changed?.Invoke();
        }

        /// <summary>
        /// Fantasma: cópia só com malhas (sem scripts/colisores/física), com material translúcido verde/vermelho.
        /// A remoção vai em ordem de dependência (scripts → juntas → resto → Rigidbody), senão o zumbi (NavMeshAgent exigido
        /// pelo ZombieAI, juntas do ragdoll presas aos Rigidbodies) não deixa apagar.
        /// </summary>
        void BuildGhost(PlaceableData d)
        {
            DestroyGhost();
            var holder = new GameObject("[GhostHolder]");
            holder.SetActive(false);                                    // Awake dos scripts do prefab não roda
            ghost = Instantiate(d.prefab, holder.transform);
            foreach (MonoBehaviour c in ghost.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(c);
            foreach (Joint c in ghost.GetComponentsInChildren<Joint>(true)) DestroyImmediate(c);
            foreach (Component c in ghost.GetComponentsInChildren<Component>(true))
            {
                if (c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer || c is Rigidbody) continue;
                DestroyImmediate(c);
            }
            foreach (Rigidbody c in ghost.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(c);
            foreach (Renderer r in ghost.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            ghost.transform.SetParent(null, false);
            ghost.name = "[Ghost] " + d.displayName;
            Destroy(holder);
            ghost.SetActive(true);
            ghostData = d;
        }

        void DestroyGhost()
        {
            if (ghost != null) Destroy(ghost);
            ghost = null;
            ghostData = null;
        }
    }
}
