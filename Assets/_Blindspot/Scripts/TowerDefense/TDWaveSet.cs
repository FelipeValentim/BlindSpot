using System;
using UnityEngine;

namespace Blindspot
{
    [CreateAssetMenu(fileName = "TDWaves", menuName = "Blindspot/TD/Wave Set")]
    public class TDWaveSet : ScriptableObject
    {
        public TDWave[] waves = Array.Empty<TDWave>();
        public int startMoney = 650;
        public int startLives = 100;
        [Tooltip("Bônus ao limpar a onda: base + porOnda × número da onda.")]
        public int waveBonusBase = 100, waveBonusPerWave = 20;
    }
}
