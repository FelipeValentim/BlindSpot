using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Partículas de ambiente perto do jogador (poeira brilhando no contraluz, sementes/paina, agulhas caindo, mosquitinhos).
    /// Os sistemas simulam em espaço de MUNDO e só o emissor acompanha a câmera — andar não arrasta as partículas.
    /// Montado pelo builder (BlindspotSceneBuilder.Atmosphere.cs). Na 1ª pessoa o emissor desce um pouco (não nascer na lente).
    /// </summary>
    public class AmbientParticles : MonoBehaviour
    {
        [Tooltip("Câmera seguida (vazio = Camera.main)")] public Camera target;
        [Tooltip("Deslocamento do emissor em relação à câmera (frente da câmera, no plano)")] public float aheadDistance = 4f;

        void LateUpdate()
        {
            if (target == null) target = Camera.main;
            if (target == null) return;
            Vector3 fwd = target.transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            transform.position = target.transform.position + fwd.normalized * aheadDistance;
        }
    }
}
