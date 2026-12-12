using System;
using System.IO;
using UnityEngine;

namespace Potter
{
    /// <summary>Reads and writes case progress as JSON.</summary>
    public sealed class CaseSaveService
    {
        public string FilePath { get; }

        public CaseSaveService()
            : this(Path.Combine(Application.persistentDataPath, "potter", "case_save.json")) { }

        public CaseSaveService(string filePath)
        {
            FilePath = filePath;
        }

        /// <summary>
        /// Returns saved progress, or empty progress if there is no file.
        /// An unreadable file is copied to *.corrupt before empty progress is returned.
        /// </summary>
        public CaseSaveData Load()
        {
            if (!File.Exists(FilePath)) return new CaseSaveData();

            try
            {
                var data = JsonUtility.FromJson<CaseSaveData>(File.ReadAllText(FilePath));
                if (data != null && data.records != null) return data;
                Debug.LogWarning($"[Potter] Save file has no data: {FilePath}");
            }
            catch (ArgumentException e)
            {
                Debug.LogWarning($"[Potter] Save file is not valid JSON: {e.Message}");
            }

            File.Copy(FilePath, FilePath + ".corrupt", true);
            return new CaseSaveData();
        }

        /// <summary>Writes to a temp file first so an interrupted write keeps the previous save.</summary>
        public void Save(CaseSaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));

            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            var tempPath = FilePath + ".tmp";
            File.WriteAllText(tempPath, JsonUtility.ToJson(data, true));

            if (File.Exists(FilePath)) File.Replace(tempPath, FilePath, null);
            else File.Move(tempPath, FilePath);
        }
    }
}
