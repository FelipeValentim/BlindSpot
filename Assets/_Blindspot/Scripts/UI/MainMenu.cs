using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Blindspot
{
    /// <summary>
    /// Menu principal (Scene_MainMenu): escolha do mapa e sair. Cada card de mapa carrega a cena com fade para preto.
    /// Montado pelo BlindspotSceneBuilder (menu "Blindspot > Build Main Menu").
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [Serializable]
        public class MapEntry
        {
            public string sceneName;
            public Button button;
        }

        [SerializeField] MapEntry[] maps = Array.Empty<MapEntry>();
        [SerializeField] Button quitButton;
        [Tooltip("Tela preta usada no fade de entrada/saída.")]
        [SerializeField] CanvasGroup fader;
        [SerializeField] float fadeTime = 0.6f;

        bool loading;

        void Awake()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            foreach (MapEntry m in maps)
            {
                if (m.button == null) continue;
                string scene = m.sceneName;
                m.button.onClick.AddListener(() => Load(scene));
            }
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
        }

        void Start()
        {
            if (fader != null) StartCoroutine(Fade(1f, 0f, null));
        }

        void Load(string scene)
        {
            if (loading || string.IsNullOrEmpty(scene)) return;
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogWarning($"[Blindspot] Cena '{scene}' não está no Build Settings. Rode Blindspot > Build ALL.");
                return;
            }
            loading = true;
            StartCoroutine(Fade(0f, 1f, () => SceneManager.LoadScene(scene)));
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        IEnumerator Fade(float from, float to, Action done)
        {
            if (fader != null)
            {
                fader.blocksRaycasts = true;
                for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
                {
                    fader.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / fadeTime));
                    yield return null;
                }
                fader.alpha = to;
                fader.blocksRaycasts = to > 0.5f;
            }
            done?.Invoke();
        }
    }
}
