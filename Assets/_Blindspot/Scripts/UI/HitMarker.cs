using UnityEngine;
using UnityEngine.UI;

namespace Blindspot
{
    /// <summary>
    /// Marcador de acerto na mira: quatro traços diagonais que "pulam" e somem a cada tiro do jogador que acerta um
    /// zumbi. Branco = acerto, maior e amarelado = cabeça, vermelho e mais demorado = abate. Toca um tique 2D curto
    /// (e um estalo próprio no tiro na cabeça) para confirmar o acerto mesmo no meio da confusão.
    /// </summary>
    public class HitMarker : MonoBehaviour
    {
        [SerializeField] RectTransform root;
        [SerializeField] Image[] strokes;
        [SerializeField] Color hitColor = Color.white;
        [SerializeField] Color headColor = new Color(1f, 0.86f, 0.35f);
        [SerializeField] Color killColor = new Color(1f, 0.22f, 0.18f);
        [SerializeField] float hitDuration = 0.16f;
        [SerializeField] float killDuration = 0.32f;

        float shownAt = -10f, duration = 0.16f, punch = 1f;

        void OnEnable() => GameEvents.EnemyHit += OnEnemyHit;
        void OnDisable() => GameEvents.EnemyHit -= OnEnemyHit;

        void Start() => Apply(0f, 1f);

        void OnEnemyHit(Vector3 point, HitZone zone, bool killed)
        {
            Color c = killed ? killColor : zone == HitZone.Head ? headColor : hitColor;
            foreach (Image s in strokes) s.color = c;
            duration = killed ? killDuration : hitDuration;
            punch = zone == HitZone.Head ? 1.55f : killed ? 1.35f : 1.15f;
            shownAt = Time.unscaledTime;
            SoundManager.Play(zone == HitZone.Head ? SoundId.Headshot : SoundId.HitMarker);
        }

        void Update()
        {
            float t = (Time.unscaledTime - shownAt) / duration;
            if (t > 1.2f) { Apply(0f, 1f); return; }
            float alpha = 1f - Mathf.Clamp01((t - 0.35f) / 0.65f);          // segura um instante e some
            float scale = Mathf.Lerp(punch, 1f, 1f - Mathf.Pow(1f - Mathf.Clamp01(t * 2.5f), 3f));
            Apply(alpha, scale);
        }

        void Apply(float alpha, float scale)
        {
            if (root != null) root.localScale = Vector3.one * scale;
            foreach (Image s in strokes)
            {
                Color c = s.color; c.a = alpha; s.color = c;
            }
        }
    }
}
