using UnityEngine;

namespace Blindspot
{
    /// <summary>Marca um item colocado pelo PlacementSystem: ao sumir (destruído/desativado) libera a vaga do item.</summary>
    public class PlacedObject : MonoBehaviour
    {
        public PlacementSystem Owner { get; set; }
        public int Index { get; set; }

        void OnDisable()
        {
            if (Owner != null) Owner.Release(this);
            Owner = null;
            if (gameObject.scene.isLoaded) Destroy(gameObject, 0.5f);   // ex.: barril explodido fica inativo -> limpa
        }
    }
}
