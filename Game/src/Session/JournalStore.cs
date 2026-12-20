using System;
using System.Collections.Generic;
using CashEngine.Core;
using CashEngine.Persistence;

namespace Robot.Game.Session
{
    /// <summary>
    /// The journal the player reads is itself persisted, so returning after
    /// hours shows real continuity. Registered with SaveSystem alongside the
    /// robot and memory sections.
    /// </summary>
    public sealed class JournalStore : ISaveable
    {
        private readonly List<Dialogue.LogEntry> _entries = new List<Dialogue.LogEntry>();
        public const int KeepLast = 60;

        public IReadOnlyList<Dialogue.LogEntry> Entries => _entries;

        public void Add(Dialogue.LogEntry e)
        {
            _entries.Add(e);
            if (_entries.Count > KeepLast)
                _entries.RemoveRange(0, _entries.Count - KeepLast);
        }

        public void ReplaceWith(IEnumerable<Dialogue.LogEntry> entries)
        {
            _entries.Clear();
            _entries.AddRange(entries);
        }

        public string SaveId => "journal";

        public void SaveTo(List<string> lines)
        {
            foreach (var e in _entries)
            {
                lines.Add(LineBasedSerializer.Kv("e", string.Join("|",
                    e.Day.ToString(),
                    ((int)e.Kind).ToString(),
                    e.ConcealsSomething ? "1" : "0",
                    LineBasedSerializer.Escape(e.Text))));
            }
        }

        public void LoadFrom(IReadOnlyList<string> lines)
        {
            _entries.Clear();
            foreach (var raw in lines)
            {
                if (!LineBasedSerializer.TryParseKv(raw, out var k, out var v)) continue;
                if (k != "e") continue;
                var p = v.Split('|');
                if (p.Length < 4) continue;
                long.TryParse(p[0], out var day);
                int.TryParse(p[1], out var kind);
                _entries.Add(new Dialogue.LogEntry
                {
                    Day = day,
                    Kind = (Dialogue.EntryKind)kind,
                    ConcealsSomething = p[2] == "1",
                    Text = LineBasedSerializer.Unescape(string.Join("|", p, 3, p.Length - 3))
                });
            }
        }
    }
}
