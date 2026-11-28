using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Blindspot
{
    /// <summary>
    /// Menu principal (Scene_MainMenu): escolha do MODO (Ondas / Defesa / Livre), do mapa e do PERSONAGEM, e sair. Cada
    /// modo mostra os seus cards; o último modo e o personagem escolhidos ficam salvos (o player aplica o personagem no
    /// Awake via PlayerSkin). Cada card carrega a cena com fade para preto.
    /// Montado pelo BlindspotSceneBuilder (menu "Blindspot > Build Main Menu").
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [Serializable]
        public class MapEntry
        {
            public string sceneName;
            public Button button;
            [Tooltip("Abre no modo LIVRE (sem ondas, tudo liberado, zumbis à mão).")]
            public bool freeMode;
        }

        [Serializable]
        public class ModeTab
        {
            public Button button;
            public Image background;
            public Text label;
            [Tooltip("Cards e textos deste modo.")] public GameObject group;
        }

        [Serializable]
        public class CharacterEntry
        {
            public string name;
            public string description;
        }

        [SerializeField] MapEntry[] maps = Array.Empty<MapEntry>();
        [Header("Personagem (mesmo índice do PlayerSkin do player; salvo em PlayerPrefs)")]
        [SerializeField] CharacterEntry[] characters = Array.Empty<CharacterEntry>();
        [Tooltip("Personagem 3D no fundo do menu: mostra o escolhido.")]
        [SerializeField] PlayerSkin characterPreview;
        [SerializeField] Button prevCharacter, nextCharacter;
        [SerializeField] Text characterName, characterDesc;
        [SerializeField] ModeTab[] modes = Array.Empty<ModeTab>();
        [SerializeField] Button quitButton;
        [Tooltip("Tela preta usada no fade de entrada/saída.")]
        [SerializeField] CanvasGroup fader;
        [SerializeField] float fadeTime = 0.6f;
        [SerializeField] Color tabOn = new Color(0.95f, 0.75f, 0.1f, 1f);
        [SerializeField] Color tabOff = new Color(1f, 1f, 1f, 0.1f);

        const string ModeKey = "bs_menu_mode";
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
                bool free = m.freeMode;
                m.button.onClick.AddListener(() => { GameSession.FreeMode = free; Load(scene); });
            }
            for (int i = 0; i < modes.Length; i++)
            {
                int index = i;
                if (modes[i].button != null) modes[i].button.onClick.AddListener(() => SelectMode(index));
            }
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
            SelectMode(Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, 0), 0, Mathf.Max(0, modes.Length - 1)));
            if (prevCharacter != null) prevCharacter.onClick.AddListener(() => ShowCharacter(characterIndex - 1));
            if (nextCharacter != null) nextCharacter.onClick.AddListener(() => ShowCharacter(characterIndex + 1));
            ShowCharacter(PlayerPrefs.GetInt(PlayerSkin.PrefKey, 0));
        }

        int characterIndex;

        /// <summary>Troca o personagem escolhido (circular): grava em PlayerPrefs, atualiza textos e o modelo 3D do fundo.</summary>
        void ShowCharacter(int index)
        {
            int n = characters.Length;
            if (n == 0) return;
            characterIndex = ((index % n) + n) % n;
            PlayerPrefs.SetInt(PlayerSkin.PrefKey, characterIndex);
            if (characterName != null) characterName.text = characters[characterIndex].name;
            if (characterDesc != null) characterDesc.text = characters[characterIndex].description;
            if (characterPreview != null) characterPreview.Apply(characterIndex);
        }

        void Start()
        {
            if (fader != null) StartCoroutine(Fade(1f, 0f, null));
        }

        void SelectMode(int index)
        {
            for (int i = 0; i < modes.Length; i++)
            {
                bool on = i == index;
                if (modes[i].group != null) modes[i].group.SetActive(on);
                if (modes[i].background != null) modes[i].background.color = on ? tabOn : tabOff;
                if (modes[i].label != null) modes[i].label.color = on ? new Color(0.08f, 0.08f, 0.08f) : Color.white;
            }
            PlayerPrefs.SetInt(ModeKey, index);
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
