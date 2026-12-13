using System.Collections.Generic;
using UnityEngine;

namespace Potter
{
    /// <summary>The seven screens of the game. There are no others.</summary>
    public enum GameState { TitleHeart, IntroCutscene, CaseDrawer, FolderInHand, ToolPrep, SurgeryOsu, PostOpShop }

    public struct SurgeryResult
    {
        public bool lost;
        public int accuracy, score, perfects, goods, oks, wrongTools, misses, maxCombo;
        public int coins, totalCoins;
    }

    /// <summary>Owns the canvas and the music, and swaps one screen for the next.</summary>
    public sealed class GameFlow : MonoBehaviour
    {
        private const float FadeSeconds = 0.18f;

        [SerializeField] private CaseCatalogSO catalog;

        public GameState State { get; private set; }
        public ScreenBase Screen { get; private set; }
        public AudioSource Music { get; private set; }
        public IReadOnlyList<CaseFileSO> Cases => catalog.Cases;
        /// <summary>Also the folder colour: 0 green, 1 blue, 2 purple, 3 pink.</summary>
        public int SelectedIndex { get; set; }
        public CaseFileSO SelectedCase => Cases[SelectedIndex];
        public SurgeryResult Result { get; set; }

        private void Start()
        {
            UiKit.MakeCanvas(gameObject);
            UiKit.EnsureEventSystem();
            Music = gameObject.AddComponent<AudioSource>();
            Music.playOnAwake = false;
            GameSettings.ApplyMaster();
            Go(GameState.TitleHeart);
        }

        private void Update()
        {
            if (Music == null || Screen == null) return;
            // Read every frame so the sliders are heard at once. A screen may fade the music out.
            Music.volume = GameSettings.MusicVolume / 100f * Screen.MusicFade;

            // While Settings waits for a new key, that key press belongs to Settings alone.
            if (ToolKeys.Busy) return;
            if (UnifiedInputAdapter.CancelPressed) Screen.Cancel();
            else if (UnifiedInputAdapter.ConfirmPressed) Screen.Confirm();
            else if (UnifiedInputAdapter.NumberPressed >= 1) Screen.Number(UnifiedInputAdapter.NumberPressed);
        }

        public void Go(GameState next)
        {
            if (Screen != null)
            {
                Screen.gameObject.SetActive(false);
                Destroy(Screen.gameObject);
            }

            State = next;
            var root = UiKit.Fill(transform, next.ToString());
            var group = root.gameObject.AddComponent<CanvasGroup>();
            Screen = Create(root.gameObject, next);
            if (next != GameState.SurgeryOsu) PlayMenuMusic();
            Screen.Init(this);

            group.alpha = 0f;
            UiMotion.Run(this, FadeSeconds, t =>
            {
                if (group != null) group.alpha = t;
            });
        }

        private static ScreenBase Create(GameObject go, GameState state)
        {
            switch (state)
            {
                case GameState.IntroCutscene: return go.AddComponent<ComicCutscenePlayer>();
                case GameState.CaseDrawer: return go.AddComponent<CaseDrawerAnimator>();
                case GameState.FolderInHand: return go.AddComponent<FolderInHandController>();
                case GameState.ToolPrep:
                case GameState.PostOpShop: return go.AddComponent<ToolShopController>();
                case GameState.SurgeryOsu: return go.AddComponent<OsuSurgeryClock>();
                default: return go.AddComponent<TitleHeartController>();
            }
        }

        /// <summary>The menu music loops behind every screen but the surgery.</summary>
        private void PlayMenuMusic()
        {
            var tracks = TrackListSO.Load();
            if (tracks == null || tracks.menu == null) return;
            var clip = tracks.menu;
            if (Music.isPlaying && Music.clip == clip && Music.loop) return;
            Music.Stop();
            Music.clip = clip;
            Music.loop = true;
            Music.time = 0f;
            Music.Play();
        }
    }
}
