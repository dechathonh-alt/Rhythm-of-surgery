using UnityEngine;

namespace Potter
{
    /// <summary>WASD movement on the XZ plane for the 2D sprite player in the 3D hospital.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class HubPlayerController : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float moveSpeed = 4f;
        [SerializeField] private SpriteRenderer body;

        private CharacterController controller;

        /// <summary>False while a menu is open.</summary>
        public bool CanMove { get; set; } = true;

        private void Awake() => controller = GetComponent<CharacterController>();

        private void Update()
        {
            var input = CanMove ? UnifiedInputAdapter.Move : Vector2.zero;
            controller.SimpleMove(new Vector3(input.x, 0f, input.y) * moveSpeed);

            if (body != null && input.x != 0f) body.flipX = input.x < 0f;
        }
    }
}
