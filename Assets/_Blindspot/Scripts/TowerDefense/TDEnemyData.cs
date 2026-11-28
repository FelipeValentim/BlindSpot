using System;
using UnityEngine;

namespace Blindspot
{
    /// <summary>Um tipo de inimigo. Filhos: ao morrer, solta N inimigos de outro tipo no mesmo ponto (Colosso → Brutamontes).</summary>
    [CreateAssetMenu(fileName = "TDEnemy_", menuName = "Blindspot/TD/Enemy")]
    public class TDEnemyData : ScriptableObject
    {
        public string displayName = "Zumbi";
        public TDEnemy prefab;
        public float health = 25f;
        public float speed = 3f;
        [Tooltip("Velocidade em que a animação de andar roda a 1× (escala junto com o tamanho).")]
        public float animationReference = 2.6f;
        public float scale = 1f;
        public int reward = 2;
        [Tooltip("Vidas perdidas se ESTE inimigo chegar ao fim (os filhos somam por cima).")]
        public int livesCost = 1;
        [Tooltip("Blindado: imune a Bullet/Pierce sem perfurante (como o balão de chumbo).")]
        public bool armored;
        [Tooltip("Chefe (classe MOAB): imune a atordoar, lentidão pela metade, barra de vida no topo.")]
        public bool boss;
        public TDEnemyData child;
        public int childCount;

        /// <summary>Vidas que custa deixar passar, contando a cadeia de filhos (como o RBE do Bloons).</summary>
        public int TotalLives(int depth = 0) =>
            livesCost + (child != null && depth < 6 ? childCount * child.TotalLives(depth + 1) : 0);
    }

}
