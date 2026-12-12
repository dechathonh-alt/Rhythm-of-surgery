using UnityEngine;

namespace Potter
{
    /// <summary>A straight shot. Hits are checked by distance, so no rigidbodies are needed.</summary>
    public sealed class Projectile : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float speed = 10f;
        [SerializeField, Min(0f)] private float hitRadius = 0.5f;
        [SerializeField, Min(0f)] private float lifetime = 2.5f;

        private ActionController arena;
        private Vector3 direction;
        private float damage;
        private bool fromPlayer;

        public void Launch(ActionController controller, Vector3 towards, float amount, bool playerShot)
        {
            arena = controller;
            direction = new Vector3(towards.x, 0f, towards.z).normalized;
            damage = amount;
            fromPlayer = playerShot;
        }

        private void Update()
        {
            if (arena == null || !arena.Running) return;

            var step = speed * Time.deltaTime;
            var blocked = arena.HitsObstacle(transform.position, direction, step);
            transform.position += direction * step;
            lifetime -= Time.deltaTime;

            var target = fromPlayer
                ? arena.NearestEnemy(transform.position, hitRadius)?.Health
                : arena.PlayerWithin(transform.position, hitRadius);

            if (target != null) target.Damage(damage);
            if (target != null || blocked || lifetime <= 0f) Destroy(gameObject);
        }
    }
}
