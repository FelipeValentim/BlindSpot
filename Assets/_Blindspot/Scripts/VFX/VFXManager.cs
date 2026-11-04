using System;
using UnityEngine;

namespace Blindspot
{
    public enum VfxId { BloodSplatter, BloodBurst, ImpactDust, MuzzleFlash, Explosion }

    [Serializable]
    public class VfxEntry
    {
        public VfxId id;
        public ParticleSystem prefab;
        [Min(1)] public int poolSize = 8;
    }

    /// <summary>
    /// Ponto único para disparar efeitos visuais. Pools round-robin pré-alocados (zero GC em combate)
    /// + decals de sangue low poly projetados no chão, que encolhem e somem depois de um tempo.
    ///   VFXManager.Play(VfxId.ImpactDust, hit.point, Quaternion.LookRotation(hit.normal));
    ///   VFXManager.Blood(hit.point, direcaoDoTiro);
    /// </summary>
    [DefaultExecutionOrder(-95)]
    public class VFXManager : MonoBehaviour
    {
        public static VFXManager Instance { get; private set; }

        [SerializeField] VfxEntry[] effects = Array.Empty<VfxEntry>();

        [Header("Cápsulas ejetadas")]
        [Tooltip("Sistema de partículas (malha de cilindro, colisão com o mundo) sem emissão própria: cada tiro emite 1 cápsula.")]
        [SerializeField] ParticleSystem shellPrefab;

        [Header("Decals de sangue no chão")]
        [SerializeField] Material decalMaterial;
        [SerializeField] LayerMask groundMask = 1 << 8;
        [SerializeField, Range(8, 256)] int maxDecals = 64;
        [SerializeField] float decalLifetime = 14f;
        [SerializeField] Vector2 decalSize = new Vector2(0.35f, 0.9f);
        [SerializeField, Range(0f, 1f)] float decalChancePerHit = 0.35f;

        ParticleSystem[][] pools;
        VfxLightFlash[][] flashes;
        int[] cursors;
        Transform root;

        ParticleSystem shells;
        static readonly Color32 BrassColor = new Color32(214, 160, 70, 255);
        static readonly Color32 HullColor = new Color32(170, 28, 22, 255);

        Transform[] decals;
        float[] decalBorn;
        Vector3[] decalScale;
        int decalCursor;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            root = new GameObject("[VFX]").transform;
            BuildPools();
            BuildDecals();
            if (shellPrefab != null)
            {
                shells = Instantiate(shellPrefab, root);
                shells.Play();
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (root != null) Destroy(root.gameObject);
        }

        void BuildPools()
        {
            int count = Enum.GetValues(typeof(VfxId)).Length;
            pools = new ParticleSystem[count][];
            flashes = new VfxLightFlash[count][];
            cursors = new int[count];
            foreach (VfxEntry e in effects)
            {
                if (e == null || e.prefab == null) continue;
                int id = (int)e.id;
                pools[id] = new ParticleSystem[e.poolSize];
                flashes[id] = new VfxLightFlash[e.poolSize];
                for (int i = 0; i < e.poolSize; i++)
                {
                    ParticleSystem ps = Instantiate(e.prefab, root);
                    ps.gameObject.name = e.prefab.name + "_" + i;
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    pools[id][i] = ps;
                    flashes[id][i] = ps.GetComponentInChildren<VfxLightFlash>(true);
                }
            }
        }

        // ---------- API ----------

        public static void Play(VfxId id, Vector3 position, Quaternion rotation, float scale = 1f, Transform parent = null)
        {
            if (Instance != null) Instance.PlayInternal(id, position, rotation, scale, parent);
        }

        /// <summary>Sangue no ponto exato do impacto, jorrando na direção do tiro (ferida de saída).</summary>
        public static void Blood(Vector3 point, Vector3 shotDirection, bool burst = false)
        {
            if (Instance == null) return;
            Vector3 dir = shotDirection.sqrMagnitude > 0.0001f ? shotDirection.normalized : Vector3.up;
            Instance.PlayInternal(burst ? VfxId.BloodBurst : VfxId.BloodSplatter, point, Quaternion.LookRotation(dir), 1f, null);
            if (burst || UnityEngine.Random.value < Instance.decalChancePerHit)
                Instance.PlaceDecal(point + Vector3.ProjectOnPlane(dir, Vector3.up) * UnityEngine.Random.Range(0.3f, 0.9f), burst ? 1.4f : 1f);
        }

        /// <summary>
        /// Uma cápsula saindo da janela de ejeção: cai girando, quica no chão e fica alguns segundos (sistema único,
        /// sem alocação — 1 partícula por tiro).
        /// </summary>
        public static void EjectShell(ShellKind kind, Vector3 position, Vector3 velocity)
        {
            if (Instance == null || Instance.shells == null || kind == ShellKind.None) return;
            var p = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                applyShapeToPosition = false,
                rotation3D = new Vector3(UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f)),
            };
            // malha = cilindro de 1 × 2 × 1: (diâmetro, meio comprimento, diâmetro) — um pouco maior que o real para ler na tela
            switch (kind)
            {
                case ShellKind.Rifle:       p.startSize3D = new Vector3(0.016f, 0.026f, 0.016f); p.startColor = BrassColor; break;
                case ShellKind.ShotgunHull: p.startSize3D = new Vector3(0.026f, 0.04f, 0.026f); p.startColor = HullColor; break;
                default:                    p.startSize3D = new Vector3(0.014f, 0.014f, 0.014f); p.startColor = BrassColor; break;
            }
            Instance.shells.Emit(p, 1);
        }

        public static void Decal(Vector3 nearPoint, float sizeMultiplier = 1f)
        {
            if (Instance != null) Instance.PlaceDecal(nearPoint, sizeMultiplier);
        }

        void PlayInternal(VfxId id, Vector3 position, Quaternion rotation, float scale, Transform parent)
        {
            ParticleSystem[] pool = pools[(int)id];
            if (pool == null) return;
            int i = cursors[(int)id];
            cursors[(int)id] = (i + 1) % pool.Length;

            ParticleSystem ps = pool[i];
            Transform t = ps.transform;
            if (parent != null)
            {
                t.SetParent(parent, false);
                t.localPosition = parent.InverseTransformPoint(position);
                t.rotation = rotation;
            }
            else
            {
                if (t.parent != root) t.SetParent(root, false);
                t.SetPositionAndRotation(position, rotation);
            }
            t.localScale = Vector3.one * scale;
            ps.Clear(true);
            ps.Play(true);
            if (flashes[(int)id][i] != null) flashes[(int)id][i].Trigger();
        }

        // ---------- Decals ----------

        void BuildDecals()
        {
            if (decalMaterial == null) return;
            Mesh mesh = BuildSplatMesh();
            decals = new Transform[maxDecals];
            decalBorn = new float[maxDecals];
            decalScale = new Vector3[maxDecals];
            var holder = new GameObject("[BloodDecals]").transform;
            holder.SetParent(root, false);
            for (int i = 0; i < maxDecals; i++)
            {
                var go = new GameObject("Decal_" + i);
                go.transform.SetParent(holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = decalMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;
                go.SetActive(false);
                decals[i] = go.transform;
            }
        }

        /// <summary>Mancha irregular de 11 lados (estilo low poly), plana em XZ.</summary>
        static Mesh BuildSplatMesh()
        {
            const int sides = 11;
            var rng = new System.Random(7);
            var verts = new Vector3[sides + 1];
            var tris = new int[sides * 3];
            verts[0] = Vector3.zero;
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                float r = 0.35f + (float)rng.NextDouble() * 0.65f;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * r * 0.5f, 0f, Mathf.Sin(a) * r * 0.5f);
                tris[i * 3] = 0;
                tris[i * 3 + 1] = (i + 1) % sides + 1;
                tris[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh { name = "BloodSplat", vertices = verts, triangles = tris };
            var normals = new Vector3[verts.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        void PlaceDecal(Vector3 nearPoint, float sizeMultiplier)
        {
            if (decals == null) return;
            if (!Physics.Raycast(nearPoint + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 4f, groundMask, QueryTriggerInteraction.Ignore)) return;
            if (hit.normal.y < 0.7f) return;

            int i = decalCursor;
            decalCursor = (decalCursor + 1) % decals.Length;
            Transform t = decals[i];
            float s = UnityEngine.Random.Range(decalSize.x, decalSize.y) * sizeMultiplier;
            decalScale[i] = new Vector3(s * UnityEngine.Random.Range(0.8f, 1.25f), 1f, s);
            decalBorn[i] = Time.time;
            t.SetPositionAndRotation(hit.point + hit.normal * (0.012f + i * 0.0002f),
                Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            t.localScale = decalScale[i];
            t.gameObject.SetActive(true);
        }

        void Update()
        {
            if (decals == null) return;
            float now = Time.time;
            for (int i = 0; i < decals.Length; i++)
            {
                Transform t = decals[i];
                if (!t.gameObject.activeSelf) continue;
                float age = now - decalBorn[i];
                if (age >= decalLifetime) { t.gameObject.SetActive(false); continue; }
                float fade = Mathf.Clamp01((decalLifetime - age) / 1.5f);
                float grow = Mathf.Clamp01(age / 0.15f);
                t.localScale = new Vector3(decalScale[i].x * grow * fade, 1f, decalScale[i].z * grow * fade);
            }
        }
    }
}
