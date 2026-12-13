using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Potter
{
    /// <summary>
    /// Measures tempo, first beat and the strength of every quarter beat of the four level songs
    /// from their decoded samples and writes Resources/TrackList.asset. Run it again after
    /// replacing a song.
    /// </summary>
    public static class TrackAnalyzer
    {
        private const string MusicFolder = "Assets/RhythmOfSurgery/Audio/Music/";
        private const string AssetPath = "Assets/RhythmOfSurgery/Resources/TrackList.asset";
        private const int Window = 1024;
        private const double HopSeconds = 0.005;
        private const double MinBpm = 70, MaxBpm = 200;

        private const string MenuFile = "Slow Pocket Funk (BGM)";
        private static readonly string[] Files =
        {
            "Pocket Funk Beat (1)", "High-Speed Funk (2)", "Slower Plaintive Alt-Rock Instrumental (3)",
            "Gritty Alt-Rock Cover (4)"
        };
        private static readonly string[] Titles = { "Pocket Funk Beat", "High-Speed Funk", "Plaintive Alt-Rock", "Gritty Alt-Rock" };
        // One grid can be counted at several tempos (72.5 and 145 share every note), so each
        // song is counted in the range its name and difficulty stand for.
        private static readonly double[] SlowestBpm = { 100, 130, 70, 70 };
        private static readonly double[] FastestBpm = { 130, 180, 130, 180 };

        public static string LastReport { get; private set; }

        private struct Onset
        {
            public double time;
            public double strength;
            public double low;
        }

        private sealed class Envelope
        {
            public double[] flux, low, times;
        }

        [MenuItem("Potter/Analyze Tracks")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[TrackAnalyzer] Leave play mode first.");
                return;
            }

            var report = new StringBuilder();
            var bias = MeasureBias(44100);
            report.AppendLine($"detector bias on synthetic hits: {bias * 1000:0.0} ms (removed)");

            var tracks = new Track[Titles.Length];
            for (var i = 0; i < Titles.Length; i++)
            {
                var path = MusicFolder + Files[i] + ".mp3";
                // Encode with the final format first, so the measured samples are the ones played.
                SetImport(path, AudioClipLoadType.DecompressOnLoad);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) throw new InvalidOperationException("No clip at " + path);
                var mono = ReadMono(clip);
                var rate = clip.frequency;
                var length = (double)mono.Length / rate;

                report.AppendLine($"== level {i + 1}: {Files[i]}  length {length:0.00} s, {rate} Hz");
                double bpm, firstBeat;
                List<Onset> onsets;
                Analyze(mono, rate, bias, SlowestBpm[i], FastestBpm[i], report, out bpm, out firstBeat, out onsets);

                SetImport(path, AudioClipLoadType.CompressedInMemory);
                tracks[i] = new Track
                {
                    title = Titles[i],
                    difficulty = DifficultyRules.Name(i + 1),
                    clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path),
                    bpm = bpm,
                    firstBeat = firstBeat,
                    accents = Accents(onsets, bpm, firstBeat, length)
                };
            }

            var list = AssetDatabase.LoadAssetAtPath<TrackListSO>(AssetPath);
            if (list == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/RhythmOfSurgery/Resources"))
                    AssetDatabase.CreateFolder("Assets/RhythmOfSurgery", "Resources");
                list = ScriptableObject.CreateInstance<TrackListSO>();
                AssetDatabase.CreateAsset(list, AssetPath);
            }
            list.tracks = tracks;
            SetImport(MusicFolder + MenuFile + ".mp3", AudioClipLoadType.CompressedInMemory);
            list.menu = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicFolder + MenuFile + ".mp3");
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssetIfDirty(list);

            LastReport = report.ToString();
            Debug.Log("[TrackAnalyzer]\n" + LastReport);
        }

        /// <summary>The strongest onset near each quarter beat, against the song's loud ones.</summary>
        private static float[] Accents(List<Onset> onsets, double bpm, double firstBeat, double length)
        {
            var quarter = 15.0 / bpm;
            var loud = onsets.Select(o => o.strength).OrderBy(v => v).ElementAt((int)(onsets.Count * 0.9));
            var accents = new float[(int)((length - firstBeat) / quarter) + 1];
            foreach (var onset in onsets)
            {
                var slot = (int)Math.Round((onset.time - firstBeat) / quarter);
                if (slot < 0 || slot >= accents.Length || Math.Abs(onset.time - firstBeat - slot * quarter) > 0.04) continue;
                accents[slot] = Mathf.Max(accents[slot], Mathf.Clamp01((float)(onset.strength / loud)));
            }
            return accents;
        }

        private static void SetImport(string path, AudioClipLoadType loadType)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) throw new InvalidOperationException("No audio importer for " + path);
            importer.forceToMono = false;
            importer.loadInBackground = false;
            var settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = true;
            settings.loadType = loadType;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        private static float[] ReadMono(AudioClip clip)
        {
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            var data = new float[clip.samples * clip.channels];
            if (!clip.GetData(data, 0)) throw new InvalidOperationException("Could not read " + clip.name);
            var mono = new float[clip.samples];
            var channels = clip.channels;
            for (var i = 0; i < mono.Length; i++)
            {
                var sum = 0f;
                for (var c = 0; c < channels; c++) sum += data[i * channels + c];
                mono[i] = sum / channels;
            }
            if (!mono.Any(v => Mathf.Abs(v) > 0.001f))
                throw new InvalidOperationException("Samples of " + clip.name + " are silent; the clip did not load.");
            return mono;
        }

        // ---- onset envelope -------------------------------------------------

        /// <summary>Spectral flux: how much louder each frequency got since the frame before.</summary>
        private static Envelope Flux(float[] mono, int rate, double bias)
        {
            var hop = (int)Math.Round(rate * HopSeconds);
            var frames = (mono.Length - Window) / hop + 1;
            var envelope = new Envelope { flux = new double[frames], low = new double[frames], times = new double[frames] };
            var window = new double[Window];
            for (var i = 0; i < Window; i++) window[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / Window);
            var re = new double[Window];
            var im = new double[Window];
            var previous = new double[Window / 2];
            var lowBins = (int)Math.Ceiling(180.0 * Window / rate);

            for (var f = 0; f < frames; f++)
            {
                for (var i = 0; i < Window; i++)
                {
                    re[i] = mono[f * hop + i] * window[i];
                    im[i] = 0;
                }
                Fft(re, im);
                for (var k = 1; k < Window / 2; k++)
                {
                    var magnitude = Math.Log(1 + Math.Sqrt(re[k] * re[k] + im[k] * im[k]));
                    var rise = f == 0 ? 0 : Math.Max(0, magnitude - previous[k]);
                    previous[k] = magnitude;
                    envelope.flux[f] += rise;
                    if (k <= lowBins) envelope.low[f] += rise;
                }
                envelope.times[f] = (double)(f * hop + Window / 2) / rate - bias;
            }
            return envelope;
        }

        private static void Fft(double[] re, double[] im)
        {
            var n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                var bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i >= j) continue;
                var t = re[i]; re[i] = re[j]; re[j] = t;
                t = im[i]; im[i] = im[j]; im[j] = t;
            }
            for (var size = 2; size <= n; size <<= 1)
            {
                var angle = -2 * Math.PI / size;
                var stepRe = Math.Cos(angle);
                var stepIm = Math.Sin(angle);
                for (var start = 0; start < n; start += size)
                {
                    double wr = 1, wi = 0;
                    for (var k = 0; k < size / 2; k++)
                    {
                        var a = start + k;
                        var b = a + size / 2;
                        var xr = re[b] * wr - im[b] * wi;
                        var xi = re[b] * wi + im[b] * wr;
                        re[b] = re[a] - xr;
                        im[b] = im[a] - xi;
                        re[a] += xr;
                        im[a] += xi;
                        var next = wr * stepRe - wi * stepIm;
                        wi = wr * stepIm + wi * stepRe;
                        wr = next;
                    }
                }
            }
        }

        /// <summary>Envelope minus its local average, so steady noise does not count.</summary>
        private static double[] Peaks(double[] flux)
        {
            const int reach = 20; // 100 ms
            var sums = new double[flux.Length + 1];
            for (var i = 0; i < flux.Length; i++) sums[i + 1] = sums[i] + flux[i];
            var result = new double[flux.Length];
            for (var i = 0; i < flux.Length; i++)
            {
                var from = Math.Max(0, i - reach);
                var to = Math.Min(flux.Length, i + reach + 1);
                result[i] = Math.Max(0, flux[i] - (sums[to] - sums[from]) / (to - from));
            }
            return result;
        }

        private static List<Onset> Onsets(Envelope envelope, double[] peaks)
        {
            var positive = peaks.Where(v => v > 0).ToArray();
            var mean = positive.Average();
            var deviation = Math.Sqrt(positive.Average(v => (v - mean) * (v - mean)));
            var threshold = mean + deviation;
            var onsets = new List<Onset>();
            const int reach = 8; // one onset per 40 ms at most
            for (var i = 1; i < peaks.Length - 1; i++)
            {
                if (peaks[i] < threshold) continue;
                var isPeak = true;
                for (var j = Math.Max(0, i - reach); j <= Math.Min(peaks.Length - 1, i + reach) && isPeak; j++)
                    if (peaks[j] > peaks[i] || (peaks[j] == peaks[i] && j < i)) isPeak = false;
                if (!isPeak) continue;

                var curve = peaks[i - 1] - 2 * peaks[i] + peaks[i + 1];
                var shift = curve < 0 ? 0.5 * (peaks[i - 1] - peaks[i + 1]) / curve : 0;
                var low = 0.0;
                for (var j = Math.Max(0, i - 3); j <= Math.Min(peaks.Length - 1, i + 3); j++)
                    low = Math.Max(low, envelope.low[j]);
                onsets.Add(new Onset
                {
                    time = envelope.times[i] + shift * (envelope.times[1] - envelope.times[0]),
                    strength = peaks[i],
                    low = low
                });
            }
            return onsets;
        }

        private static double MeasureBias(int rate)
        {
            var samples = new float[rate * 20];
            var random = new System.Random(5);
            var truth = new List<double>();
            for (var t = 0.5; t < 19.5; t += 0.4371)
            {
                truth.Add(t);
                var start = (int)Math.Round(t * rate);
                for (var i = 0; i < rate / 20; i++)
                {
                    var seconds = (double)i / rate;
                    samples[start + i] += (float)(Math.Sin(2 * Math.PI * 70 * seconds) * Math.Exp(-seconds * 60) * 0.5
                                                  + (random.NextDouble() * 2 - 1) * Math.Exp(-seconds * 250) * 0.4);
                }
            }
            var envelope = Flux(samples, rate, 0);
            var onsets = Onsets(envelope, Peaks(envelope.flux));
            var errors = new List<double>();
            foreach (var time in truth)
            {
                var near = onsets.Where(o => Math.Abs(o.time - time) < 0.04).ToList();
                if (near.Count > 0) errors.Add(near.OrderByDescending(o => o.strength).First().time - time);
            }
            return Median(errors);
        }

        // ---- tempo and phase ------------------------------------------------

        private static void Analyze(float[] mono, int rate, double bias, double slowest, double fastest,
            StringBuilder report, out double bpm, out double firstBeat, out List<Onset> onsets)
        {
            var envelope = Flux(mono, rate, bias);
            var peaks = Peaks(envelope.flux);
            onsets = Onsets(envelope, peaks);
            var hop = envelope.times[1] - envelope.times[0];

            // 1. Coarse tempo from the autocorrelation of the onset envelope.
            var scores = new List<KeyValuePair<double, double>>();
            var shortest = (int)(60.0 / MaxBpm / hop);
            var longest = (int)Math.Ceiling(60.0 / MinBpm / hop);
            var correlation = new double[longest * 4 + 3];
            for (var lag = 1; lag < correlation.Length; lag++)
            {
                var sum = 0.0;
                for (var i = lag; i < peaks.Length; i++) sum += peaks[i] * peaks[i - lag];
                correlation[lag] = sum / (peaks.Length - lag);
            }
            for (var lag = shortest; lag <= longest; lag++)
            {
                if (correlation[lag] < correlation[lag - 1] || correlation[lag] < correlation[lag + 1]) continue;
                var candidate = 60.0 / (lag * hop);
                var score = correlation[lag]
                            + 0.5 * Math.Max(correlation[2 * lag - 1], Math.Max(correlation[2 * lag], correlation[2 * lag + 1]))
                            + 0.25 * Math.Max(correlation[4 * lag - 2], Math.Max(correlation[4 * lag - 1], correlation[4 * lag]));
                var octaves = Math.Log(candidate / 110.0, 2.0);
                scores.Add(new KeyValuePair<double, double>(candidate, score * Math.Exp(-0.5 * octaves * octaves / 0.49)));
            }
            scores = scores.OrderByDescending(s => s.Value).ToList();
            report.AppendLine("tempo candidates: " + string.Join(", ",
                scores.Take(4).Select(s => $"{s.Key:0.0} ({s.Value / scores[0].Value:0.00})")));

            // 2. The steady pulse that the whole song keeps (eighth, triplet or sixteenth notes).
            var pulse = 0.0;
            var bestPower = -1.0;
            for (var trial = 140.0; trial <= 480.0; trial += 0.02)
            {
                var power = Power(onsets, trial / 60.0);
                if (power > bestPower)
                {
                    bestPower = power;
                    pulse = trial;
                }
            }

            // The tempo is that pulse divided by 2, 3 or 4. Choose the grouping whose bar of
            // four beats, and two bars, repeat most like themselves.
            var best = 0.0;
            var bestRepeat = -1.0;
            var total = peaks.Sum(v => v * v) / peaks.Length;
            var options = new StringBuilder($"steady pulse {pulse:0.00}/min (R {bestPower / onsets.Sum(o => o.strength):0.00});");
            for (var k = 2; k <= 4; k++)
            {
                var trial = pulse / k;
                if (trial < MinBpm || trial > MaxBpm) continue;
                var oneBar = Repeat(peaks, 4 * 60.0 / trial / hop) / total;
                var twoBars = Repeat(peaks, 8 * 60.0 / trial / hop) / total;
                var repeat = 0.5 * (oneBar + twoBars);
                options.Append($"  {trial:0.00} BPM: bar {oneBar:0.00}, two bars {twoBars:0.00}");
                if (trial >= slowest - 0.5 && trial <= fastest + 0.5 && repeat > bestRepeat)
                {
                    bestRepeat = repeat;
                    best = trial;
                }
            }
            if (best <= 0) best = scores[0].Key;
            report.AppendLine(options.ToString());

            // 3. Grid of half beats: best starting phase, then a least-squares fit of the onsets near it.
            var half = 30.0 / best;
            var phase = 0.0;
            var bestFit = -1.0;
            for (var trial = 0.0; trial < half; trial += 0.001)
            {
                var fit = 0.0;
                foreach (var o in onsets)
                {
                    var d = Offset(o.time, trial, half) / 0.012;
                    fit += o.strength * Math.Exp(-0.5 * d * d);
                }
                if (fit > bestFit)
                {
                    bestFit = fit;
                    phase = trial;
                }
            }
            foreach (var tolerance in new[] { 0.045, 0.035, 0.028, 0.025, 0.025 })
            {
                double sw = 0, sk = 0, st = 0, skk = 0, skt = 0;
                foreach (var o in onsets)
                {
                    var k = Math.Round((o.time - phase) / half);
                    if (Math.Abs(o.time - phase - k * half) > tolerance) continue;
                    var w = o.strength;
                    sw += w;
                    sk += w * k;
                    st += w * o.time;
                    skk += w * k * k;
                    skt += w * k * o.time;
                }
                var divisor = sw * skk - sk * sk;
                if (divisor <= 0) break;
                half = (sw * skt - sk * st) / divisor;
                phase = (st - half * sk) / sw;
            }
            var beat = half * 2;
            bpm = Math.Round(60.0 / beat, 3);
            beat = 60.0 / bpm;
            half = beat / 2;

            // 4. Which of the two half-beat phases carries the kick is the beat.
            var onPhase = LowNear(envelope, phase, beat);
            var offPhase = LowNear(envelope, phase + half, beat);
            if (offPhase > onPhase) phase += half;
            report.AppendLine($"kick-band weight on beat vs off beat: {Math.Max(onPhase, offPhase):0.000} vs {Math.Min(onPhase, offPhase):0.000}");

            phase %= beat;
            if (phase < 0) phase += beat;
            var sorted = onsets.Select(o => o.strength).OrderBy(v => v).ToList();
            var audible = sorted[sorted.Count / 4];
            var start = onsets.First(o => o.strength >= audible).time;
            firstBeat = phase;
            while (firstBeat < start - 0.05) firstBeat += beat;
            firstBeat = Math.Round(firstBeat, 4);

            report.AppendLine($"bpm {bpm:0.000}   beat {beat * 1000:0.00} ms   firstBeat {firstBeat:0.0000} s (music starts {start:0.000} s)");
            Verify(onsets, bpm, firstBeat, (double)mono.Length / rate, report);
            SectionTempos(onsets, (double)mono.Length / rate, report);
        }

        /// <summary>
        /// The pulse rate of each 20 s section on its own (per minute, up to eighth-note rates).
        /// R near 1 means every onset falls on that pulse; below about 0.3 means no clear pulse.
        /// </summary>
        private static void SectionTempos(List<Onset> onsets, double length, StringBuilder report)
        {
            var text = new StringBuilder("strongest pulse per 20 s section (pulses/min, R):");
            for (var from = 0.0; from + 10 < length; from += 20)
            {
                var part = onsets.Where(o => o.time >= from && o.time < from + 20).ToList();
                if (part.Count < 8)
                {
                    text.Append($"  {from:0}s -");
                    continue;
                }
                var total = part.Sum(o => o.strength);
                var rates = new List<KeyValuePair<double, double>>();
                for (var rate = 70.0; rate <= 480.0; rate += 0.1)
                    rates.Add(new KeyValuePair<double, double>(rate, Power(part, rate / 60.0) / total));
                var first = rates.OrderByDescending(r => r.Value).First();
                var second = rates.Where(r => Math.Abs(r.Key - first.Key) > 8).OrderByDescending(r => r.Value).First();
                text.Append($"  {from:0}s {first.Key:0.0} ({first.Value:0.00}) / {second.Key:0.0} ({second.Value:0.00})");
            }
            report.AppendLine(text.ToString());
        }

        /// <summary>How alike the envelope is to itself this many frames later.</summary>
        private static double Repeat(double[] peaks, double lag)
        {
            var top = 0.0;
            for (var l = (int)Math.Round(lag) - 3; l <= (int)Math.Round(lag) + 3; l++)
            {
                var sum = 0.0;
                for (var i = l; i < peaks.Length; i++) sum += peaks[i] * peaks[i - l];
                top = Math.Max(top, sum / (peaks.Length - l));
            }
            return top;
        }

        private static double Power(List<Onset> onsets, double hz)
        {
            double re = 0, im = 0;
            foreach (var o in onsets)
            {
                var angle = 2 * Math.PI * hz * o.time;
                re += o.strength * Math.Cos(angle);
                im += o.strength * Math.Sin(angle);
            }
            return Math.Sqrt(re * re + im * im);
        }

        private static double Offset(double time, double phase, double period) =>
            time - phase - Math.Round((time - phase) / period) * period;

        private static double LowNear(Envelope envelope, double phase, double beat)
        {
            var hop = envelope.times[1] - envelope.times[0];
            var sum = 0.0;
            var count = 0;
            var first = phase - Math.Floor((phase - envelope.times[0]) / beat) * beat;
            for (var t = first; t < envelope.times[envelope.times.Length - 1]; t += beat)
            {
                var centre = (int)Math.Round((t - envelope.times[0]) / hop);
                var top = 0.0;
                for (var i = Math.Max(0, centre - 5); i <= Math.Min(envelope.low.Length - 1, centre + 5); i++)
                    top = Math.Max(top, envelope.low[i]);
                sum += top;
                count++;
            }
            return count == 0 ? 0 : sum / count;
        }

        // ---- verification ---------------------------------------------------

        private static void Verify(List<Onset> onsets, double bpm, double firstBeat, double length, StringBuilder report)
        {
            var beat = 60.0 / bpm;
            var cut = onsets.Select(o => o.strength).OrderBy(v => v).ElementAt((int)(onsets.Count * 0.6));
            var strong = onsets.Where(o => o.strength >= cut).ToList();

            Func<double, double> share = period =>
                strong.Count(o => Math.Abs(Offset(o.time, firstBeat, period)) <= 0.030) / (double)strong.Count;
            Func<double, double> chance = period => Math.Min(1.0, 0.060 / period);
            report.AppendLine($"strong onsets: {strong.Count}. Within 30 ms of  beat {share(beat):P0} (chance {chance(beat):P0}), " +
                              $"half beat {share(beat / 2):P0} (chance {chance(beat / 2):P0}), " +
                              $"quarter beat {share(beat / 4):P0} (chance {chance(beat / 4):P0}), " +
                              $"third of beat {share(beat / 3):P0} (chance {chance(beat / 3):P0})");

            var on = strong.Where(o => Math.Abs(Offset(o.time, firstBeat, beat / 2)) <= 0.060).ToList();
            var thirds = new string[3];
            for (var i = 0; i < 3; i++)
            {
                var part = on.Where(o => o.time >= length * i / 3 && o.time < length * (i + 1) / 3).ToList();
                thirds[i] = part.Count == 0 ? "none"
                    : $"{Median(part.Select(o => Offset(o.time, firstBeat, beat / 2))) * 1000:+0.0;-0.0} ms (n={part.Count})";
            }
            report.AppendLine($"median offset to half-beat grid: start {thirds[0]}, middle {thirds[1]}, end {thirds[2]}");

            var windows = new StringBuilder();
            for (var from = 0.0; from < length; from += 10)
            {
                var part = on.Where(o => o.time >= from && o.time < from + 10).ToList();
                var all = strong.Count(o => o.time >= from && o.time < from + 10);
                if (part.Count < 3) windows.Append($" {from:0}s:-");
                else
                    windows.Append($" {from:0}s:{Median(part.Select(o => Offset(o.time, firstBeat, beat / 2))) * 1000:+0;-0;0}" +
                                   $"({100.0 * part.Count(o => Math.Abs(Offset(o.time, firstBeat, beat / 2)) <= 0.030) / all:0}%)");
            }
            report.AppendLine("10 s windows, median ms (share within 30 ms):" + windows);
        }

        private static double Median(IEnumerable<double> values)
        {
            var list = values.OrderBy(v => v).ToList();
            if (list.Count == 0) return 0;
            return list.Count % 2 == 1 ? list[list.Count / 2] : 0.5 * (list[list.Count / 2 - 1] + list[list.Count / 2]);
        }
    }
}
