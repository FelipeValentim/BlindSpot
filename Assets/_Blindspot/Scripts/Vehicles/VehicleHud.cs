using UnityEngine;
using UnityEngine.UI;

namespace Blindspot
{
    /// <summary>HUD do carro: "[F] DIRIGIR" perto da porta; dirigindo, velocímetro, marcha e conta-giros.</summary>
    public class VehicleHud : MonoBehaviour
    {
        [SerializeField] Text prompt;
        [SerializeField] GameObject gauge;
        [SerializeField] Text speedText;
        [SerializeField] Text gearText;
        [SerializeField] Image rpmFill;
        [SerializeField] Text controlsText;
        [Tooltip("HUD do jogador que não faz sentido dirigindo (barra de armas): some enquanto dirige.")]
        [SerializeField] GameObject[] hideWhileDriving = System.Array.Empty<GameObject>();

        void LateUpdate()
        {
            VehicleDriver d = VehicleDriver.Instance;
            bool driving = d != null && d.IsDriving && !d.IsTransitioning;
            if (gauge.activeSelf != driving) gauge.SetActive(driving);
            if (controlsText != null && controlsText.gameObject.activeSelf != driving) controlsText.gameObject.SetActive(driving);
            foreach (GameObject g in hideWhileDriving) if (g != null && g.activeSelf == driving) g.SetActive(!driving);
            if (d == null) { prompt.text = ""; return; }
            if (!driving)
            {
                prompt.text = d.Nearby != null && GameManager.IsGameplayActive ? "[F]  DIRIGIR" : "";
                return;
            }
            VehicleController v = d.Current;
            prompt.text = "";
            speedText.text = Mathf.RoundToInt(v.SpeedKmh).ToString();
            gearText.text = v.Gear < 0 ? "R" : v.Gear.ToString();
            rpmFill.fillAmount = Mathf.Clamp01(v.Rpm / v.RevLimit);
            rpmFill.color = v.Rpm > v.RevLimit * 0.9f ? new Color(1f, 0.3f, 0.2f) : new Color(1f, 0.82f, 0.3f);
        }
    }
}
