using Unity.Cinemachine;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Câmera over-the-shoulder tática (Cinemachine ThirdPersonFollow) com perfis por estado:
    ///   Explorar (FOV 60, player no canto esquerdo) · Mirar (zoom no ombro, FOV 46) ·
    ///   Sprint (abre FOV p/ sensação de velocidade) · Agachado (mais próxima; a altura vem do CameraTarget).
    /// Interpolação suave e independente de framerate.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    public class TacticalCamera : MonoBehaviour
    {
        [System.Serializable]
        public struct Profile
        {
            public Vector3 shoulderOffset;
            public float distance;
            public float verticalArm;
            public float fov;
        }

        [SerializeField] PlayerController player;
        // Distâncias abertas o bastante para ler a horda em volta sem perder a pegada de ombro.
        [SerializeField] Profile explore = new Profile { shoulderOffset = new Vector3(0.62f, 0.3f, 0f), distance = 3.3f, verticalArm = 0.45f, fov = 60f };
        [SerializeField] Profile aim = new Profile { shoulderOffset = new Vector3(0.65f, 0.2f, 0f), distance = 1.8f, verticalArm = 0.3f, fov = 46f };
        [SerializeField] Profile sprint = new Profile { shoulderOffset = new Vector3(0.55f, 0.32f, 0f), distance = 3.8f, verticalArm = 0.45f, fov = 67f };
        [SerializeField] Profile crouch = new Profile { shoulderOffset = new Vector3(0.6f, 0.25f, 0f), distance = 2.9f, verticalArm = 0.35f, fov = 57f };
        [Tooltip("Primeira pessoa (V): câmera no olho (CameraTarget fica no centro do corpo, 1,55 m).")]
        [SerializeField] Profile firstPerson = new Profile { shoulderOffset = new Vector3(0f, 0.13f, 0.14f), distance = 0f, verticalArm = 0f, fov = 72f };
        [SerializeField] Profile firstPersonAim = new Profile { shoulderOffset = new Vector3(0f, 0.13f, 0.14f), distance = 0f, verticalArm = 0f, fov = 58f };
        [SerializeField] float firstPersonNearClip = 0.04f;
        [SerializeField] float thirdPersonNearClip = 0.1f;
        [SerializeField] float blendSpeed = 9f;
        [SerializeField] float aimBlendSpeed = 14f;

        CinemachineCamera cam;
        CinemachineThirdPersonFollow follow;
        Profile current;
        bool wasFirstPerson;
        Vector3 thirdPersonDamping;

        void Awake()
        {
            cam = GetComponent<CinemachineCamera>();
            follow = GetComponent<CinemachineThirdPersonFollow>();
            if (follow != null) thirdPersonDamping = follow.Damping;
            current = explore;
            Apply();
        }

        void LateUpdate()
        {
            if (player == null) return;
            Profile target = player.IsFirstPerson ? (player.IsAiming ? firstPersonAim : firstPerson)
                           : player.IsAiming ? aim : player.IsSprinting ? sprint : player.IsCrouching ? crouch : explore;
            // troca de vista: rápida (sem "voar" pelo corpo do personagem)
            bool switching = player.IsFirstPerson != wasFirstPerson;
            wasFirstPerson = player.IsFirstPerson;
            if (switching) current = target;
            cam.Lens.NearClipPlane = player.IsFirstPerson ? firstPersonNearClip : thirdPersonNearClip;
            if (follow != null)
            {
                follow.Damping = player.IsFirstPerson ? Vector3.zero : thirdPersonDamping;      // olho preso à cabeça
                follow.AvoidObstacles.Enabled = !player.IsFirstPerson;
            }
            float speed = player.IsAiming ? aimBlendSpeed : blendSpeed;
            float k = 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime);

            current.shoulderOffset = Vector3.Lerp(current.shoulderOffset, target.shoulderOffset, k);
            current.distance = Mathf.Lerp(current.distance, target.distance, k);
            current.verticalArm = Mathf.Lerp(current.verticalArm, target.verticalArm, k);
            current.fov = Mathf.Lerp(current.fov, target.fov, k);
            Apply();
        }

        void Apply()
        {
            if (follow != null)
            {
                follow.ShoulderOffset = current.shoulderOffset;
                follow.CameraDistance = current.distance;
                follow.VerticalArmLength = current.verticalArm;
            }
            cam.Lens.FieldOfView = current.fov;
        }
    }
}
