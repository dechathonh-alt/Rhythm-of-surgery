using System.Collections.Generic;

namespace Potter
{
    public static class ToolIds
    {
        public const string Forceps = "forceps";
        public const string Scissors = "scissors";
        public const string Hemostat = "hemostat";
        public const string SuctionTip = "suction_tip";
        public const string BoneSaw = "bone_saw";
    }

    /// <summary>How strong each tool is. Times are set on the tool assets.</summary>
    public static class ToolRules
    {
        public const float HemostatBlood = 15f;
        public const float ForcepsCircleScale = 1.2f;
        public const float SuctionBloodPerMiss = 6f;
        public const int ScissorsMaxBlood = 10;
    }

    /// <summary>
    /// The carried tools, in number-key order, with their timers. The caller passes the clock,
    /// so it works with song time.
    /// </summary>
    public sealed class ToolBelt
    {
        private readonly List<ToolSO> tools = new List<ToolSO>();
        private readonly List<double> activeUntil = new List<double>();
        private readonly List<double> readyAt = new List<double>();

        public int Count => tools.Count;
        public ToolSO this[int slot] => tools[slot];

        public ToolBelt(IEnumerable<string> equippedIds, IReadOnlyList<ToolSO> catalog)
        {
            foreach (var id in equippedIds)
            foreach (var tool in catalog)
            {
                if (tool.toolId != id || tools.Count >= Inventory.MaxLoadout) continue;
                tools.Add(tool);
                activeUntil.Add(double.NegativeInfinity);
                readyAt.Add(double.NegativeInfinity);
            }
        }

        /// <summary>The loadout from the save file. Empty if there is no tool catalog.</summary>
        public static ToolBelt FromSave()
        {
            var catalog = ToolCatalogSO.Load();
            if (catalog == null) return new ToolBelt(new string[0], new ToolSO[0]);
            var data = SaveStore.Update(save => Inventory.Normalize(save, catalog.Tools));
            return new ToolBelt(data.equippedTools, catalog.Tools);
        }

        public int SlotOf(string toolId) => tools.FindIndex(t => t.toolId == toolId);

        public float ActiveLeft(int slot, double now) => (float)System.Math.Max(0.0, activeUntil[slot] - now);
        public float RechargeLeft(int slot, double now) => (float)System.Math.Max(0.0, readyAt[slot] - now);

        public bool IsActive(string toolId, double now)
        {
            var slot = SlotOf(toolId);
            return slot >= 0 && now < activeUntil[slot];
        }

        /// <summary>True if the slot's key would do something now.</summary>
        public bool CanUse(int slot, double now) => slot >= 0 && slot < tools.Count && now >= readyAt[slot];

        /// <summary>Starts the effect and the recharge.</summary>
        public void Use(int slot, double now)
        {
            activeUntil[slot] = now + tools[slot].activeSeconds;
            readyAt[slot] = now + tools[slot].rechargeSeconds;
        }
    }
}
