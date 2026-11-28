using UnityEngine;
using UnityEngine.UI;

namespace Blindspot
{
    /// <summary>
    /// Barra do modo construção (tecla B): troca a barra de armas por 10 slots de itens com ícone, uso (ativos/máx.),
    /// cadeado com a onda de desbloqueio e o nome/descrição do item selecionado.
    /// </summary>
    public class BuildBarUI : MonoBehaviour
    {
        [SerializeField] GameObject weaponBar;
        [SerializeField] GameObject buildBar;
        [SerializeField] Image[] slotBackgrounds;
        [SerializeField] Image[] slotIcons;
        [SerializeField] Text[] slotCounts;
        [SerializeField] Text[] slotLocks;
        [SerializeField] Text titleText;
        [SerializeField] Text descriptionText;

        static readonly Color Active = new Color(0.13f, 0.42f, 0.47f, 0.92f);
        static readonly Color Idle = new Color(0.05f, 0.06f, 0.07f, 0.62f);
        static readonly Color Locked = new Color(0.05f, 0.06f, 0.07f, 0.35f);

        PlacementSystem system;

        void Start()
        {
            system = PlacementSystem.Instance;
            if (system != null) system.Changed += Refresh;
            Refresh();
        }

        void OnDestroy() { if (system != null) system.Changed -= Refresh; }

        void Update()
        {
            // cooldown (escurece o ícone) muda sem evento: atualiza leve por frame só no modo construção
            if (system == null || !system.IsBuilding) return;
            for (int i = 0; i < slotIcons.Length && i < system.Items.Count; i++)
            {
                if (slotIcons[i] == null || !system.IsUnlocked(i)) continue;
                bool full = system.ActiveCount(i) >= system.MaxActive(i);
                float cd = system.CooldownLeft(i);
                slotIcons[i].color = full || cd > 0f ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            }
        }

        void Refresh()
        {
            if (system == null) return;
            bool building = system.IsBuilding;
            if (weaponBar != null) weaponBar.SetActive(!building);
            if (buildBar != null) buildBar.SetActive(building);
            if (!building) return;

            for (int i = 0; i < slotBackgrounds.Length; i++)
            {
                bool exists = i < system.Items.Count && system.Items[i] != null;
                slotBackgrounds[i].transform.gameObject.SetActive(exists);
                if (!exists) continue;
                PlaceableData d = system.Items[i];
                bool unlocked = system.IsUnlocked(i);
                slotBackgrounds[i].color = i == system.Selected ? Active : unlocked ? Idle : Locked;
                if (slotIcons[i] != null) { slotIcons[i].sprite = d.icon; slotIcons[i].enabled = d.icon != null; }
                if (slotCounts[i] != null) slotCounts[i].text = unlocked && !system.IsZombiePage && !system.FreeMode ? $"{system.ActiveCount(i)}/{d.maxActive}" : "";
                if (slotLocks[i] != null) slotLocks[i].text = unlocked ? "" : $"ONDA {d.unlockWave}";
            }
            if (system.Selected >= system.Items.Count) return;
            PlaceableData sel = system.Items[system.Selected];
            string page = system.IsZombiePage ? "ZUMBI  ·  " : "";
            if (titleText != null) titleText.text = system.IsUnlocked(system.Selected) ? page + sel.displayName.ToUpperInvariant() : $"{sel.displayName.ToUpperInvariant()}  ·  LIBERA NA ONDA {sel.unlockWave}";
            string keys = system.IsZombiePage
                ? "CLIQUE colocar no ponto mirado  ·  1–5/RODA trocar  ·  TAB itens  ·  Z/BOTÃO DIR. sair"
                : system.FreeMode ? "CLIQUE colocar  ·  E girar  ·  1–0/RODA trocar  ·  TAB zumbis  ·  B/BOTÃO DIR. sair"
                : "CLIQUE colocar  ·  E girar  ·  1–0/RODA trocar  ·  B/BOTÃO DIR. sair";
            if (descriptionText != null) descriptionText.text = sel.description + "\n<size=12>" + keys + "</size>";
        }
    }
}
