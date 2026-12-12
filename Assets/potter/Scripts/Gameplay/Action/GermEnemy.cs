using UnityEngine;
using UnityEngine.AI;

namespace Potter
{
    /// <summary>A germ that chases to bite, or keeps its distance and spits.</summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public sealed class GermEnemy : MonoBehaviour
    {
        [SerializeField] private bool ranged;
        [SerializeField] private float damage = 8f;
        [SerializeField] private float attackRange = 1.1f;
        [SerializeField] private float attackInterval = 1.2f;
        [SerializeField] private float keepDistance = 5f;
        [SerializeField] private Projectile shotPrefab;

        private NavMeshAgent agent;
        private ActionController arena;
        private Cooldown attack;
        private float repath;

        public Health Health { get; private set; }

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.updateRotation = false; // the sprite keeps facing the camera
            Health = GetComponent<Health>();
        }

        public void Init(ActionController owner)
        {
            arena = owner;
            // Biters stop just inside reach, so they do not stand on top of the surgeon.
            if (!ranged) agent.stoppingDistance = attackRange * 0.75f;
            Health.Died += () =>
            {
                arena.Remove(this);
                Destroy(gameObject);
            };
            attack.TryUse(Time.time, 1.5f); // a moment to react when the fight starts
        }

        private void Update()
        {
            if (arena == null || !agent.isOnNavMesh) return;
            if (!arena.Running)
            {
                agent.isStopped = true;
                return;
            }

            var target = arena.Player.transform.position;
            var offset = target - transform.position;
            offset.y = 0f;
            var distance = offset.magnitude;

            if ((repath -= Time.deltaTime) <= 0f)
            {
                repath = 0.25f;
                var goal = ranged ? target - offset.normalized * keepDistance : target;
                agent.SetDestination(goal);
            }

            if (distance > attackRange || !attack.TryUse(Time.time, attackInterval)) return;

            if (ranged)
                Instantiate(shotPrefab, transform.position, Quaternion.identity)
                    .Launch(arena, offset, damage, false);
            else
                arena.Player.Health.Damage(damage);
        }
    }
}
