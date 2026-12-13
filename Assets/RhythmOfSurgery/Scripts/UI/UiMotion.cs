using System;
using System.Collections;
using UnityEngine;

namespace Potter
{
    /// <summary>Small tweens for UI, stepped with Time.deltaTime.</summary>
    public static class UiMotion
    {
        public static float EaseOut(float t) => 1f - (1f - t) * (1f - t) * (1f - t);

        /// <summary>Calls step with 0 to 1. The host must be active.</summary>
        public static Coroutine Run(MonoBehaviour host, float seconds, Action<float> step, Action done = null) =>
            host.StartCoroutine(Animate(seconds, step, done));

        private static IEnumerator Animate(float seconds, Action<float> step, Action done)
        {
            var time = 0f;
            step(0f);
            while (time < seconds)
            {
                yield return null;
                // Capped so a slow frame does not skip the whole tween.
                time += Mathf.Min(Time.deltaTime, 0.05f);
                step(Mathf.Clamp01(time / seconds));
            }
            done?.Invoke();
        }
    }
}
