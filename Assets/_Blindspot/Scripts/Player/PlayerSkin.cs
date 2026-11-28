using System.Collections.Generic;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Troca o personagem do jogador SEM trocar o rig: todos os personagens jogáveis usam o MESMO esqueleto (19 ossos,
    /// mesmas juntas — PLAYER_JOINTS em Tools/Blender/bs_characters.py). Basta trocar a malha e os materiais do
    /// SkinnedMeshRenderer do Visual e remapear os ossos pelo nome: Animator/avatar, IK das armas (PlayerWeaponRig),
    /// DriverRig, câmera em 1ª pessoa (cabeça escalada) e clipes continuam ligados aos mesmos Transforms.
    /// O índice escolhido fica em PlayerPrefs (<see cref="PrefKey"/>); o menu principal grava, o player aplica no Awake.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class PlayerSkin : MonoBehaviour
    {
        public const string PrefKey = "Blindspot.Character";

        [Tooltip("SkinnedMeshRenderer do Visual do player (o personagem padrão = índice 0).")]
        [SerializeField] SkinnedMeshRenderer body;
        [Tooltip("Modelos (FBX) com o MESMO esqueleto. Índice 0 = nulo (mantém o personagem padrão).")]
        [SerializeField] GameObject[] skins;

        Mesh defaultMesh; Material[] defaultMats; Transform[] defaultBones; Transform defaultRoot; Bounds defaultBounds;
        bool cached;

        public int Count => skins != null ? skins.Length : 1;
        public int Current { get; private set; }

        void Awake() => Apply(PlayerPrefs.GetInt(PrefKey, 0));

        /// <summary>Aplica o personagem de índice <paramref name="index"/> (fora do intervalo = padrão). Funciona fora do Play.</summary>
        public bool Apply(int index)
        {
            if (body == null) return false;
            if (!cached)
            {
                defaultMesh = body.sharedMesh; defaultMats = body.sharedMaterials; defaultBones = body.bones;
                defaultRoot = body.rootBone; defaultBounds = body.localBounds; cached = true;
            }
            // desliga o renderer durante a troca: com outra contagem de vértices, o buffer de skinning da GPU ficava do
            // tamanho antigo ("Rendering stopped ... mesh data size and vertex stride"); religar recria os buffers
            bool wasEnabled = body.enabled;
            body.enabled = false;
            try { return Swap(index); }
            finally { body.enabled = wasEnabled; }
        }

        bool Swap(int index)
        {
            SkinnedMeshRenderer src = null;
            if (skins != null && index > 0 && index < skins.Length && skins[index] != null)
                src = skins[index].GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (src == null)
            {
                body.sharedMesh = defaultMesh; body.sharedMaterials = defaultMats; body.bones = defaultBones;
                body.rootBone = defaultRoot; body.localBounds = defaultBounds; Current = 0;
                return index == 0;
            }
            // ossos do esqueleto atual, pelo nome
            var map = new Dictionary<string, Transform>();
            Transform skeletonRoot = defaultRoot != null ? defaultRoot.root : body.transform.parent;
            foreach (Transform t in (body.transform.parent != null ? body.transform.parent : skeletonRoot).GetComponentsInChildren<Transform>(true))
                if (!map.ContainsKey(t.name)) map[t.name] = t;
            var bones = new Transform[src.bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (src.bones[i] == null || !map.TryGetValue(src.bones[i].name, out bones[i]))
                {
                    Debug.LogWarning($"[Blindspot] PlayerSkin: osso '{(src.bones[i] != null ? src.bones[i].name : "?")}' não existe no esqueleto do player — personagem {index} ignorado.");
                    return Swap(0);
                }
            }
            body.sharedMesh = src.sharedMesh;
            body.sharedMaterials = src.sharedMaterials;
            body.bones = bones;
            body.rootBone = src.rootBone != null && map.TryGetValue(src.rootBone.name, out var r) ? r : defaultRoot;
            body.localBounds = src.localBounds;
            Current = index;
            return true;
        }
    }
}
