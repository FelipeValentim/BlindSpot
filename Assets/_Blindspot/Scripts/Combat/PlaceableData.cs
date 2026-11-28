using UnityEngine;

namespace Blindspot
{
    /// <summary>Item construível (barricada, barril, torreta, mina...). Crie via: Create > Blindspot > Placeable Data.</summary>
    [CreateAssetMenu(fileName = "Placeable_", menuName = "Blindspot/Placeable Data")]
    public class PlaceableData : ScriptableObject
    {
        [Header("Identidade")]
        public string displayName = "Barricada";
        [TextArea] public string description;
        public GameObject prefab;
        public Sprite icon;

        [Header("Progressão / limites")]
        [Tooltip("Onda em que o item é liberado.")]
        [Min(1)] public int unlockWave = 1;
        [Tooltip("Quantos podem estar no mapa ao mesmo tempo.")]
        [Min(1)] public int maxActive = 3;
        [Tooltip("Intervalo mínimo entre duas colocações deste item (s).")]
        public float cooldown = 0.75f;

        [Header("Encaixe")]
        [Tooltip("Meia-dimensão da caixa usada para checar se cabe (x largura, y altura, z profundidade).")]
        public Vector3 footprint = new Vector3(1.4f, 0.8f, 0.35f);
        [Tooltip("Armadilha rasteira (mina, espinhos, arame): pode ficar no caminho dos zumbis.")]
        public bool flat;
        public SoundId placeSound = SoundId.BarricadePlace;

        [Header("Zumbi (modo livre)")]
        [Tooltip("≥ 0: em vez de instanciar o prefab, pede ao WaveSpawner um zumbi desta variante (o prefab só serve de fantasma/ícone).")]
        public int zombieVariant = -1;
        [Tooltip("Alcance de colocação (m); 0 = o padrão do modo construção.")]
        public float placeRange;
    }
}
