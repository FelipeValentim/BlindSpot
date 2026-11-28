using System;
using UnityEngine;

namespace Blindspot
{
    // =====================================================================================================
    // Modo DEFESA (tower defense estilo Sanctum / Bloons TD): dados. Tudo é ScriptableObject montado pelo builder
    // (BlindspotSceneBuilder.TD.cs) — equilíbrio fica nos assets Data/TD/*, não no código.
    // =====================================================================================================

    /// <summary>Tipo de dano: define o que atravessa blindagem (só Bullet/Pierce são barrados sem perfurante).</summary>
    public enum TDDamageType { Bullet, Explosive, Fire, Energy, Pierce }

    public enum TowerKind { MachineGun, Cannon, Sniper, Flamethrower, Tesla, Mortar }

    /// <summary>Prioridade de alvo (como no Bloons): primeiro da fila, último, mais forte, mais próximo.</summary>
    public enum TargetMode { First, Last, Strong, Close }

    /// <summary>Atributos finais de uma torre (base + upgrades comprados).</summary>
    [Serializable]
    public struct TowerStats
    {
        public float damage;
        [Tooltip("Disparos (ou pulsos do lança-chamas) por segundo.")] public float fireRate;
        public float range;
        [Tooltip("Metralhadora/sniper: alvos por disparo · canhão/morteiro/chamas: máx. atingidos · tesla: saltos.")]
        public int targets;
        [Tooltip("Raio da explosão (canhão/morteiro).")] public float splash;
        public TDDamageType damageType;
        [Tooltip("Enxerga inimigos camuflados.")] public bool camoDetection;
        [Tooltip("Fura blindagem mesmo com dano Bullet/Pierce.")] public bool armorPiercing;
        public float burnDps, burnTime;
        [Tooltip("Fator de velocidade aplicado (0,6 = 40% mais lento). 1 = sem lentidão.")] public float slow;
        public float slowTime;
        [Range(0f, 1f)] public float stunChance;
        public float stunTime;
        [Tooltip("Multiplicador de dano em chefes (Colosso/Behemoth).")] public float bossMultiplier;
        public float projectileSpeed;
    }

    /// <summary>O que um nível de upgrade muda. Multiplicadores = 1 e somas = 0 não mexem em nada.</summary>
    [Serializable]
    public class StatMod
    {
        public float damageMul = 1f, damageAdd;
        public float fireRateMul = 1f;
        public float rangeAdd;
        public int targetsAdd;
        public float splashAdd;
        public float burnDpsAdd, burnTimeAdd;
        [Tooltip("> 0: lentidão passa a ser no mínimo este fator (menor = mais lento).")] public float slow;
        public float slowTimeAdd;
        public float stunChanceAdd, stunTimeAdd;
        public float bossMul = 1f;
        public bool camo, armorPiercing;
        public bool changeType;
        public TDDamageType damageType;

        public void Apply(ref TowerStats s)
        {
            s.damage = (s.damage + damageAdd) * damageMul;
            s.fireRate *= fireRateMul;
            s.range += rangeAdd;
            s.targets += targetsAdd;
            s.splash += splashAdd;
            s.burnDps += burnDpsAdd;
            s.burnTime += burnTimeAdd;
            if (slow > 0f) s.slow = Mathf.Min(s.slow <= 0f ? 1f : s.slow, slow);
            s.slowTime += slowTimeAdd;
            s.stunChance = Mathf.Clamp01(s.stunChance + stunChanceAdd);
            s.stunTime += stunTimeAdd;
            s.bossMultiplier *= bossMul;
            s.camoDetection |= camo;
            s.armorPiercing |= armorPiercing;
            if (changeType) s.damageType = damageType;
        }
    }

    [Serializable]
    public class UpgradeTier
    {
        public string name;
        [TextArea] public string description;
        public int cost;
        public StatMod mod = new StatMod();
    }

    [Serializable]
    public class UpgradePath
    {
        public string name;
        public UpgradeTier[] tiers = Array.Empty<UpgradeTier>();
    }

    /// <summary>Modificadores de um grupo da onda (combinam com qualquer tipo).</summary>
    [Flags]
    public enum TDModifiers { None = 0, Camo = 1, Regen = 2, Fortified = 4 }

    [Serializable]
    public class TDWaveGroup
    {
        public TDEnemyData enemy;
        public int count = 10;
        [Tooltip("Segundos entre um inimigo e o próximo do grupo.")] public float interval = 1f;
        [Tooltip("Segundos após o início da onda.")] public float delay;
        public TDModifiers modifiers;
    }

    [Serializable]
    public class TDWave
    {
        public TDWaveGroup[] groups = Array.Empty<TDWaveGroup>();
    }

}
