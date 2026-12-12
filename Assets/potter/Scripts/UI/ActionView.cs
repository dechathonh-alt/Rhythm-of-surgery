using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>Greybox HUD for the fight, built in code.</summary>
    public sealed class ActionView : MonoBehaviour
    {
        private Font font;
        private Text status, tools, hint, result;

        public void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            status = Label(36, new Vector2(0, 500));
            tools = Label(28, new Vector2(0, 450));
            hint = Label(40, new Vector2(0, -410));
            hint.color = new Color32(251, 191, 36, 255);
            Label(26, new Vector2(0, -500)).text =
                "WASD: move   J: scalpel   K: syringe   Space: dash   Q: gauze on blood   Hold E: repair organ   Esc: leave";
            result = Label(72, Vector2.zero);
        }

        public void Refresh(ActionController fight, OrganSite nearOrgan)
        {
            var player = fight.Player;
            var total = fight.Organs.Count;
            status.text = $"You {player.Health.Current:0} HP      Patient blood {fight.PatientBlood:0}%      " +
                          $"Organs repaired {total - fight.OrgansLeft}/{total}      Germs {fight.Enemies.Count}";
            tools.text = $"Scalpel {Ready(player.MeleeWait)}    Syringe {Ready(player.ShotWait)}    " +
                         $"Dash {Ready(player.DashWait)}    Gauze {Ready(player.StabilizeWait)}";
            hint.text = nearOrgan == null ? ""
                : nearOrgan.Fraction > 0f ? $"Repairing {nearOrgan.Fraction * 100f:0}%"
                : $"Hold E for {ActionRules.OrganRepairHoldSeconds} s to repair";
        }

        public void ShowResult(ActionOutcome outcome)
        {
            hint.text = "";
            result.text = outcome == ActionOutcome.Won ? "ORGANS STABLE\nBack to surgery" : "PATIENT LOST";
        }

        private static string Ready(float wait) => wait <= 0f ? "ready" : $"{wait:0.0}s";

        private Text Label(int size, Vector2 position)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(transform, false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(1850, 200);
            rect.anchoredPosition = position;
            var label = go.GetComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            return label;
        }
    }
}
