using System.Collections.Generic;
using UnityEngine;

namespace Potter
{
    /// <summary>Ordered list of the tools in the shop. The asset is Resources/ToolCatalog.</summary>
    [CreateAssetMenu(fileName = "ToolCatalog", menuName = "Potter/Tool Catalog")]
    public sealed class ToolCatalogSO : ScriptableObject
    {
        [SerializeField] private List<ToolSO> tools = new List<ToolSO>();

        public IReadOnlyList<ToolSO> Tools => tools;

        public static ToolCatalogSO Load() => Resources.Load<ToolCatalogSO>("ToolCatalog");
    }
}
