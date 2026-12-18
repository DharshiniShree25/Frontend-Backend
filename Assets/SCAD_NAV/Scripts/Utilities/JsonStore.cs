using System;
using System.IO;
using UnityEngine;

namespace SCADNav.Utilities
{
    /// <summary>
    /// Small, crash-safe JSON persistence in Application.persistentDataPath.
    /// Writes go to a temp file first and are then swapped in, so a crash mid-write never
    /// leaves a half-written favourites/history file behind.
    /// </summary>
    public static class JsonStore
    {
        public static string PathFor(string fileName)
        {
            return Path.Combine(Application.persistentDataPath, fileName);
        }

        public static T Load<T>(string fileName) where T : class, new()
        {
            string path = PathFor(fileName);
            try
            {
                if (!File.Exists(path))
                {
                    // recover from an interrupted swap
                    string bak = path + ".bak";
                    if (File.Exists(bak)) path = bak;
                    else return new T();
                }
                string json = File.ReadAllText(path);
                if (string.IsNullOrEmpty(json)) return new T();
                var value = JsonUtility.FromJson<T>(json);
                return value ?? new T();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SCAD NAV] Could not read " + fileName + ": " + e.Message);
                return new T();
            }
        }

        public static bool Save<T>(string fileName, T value)
        {
            string path = PathFor(fileName);
            string tmp = path + ".tmp";
            string bak = path + ".bak";
            try
            {
                File.WriteAllText(tmp, JsonUtility.ToJson(value));
                if (File.Exists(bak)) File.Delete(bak);
                if (File.Exists(path)) File.Move(path, bak);
                File.Move(tmp, path);
                if (File.Exists(bak)) File.Delete(bak);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SCAD NAV] Could not save " + fileName + ": " + e.Message);
                return false;
            }
        }

        public static void Delete(string fileName)
        {
            try
            {
                string path = PathFor(fileName);
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SCAD NAV] Could not delete " + fileName + ": " + e.Message);
            }
        }
    }
}
