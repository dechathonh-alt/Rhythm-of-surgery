using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>The tool key buttons of the Settings panel. It waits for the new key.</summary>
    public sealed class KeyRemapper : MonoBehaviour
    {
        private const string Help = "Click a tool, then press its new key.   Click / Z / X / Space: hit    F: tool power";

        private readonly Button[] buttons = new Button[ToolKeys.Count];
        private readonly Text[] labels = new Text[ToolKeys.Count];
        private Text message;
        private int waiting = -1;

        /// <summary>The tool waiting for a key, or -1.</summary>
        public int Waiting => waiting;
        public string Message => message.text;

        /// <summary>Adds the buttons to the card, in a row at height y.</summary>
        public void Build(Transform card, float y)
        {
            for (var i = 0; i < ToolKeys.Count; i++)
            {
                var slot = i;
                buttons[i] = UiKit.Button(card, "", new Vector2((i - 2) * 205, y), new Vector2(196, 100), UiKit.Cream,
                    () => Capture(slot));
                labels[i] = buttons[i].GetComponentInChildren<Text>();
                labels[i].fontSize = 28;
            }
            message = UiKit.Label(card, Help, 24, new Vector2(0, y - 85), new Vector2(1040, 34));
            message.color = UiKit.Ink;
            Refresh();
        }

        /// <summary>Starts waiting for a key for one tool.</summary>
        public void Capture(int slot)
        {
            waiting = slot;
            ToolKeys.Listening = true;
            message.text = $"Press a key for {ToolKeys.Names[slot]}.  Esc cancels.";
            Refresh();
        }

        /// <summary>The key that was pressed while waiting.</summary>
        public void Give(Key key)
        {
            if (waiting < 0) return;

            if (key == Key.Escape)
            {
                Stop(Help);
                return;
            }
            if (!ToolKeys.IsAllowed(key))
            {
                message.text = "That key is used by the game. Press another one.";
                return;
            }

            var other = -1;
            for (var i = 0; i < ToolKeys.Count; i++)
                if (i != waiting && ToolKeys.Get(i) == key) other = i;
            ToolKeys.Assign(waiting, key);
            Stop(other < 0
                ? $"{ToolKeys.Names[waiting]} now uses {ToolKeys.Label(waiting)}."
                : $"Swapped: {ToolKeys.Names[waiting]} now uses {ToolKeys.Label(waiting)}, " +
                  $"{ToolKeys.Names[other]} uses {ToolKeys.Label(other)}.");
        }

        public void ResetKeys()
        {
            ToolKeys.ResetDefaults();
            Stop("The tool keys are 1 to 5 again.");
        }

        private void Stop(string words)
        {
            waiting = -1;
            ToolKeys.Listening = false;
            message.text = words;
            Refresh();
        }

        private void Refresh()
        {
            for (var i = 0; i < ToolKeys.Count; i++)
            {
                labels[i].text = $"{ToolKeys.Names[i]}\n{(i == waiting ? "press a key" : "[" + ToolKeys.Label(i) + "]")}";
                buttons[i].targetGraphic.color = i == waiting ? UiKit.Gold : UiKit.Cream;
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (waiting < 0 || keyboard == null) return;

            foreach (var key in keyboard.allKeys)
            {
                if (key == null || !key.wasPressedThisFrame) continue;
                Give(key.keyCode);
                return;
            }
        }

        // The panel closed while waiting.
        private void OnDisable()
        {
            waiting = -1;
            ToolKeys.Listening = false;
        }
    }
}
