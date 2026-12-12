using UnityEngine;

namespace Potter
{
    /// <summary>A damaged organ. Hold E beside it to repair.</summary>
    public sealed class OrganSite : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float reach = 1.8f;
        [SerializeField] private Renderer visual;
        [SerializeField] private Material repairedMaterial;

        private RepairProgress progress;

        public bool Repaired => progress.Done;
        public float Fraction => progress.Fraction;

        public bool InReach(Vector3 point)
        {
            var offset = point - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= reach * reach;
        }

        public void Tick(bool holding, float deltaTime)
        {
            if (progress.Tick(holding, deltaTime)) visual.sharedMaterial = repairedMaterial;
        }
    }
}
