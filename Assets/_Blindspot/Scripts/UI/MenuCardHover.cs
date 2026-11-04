using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Blindspot
{
    /// <summary>Card do menu: cresce levemente e acende a borda ao passar o mouse.</summary>
    public class MenuCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] Graphic border;
        [SerializeField] Color idleColor = new Color(1f, 1f, 1f, 0.15f);
        [SerializeField] Color hoverColor = new Color(0.95f, 0.75f, 0.1f, 1f);
        [SerializeField] float hoverScale = 1.04f;
        [SerializeField] float speed = 12f;

        bool hover;

        void OnEnable() { hover = false; transform.localScale = Vector3.one; if (border != null) border.color = idleColor; }

        public void OnPointerEnter(PointerEventData e) => hover = true;
        public void OnPointerExit(PointerEventData e) => hover = false;

        void Update()
        {
            float k = 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime);
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * (hover ? hoverScale : 1f), k);
            if (border != null) border.color = Color.Lerp(border.color, hover ? hoverColor : idleColor, k);
        }
    }
}
