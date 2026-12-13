using UnityEngine;

namespace Potter
{
    /// <summary>Scales a 1920 x 1080 picture stage so it covers the screen at any shape.</summary>
    public sealed class StageFit : MonoBehaviour
    {
        private void OnEnable() => Fit();
        private void Update() => Fit();

        private void Fit()
        {
            var parent = transform.parent as RectTransform;
            if (parent == null) return;
            var size = parent.rect.size;
            if (size.x <= 0f || size.y <= 0f) return;
            var scale = Mathf.Max(size.x / 1920f, size.y / 1080f);
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
