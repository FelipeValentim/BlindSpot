using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Liga/desliga o ragdoll de um personagem riggado. Desligado: corpos kinemáticos, colliders
    /// desativados e Animator no controle (custo ~zero). Ligado: Animator desligado, física assume.
    /// Os colliders por osso (cabeça/tronco/braços/pernas) também servirão de base para Hit Zones.
    /// </summary>
    public class Ragdoll : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] Rigidbody[] bodies;
        [SerializeField] Collider[] colliders;
        [Tooltip("Corpo central (pelve) — recebe um empurrão extra para o corpo 'voar' na direção do tiro.")]
        [SerializeField] Rigidbody pelvis;

        public bool IsActive { get; private set; }
        public Rigidbody[] Bodies => bodies;

        void Awake() => SetActive(false);

        public void SetActive(bool active)
        {
            IsActive = active;
            foreach (Rigidbody rb in bodies)
            {
                rb.isKinematic = !active;
                rb.detectCollisions = active;
                if (active)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
            foreach (Collider c in colliders) c.enabled = active;

            if (animator == null) return;
            animator.enabled = !active;
            if (!active)
            {
                animator.Rebind();      // restaura a pose dos ossos após o ragdoll (pooling)
                animator.Update(0f);
            }
        }

        /// <summary>Congela o corpo na pose atual (para afundar no chão antes do despawn).</summary>
        public void Freeze()
        {
            foreach (Rigidbody rb in bodies) rb.isKinematic = true;
            foreach (Collider c in colliders) c.enabled = false;
        }

        /// <summary>Aplica o impulso no osso mais próximo do ponto de impacto.</summary>
        public void AddImpulse(Vector3 point, Vector3 impulse)
        {
            if (!IsActive || bodies.Length == 0) return;
            Rigidbody closest = bodies[0];
            float best = float.MaxValue;
            foreach (Rigidbody rb in bodies)
            {
                float d = (rb.worldCenterOfMass - point).sqrMagnitude;
                if (d < best) { best = d; closest = rb; }
            }
            closest.AddForceAtPosition(impulse, point, ForceMode.Impulse);
            if (pelvis != null && pelvis != closest) pelvis.AddForce(impulse * 0.5f, ForceMode.Impulse);
        }
    }
}
