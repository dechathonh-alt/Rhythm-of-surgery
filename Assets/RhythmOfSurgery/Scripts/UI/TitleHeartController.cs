using UnityEngine;
using UnityEngine.UI;

namespace Potter
{
    /// <summary>The title: a zippered heart. Unzipping it is the only way in.</summary>
    public sealed class TitleHeartController : ScreenBase
    {
        public const float HoverTilt = 6f;
        public const float TiltSmoothSeconds = 0.15f;
        public const float HoverDrop = 18f;
        public static readonly Color32 ExitGlow = new Color32(0xFF, 0x2A, 0x2A, 255);
        /// <summary>How bright the light inside the power button gets.</summary>
        public const float LedAlpha = 0.85f;
        /// <summary>The faint edge round the settings and sound buttons.</summary>
        public const float IconGlowAlpha = 0.25f;
        public const float IconGlowPixels = 2f;
        /// <summary>The red face of the power button on the picture, in source pixels.</summary>
        private static readonly Rect PowerFace = new Rect(793f, 700f, 84f, 73f);
        private const float UnzipSeconds = 0.35f;
        /// <summary>The dive into the heart: an orthographic size going from 5.0 down to 0.8.</summary>
        public const float ZoomSeconds = 0.65f;
        public const float ZoomFromSize = 5f, ZoomToSize = 0.8f;

        // Places on the title picture, in source pixels.
        private static readonly Vector2 HeartCentre = new Vector2(833f, 483f);
        private static readonly Vector2 HeartRadius = new Vector2(230f, 188f);
        private static readonly Rect ZipperArea = new Rect(800f, 355f, 70f, 315f);
        private static readonly Vector2 ExitSpot = new Vector2(835f, 738f);
        private static readonly Vector2 GearSpot = new Vector2(1352f, 174f);
        private static readonly Vector2 SpeakerSpot = new Vector2(1358f, 268f);
        private const float PullTopY = 392f, PullBottomY = 628f;

        private RectTransform stage, heart, pull, opening;
        private Image led, gearGlow, speakerGlow;
        private Material iconEdge;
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
        public float ExitGlowAlpha => led.color.a;
        /// <summary>The settings button's edge as it shows now.</summary>
        public float GearGlowAlpha => gearGlow.color.a * IconGlowAlpha;
        /// <summary>The box the power light is clipped to.</summary>
        public RectTransform LedHousing => (RectTransform)led.transform.parent;
        /// <summary>How far the dive has magnified the picture: 1 before it, 6.25 at the end.</summary>
        public float Zoom => transform.localScale.x;

        protected override void Build()
        {
            stage = ArtUi.Stage(transform);
            ArtUi.Full(stage, Art.titleBackground);

            BuildLed();
            BuildIconGlows();

            heart = ArtUi.Piece(stage, Art.heart).rectTransform;
            // The dark slit that opens above the pull while the heart is unzipped.
            opening = UiKit.Box(heart, Vector2.zero, Vector2.zero, new Color32(60, 4, 24, 255), UiKit.Circle).rectTransform;
            pull = ArtUi.Piece(heart, Art.zipPull, Art.heart.area.center).rectTransform;
            pullRest = pull.anchoredPosition;
            ArtUi.Piece(stage, Art.titleOverlay);

            muteText = UiKit.Title(stage, "", 26, ArtUi.ToStage(1358f, 322f), new Vector2(200, 36));
        }

        /// <summary>
        /// A light inside the power button. The housing clips it, so nothing glows outside the
        /// button, and the white sign is drawn again over it.
        /// </summary>
        private void BuildLed()
        {
            var centre = PowerFace.center;
            var housing = UiKit.Node(stage, ArtUi.ToStage(centre.x, centre.y), PowerFace.size * ArtUi.Scale,
                "PowerHousing");
            housing.gameObject.AddComponent<RectMask2D>();
            var color = (Color)ExitGlow;
            color.a = 0f;
            led = UiKit.Box(housing, Vector2.zero, housing.sizeDelta, color, UiKit.Lamp);
            ArtUi.Piece(stage, Art.powerIcon);
        }

        private void BuildIconGlows()
        {
            var shader = Resources.Load<Shader>("UIOutline");
            if (shader != null)
            {
                iconEdge = new Material(shader);
                iconEdge.SetColor("_OutlineColor", new Color(1f, 1f, 1f, IconGlowAlpha));
                iconEdge.SetFloat("_Width", IconGlowPixels / ArtUi.Scale);
            }
            gearGlow = IconGlow(Art.gearIcon);
            speakerGlow = IconGlow(Art.speakerIcon);
        }

        /// <summary>The button cut out of the picture, only there to carry the edge.</summary>
        private Image IconGlow(ArtPiece piece)
        {
            var image = ArtUi.Piece(stage, piece);
            image.material = iconEdge;
            image.color = new Color(1f, 1f, 1f, 0f);
            return image;
        }

        private void OnDestroy()
        {
            if (iconEdge != null) Destroy(iconEdge);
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

            Fade(led, ExitGlow, overExit ? LedAlpha : 0f);
            Fade(gearGlow, Color.white, overGear ? 1f : 0f);
            Fade(speakerGlow, Color.white, overSpeaker ? 1f : 0f);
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

        /// <summary>Unzips the heart, dives into it, then starts the intro.</summary>
        public void Play()
        {
            if (leaving || SettingsOpen) return;
            leaving = true;
            dragging = false;
            Sfx.Play(CueSynth.Zip);
            var from = pullOffset;
            var to = (PullBottomY - PullTopY) * ArtUi.Scale;
            UiMotion.Run(this, UnzipSeconds, t => SetPull(Mathf.Lerp(from, to, UiMotion.EaseOut(t))),
                Dive);
        }

        /// <summary>
        /// The menu is drawn flat on the screen, so the camera's zoom is done by magnifying the
        /// picture about the heart: the same view as an orthographic size shrinking from 5 to 0.8.
        /// </summary>
        private void Dive()
        {
            var screen = (RectTransform)transform;
            var cavity = (Vector2)screen.InverseTransformPoint(heart.TransformPoint(Vector3.zero));
            var slit = opening.sizeDelta;
            UiMotion.Run(this, ZoomSeconds, t =>
            {
                var eased = t * t; // EaseInQuad
                var zoom = ZoomFromSize / Mathf.Lerp(ZoomFromSize, ZoomToSize, eased);
                screen.localScale = Vector3.one * zoom;
                // The heart slides to the middle of the screen as it grows.
                screen.anchoredPosition = -cavity * zoom * eased;
                // The slit gapes wide enough to swallow the view.
                opening.sizeDelta = Vector2.Lerp(slit, new Vector2(330f, slit.y * 1.3f), eased);
                opening.anchoredPosition = Vector2.Lerp(opening.anchoredPosition, Vector2.zero, eased);
                opening.SetAsLastSibling();
            }, () => Flow.Go(GameState.IntroCutscene));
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
    }
}
