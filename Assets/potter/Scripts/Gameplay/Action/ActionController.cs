using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Potter
{
    /// <summary>Sets up one fight, decides win or loss and returns to surgery.</summary>
    public sealed class ActionController : MonoBehaviour
    {
        [SerializeField] private CaseCatalogSO catalog;
        [SerializeField] private Transform arena;
        [SerializeField] private ActionView view;
        [SerializeField] private ActionPlayer player;
        [SerializeField] private GermEnemy meleePrefab;
        [SerializeField] private GermEnemy rangedPrefab;
        [SerializeField] private OrganSite organPrefab;
        [SerializeField] private BleedZone bleedPrefab;
        [SerializeField] private Transform[] organPoints;
        [SerializeField] private Transform[] bleedPoints;
        [SerializeField] private Transform[] enemyPoints;
        [SerializeField] private string surgerySceneName = "SurgeryScene";
        [SerializeField] private string hospitalSceneName = "HospitalScene";

        private const float EndPause = 2f;

        private readonly List<GermEnemy> enemies = new List<GermEnemy>();
        private readonly List<OrganSite> organs = new List<OrganSite>();
        private readonly List<BleedZone> bleeds = new List<BleedZone>();
        private NavMeshData navData;
        private NavMeshDataInstance navInstance;
        private ActionOutcome outcome;
        private float endTimer;

        public bool Running => outcome == ActionOutcome.None;
        public ActionPlayer Player => player;
        public IReadOnlyList<GermEnemy> Enemies => enemies;
        public IReadOnlyList<OrganSite> Organs => organs;
        public IReadOnlyList<BleedZone> Bleeds => bleeds;
        public float PatientBlood { get; private set; }

        public int OrgansLeft => organs.FindAll(o => !o.Repaired).Count;

        private void Start()
        {
            // Pressing Play directly in ActionScene uses the first case.
            if (CaseSession.SelectedCase == null) CaseSession.SelectedCase = catalog.Cases[0];
            if (CaseSession.Run == null) CaseSession.Run = new SurgeryRun();

            var difficulty = CaseSession.SelectedCase.difficulty;
            PatientBlood = Mathf.Max(CaseSession.Run.blood, ActionRules.MinStartBlood);

            BuildNavMesh();
            player.Init(this);
            Spawn(organPrefab, organPoints, ActionRules.OrganCount(difficulty), organs);
            Spawn(bleedPrefab, bleedPoints, ActionRules.BleedCount(difficulty), bleeds);
            SpawnEnemies(meleePrefab, ActionRules.MeleeCount(difficulty), 0);
            SpawnEnemies(rangedPrefab, ActionRules.RangedCount(difficulty), ActionRules.MeleeCount(difficulty));
            view.Build();
        }

        private void OnDestroy()
        {
            if (navInstance.valid) navInstance.Remove();
        }

        private void Update()
        {
            if (UnifiedInputAdapter.CancelPressed)
            {
                CaseSession.Run = null;
                SceneManager.LoadScene(hospitalSceneName);
                return;
            }

            if (!Running)
            {
                if ((endTimer -= Time.deltaTime) <= 0f) SceneManager.LoadScene(surgerySceneName);
                return;
            }

            var position = player.transform.position;
            PatientBlood = Mathf.Max(0f, PatientBlood - bleeds.Count * ActionRules.BloodDrainPerBleed * Time.deltaTime);
            foreach (var bleed in bleeds)
                if (bleed.Contains(position)) player.Health.Damage(bleed.DamagePerSecond * Time.deltaTime);

            var organ = organs.Find(o => !o.Repaired && o.InReach(position));
            foreach (var other in organs)
                other.Tick(other == organ && UnifiedInputAdapter.InteractHeld, Time.deltaTime);

            view.Refresh(this, organ);

            var result = ActionRules.Evaluate(player.Health.Current, PatientBlood, OrgansLeft);
            if (result != ActionOutcome.None) Finish(result);
        }

        public void Finish(ActionOutcome result)
        {
            if (!Running || result == ActionOutcome.None) return;
            outcome = result;
            endTimer = EndPause;
            CaseSession.Run.actionOutcome = result;
            CaseSession.Run.blood = PatientBlood;
            view.ShowResult(result);
        }

        public void Remove(GermEnemy enemy) => enemies.Remove(enemy);

        public void Stabilize(BleedZone bleed)
        {
            if (!bleeds.Remove(bleed)) return;
            PatientBlood = Mathf.Min(100f, PatientBlood + ActionRules.BloodPerStabilize);
            Destroy(bleed.gameObject);
        }

        public GermEnemy NearestEnemy(Vector3 from, float range) => Nearest(enemies, from, range);

        public BleedZone NearestBleed(Vector3 from, float range) => Nearest(bleeds, from, range);

        public Health PlayerWithin(Vector3 point, float radius)
        {
            var offset = player.transform.position - point;
            offset.y = 0f;
            return offset.sqrMagnitude <= radius * radius ? player.Health : null;
        }

        /// <summary>True if a wall or block of the arena is within the next step of a shot.</summary>
        public bool HitsObstacle(Vector3 from, Vector3 direction, float distance)
        {
            return Physics.Raycast(from + Vector3.up * 0.5f, direction, out var hit, distance)
                   && hit.transform.IsChildOf(arena);
        }

        private static T Nearest<T>(List<T> items, Vector3 from, float range) where T : Component
        {
            T best = null;
            var bestSqr = range * range;
            foreach (var item in items)
            {
                var offset = item.transform.position - from;
                offset.y = 0f;
                if (offset.sqrMagnitude > bestSqr) continue;
                best = item;
                bestSqr = offset.sqrMagnitude;
            }
            return best;
        }

        /// <summary>Built when the fight starts, from the arena's colliders.</summary>
        private void BuildNavMesh()
        {
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(arena, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);
            navData = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources,
                new Bounds(Vector3.zero, new Vector3(40f, 10f, 40f)), Vector3.zero, Quaternion.identity);
            navInstance = NavMesh.AddNavMeshData(navData);
        }

        private static void Spawn<T>(T prefab, Transform[] points, int count, List<T> into) where T : Component
        {
            for (var i = 0; i < Mathf.Min(count, points.Length); i++)
                into.Add(Instantiate(prefab, points[i].position, Quaternion.identity));
        }

        private void SpawnEnemies(GermEnemy prefab, int count, int firstPoint)
        {
            for (var i = 0; i < count; i++)
            {
                var point = enemyPoints[(firstPoint + i) % enemyPoints.Length].position;
                var enemy = Instantiate(prefab, point, Quaternion.identity);
                enemy.Init(this);
                enemies.Add(enemy);
            }
        }
    }
}
