using UnityEngine;

namespace Potter
{
    /// <summary>One surgical tool that can be owned and taken into surgery.</summary>
    [CreateAssetMenu(fileName = "Tool_", menuName = "Potter/Tool")]
    public sealed class ToolSO : ScriptableObject
    {
        [Tooltip("Stable save key. Do not change after players have saves.")]
        public string toolId;
        public string displayName;
        [TextArea] public string description;
        [Min(0)] public int price;
        [Tooltip("Given to the player for free.")]
        public bool starter;
        public Sprite icon;

        [Header("Use in surgery")]
        [Tooltip("How long the effect lasts. 0 means it happens at once.")]
        [Min(0)] public float activeSeconds;
        [Tooltip("Time from one use to the next.")]
        [Min(0)] public float rechargeSeconds;
    }
}
