using System;
using UnityEngine;

namespace Potter
{
    public sealed class Health : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float max = 100f;
        [SerializeField] private SpriteRenderer body;

        private float flash;

        public float Current { get; private set; }
        public bool Invulnerable { get; set; }
        public event Action Died;

        private void Awake() => Current = max;

        public void Damage(float amount)
        {
            if (Invulnerable || Current <= 0f) return;
            Current = Mathf.Max(0f, Current - amount);
            flash = 0.12f;
            if (Current <= 0f) Died?.Invoke();
        }

        private void Update()
        {
            if (body == null) return;
            flash -= Time.deltaTime;
            body.color = flash > 0f ? new Color(1f, 0.35f, 0.35f) : Color.white;
        }
    }
}
