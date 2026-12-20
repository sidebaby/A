using System;
using System.Collections.Generic;
using System.IO;
using CashEngine.Core;
using CashEngine.Persistence;
using Robot.Game.Robot;

namespace Robot.Game.Dialogue
{
    /// <summary>
    /// Loads all prose from data files (Data/dialogue.txt). Logic never
    /// contains strings the robot says. Keys look like "ok.water_plant[0]";
    /// a family is addressed as "ok.water_plant" and picked from at random.
    /// Values are unescaped with LineBasedSerializer rules.
    /// </summary>
    public sealed class DialogueDatabase
    {
        private readonly Dictionary<string, List<string>> _families =
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        public static DialogueDatabase LoadFromDirectory(string dir)
        {
            Guard.NotNullOrWhiteSpace(dir, nameof(dir));
            var db = new DialogueDatabase();
            foreach (var file in Directory.GetFiles(dir, "*.txt"))
                if (Path.GetFileName(file).StartsWith("dialogue", StringComparison.OrdinalIgnoreCase))
                    db.Ingest(File.ReadAllLines(file));
            Logger.Info(typeof(DialogueDatabase), "Loaded " + db.FamilyCount + " dialogue families.");
            return db;
        }

        public static DialogueDatabase LoadFromText(IEnumerable<string> lines)
        {
            var db = new DialogueDatabase();
            db.Ingest(lines);
            return db;
        }

        private void Ingest(IEnumerable<string> lines)
        {
            foreach (var raw in lines)
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith(";")) continue;
                if (!LineBasedSerializer.TryParseKv(line, out var key, out var value)) continue;

                // "family[i]" -> "family"
                string family = key, idxPart = null;
                int open = key.IndexOf('[');
                if (open > 0 && key.EndsWith("]"))
                {
                    family = key.Substring(0, open);
                    idxPart = key.Substring(open + 1, key.Length - open - 2);
                }
                if (!_families.TryGetValue(family, out var list))
                {
                    list = new List<string>();
                    _families[family] = list;
                }
                if (idxPart != null && int.TryParse(idxPart, out int idx) && idx >= 0)
                {
                    while (list.Count <= idx) list.Add(null);
                    list[idx] = value;
                }
                else list.Add(value);
            }
        }

        public int FamilyCount => _families.Count;
        public bool Has(string family) => _families.ContainsKey(family);

        /// <summary>Pick a line from a family. Returns null when the family is empty/missing.</summary>
        public string Get(IRandomSource rng, string family)
        {
            if (!_families.TryGetValue(family, out var list)) return null;
            var candidates = new List<string>();
            foreach (var s in list) if (!string.IsNullOrEmpty(s)) candidates.Add(s);
            if (candidates.Count == 0) return null;
            return rng != null ? rng.Pick(candidates) : candidates[0];
        }

        /// <summary>Get a line and fill {tokens}.</summary>
        public string GetFormatted(IRandomSource rng, string family,
                                   params (string token, string value)[] tokens)
        {
            var s = Get(rng, family);
            if (s == null) return null;
            foreach (var (token, value) in tokens)
                s = s.Replace("{" + token + "}", value);
            return s;
        }
    }
}
