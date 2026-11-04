using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Zumbi Cuspidor: mantém distância, para com linha de visada e cospe ácido em arco (AcidBlob).
    /// Se o alvo chega muito perto, volta ao golpe corpo a corpo do ZombieAI.
    /// </summary>
    public class ZombieSpitter : ZombieBehaviour
    {
        [SerializeField] AcidBlob blobPrefab;
        [SerializeField] Transform mouth;
        [SerializeField] float preferredMin = 6f;
        [SerializeField] float preferredMax = 13f;
        [SerializeField] float cooldown = 2.8f;
        [SerializeField] float windup = 0.45f;
        [SerializeField] float blobSpeed = 13f;
        [SerializeField] LayerMask sightMask;

        float nextSpit, spitAt = -1f, nextSight;
        bool hasSight;

        public override void OnSpawned()
        {
            spitAt = -1f;
            nextSpit = Time.time + Random.Range(0.5f, cooldown);
        }

        bool InRange(Transform goal, float distance)
        {
            if (distance > preferredMax || distance < preferredMin * 0.45f) return false;
            if (Time.time >= nextSight)
            {
                nextSight = Time.time + 0.25f;
                Vector3 eye = MouthPosition();
                hasSight = !Physics.Linecast(eye, goal.position + Vector3.up * 1.2f, sightMask, QueryTriggerInteraction.Ignore);
            }
            return hasSight;
        }

        Vector3 MouthPosition() => mouth != null ? mouth.position : transform.position + Vector3.up * 1.5f + transform.forward * 0.3f;

        public override bool HoldPosition(Transform goal, float distance) => spitAt > 0f || (InRange(goal, distance) && distance <= preferredMax * 0.85f);

        public override bool TryAttack(Transform goal, float distance, float now)
        {
            if (spitAt > 0f)
            {
                if (now >= spitAt) { spitAt = -1f; Spit(goal); }
                return true;
            }
            if (InRange(goal, distance) && now >= nextSpit)
            {
                spitAt = now + windup;
                nextSpit = now + cooldown;
                Zombie.PlayAttackAnimation();
                SoundManager.PlayAt(SoundId.ZombieGrowl, transform.position);
                return true;
            }
            return distance >= preferredMin * 0.45f;    // de perto: deixa o ZombieAI morder
        }

        void Spit(Transform goal)
        {
            if (blobPrefab == null) return;
            Vector3 origin = MouthPosition();
            // mira um pouco à frente se o alvo estiver se movendo (CharacterController)
            Vector3 target = goal.position + Vector3.up * 0.9f;
            var cc = goal.GetComponent<CharacterController>();
            float flight = Mathf.Clamp(Vector3.Distance(origin, target) / blobSpeed, 0.45f, 1.4f);
            if (cc != null) target += Vector3.ProjectOnPlane(cc.velocity, Vector3.up) * flight * 0.6f;
            Vector3 g = Physics.gravity * AcidBlob.GravityScale;
            Vector3 v = (target - origin) / flight - 0.5f * g * flight;
            AcidBlob blob = Instantiate(blobPrefab, origin, Quaternion.identity);
            blob.Launch(v, Zombie);
        }
    }
}
