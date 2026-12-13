using UnityEngine;

namespace Potter
{
    /// <summary>One of the six screens. It builds its own UI when the flow shows it.</summary>
    public abstract class ScreenBase : MonoBehaviour
    {
        protected GameFlow Flow { get; private set; }
        protected GameArtSO Art { get; private set; }

        /// <summary>1 is full music volume.</summary>
        public float MusicFade { get; protected set; } = 1f;

        public void Init(GameFlow flow)
        {
            Flow = flow;
            Art = GameArtSO.Load();
            Build();
        }

        protected abstract void Build();

        /// <summary>Esc.</summary>
        public virtual void Cancel() { }

        /// <summary>Enter.</summary>
        public virtual void Confirm() { }

        /// <summary>Number keys 1-9.</summary>
        public virtual void Number(int key) { }
    }
}
