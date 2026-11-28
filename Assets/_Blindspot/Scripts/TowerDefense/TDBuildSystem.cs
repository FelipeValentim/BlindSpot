using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Blindspot
{
    /// <summary>
    /// Construção e gerência das torres do modo Defesa (no player).
    /// B: modo construção — 1–6 escolhe a torre, fantasma verde/vermelho no ponto mirado com o anel de alcance,
    /// clique esquerdo constrói, botão direito/ESC sai. Fora dele: mirar numa torre e apertar E abre o painel de
    /// upgrade (cursor livre; E/ESC fecha). Enquanto constrói ou com o painel aberto, as armas não disparam.
    /// </summary>
    public class TDBuildSystem : MonoBehaviour
    {
        public static TDBuildSystem Instance { get; private set; }
        /// <summary>Construindo ou com painel aberto (o WeaponSystem não atira).</summary>
        public static bool Blocking => Instance != null && (Instance.BuildMode || Instance.SelectedTower != null);

        [SerializeField] TowerData[] towers = Array.Empty<TowerData>();
        [SerializeField] PlayerController controller;
        [SerializeField] LayerMask groundMask;
        [Tooltip("Cenário e outras torres: bloqueiam a construção.")]
        [SerializeField] LayerMask blockMask;
        [SerializeField] LayerMask towerMask;
        [SerializeField] Material ghostValid;
        [SerializeField] Material ghostInvalid;
        [SerializeField] Material rangeMaterial;
        [SerializeField] float maxBuildDistance = 40f;
        [SerializeField] float towerRadius = 0.85f;

        /// <summary>Seleção, modo, torre selecionada ou alvo do cursor mudaram (HUD).</summary>
        public event Action Changed;

        public TowerData[] Towers => towers;
        public bool BuildMode { get; private set; }
        public int Selected { get; private set; }
        public Tower SelectedTower { get; private set; }
        public Tower HoverTower { get; private set; }
        public bool GhostValid { get; private set; }
        public string InvalidReason { get; private set; } = "";

        GameObject ghost;
        int ghostIndex = -1;
        Vector3 ghostPos;
        LineRenderer ring;
        Camera cam;

        void Awake()
        {
            Instance = this;
            if (controller == null) controller = GetComponent<PlayerController>();
            var go = new GameObject("[TD Range]");
            ring = go.AddComponent<LineRenderer>();
            ring.useWorldSpace = true;
            ring.loop = true;
            ring.positionCount = 64;
            ring.widthMultiplier = 0.09f;
            ring.sharedMaterial = rangeMaterial;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.enabled = false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            GameManager.CursorFree = false;
        }

        void Update()
        {
            if (cam == null) cam = Camera.main;
            bool active = GameManager.IsGameplayActive && TDGameManager.Instance != null && !TDGameManager.Instance.Finished;
            if (!active)
            {
                if (BuildMode) SetBuildMode(false);
                if (SelectedTower != null) CloseTower();
                ring.enabled = false;
                return;
            }
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (SelectedTower != null)
            {
                if (kb != null && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.bKey.wasPressedThisFrame)) CloseTower();
                else ShowRing(SelectedTower.transform.position, SelectedTower.Stats.range, new Color(1f, 1f, 1f, 0.8f));
                return;
            }

            if (kb != null && kb.bKey.wasPressedThisFrame) SetBuildMode(!BuildMode);
            if (BuildMode)
            {
                if (kb != null)
                {
                    Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8 };
                    for (int i = 0; i < keys.Length && i < towers.Length; i++)
                        if (kb[keys[i]].wasPressedThisFrame) Select(i);
                    if (kb.escapeKey.wasPressedThisFrame) { SetBuildMode(false); return; }
                }
                if (mouse != null)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (scroll > 0.1f) Select((Selected + 1) % towers.Length);
                    else if (scroll < -0.1f) Select((Selected - 1 + towers.Length) % towers.Length);
                    if (mouse.rightButton.wasPressedThisFrame) { SetBuildMode(false); return; }
                }
                UpdateGhost();
                if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked) TryPlace();
                return;
            }

            UpdateHover();
            if (HoverTower != null) ShowRing(HoverTower.transform.position, HoverTower.Stats.range, new Color(1f, 1f, 1f, 0.35f));
            else ring.enabled = false;
            if (kb != null && kb.eKey.wasPressedThisFrame && HoverTower != null) OpenTower(HoverTower);
        }

        // ------------------------------------------------------------------------------- construção

        void SetBuildMode(bool on)
        {
            if (BuildMode == on) return;
            BuildMode = on;
            if (!on) { DestroyGhost(); ring.enabled = false; }
            GameEvents.RaiseBuildModeChanged(on);
            Changed?.Invoke();
        }

        public void Select(int i)
        {
            if (i < 0 || i >= towers.Length) return;
            Selected = i;
            if (!BuildMode) SetBuildMode(true);
            DestroyGhost();
            Changed?.Invoke();
        }

        void UpdateGhost()
        {
            TowerData d = towers[Selected];
            if (d == null || d.prefab == null || cam == null) return;
            if (ghost == null || ghostIndex != Selected) BuildGhost(d);

            bool hitGround = Physics.Raycast(cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)), out RaycastHit hit, 120f, groundMask, QueryTriggerInteraction.Ignore);
            string reason = "";
            if (!hitGround) reason = "MIRE NO CHÃO";
            else
            {
                ghostPos = hit.point;
                Vector3 flat = ghostPos - transform.position; flat.y = 0f;
                if (flat.magnitude > maxBuildDistance) reason = "LONGE DEMAIS";
                else if (flat.magnitude < 1.4f) reason = "MUITO PERTO DE VOCÊ";
                else if (hit.normal.y < 0.8f) reason = "TERRENO INCLINADO";
                else if (TDGameManager.Instance.Path.DistanceTo(ghostPos) < TDGameManager.Instance.Path.HalfWidth + towerRadius) reason = "EM CIMA DA TRILHA";
                else if (Physics.CheckCapsule(ghostPos + Vector3.up * (towerRadius + 0.2f), ghostPos + Vector3.up * 2f, towerRadius, blockMask, QueryTriggerInteraction.Ignore)) reason = "ESPAÇO OCUPADO";
                else if (TDGameManager.Instance.Money < d.cost) reason = "DINHEIRO INSUFICIENTE";
            }
            bool valid = reason.Length == 0;
            if (valid != GhostValid || reason != InvalidReason) { GhostValid = valid; InvalidReason = reason; Changed?.Invoke(); }

            ghost.SetActive(hitGround);
            ghost.transform.SetPositionAndRotation(ghostPos, Quaternion.Euler(0f, cam.transform.eulerAngles.y + 180f, 0f));
            Material m = valid ? ghostValid : ghostInvalid;
            foreach (Renderer r in ghost.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                if (mats.Length > 0 && mats[0] == m) continue;
                for (int k = 0; k < mats.Length; k++) mats[k] = m;
                r.sharedMaterials = mats;
            }
            if (hitGround) ShowRing(ghostPos, d.baseStats.range, valid ? new Color(0.4f, 1f, 0.5f, 0.85f) : new Color(1f, 0.3f, 0.25f, 0.85f));
            else ring.enabled = false;
        }

        void TryPlace()
        {
            TowerData d = towers[Selected];
            if (!GhostValid || d == null || !TDGameManager.Instance.TrySpend(d.cost))
            {
                SoundManager.Play(SoundId.EmptyClick);
                return;
            }
            GameObject go = Instantiate(d.prefab, ghostPos, ghost.transform.rotation);
            go.GetComponent<Tower>().Init(d, d.cost);
            Physics.SyncTransforms();
            VFXManager.Play(VfxId.ImpactDust, ghostPos + Vector3.up * 0.2f, Quaternion.LookRotation(Vector3.up), 2f);
            SoundManager.PlayAt(SoundId.BarricadePlace, ghostPos);
            Changed?.Invoke();
        }

        /// <summary>Fantasma: só as malhas do prefab (sem scripts/colisores), com material translúcido.</summary>
        void BuildGhost(TowerData d)
        {
            DestroyGhost();
            var holder = new GameObject("[GhostHolder]");
            holder.SetActive(false);
            ghost = Instantiate(d.prefab, holder.transform);
            foreach (Component c in ghost.GetComponentsInChildren<Component>(true))
            {
                if (c is Transform || c is MeshFilter || c is MeshRenderer) continue;
                DestroyImmediate(c);
            }
            foreach (Renderer r in ghost.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            ghost.transform.SetParent(null, false);
            ghost.name = "[Ghost] " + d.displayName;
            Destroy(holder);
            ghost.SetActive(true);
            ghostIndex = Selected;
        }

        void DestroyGhost()
        {
            if (ghost != null) Destroy(ghost);
            ghost = null;
            ghostIndex = -1;
        }

        // ------------------------------------------------------------------------------- torre existente

        void UpdateHover()
        {
            Tower hover = null;
            if (cam != null && Physics.Raycast(cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)), out RaycastHit hit, maxBuildDistance + 10f, towerMask, QueryTriggerInteraction.Ignore))
                hover = hit.collider.GetComponentInParent<Tower>();
            if (hover != HoverTower) { HoverTower = hover; Changed?.Invoke(); }
        }

        public void OpenTower(Tower t)
        {
            SelectedTower = t;
            GameManager.CursorFree = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Changed?.Invoke();
        }

        public void CloseTower()
        {
            SelectedTower = null;
            GameManager.CursorFree = false;
            if (GameManager.IsGameplayActive) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            ring.enabled = false;
            Changed?.Invoke();
        }

        /// <summary>Compra o próximo nível do caminho (respeitando a regra de caminhos e o dinheiro).</summary>
        public bool BuyUpgrade(int path)
        {
            Tower t = SelectedTower;
            if (t == null || t.IsPathLocked(path)) return false;
            UpgradeTier next = t.NextTier(path);
            if (next == null || !TDGameManager.Instance.TrySpend(next.cost)) { SoundManager.Play(SoundId.EmptyClick); return false; }
            t.ApplyUpgrade(path);
            Changed?.Invoke();
            return true;
        }

        public void SellSelected()
        {
            Tower t = SelectedTower;
            if (t == null) return;
            TDGameManager.Instance.Refund(t.SellValue(TDGameManager.Instance.SellRatio));
            VFXManager.Play(VfxId.ImpactDust, t.transform.position + Vector3.up * 0.4f, Quaternion.LookRotation(Vector3.up), 2.2f);
            SoundManager.PlayAt(SoundId.BarricadePlace, t.transform.position);
            Destroy(t.gameObject);
            CloseTower();
        }

        public void CycleTargetMode()
        {
            if (SelectedTower == null) return;
            SelectedTower.Mode = (TargetMode)(((int)SelectedTower.Mode + 1) % 4);
            Changed?.Invoke();
        }

        void ShowRing(Vector3 center, float radius, Color color)
        {
            ring.enabled = true;
            ring.startColor = ring.endColor = color;
            for (int i = 0; i < ring.positionCount; i++)
            {
                float a = i / (float)ring.positionCount * Mathf.PI * 2f;
                Vector3 p = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                // acompanha o relevo (senão some dentro dos morros)
                p.y = Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out RaycastHit h, 20f, groundMask, QueryTriggerInteraction.Ignore) ? h.point.y + 0.15f : center.y + 0.25f;
                ring.SetPosition(i, p);
            }
        }
    }
}
