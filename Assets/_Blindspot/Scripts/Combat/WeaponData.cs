using UnityEngine;

namespace Blindspot
{
    public enum FireMode { SemiAuto, FullAuto }

    /// <summary>Coreografia da recarga no PlayerWeaponRig.</summary>
    public enum ReloadStyle
    {
        Magazine,   // tira o pente, pega outro no colete, encaixa e puxa o ferrolho/slide
        Shells,     // cartucho a cartucho pela janela de carga + bombeia a telha (shotgun)
        Belt        // metralhadora de fita: abre a tampa (Cover), troca a caixa (Mag) da cintura, fecha a tampa e arma o ferrolho
    }

    /// <summary>Cápsula ejetada a cada disparo (VFXManager.EjectShell).</summary>
    public enum ShellKind { None, Pistol, Rifle, ShotgunHull }

    /// <summary>Configuração de uma arma (ScriptableObject). Crie via: Create > Blindspot > Weapon Data.</summary>
    [CreateAssetMenu(fileName = "Weapon_", menuName = "Blindspot/Weapon Data")]
    public class WeaponData : ScriptableObject
    {
        [Header("Identidade")]
        public string displayName = "Pistola";
        public GameObject modelPrefab;
        public Vector3 modelLocalEuler;

        [Header("Disparo")]
        public FireMode fireMode = FireMode.SemiAuto;
        [Tooltip("Disparos por segundo.")] public float fireRate = 5f;
        public float damage = 30f;
        [Tooltip(">1 = leque (shotgun).")] public int pelletsPerShot = 1;
        [Tooltip("Ângulo de dispersão em graus (meio-ângulo do leque para shotgun).")] public float spreadAngle = 1f;
        public float projectileSpeed = 90f;
        public float projectileLifetime = 1.2f;
        [Tooltip("Força de empurrão aplicada ao zumbi / ragdoll.")] public float knockback = 1.5f;

        [Header("Munição")]
        public bool infiniteAmmo = true;
        public int magazineSize = 12;
        [Tooltip("Magazine: tempo total. Shells: tempo por cartucho (+ 0,45 s de bombear).")]
        public float reloadTime = 1.2f;
        public ReloadStyle reloadStyle = ReloadStyle.Magazine;

        [Header("Progressão (Killstreak)")]
        [Tooltip("Combo necessário para desbloquear na partida. 0 = disponível desde o início.")]
        public int unlockAtStreak = 0;

        [Header("Game Juice")]
        [Tooltip("Recuo da câmera em graus (pitch).")] public float recoil = 1f;
        [Tooltip("Intensidade do screen shake (Cinemachine Impulse) por disparo.")] public float screenShake = 0.1f;
        [Tooltip("Coice do modelo para trás, em metros.")] public float kickBack = 0.03f;
        [Tooltip("Empinada do cano, em graus.")] public float kickAngle = 6f;
        [Tooltip("Desvio lateral aleatório do cano no recuo, em graus.")] public float recoilYaw = 1.5f;
        public float muzzleFlashScale = 1f;
        [Tooltip("Cápsula que sai pela janela de ejeção (empty Port do modelo).")]
        public ShellKind shellKind = ShellKind.Pistol;

        [Header("Empunhadura (PlayerWeaponRig)")]
        [Tooltip("Posição da arma relativa à base do pescoço, no espaço da mira (x direita, y cima, z frente).")]
        public Vector3 holdOffset = new Vector3(0.12f, -0.12f, 0.35f);
        [Tooltip("Giro do tronco (graus) para a postura de tiro: ombro esquerdo à frente em armas longas.")]
        public float stanceYaw = 10f;
        [Tooltip("Mão de apoio no Grip_L.")] public bool twoHanded = true;
        [Tooltip("Mão de apoio por baixo do cano (shotgun/SMG) em vez de envolver a empunhadura (pistola).")]
        public bool supportUnderBarrel = false;

        [Header("Áudio")]
        public SoundId shootSound = SoundId.ShootPistol;
    }
}
