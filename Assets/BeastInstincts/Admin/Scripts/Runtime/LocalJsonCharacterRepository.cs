using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace BeastInstincts.Admin
{
    /// <summary>
    /// Guarda los personajes en un JSON en Application.persistentDataPath.
    /// Se usa cuando Firebase no está activado (sin el símbolo BEAST_FIREBASE).
    /// </summary>
    public class LocalJsonCharacterRepository : ICharacterRepository
    {
        [Serializable]
        private class FileModel
        {
            public List<CharacterRecord> characters = new List<CharacterRecord>();
        }

        private readonly string _path;

        public LocalJsonCharacterRepository(string fileName = "characters.json")
        {
            _path = Path.Combine(Application.persistentDataPath, fileName);
        }

        public string Name => "Local (" + _path + ")";

        public Task<List<CharacterRecord>> LoadAllAsync()
        {
            return Task.FromResult(new List<CharacterRecord>(Read().characters));
        }

        public Task SaveAsync(CharacterRecord record)
        {
            var model = Read();
            int index = model.characters.FindIndex(c => c.id == record.id);
            if (index >= 0) model.characters[index] = record.Clone();
            else model.characters.Add(record.Clone());
            Write(model);
            return Task.CompletedTask;
        }

        public Task DeleteAsync(string id)
        {
            var model = Read();
            model.characters.RemoveAll(c => c.id == id);
            Write(model);
            return Task.CompletedTask;
        }

        private FileModel Read()
        {
            if (!File.Exists(_path)) return new FileModel();
            var model = JsonUtility.FromJson<FileModel>(File.ReadAllText(_path));
            return model ?? new FileModel();
        }

        private void Write(FileModel model)
        {
            File.WriteAllText(_path, JsonUtility.ToJson(model, true));
        }
    }
}
