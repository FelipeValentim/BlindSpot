using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Blindspot
{
    /// <summary>
    /// Mecânica central do BLINDSPOT: câmera traseira -> RenderTexture -> RawImage na HUD (retrovisor).
    /// Segurar Q (ou botão do meio) expande o espelho, escurece a visão frontal e
    /// redireciona a mira para trás (tiro "às cegas" com mais dispersão).
    ///
    /// "mirrorEnabled" desliga a mecânica inteira sem remover nada: esconde o espelho, desativa a
    /// câmera traseira (economiza um render por frame) e ignora o input de foco.
    /// </summary>
    public class RearViewCamera : MonoBehaviour
    {
        [Header("Liga/Desliga")]
        [Tooltip("Desmarcado: retrovisor escondido, câmera traseira desligada e foco tático desativado.")]
        [SerializeField] bool mirrorEnabled = true;

        [Header("Câmera traseira")]
        [SerializeField] Camera rearCamera;
        [Tooltip("Ponto nas costas/nuca do personagem onde a câmera fica presa.")]
        [SerializeField] Transform anchor;
        [Tooltip("Transform cujo yaw a câmera segue (o corpo do player).")]
        [SerializeField] Transform yawSource;
        [SerializeField] float pitchDown = 10f;
        [SerializeField] float normalFov = 75f;
        [SerializeField] float focusedFov = 62f;

        [Header("Render Texture")]
        [SerializeField] Vector2Int resolution = new Vector2Int(768, 320);
        [Tooltip("Espelha horizontalmente, como um retrovisor de verdade.")]
        [SerializeField] bool mirrorHorizontally = true;

        [Header("HUD")]
        [SerializeField] RawImage mirrorImage;
        [SerializeField] RectTransform mirrorFrame;
        [SerializeField] CanvasGroup focusVignette;
        [SerializeField] CanvasGroup rearCrosshair;
        [SerializeField] CanvasGroup mainCrosshair;

        [Header("Foco tático")]
        [SerializeField] Vector2 normalSize = new Vector2(520f, 220f);
        [SerializeField] Vector2 focusedSize = new Vector2(1400f, 600f);
        [SerializeField] Vector2 normalPosition = new Vector2(0f, -18f);
        [SerializeField] Vector2 focusedPosition = new Vector2(0f, -150f);
        [SerializeField] float focusSpeed = 9f;
        [SerializeField, Range(0f, 1f)] float vignetteAlpha = 0.8f;

        RenderTexture renderTexture;
        float focus;

        public bool IsFocused { get; private set; }
        public bool MirrorEnabled => mirrorEnabled;
        public Camera Camera => rearCamera;
        public RenderTexture Texture => renderTexture;

        void Awake()
        {
            if (rearCamera == null) rearCamera = GetComponent<Camera>();

            renderTexture = new RenderTexture(resolution.x, resolution.y, 24, RenderTextureFormat.Default)
            {
                name = "Blindspot_RearView",
                antiAliasing = 1
            };
            renderTexture.Create();

            rearCamera.targetTexture = renderTexture;
            rearCamera.aspect = (float)resolution.x / resolution.y;
            rearCamera.fieldOfView = normalFov;

            if (mirrorImage != null)
            {
                mirrorImage.texture = renderTexture;
                mirrorImage.uvRect = mirrorHorizontally ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f);
            }
            ApplyFocus(0f);
            SetMirrorEnabled(mirrorEnabled);
        }

        /// <summary>Liga/desliga o retrovisor em runtime (ex.: item/upgrade que dá o espelho ao jogador).</summary>
        public void SetMirrorEnabled(bool enabled)
        {
            mirrorEnabled = enabled;
            if (rearCamera != null) rearCamera.enabled = enabled;
            if (mirrorFrame != null) mirrorFrame.gameObject.SetActive(enabled);
            if (!enabled)
            {
                if (IsFocused)
                {
                    IsFocused = false;
                    GameEvents.RaiseMirrorFocusChanged(false);
                }
                focus = 0f;
                ApplyFocus(0f);
            }
        }

        void OnDestroy()
        {
            if (rearCamera != null) rearCamera.targetTexture = null;
            if (renderTexture != null)
            {
                renderTexture.Release();
                Destroy(renderTexture);
            }
        }

        void Update()
        {
            if (!mirrorEnabled) return;

            bool wantsFocus = false;
            if (GameManager.IsGameplayActive)
            {
                var kb = Keyboard.current;
                var mouse = Mouse.current;
                // SHIFT = sprint e botão direito = mirar; o retrovisor usa Q (ou botão do meio).
                wantsFocus = (kb != null && kb.qKey.isPressed) || (mouse != null && mouse.middleButton.isPressed);
            }

            if (wantsFocus != IsFocused)
            {
                IsFocused = wantsFocus;
                GameEvents.RaiseMirrorFocusChanged(wantsFocus);
            }

            focus = Mathf.MoveTowards(focus, wantsFocus ? 1f : 0f, focusSpeed * Time.unscaledDeltaTime);
            ApplyFocus(Mathf.SmoothStep(0f, 1f, focus));
        }

        void LateUpdate()
        {
            if (!mirrorEnabled || anchor == null || rearCamera == null) return;
            float yaw = (yawSource != null ? yawSource : anchor).eulerAngles.y + 180f;
            rearCamera.transform.SetPositionAndRotation(anchor.position, Quaternion.Euler(pitchDown, yaw, 0f));
        }

        void ApplyFocus(float t)
        {
            if (mirrorFrame != null)
            {
                mirrorFrame.sizeDelta = Vector2.LerpUnclamped(normalSize, focusedSize, t);
                mirrorFrame.anchoredPosition = Vector2.LerpUnclamped(normalPosition, focusedPosition, t);
            }
            if (focusVignette != null) focusVignette.alpha = t * vignetteAlpha;
            if (rearCrosshair != null) rearCrosshair.alpha = t;
            if (mainCrosshair != null) mainCrosshair.alpha = 1f - t;
            if (rearCamera != null) rearCamera.fieldOfView = Mathf.Lerp(normalFov, focusedFov, t);
        }
    }
}
