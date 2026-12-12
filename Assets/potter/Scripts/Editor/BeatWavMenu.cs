using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Potter.EditorTools
{
    /// <summary>Writes one WAV per tempo into Audio/ and assigns it to each case.</summary>
    public static class BeatWavMenu
    {
        private const string AudioFolder = "Assets/potter/Audio";

        [MenuItem("Potter/Generate Beat WAVs")]
        public static void Generate()
        {
            var tempos = new HashSet<int> { SurgeryRules.DefaultBpm };
            var cases = new List<CaseFileSO>();
            foreach (var guid in AssetDatabase.FindAssets("t:CaseFileSO", new[] { "Assets/potter/ScriptableObjects" }))
            {
                var caseFile = AssetDatabase.LoadAssetAtPath<CaseFileSO>(AssetDatabase.GUIDToAssetPath(guid));
                cases.Add(caseFile);
                tempos.Add(caseFile.bpm);
            }

            var beats = SurgeryRules.CountInBeats + SurgeryRules.SongBeats + SurgeryRules.TailBeats;
            foreach (var bpm in tempos)
            {
                var path = PathFor(bpm);
                File.WriteAllBytes(path, WavSynth.ToWav16(WavSynth.Backing(bpm, beats)));
                AssetDatabase.ImportAsset(path);

                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM; // exact seeking on resume
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }

            foreach (var caseFile in cases)
            {
                caseFile.audioClip = AssetDatabase.LoadAssetAtPath<AudioClip>(PathFor(caseFile.bpm));
                EditorUtility.SetDirty(caseFile);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Potter] Generated {tempos.Count} beat WAVs for {cases.Count} cases.");
        }

        private static string PathFor(int bpm) => $"{AudioFolder}/beat_{bpm}.wav";
    }
}
