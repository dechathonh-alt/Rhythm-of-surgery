using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>The title: a zippered heart. Unzip it or press Play.</summary>
    public sealed class TitleHeartController : ScreenBase
    {
        public const float HoverTilt = 6f;
        public const float TiltSmoothSeconds = 0.15f;
        public const float HoverDrop = 18f;
        public static readonly Color32 ExitGlow = new Color32(0xFF, 0x2A, 0x2A, 255);
        private const float UnzipSeconds = 0.35f;

        // Places on the title picture, in source pixels.
        private static readonly Vector2 HeartCentre = new Vector2(833f, 483f);
        private static readonly Vector2 HeartRadius = new Vector2(230f, 188f);
        private static readonly Rect ZipperArea = new Rect(800f, 355f, 70f, 315f);
        private static readonly Vector2 ExitSpot = new Vector2(835f, 738f);
        private static readonly Vector2 GearSpot = new Vector2(1352f, 174f);
        private static readonly Vector2 SpeakerSpot = new Vector2(1358f, 268f);
        private const float PullTopY = 392f, PullBottomY = 628f;

        private RectTransform stage, heart, pull, opening;
        private Image exitGlow, gearGlow, speakerGlow;
        private Text muteText;
        private Vector2 pullRest;
        private float angle, angleVelocity, pullVelocity, pullOffset, pressedAt, grabbedAt;
        private bool overZipper, dragging, leaving;
        private GameObject settings;
        private int volumeBeforeMute = 100;

        public float HeartAngle => angle;
        /// <summary>How far the zip pull is below its rest place, in canvas pixels.</summary>
        public float PullOffset => pullOffset;
        public bool SettingsOpen => settings != null;
        public float ExitGlowAlpha => exitGlow.color.a;

        protected override void Build()
        {
            stage = ArtUi.Stage(transform);
            ArtUi.Full(stage, Art.titleBackground);

            var glowColor = (Color)ExitGlow;
            glowColor.a = 0f;
            exitGlow = UiKit.Box(stage, ArtUi.ToStage(ExitSpot.x, ExitSpot.y), Vector2.one * 250f, glowColor, UiKit.Glow);
            gearGlow = UiKit.Box(stage, ArtUi.ToStage(GearSpot.x, GearSpot.y), Vector2.one * 190f, Color.clear, UiKit.Glow);
            speakerGlow = UiKit.Box(stage, ArtUi.ToStage(SpeakerSpot.x, SpeakerSpot.y), Vector2.one * 190f, Color.clear, UiKit.Glow);

            heart = ArtUi.Piece(stage, Art.heart).rectTransform;
            // The dark slit that opens above the pull while the heart is unzipped.
            opening = UiKit.Box(heart, Vector2.zero, Vector2.zero, new Color32(60, 4, 24, 255), UiKit.Circle).rectTransform;
            pull = ArtUi.Piece(heart, Art.zipPull, Art.heart.area.center).rectTransform;
            pullRest = pull.anchoredPosition;
            ArtUi.Piece(stage, Art.titleOverlay);

            UiKit.Button(stage, "PLAY", ArtUi.ToStage(1052f, 742f), new Vector2(230, 84), UiKit.Mint, Play);
            muteText = UiKit.Title(stage, "", 26, ArtUi.ToStage(1358f, 322f), new Vector2(200, 36));
            UiKit.Title(stage, "click or drag the zipper", 26, ArtUi.ToStage(600f, 742f), new Vector2(380, 40));
        }

        private void Update()
        {
            if (stage == null) return;

            var point = ArtUi.ToSource(ArtUi.PointerIn(stage));
            // The heart is tilted, so the pointer is turned back before testing it.
            var turned = (Vector2)(Quaternion.Euler(0, 0, -angle) * (ArtUi.PointerIn(stage) - heart.anchoredPosition))
                         + heart.anchoredPosition;
            var local = ArtUi.ToSource(turned);
            var free = !SettingsOpen && !leaving;

            var overHeart = free && Ellipse(local, HeartCentre, HeartRadius) <= 1f;
            var onZipper = free && (ZipperArea.Contains(local) || dragging);
            if (onZipper && !overZipper) Sfx.Play(CueSynth.Zip);
            overZipper = onZipper;

            var target = overHeart ? (local.x < HeartCentre.x ? HoverTilt : -HoverTilt) : 0f;
            if (dragging) target = 0f;
            angle = Mathf.SmoothDamp(angle, target, ref angleVelocity, TiltSmoothSeconds, Mathf.Infinity, Time.deltaTime);
            heart.localRotation = Quaternion.Euler(0, 0, angle);

            if (!leaving) UpdatePull(local, onZipper);
            UpdateButtons(point, free);
        }

        private void UpdatePull(Vector2 local, bool onZipper)
        {
            var travel = (PullBottomY - PullTopY) * ArtUi.Scale;

            if (onZipper && !dragging && UnifiedInputAdapter.ClickPressed)
            {
                dragging = true;
                pressedAt = local.y;
                grabbedAt = pullOffset;
            }

            if (dragging && UnifiedInputAdapter.ClickHeld)
            {
                var dragged = Mathf.Clamp(grabbedAt + (local.y - pressedAt) * ArtUi.Scale, 0f, travel);
                SetPull(dragged);
                if (dragged >= travel * 0.95f) Play();
                return;
            }

            if (dragging)
            {
                dragging = false;
                // A plain click unzips; so does letting go past half way. A short drag springs back.
                var moved = Mathf.Abs(local.y - pressedAt);
                if (moved < 8f || pullOffset > travel * 0.5f) Play();
                return;
            }

            var rest = onZipper ? HoverDrop : 0f;
            SetPull(Mathf.SmoothDamp(pullOffset, rest, ref pullVelocity, 0.08f, Mathf.Infinity, Time.deltaTime));
        }

        private void SetPull(float offset)
        {
            pullOffset = offset;
            pull.anchoredPosition = pullRest + Vector2.down * offset;

            var gap = Mathf.Max(0f, offset - HoverDrop);
            opening.anchoredPosition = pullRest + Vector2.down * (gap * 0.5f - 6f);
            opening.sizeDelta = new Vector2(Mathf.Min(70f, gap * 0.35f), gap);
        }

        private void UpdateButtons(Vector2 point, bool free)
        {
            var overExit = free && Vector2.Distance(point, ExitSpot) <= 58f;
            var overGear = free && Vector2.Distance(point, GearSpot) <= 50f;
            var overSpeaker = free && Vector2.Distance(point, SpeakerSpot) <= 50f;

            Fade(exitGlow, ExitGlow, overExit ? 1f : 0f);
            Fade(gearGlow, Color.white, overGear ? 0.9f : 0f);
            Fade(speakerGlow, Color.white, overSpeaker ? 0.9f : 0f);
            muteText.text = GameSettings.MasterVolume == 0 ? "SOUND OFF" : "";

            if (!UnifiedInputAdapter.ClickPressed) return;
            if (overExit) Quit();
            else if (overGear) OpenSettings();
            else if (overSpeaker) ToggleMute();
        }

        private static void Fade(Image image, Color color, float alpha)
        {
            color.a = Mathf.MoveTowards(image.color.a, alpha, Time.deltaTime * 8f);
            image.color = color;
        }

        private static float Ellipse(Vector2 point, Vector2 centre, Vector2 radius)
        {
            var d = point - centre;
            return d.x * d.x / (radius.x * radius.x) + d.y * d.y / (radius.y * radius.y);
        }

        /// <summary>Unzips the heart, then opens the case drawer.</summary>
        public void Play()
        {
            if (leaving || SettingsOpen) return;
            leaving = true;
            dragging = false;
            Sfx.Play(CueSynth.Zip);
            var from = pullOffset;
            var to = (PullBottomY - PullTopY) * ArtUi.Scale;
            UiMotion.Run(this, UnzipSeconds, t => SetPull(Mathf.Lerp(from, to, UiMotion.EaseOut(t))),
                () => Flow.Go(GameState.CaseDrawer));
        }

        public void OpenSettings()
        {
            if (SettingsOpen || leaving) return;
            settings = SettingsPanel.Show(transform, CloseSettings);
        }

        public void CloseSettings()
        {
            if (settings == null) return;
            Destroy(settings);
            settings = null;
        }

        public void ToggleMute()
        {
            if (GameSettings.MasterVolume > 0)
            {
                volumeBeforeMute = GameSettings.MasterVolume;
                GameSettings.MasterVolume = 0;
            }
            else GameSettings.MasterVolume = volumeBeforeMute;
        }

        public void Quit()
        {
            Application.Quit();
#if UNITY_EDITOR
            // Application.Quit does nothing inside the editor.
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        public override void Cancel() => CloseSettings();

        public override void Confirm() => Play();
    }
}
