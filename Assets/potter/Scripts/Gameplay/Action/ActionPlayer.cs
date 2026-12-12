using UnityEngine;

namespace Potter
{
    /// <summary>The surgeon inside the patient: move, scalpel, syringe, dash and gauze.</summary>
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    public sealed class ActionPlayer : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float moveSpeed = 4.5f;
        [SerializeField] private float dashSpeed = 16f;
        [SerializeField] private float dashSeconds = 0.18f;
        [SerializeField] private float dashCooldown = 1.2f;

        [Header("Scalpel (melee)")]
        [SerializeField] private float meleeDamage = 34f;
        [SerializeField] private float meleeRange = 1.8f;
        [SerializeField] private float meleeCooldown = 0.4f;

        [Header("Syringe (ranged)")]
        [SerializeField] private Projectile shotPrefab;
        [SerializeField] private float shotDamage = 20f;
        [SerializeField] private float shotCooldown = 0.8f;
        [SerializeField] private float aimRange = 8f;

        [Header("Gauze (stabilize)")]
        [SerializeField] private float stabilizeRange = 2.5f;
        [SerializeField] private float stabilizeCooldown = 6f;

        [SerializeField] private SpriteRenderer body;
        [SerializeField] private GameObject slashEffect;

        private CharacterController controller;
        private ActionController arena;
        private Vector3 facing = Vector3.forward;
        private Vector3 dashDirection;
        private float dashLeft, slashLeft;
        private Cooldown dash, melee, shot, stabilize;

        public Health Health { get; private set; }
        public float DashWait => dash.Remaining(Time.time);
        public float MeleeWait => melee.Remaining(Time.time);
        public float ShotWait => shot.Remaining(Time.time);
        public float StabilizeWait => stabilize.Remaining(Time.time);

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            Health = GetComponent<Health>();
            slashEffect.SetActive(false);
        }

        public void Init(ActionController owner) => arena = owner;

        private void Update()
        {
            if (arena == null || !arena.Running) return;

            var input = UnifiedInputAdapter.Move;
            var move = new Vector3(input.x, 0f, input.y);
            if (move != Vector3.zero) facing = move;
            if (input.x != 0f) body.flipX = input.x < 0f;

            if (UnifiedInputAdapter.DashPressed) TryDash();
            if (UnifiedInputAdapter.MeleePressed) TryMelee();
            if (UnifiedInputAdapter.ShootPressed) TryShoot();
            if (UnifiedInputAdapter.StabilizePressed) TryStabilize();

            var velocity = move * moveSpeed;
            if (dashLeft > 0f)
            {
                dashLeft -= Time.deltaTime;
                velocity = dashDirection * dashSpeed;
                if (dashLeft <= 0f) Health.Invulnerable = false;
            }
            controller.SimpleMove(velocity);

            if (slashLeft > 0f && (slashLeft -= Time.deltaTime) <= 0f) slashEffect.SetActive(false);
        }

        /// <summary>A short burst in the facing direction. Nothing can hurt the player during it.</summary>
        public bool TryDash()
        {
            if (!dash.TryUse(Time.time, dashCooldown)) return false;
            dashDirection = facing;
            dashLeft = dashSeconds;
            Health.Invulnerable = true;
            return true;
        }

        public bool TryMelee()
        {
            if (!melee.TryUse(Time.time, meleeCooldown)) return false;

            // Turn to the closest germ in reach, so keyboard aiming is not needed.
            var closest = arena.NearestEnemy(transform.position, meleeRange);
            if (closest != null) facing = Flat(closest.transform.position - transform.position);

            slashEffect.transform.position = transform.position + facing * 1f + Vector3.up * 0.5f;
            slashEffect.SetActive(true);
            slashLeft = 0.1f;

            for (var i = arena.Enemies.Count - 1; i >= 0; i--)
            {
                var offset = Flat(arena.Enemies[i].transform.position - transform.position, false);
                if (offset.magnitude <= meleeRange && Vector3.Dot(offset.normalized, facing) > -0.2f)
                    arena.Enemies[i].Health.Damage(meleeDamage);
            }
            return true;
        }

        public bool TryShoot()
        {
            if (!shot.TryUse(Time.time, shotCooldown)) return false;

            var target = arena.NearestEnemy(transform.position, aimRange);
            var direction = target != null ? Flat(target.transform.position - transform.position) : facing;
            var projectile = Instantiate(shotPrefab, transform.position, Quaternion.identity);
            projectile.Launch(arena, direction, shotDamage, true);
            return true;
        }

        /// <summary>Closes the nearest bleed in reach. The cooldown is only spent when one is there.</summary>
        public bool TryStabilize()
        {
            var bleed = arena.NearestBleed(transform.position, stabilizeRange);
            if (bleed == null || !stabilize.TryUse(Time.time, stabilizeCooldown)) return false;
            arena.Stabilize(bleed);
            return true;
        }

        private static Vector3 Flat(Vector3 v, bool normalize = true)
        {
            v.y = 0f;
            return normalize ? v.normalized : v;
        }
    }
}
