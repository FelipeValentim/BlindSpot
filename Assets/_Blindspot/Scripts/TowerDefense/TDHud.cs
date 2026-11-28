using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Blindspot
{
    /// <summary>
    /// HUD do modo Defesa (montado pelo builder): dinheiro/vidas/onda no topo, barra de torres (B), painel de upgrade
    /// estilo Bloons (3 caminhos, vender, prioridade de alvo), barras de vida sobre os inimigos feridos, barra de chefe
    /// e tela de fim (vitória / base caiu).
    /// </summary>
    public class TDHud : MonoBehaviour
    {
        [Header("Topo")]
        [SerializeField] Text moneyText;
        [SerializeField] Text livesText;
        [SerializeField] Text waveText;
        [SerializeField] Text statusText;

        [Header("Barra de torres")]
        [SerializeField] CanvasGroup towerBar;
        [SerializeField] Image[] slotFrames;
        [SerializeField] Image[] slotIcons;
        [SerializeField] Text[] slotCosts;
        [SerializeField] Text towerInfo;
        [SerializeField] Text buildHint;
        [SerializeField] Text prompt;

        [Header("Painel da torre")]
        [SerializeField] GameObject panel;
        [SerializeField] Text panelTitle;
        [SerializeField] Text panelStats;
        [SerializeField] Text[] pathNames;
        [Tooltip("4 por caminho (caminho × 4 + nível).")]
        [SerializeField] Image[] pathPips;
        [SerializeField] Text[] upgradeNames;
        [SerializeField] Text[] upgradeDescs;
        [SerializeField] Text[] upgradeCosts;
        [SerializeField] Button[] upgradeButtons;
        [SerializeField] Image[] upgradeBgs;
        [SerializeField] Button sellButton;
        [SerializeField] Text sellText;
        [SerializeField] Button targetButton;
        [SerializeField] Text targetText;
        [SerializeField] Button closeButton;
        [SerializeField] Color[] pathColors = { new Color(1f, 0.55f, 0.15f), new Color(0.3f, 0.8f, 1f), new Color(0.65f, 1f, 0.35f) };

        [Header("Barras de vida")]
        [SerializeField] RectTransform barRoot;
        [SerializeField] RectTransform barTemplate;
        [SerializeField] int barPool = 40;
        [SerializeField] float barMaxDistance = 45f;

        [Header("Chefe")]
        [SerializeField] GameObject bossBar;
        [SerializeField] Image bossFill;
        [SerializeField] Text bossName;

        [Header("Fim")]
        [SerializeField] GameObject endPanel;
        [SerializeField] Text endTitle;
        [SerializeField] Text endStats;
        [SerializeField] Button restartButton;
        [SerializeField] Button menuButton;

        static readonly string[] ModeNames = { "PRIMEIRO", "ÚLTIMO", "MAIS FORTE", "MAIS PERTO" };
        static readonly Color PipOff = new Color(1f, 1f, 1f, 0.15f);

        class Bar { public RectTransform rt; public Image fill; public GameObject go; }
        readonly List<Bar> bars = new List<Bar>();
        TDGameManager gm;
        TDBuildSystem build;
        Camera cam;

        void Start()
        {
            gm = TDGameManager.Instance;
            build = TDBuildSystem.Instance;
            if (gm != null) { gm.Changed += Refresh; gm.Ended += OnEnded; }
            if (build != null) build.Changed += Refresh;
            for (int i = 0; i < upgradeButtons.Length; i++)
            {
                int p = i;
                upgradeButtons[i].onClick.AddListener(() => { if (build != null) build.BuyUpgrade(p); });
            }
            if (sellButton != null) sellButton.onClick.AddListener(() => { if (build != null) build.SellSelected(); });
            if (targetButton != null) targetButton.onClick.AddListener(() => { if (build != null) build.CycleTargetMode(); });
            if (closeButton != null) closeButton.onClick.AddListener(() => { if (build != null) build.CloseTower(); });
            if (restartButton != null) restartButton.onClick.AddListener(() => GameManager.Instance?.Restart());
            if (menuButton != null) menuButton.onClick.AddListener(() => GameManager.Instance?.ReturnToMenu());
            if (endPanel != null) endPanel.SetActive(false);
            if (barTemplate != null)
            {
                barTemplate.gameObject.SetActive(false);
                for (int i = 0; i < barPool; i++)
                {
                    var rt = Instantiate(barTemplate, barRoot);
                    bars.Add(new Bar { rt = rt, go = rt.gameObject, fill = rt.Find("Fill").GetComponent<Image>() });
                }
            }
            if (build != null && slotIcons != null)
                for (int i = 0; i < slotIcons.Length && i < build.Towers.Length; i++)
                    if (build.Towers[i].icon != null) slotIcons[i].sprite = build.Towers[i].icon;
            Refresh();
        }

        void OnDestroy()
        {
            if (gm != null) { gm.Changed -= Refresh; gm.Ended -= OnEnded; }
            if (build != null) build.Changed -= Refresh;
        }

        static string Money(int v) => "$ " + v.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));

        void Refresh()
        {
            if (gm == null) return;
            moneyText.text = Money(gm.Money);
            livesText.text = "VIDAS " + gm.Lives;
            waveText.text = $"ONDA {Mathf.Max(gm.WaveNumber, gm.WaveRunning ? gm.WaveNumber : gm.WaveNumber)} / {gm.TotalWaves}";
            string next = gm.WaveRunning ? "ONDA EM ANDAMENTO" : gm.WaveNumber >= gm.TotalWaves ? "" : $"[G] INICIAR ONDA {gm.WaveNumber + 1}";
            statusText.text = $"{next}    [H] AUTO: {(gm.AutoStart ? "SIM" : "NÃO")}    [T] VELOCIDADE {(gm.FastForward ? "2×" : "1×")}";

            if (build == null) return;
            bool building = build.BuildMode;
            towerBar.alpha = building ? 1f : 0.55f;
            for (int i = 0; i < slotFrames.Length && i < build.Towers.Length; i++)
            {
                TowerData d = build.Towers[i];
                bool afford = gm.Money >= d.cost;
                slotFrames[i].color = building && i == build.Selected ? new Color(1f, 0.8f, 0.2f, 0.95f) : new Color(1f, 1f, 1f, 0.12f);
                slotCosts[i].text = "$" + d.cost;
                slotCosts[i].color = afford ? new Color(0.75f, 1f, 0.7f) : new Color(1f, 0.4f, 0.35f);
                slotIcons[i].color = afford ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            }
            if (building)
            {
                TowerData d = build.Towers[build.Selected];
                towerInfo.text = $"<b>{d.displayName.ToUpper()}</b>  —  {Money(d.cost)}\n{d.description}";
                buildHint.text = build.GhostValid ? "CLIQUE: CONSTRUIR    ·    1–6 / RODA: TROCAR    ·    B / BOTÃO DIREITO: SAIR" : build.InvalidReason;
                buildHint.color = build.GhostValid ? new Color(1f, 1f, 1f, 0.8f) : new Color(1f, 0.45f, 0.4f);
            }
            else
            {
                towerInfo.text = "";
                buildHint.text = "[B] CONSTRUIR TORRES";
                buildHint.color = new Color(1f, 1f, 1f, 0.6f);
            }
            Tower hover = build.HoverTower;
            prompt.text = !building && build.SelectedTower == null && hover != null
                ? $"[E]  {hover.Data.displayName.ToUpper()}  {hover.Tiers[0]}-{hover.Tiers[1]}-{hover.Tiers[2]}" : "";

            RefreshPanel();
        }

        void RefreshPanel()
        {
            Tower t = build.SelectedTower;
            panel.SetActive(t != null);
            if (t == null) return;
            TowerStats s = t.Stats;
            panelTitle.text = $"{t.Data.displayName.ToUpper()}   <color=#FFFFFF88>{t.Tiers[0]}-{t.Tiers[1]}-{t.Tiers[2]}</color>";
            panelStats.text =
                $"Dano {s.damage:0.#} ({s.damageType switch { TDDamageType.Explosive => "explosivo", TDDamageType.Fire => "fogo", TDDamageType.Energy => "energia", TDDamageType.Pierce => "perfurante", _ => "balas" }})" +
                $"   ·   {s.fireRate:0.##}/s   ·   alcance {s.range:0.#} m   ·   alvos {Mathf.Max(1, s.targets)}" +
                (s.splash > 0f ? $"   ·   área {s.splash:0.#} m" : "") +
                $"\nCamuflados: {(s.camoDetection ? "<color=#8F8>VÊ</color>" : "<color=#F88>NÃO VÊ</color>")}" +
                $"   ·   Blindados: {(s.armorPiercing || (s.damageType != TDDamageType.Bullet && s.damageType != TDDamageType.Pierce) ? "<color=#8F8>FERE</color>" : "<color=#F88>RICOCHETEIA</color>")}" +
                (s.burnDps > 0f ? $"   ·   queima {s.burnDps:0}/s" : "") +
                (s.slow > 0f && s.slow < 1f ? $"   ·   lentidão {Mathf.RoundToInt((1f - s.slow) * 100f)}%" : "") +
                (s.stunChance > 0f ? $"   ·   atordoa {Mathf.RoundToInt(s.stunChance * 100f)}%" : "") +
                $"\nDano causado: {t.DamageDealt:N0}";
            for (int p = 0; p < TowerData.Paths; p++)
            {
                pathNames[p].text = t.Data.paths[p].name.ToUpper();
                pathNames[p].color = pathColors[p];
                for (int k = 0; k < TowerData.MaxTier; k++)
                    pathPips[p * TowerData.MaxTier + k].color = k < t.Tiers[p] ? pathColors[p] : PipOff;
                UpgradeTier next = t.NextTier(p);
                bool locked = t.IsPathLocked(p);
                if (next == null)
                {
                    upgradeNames[p].text = "MÁXIMO";
                    upgradeDescs[p].text = "Caminho completo.";
                    upgradeCosts[p].text = "";
                }
                else
                {
                    upgradeNames[p].text = next.name.ToUpper();
                    upgradeDescs[p].text = locked ? "<color=#F99>Bloqueado: só 2 caminhos, e apenas um passa do nível 2.</color>" : next.description;
                    upgradeCosts[p].text = locked ? "" : Money(next.cost);
                }
                bool can = next != null && !locked && gm.Money >= next.cost;
                upgradeButtons[p].interactable = can;
                upgradeBgs[p].color = can ? new Color(pathColors[p].r * 0.45f, pathColors[p].g * 0.45f, pathColors[p].b * 0.45f, 0.95f) : new Color(0.12f, 0.12f, 0.13f, 0.9f);
                upgradeCosts[p].color = next != null && gm.Money >= next.cost ? new Color(0.75f, 1f, 0.7f) : new Color(1f, 0.45f, 0.4f);
            }
            sellText.text = "VENDER  " + Money(t.SellValue(gm.SellRatio));
            targetText.text = "ALVO: " + ModeNames[(int)t.Mode];
        }

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            UpdateBars();
            if (build != null && build.SelectedTower != null && Time.frameCount % 10 == 0) RefreshPanel();   // dano causado ao vivo
        }

        void UpdateBars()
        {
            int used = 0;
            TDEnemy boss = null;
            if (cam != null)
            {
                Vector3 camPos = cam.transform.position;
                foreach (TDEnemy e in TDEnemy.Active)
                {
                    if (e.IsBoss && (boss == null || e.Distance > boss.Distance)) boss = e;
                    if (used >= bars.Count || (e.Hp >= e.MaxHp && !e.IsBoss)) continue;
                    Vector3 world = e.transform.position + Vector3.up * (e.Height + 0.25f);
                    if ((world - camPos).sqrMagnitude > barMaxDistance * barMaxDistance) continue;
                    Vector3 sp = cam.WorldToScreenPoint(world);
                    if (sp.z <= 0f) continue;
                    Bar b = bars[used++];
                    if (!b.go.activeSelf) b.go.SetActive(true);
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(barRoot, sp, null, out Vector2 local);
                    b.rt.anchoredPosition = local;
                    b.rt.localScale = Vector3.one * (e.IsBoss ? 1.8f : 1f);
                    b.fill.fillAmount = e.Hp / Mathf.Max(1f, e.MaxHp);
                    b.fill.color = e.IsCamo ? new Color(0.7f, 0.7f, 0.75f) : e.IsFortified ? new Color(0.35f, 0.6f, 1f)
                                 : e.IsArmored ? new Color(0.75f, 0.78f, 0.82f) : e.IsRegen ? new Color(0.4f, 1f, 0.45f) : new Color(1f, 0.25f, 0.2f);
                }
            }
            for (int i = used; i < bars.Count; i++) if (bars[i].go.activeSelf) bars[i].go.SetActive(false);

            if (bossBar == null) return;
            bossBar.SetActive(boss != null);
            if (boss != null)
            {
                bossName.text = boss.Data.displayName.ToUpper() + (boss.IsFortified ? "  (FORTIFICADO)" : "");
                bossFill.fillAmount = boss.Hp / Mathf.Max(1f, boss.MaxHp);
            }
        }

        void OnEnded(bool victory)
        {
            if (endPanel == null) return;
            endPanel.SetActive(true);
            endTitle.text = victory ? "VITÓRIA!" : "A BASE CAIU";
            endTitle.color = victory ? new Color(0.55f, 1f, 0.5f) : new Color(1f, 0.35f, 0.3f);
            endStats.text = $"Ondas: {gm.WaveNumber} / {gm.TotalWaves}     Abates: {gm.Kills}     Vidas: {gm.Lives}     Torres: {Tower.All.Count}";
        }
    }
}
