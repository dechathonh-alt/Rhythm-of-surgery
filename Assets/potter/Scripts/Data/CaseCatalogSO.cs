using System.Collections.Generic;
using UnityEngine;

namespace Potter
{
    /// <summary>Ordered list of the cases offered at the Case File Desk.</summary>
    [CreateAssetMenu(fileName = "CaseCatalog", menuName = "Potter/Case Catalog")]
    public sealed class CaseCatalogSO : ScriptableObject
    {
        [SerializeField] private List<CaseFileSO> cases = new List<CaseFileSO>();

        public IReadOnlyList<CaseFileSO> Cases => cases;

        public CaseFileSO Find(string caseId) => cases.Find(c => c != null && c.caseId == caseId);
    }
}
