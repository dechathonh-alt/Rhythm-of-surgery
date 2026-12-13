using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>
    /// ToolPrep and PostOpShop: the five tools, to buy and to carry. After surgery it shows the
    /// result on top.
    /// </summary>
    public sealed class ToolShopController : ScreenBase
    {
        private IReadOnlyList<ToolSO> tools;
        private readonly List<Image> slotIcons = new List<Image>();
        private readonly List<Text> slotNames = new List<Text>();
        private readonly List<Text> slotKeys = new List<Text>();
        private readonly List<Text> states = new List<Text>();
        private readonly List<Image> cards = new List<Image>();
        private Text coins, message;
        private bool after;

        protected override void Build()
        {
            after = Flow.State == GameState.PostOpShop;
            tools = ToolCatalogSO.Load().Tools;

            var stage = ArtUi.Stage(transform);
            ArtUi.Full(stage, Art.tileBackground);
            var panel = UiKit.Card(transform, Vector2.zero, new Vector2(1740, 1000), UiKit.Pink).transform;

            Heading(panel);
            coins = UiKit.Title(panel, "", 36, new Vector2(620, 440), new Vector2(380, 60));
            coins.color = UiKit.Gold;

            UiKit.Label(panel, "CARRIED POWERS  (hold that tool in surgery, then press F)", 26, new Vector2(0, 232), new Vector2(900, 36))
                .color = UiKit.Ink;
            for (var i = 0; i < Inventory.MaxLoadout; i++)
            {
                var slot = UiKit.Card(panel, new Vector2((i - 2) * 250, 140), new Vector2(230, 140), UiKit.Cream).transform;
                slotIcons.Add(UiKit.Box(slot, new Vector2(10, 14), new Vector2(92, 92), Color.white));
                slotNames.Add(UiKit.Label(slot, "", 22, new Vector2(0, -46), new Vector2(214, 30)));
                slotNames[i].color = UiKit.Ink;
                slotKeys.Add(UiKit.Label(slot, "", 28, new Vector2(-80, 40), new Vector2(60, 40)));
                slotKeys[i].color = UiKit.Grape;
            }

            for (var i = 0; i < tools.Count && i < Inventory.MaxLoadout; i++) ToolCard(panel, i);

            message = UiKit.Label(panel, "", 28, new Vector2(0, -350), new Vector2(1500, 40));
            message.color = UiKit.Red;

            if (after)
            {
                UiKit.Button(panel, "Title", new Vector2(-320, -425), new Vector2(360, 90), UiKit.Cream,
                    () => Flow.Go(GameState.TitleHeart));
                UiKit.Button(panel, "Next Patient  (Enter)", new Vector2(220, -425), new Vector2(520, 90), UiKit.Mint, Confirm);
            }
            else
            {
                UiKit.Button(panel, "Back  (Esc)", new Vector2(-320, -425), new Vector2(360, 90), UiKit.Cream, Cancel);
                UiKit.Button(panel, "Start Surgery  (Enter)", new Vector2(220, -425), new Vector2(520, 90), UiKit.Mint, Confirm);
            }

            Refresh(SaveStore.Update(data => Inventory.Normalize(data, tools)));
        }

        private void Heading(Transform panel)
        {
            var file = Flow.SelectedCase;
            var result = Flow.Result;
            var title = !after ? "PREPARE TOOLS" : result.lost ? "PATIENT LOST" : "OPERATION COMPLETE";
            var line = !after
                ? $"{file.patientName}  -  {file.condition}  -  {DifficultyRules.Name(file.difficulty)}"
                : $"Score {result.score}      Accuracy {result.accuracy}%      Best combo {result.maxCombo}x      Earned {result.coins} coins\n" +
                  $"Perfect {result.perfects}    Good {result.goods}    OK {result.oks}    Wrong tool {result.wrongTools}    Miss {result.misses}";

            var head = UiKit.Title(panel, title, 64, new Vector2(0, 420), new Vector2(1100, 80));
            if (after && result.lost) head.color = UiKit.Red;
            UiKit.Label(panel, line, after ? 28 : 30, new Vector2(0, after ? 322 : 330), new Vector2(1600, after ? 80 : 44)).color = UiKit.Ink;
        }

        private void ToolCard(Transform panel, int index)
        {
            var tool = tools[index];
            var fill = UiKit.Card(panel, new Vector2((index - 2) * 324, -130), new Vector2(304, 350), UiKit.Cream);
            var edge = fill.transform.parent.GetComponent<Image>();
            edge.raycastTarget = true;
            var button = edge.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => Choose(index));
            cards.Add(fill);

            var card = fill.transform;
            var icon = UiKit.Box(card, new Vector2(0, 100), new Vector2(120, 120), Color.white, tool.icon);
            icon.preserveAspect = true;
            icon.enabled = tool.icon != null;
            UiKit.Label(card, tool.displayName, 32, new Vector2(0, 20), new Vector2(280, 42)).color = UiKit.Ink;
            UiKit.Label(card, tool.description, 22, new Vector2(0, -50), new Vector2(264, 90)).color = UiKit.Grape;
            states.Add(UiKit.Label(card, "", 28, new Vector2(0, -135), new Vector2(280, 40)));
        }

        /// <summary>Buys the tool if it is not owned, otherwise puts it in or takes it out.</summary>
        public void Choose(int index)
        {
            if (index < 0 || index >= tools.Count) return;

            var tool = tools[index];
            var note = "";
            var bought = false;
            var data = SaveStore.Update(save =>
            {
                Inventory.Normalize(save, tools);
                if (!save.ownedTools.Contains(tool.toolId))
                {
                    bought = Inventory.TryBuy(save, tool);
                    if (!bought) note = $"Not enough coins for {tool.displayName}.";
                    else Inventory.TryToggle(save, tool);
                }
                else if (!Inventory.TryToggle(save, tool))
                {
                    note = $"You can carry {Inventory.MaxLoadout} tools. Take one out first.";
                }
            });

            if (bought) Sfx.Play(CueSynth.Buy);
            else Sfx.Play(CueSynth.Clamp);
            message.text = note;
            Refresh(data);
        }

        private void Refresh(CaseSaveData data)
        {
            coins.text = $"Coins {data.coins}";

            for (var i = 0; i < slotNames.Count; i++)
            {
                var tool = i < data.equippedTools.Count ? Find(data.equippedTools[i]) : null;
                slotNames[i].text = tool != null ? tool.displayName : "empty";
                slotIcons[i].sprite = tool != null ? tool.icon : null;
                slotIcons[i].enabled = tool != null && tool.icon != null;
                slotIcons[i].preserveAspect = true;
                // The key that picks this tool in surgery.
                var key = tool != null ? Array.IndexOf(ToolKeys.Ids, tool.toolId) : -1;
                slotKeys[i].text = key >= 0 ? $"[{ToolKeys.Label(key)}]" : "";
            }

            for (var i = 0; i < states.Count; i++)
            {
                var tool = tools[i];
                var equipped = data.equippedTools.Contains(tool.toolId);
                var owned = data.ownedTools.Contains(tool.toolId);
                states[i].text = equipped ? "CARRIED" : owned ? "carry" : $"BUY  {tool.price}";
                states[i].color = equipped ? new Color32(24, 140, 90, 255) : owned ? UiKit.Grape : UiKit.Red;
                cards[i].color = equipped ? new Color32(214, 250, 226, 255) : (Color)UiKit.Cream;
            }
        }

        private ToolSO Find(string toolId)
        {
            foreach (var tool in tools)
                if (tool.toolId == toolId) return tool;
            return null;
        }

        public override void Number(int key) => Choose(key - 1);

        public override void Confirm()
        {
            if (!after && SaveStore.Read().equippedTools.Count == 0)
            {
                message.text = "Carry at least one tool.";
                Sfx.Play(CueSynth.Clamp);
                return;
            }
            Flow.Go(after ? GameState.CaseDrawer : GameState.SurgeryOsu);
        }

        public override void Cancel() => Flow.Go(after ? GameState.TitleHeart : GameState.FolderInHand);
    }
}
