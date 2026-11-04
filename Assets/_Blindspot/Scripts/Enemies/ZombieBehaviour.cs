using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Comportamento extra plugável de uma variante de zumbi (Inchado, Cuspidor...). O ZombieAI consulta todos os
    /// componentes deste tipo no mesmo GameObject: podem segurar a posição (ataque à distância) ou substituir o golpe.
    /// </summary>
    [RequireComponent(typeof(ZombieAI))]
    public abstract class ZombieBehaviour : MonoBehaviour
    {
        protected ZombieAI Zombie { get; private set; }

        protected virtual void Awake() => Zombie = GetComponent<ZombieAI>();

        /// <summary>Chamado no Init do pool (zumbi reaproveitado).</summary>
        public virtual void OnSpawned() { }

        /// <summary>true = o agente fica parado neste frame (ex.: cuspidor mirando).</summary>
        public virtual bool HoldPosition(Transform goal, float distance) => false;

        /// <summary>true = este comportamento cuidou do ataque neste frame (o golpe corpo a corpo é pulado).</summary>
        public virtual bool TryAttack(Transform goal, float distance, float now) => false;
    }
}
