using System;
using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>Volume sliders, hit timing, tool keys and full screen.</summary>
    public static class SettingsPanel
    {
        public static GameObject Show(Transform parent, Action onClose)
        {
            var dim = UiKit.Box(UiKit.Fill(parent, "Settings"), Vector2.zero, new Vector2(4000, 4000), UiKit.Shade);
            dim.raycastTarget = true;
            var root = dim.transform.parent.gameObject;
            var card = UiKit.Card(dim.transform, Vector2.zero, new Vector2(1100, 900), UiKit.Pink).transform;
            UiKit.Title(card, "SETTINGS", 56, new Vector2(0, 385), new Vector2(900, 70));

            Row(card, 285, "Master", 0, 100, GameSettings.MasterVolume, "%", v => GameSettings.MasterVolume = v);
            Row(card, 195, "Music (BGM)", 0, 100, GameSettings.MusicVolume, "%", v => GameSettings.MusicVolume = v);
            Row(card, 105, "Sound effects", 0, 100, GameSettings.SoundVolume, "%", v => GameSettings.SoundVolume = v);
            Row(card, 15, "Hit timing", -GameSettings.OffsetLimit, GameSettings.OffsetLimit, GameSettings.HitOffsetMs,
                " ms", v => GameSettings.HitOffsetMs = v);
            UiKit.Label(card, "Raise hit timing if your hits keep showing as late.", 24, new Vector2(0, -35),
                new Vector2(900, 34)).color = UiKit.Ink;

            UiKit.Title(card, "TOOL KEYS", 34, new Vector2(0, -95), new Vector2(600, 44));
            var remapper = root.AddComponent<KeyRemapper>();
            remapper.Build(card, -175);

            Text screen = null;
            var toggle = UiKit.Button(card, "", new Vector2(-340, -360), new Vector2(340, 80), UiKit.Cream, () =>
            {
                var full = !Screen.fullScreen;
                Screen.fullScreen = full;
                screen.text = FullScreenText(full); // the screen itself changes a frame later
            });
            screen = toggle.GetComponentInChildren<Text>();
            screen.text = FullScreenText(Screen.fullScreen);
            UiKit.Button(card, "Reset keys", new Vector2(0, -360), new Vector2(280, 80), UiKit.Cream, remapper.ResetKeys);
            UiKit.Button(card, "Back  (Esc)", new Vector2(340, -360), new Vector2(340, 80), UiKit.Mint, onClose);

            return root;
        }

        private static string FullScreenText(bool on) => on ? "Full screen: on" : "Full screen: off";

        private static void Row(Transform card, float y, string name, int min, int max, int value, string unit,
            Action<int> store)
        {
            UiKit.Label(card, name, 32, new Vector2(-370, y), new Vector2(300, 50)).color = UiKit.Ink;
            var shown = UiKit.Label(card, value + unit, 32, new Vector2(400, y), new Vector2(180, 50));
            shown.color = UiKit.Ink;
            UiKit.Slider(card, new Vector2(50, y), 480, min, max, value, v =>
            {
                var whole = Mathf.RoundToInt(v);
                store(whole);
                shown.text = whole + unit;
            });
        }
    }
}
