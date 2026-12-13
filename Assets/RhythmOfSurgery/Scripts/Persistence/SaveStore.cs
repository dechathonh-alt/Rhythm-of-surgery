using System;
using System.IO;
using UnityEngine;

namespace Potter
{
    /// <summary>Load-change-save in one step. A disk error is logged and does not stop the game.</summary>
    public static class SaveStore
    {
        public static CaseSaveData Read() => Update(null);

        public static CaseSaveData Update(Action<CaseSaveData> change)
        {
            var data = new CaseSaveData();
            var changed = false;
            try
            {
                var service = new CaseSaveService();
                data = service.Load();
                if (change == null) return data;
                changed = true;
                change(data);
                service.Save(data);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Potter] Could not use the save file: {e.Message}");
                if (!changed) change?.Invoke(data);
            }
            return data;
        }
    }
}
