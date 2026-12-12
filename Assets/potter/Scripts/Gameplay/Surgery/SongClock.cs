using System;
using UnityEngine;

namespace Potter
{
    /// <summary>
    /// Song position from AudioSettings.dspTime. dspTime only moves once per audio buffer,
    /// so the time between those steps is filled in from the real-time clock.
    /// </summary>
    public sealed class SongClock
    {
        private const double LeadSeconds = 0.1;
        private const double MaxFillSeconds = 0.05;

        private double songStart;
        private double lastDsp;
        private double lastReal;
        private double latest;

        public void Play(AudioSource source, double fromSeconds)
        {
            source.time = (float)fromSeconds;
            var startAt = AudioSettings.dspTime + LeadSeconds;
            source.PlayScheduled(startAt);
            songStart = startAt - fromSeconds;
            lastDsp = AudioSettings.dspTime;
            lastReal = Time.realtimeSinceStartupAsDouble;
            latest = fromSeconds - LeadSeconds;
        }

        public double Now
        {
            get
            {
                var dsp = AudioSettings.dspTime;
                var real = Time.realtimeSinceStartupAsDouble;
                if (dsp != lastDsp)
                {
                    lastDsp = dsp;
                    lastReal = real;
                }
                var filled = lastDsp + Math.Min(real - lastReal, MaxFillSeconds);
                latest = Math.Max(latest, filled - songStart);
                return latest;
            }
        }
    }
}
