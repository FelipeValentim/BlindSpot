using System;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Torre: atributos base + 3 caminhos de upgrade com 4 níveis. Regra do Bloons TD 6: no máximo 2 caminhos com
    /// upgrade, e só um deles passa do nível 2.
    /// </summary>
    [CreateAssetMenu(fileName = "Tower_", menuName = "Blindspot/TD/Tower")]
    public class TowerData : ScriptableObject
    {
        public const int Paths = 3, MaxTier = 4, SecondaryCap = 2;

        public string displayName = "Torre";
        [TextArea] public string description;
        public TowerKind kind;
        public int cost = 300;
        public GameObject prefab;
        public Sprite icon;
        public TowerStats baseStats;
        public UpgradePath[] paths = new UpgradePath[Paths];
        [Tooltip("Imprecisão do disparo indireto (morteiro), em metros.")] public float inaccuracy;
        public SoundId fireSound = SoundId.ShootSMG;
    }

}
