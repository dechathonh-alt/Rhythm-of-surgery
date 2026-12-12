using UnityEngine;

namespace Potter
{
    /// <summary>A pool of blood. It hurts the surgeon standing in it and drains the patient.</summary>
    public sealed class BleedZone : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float radius = 1.3f;
        [SerializeField, Min(0f)] private float damagePerSecond = 6f;

        public float Radius => radius;
        public float DamagePerSecond => damagePerSecond;

        public bool Contains(Vector3 point)
        {
            var offset = point - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= radius * radius;
        }
    }
}
