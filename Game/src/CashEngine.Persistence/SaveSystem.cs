using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CashEngine.Core;

namespace CashEngine.Persistence
{
    /// <summary>Storage abstraction so tests can run fully in-memory.</summary>
    public interface ISaveStorage
    {
        bool Exists(string name);
        string Read(string name);
        void Write(string name, string content);
        void Delete(string name);
    }

    public sealed class FileSaveStorage : ISaveStorage
    {
        private readonly string _root;
        public FileSaveStorage(string root)
        {
            Guard.NotNullOrWhiteSpace(root, nameof(root));
            _root = root;
            Directory.CreateDirectory(root);
        }
        private string PathFor(string name) => Path.Combine(_root, name + ".save");
        public bool Exists(string name) => File.Exists(PathFor(name));
        public string Read(string name) => File.ReadAllText(PathFor(name), Encoding.UTF8);
        public void Write(string name, string content) => File.WriteAllText(PathFor(name), content, Encoding.UTF8);
        public void Delete(string name) { if (Exists(name)) File.Delete(PathFor(name)); }
    }

    public sealed class InMemorySaveStorage : ISaveStorage
    {
        private readonly Dictionary<string, string> _files = new Dictionary<string, string>();
        public bool Exists(string name) => _files.ContainsKey(name);
        public string Read(string name) => _files.TryGetValue(name, out var c) ? c : throw new FileNotFoundException(name);
        public void Write(string name, string content) => _files[name] = content;
        public void Delete(string name) => _files.Remove(name);
    }

    /// <summary>
    /// Coordinates save/load across a set of ISaveable participants.
    /// Format: one section per saveable, keyed by SaveId.
    /// </summary>
    public sealed class SaveSystem
    {
        private readonly ISaveStorage _storage;
        private readonly List<ISaveable> _saveables = new List<ISaveable>();

        public SaveSystem(ISaveStorage storage)
        {
            _storage = Guard.NotNull(storage, nameof(storage));
        }

        public void Register(ISaveable saveable)
        {
            Guard.NotNull(saveable, nameof(saveable));
            if (_saveables.Any(s => string.Equals(s.SaveId, saveable.SaveId, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Duplicate SaveId: " + saveable.SaveId);
            _saveables.Add(saveable);
        }

        public void Unregister(string saveId) =>
            _saveables.RemoveAll(s => string.Equals(s.SaveId, saveId, StringComparison.OrdinalIgnoreCase));

        public void Save(string slot)
        {
            Guard.NotNullOrWhiteSpace(slot, nameof(slot));
            var sb = new StringBuilder();
            sb.Append(";GameSave v1\n");
            foreach (var s in _saveables)
            {
                var lines = new List<string>();
                s.SaveTo(lines);
                LineBasedSerializer.AppendSection(sb, s.SaveId, lines);
            }
            _storage.Write(slot, sb.ToString());
            Logger.Debug(typeof(SaveSystem), "Saved slot '" + slot + "' (" + _saveables.Count + " sections).");
        }

        public bool Load(string slot)
        {
            Guard.NotNullOrWhiteSpace(slot, nameof(slot));
            if (!_storage.Exists(slot)) return false;
            var text = _storage.Read(slot);
            var lines = text.Split('\n');
            var sections = LineBasedSerializer.SplitSections(lines);
            foreach (var s in _saveables)
            {
                if (sections.TryGetValue(s.SaveId, out var body))
                {
                    try { s.LoadFrom(body); }
                    catch (Exception ex)
                    {
                        Logger.Error(typeof(SaveSystem), $"Section '{s.SaveId}' failed to load: {ex.Message}");
                    }
                }
            }
            Logger.Debug(typeof(SaveSystem), "Loaded slot '" + slot + "'.");
            return true;
        }

        public bool SlotExists(string slot) => _storage.Exists(slot);
        public void Delete(string slot) => _storage.Delete(slot);
    }
}
