using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Game juice de câmera e arma, 100% orientado a eventos:
    ///  • Screen shake via Cinemachine Impulse (tiro proporcional a WeaponData.screenShake, explosões por distância, dano no player).
    ///  • Recuo visual do modelo da arma (coice para trás + empinada do cano) com retorno suave.
    ///  • Hit stop: congelamento de poucos milissegundos em kills e ao tomar dano.
    /// Requer um CinemachineImpulseListener na CinemachineCamera.
    /// </summary>
    public class CameraJuice : MonoBehaviour
    {
        [Header("Screen Shake (Cinemachine Impulse)")]
        [SerializeField] CinemachineImpulseSource weaponImpulse;
        [SerializeField] CinemachineImpulseSource explosionImpulse;
        [SerializeField] float explosionMaxDistance = 28f;
        [SerializeField] float playerHurtShake = 0.45f;

        [Header("Recuo visual da arma")]
        [SerializeField] float recoilReturnSpeed = 16f;
        [Tooltip("Tremor de câmera a cada disparo (Cinemachine Impulse). Explosões e dano continuam tremendo.")]
        [SerializeField] bool weaponShakeEnabled = false;
        [SerializeField] bool animateWeaponModel = false;

        [Header("Hit Stop")]
        [SerializeField] float killHitStop = 0.035f;
        [SerializeField] float hurtHitStop = 0.07f;
        [SerializeField, Range(0f, 0.5f)] float hitStopTimeScale = 0.05f;
        [SerializeField] float hitStopCooldown = 0.12f;

        readonly Dictionary<Transform, Pose> basePoses = new Dictionary<Transform, Pose>();
        Transform recoilModel;
        WeaponData recoilData;
        float recoil;
        float nextHitStop;
        bool inHitStop;

        void OnEnable()
        {
            GameEvents.WeaponFired += OnWeaponFired;
            GameEvents.Explosion += OnExplosion;
            GameEvents.ZombieKilled += OnZombieKilled;
            GameEvents.PlayerDamaged += OnPlayerDamaged;
        }

        void OnDisable()
        {
            GameEvents.WeaponFired -= OnWeaponFired;
            GameEvents.Explosion -= OnExplosion;
            GameEvents.ZombieKilled -= OnZombieKilled;
            GameEvents.PlayerDamaged -= OnPlayerDamaged;
            if (inHitStop && GameManager.IsGameplayActive) Time.timeScale = 1f;
        }

        void OnWeaponFired(WeaponData data, Transform model, Vector3 origin)
        {
            // Tremor de câmera no disparo desligado por padrão (pedido de design: só o coice da arma/mira).
            if (weaponShakeEnabled && weaponImpulse != null && data.screenShake > 0f)
            {
                var v = new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0.6f, 1f), -0.4f);
                weaponImpulse.GenerateImpulseWithVelocity(v * data.screenShake);
            }

            // O coice do modelo agora é feito pelo PlayerWeaponRig (mola + IK dos braços). Mantido para armas sem rig.
            if (model == null || !animateWeaponModel) return;
            if (model != recoilModel) RestoreModel();
            if (!basePoses.ContainsKey(model)) basePoses[model] = new Pose(model.localPosition, model.localRotation);
            recoilModel = model;
            recoilData = data;
            recoil = 1f;
        }

        void RestoreModel()
        {
            if (recoilModel != null && basePoses.TryGetValue(recoilModel, out Pose p))
                recoilModel.SetLocalPositionAndRotation(p.position, p.rotation);
            recoilModel = null;
        }

        void LateUpdate()
        {
            if (recoilModel == null || recoilData == null) return;
            recoil = Mathf.Lerp(recoil, 0f, 1f - Mathf.Exp(-recoilReturnSpeed * Time.deltaTime));
            Pose p = basePoses[recoilModel];
            recoilModel.SetLocalPositionAndRotation(
                p.position + Vector3.back * (recoilData.kickBack * recoil),
                p.rotation * Quaternion.Euler(-recoilData.kickAngle * recoil, 0f, 0f));
        }

        void OnExplosion(Vector3 position, float radius, float intensity)
        {
            if (explosionImpulse == null) return;
            Camera cam = Camera.main;
            float d = cam != null ? Vector3.Distance(cam.transform.position, position) : 0f;
            float falloff = 1f - Mathf.Clamp01(d / explosionMaxDistance);
            if (falloff <= 0f) return;
            explosionImpulse.GenerateImpulseWithVelocity(Random.onUnitSphere * (intensity * falloff * 1.6f));
        }

        void OnZombieKilled(Vector3 position, int score) => HitStop(killHitStop);

        void OnPlayerDamaged()
        {
            if (explosionImpulse != null) explosionImpulse.GenerateImpulseWithVelocity(Random.onUnitSphere * playerHurtShake);
            HitStop(hurtHitStop);
        }

        void HitStop(float duration)
        {
            if (duration <= 0f || inHitStop || !GameManager.IsGameplayActive || Time.unscaledTime < nextHitStop) return;
            nextHitStop = Time.unscaledTime + hitStopCooldown;
            StartCoroutine(HitStopRoutine(duration));
        }

        IEnumerator HitStopRoutine(float duration)
        {
            inHitStop = true;
            Time.timeScale = hitStopTimeScale;
            yield return new WaitForSecondsRealtime(duration);
            if (GameManager.IsGameplayActive) Time.timeScale = 1f;
            inHitStop = false;
        }
    }
}
