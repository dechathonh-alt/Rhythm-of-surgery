using System.Collections.Generic;

namespace Potter
{
    /// <summary>Rules for buying tools and filling the loadout. Changes the save data only.</summary>
    public static class Inventory
    {
        public const int MaxLoadout = 5;

        /// <summary>Gives the starter tools and drops anything that breaks the rules.</summary>
        public static void Normalize(CaseSaveData data, IReadOnlyList<ToolSO> tools)
        {
            var known = new HashSet<string>();
            foreach (var tool in tools) known.Add(tool.toolId);
            var seen = new HashSet<string>();
            // Old saves may carry tools that are no longer in the game.
            data.equippedTools.RemoveAll(id => !known.Contains(id) || !seen.Add(id));

            foreach (var tool in tools)
                if (tool.starter && !data.ownedTools.Contains(tool.toolId))
                {
                    data.ownedTools.Add(tool.toolId);
                    // A new starter is equipped once. After that the player's choice is kept.
                    if (data.equippedTools.Count < MaxLoadout) data.equippedTools.Add(tool.toolId);
                }

            data.equippedTools.RemoveAll(id => !data.ownedTools.Contains(id));
            if (data.equippedTools.Count > MaxLoadout)
                data.equippedTools.RemoveRange(MaxLoadout, data.equippedTools.Count - MaxLoadout);
        }

        public static bool TryBuy(CaseSaveData data, ToolSO tool)
        {
            if (data.ownedTools.Contains(tool.toolId) || data.coins < tool.price) return false;
            data.coins -= tool.price;
            data.ownedTools.Add(tool.toolId);
            return true;
        }

        /// <summary>Takes a tool out, or puts it in if it is owned and a slot is free.</summary>
        public static bool TryToggle(CaseSaveData data, ToolSO tool)
        {
            if (data.equippedTools.Remove(tool.toolId)) return true;
            if (!data.ownedTools.Contains(tool.toolId) || data.equippedTools.Count >= MaxLoadout) return false;
            data.equippedTools.Add(tool.toolId);
            return true;
        }
    }
}
