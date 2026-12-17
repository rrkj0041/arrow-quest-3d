using System;
using System.IO;
using UnityEngine;

namespace ArrowQuest.Data
{
    /// <summary>
    /// Save storage in Application.persistentDataPath. Writes go to a temp file first and
    /// are then moved into place, so a crash or power loss mid-write cannot corrupt the save.
    /// </summary>
    public sealed class FileSaveStorage : ISaveStorage
    {
        private readonly string _directory;

        public FileSaveStorage(string directory = null)
        {
            _directory = directory ?? Application.persistentDataPath;
        }

        private string PathFor(string name) => Path.Combine(_directory, name);

        public bool TryRead(string name, out string content)
        {
            content = null;
            try
            {
                string path = PathFor(name);
                if (!File.Exists(path)) return false;
                content = File.ReadAllText(path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ArrowQuest] Could not read {name}: {e.Message}");
                return false;
            }
        }

        public void Write(string name, string content)
        {
            Directory.CreateDirectory(_directory);
            string path = PathFor(name);
            string temp = path + ".tmp";
            File.WriteAllText(temp, content);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        public void Delete(string name)
        {
            try
            {
                string path = PathFor(name);
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ArrowQuest] Could not delete {name}: {e.Message}");
            }
        }
    }
}
