using System;
using System.Collections.Generic;
using CashEngine.Core;
using CashEngine.Persistence;

namespace Robot.Game.Robot
{
    /// <summary>
    /// The robot's autobiographical memory. Incidents are only ever generated
    /// from stored history — dialogue references this store, never templates.
    /// Trust gates retention: low trust means things stop being written down,
    /// which is why a low-trust robot "never mentions the cup again".
    /// Implements ISaveable so the relationship persists across sessions.
    /// </summary>
    public sealed class IncidentMemory : ISaveable
    {
        private readonly IRandomSource _random;
        private readonly List<Incident> _incidents = new List<Incident>();

        public IncidentMemory(IRandomSource random)
        {
            _random = Guard.NotNull(random, nameof(random));
        }

        public IReadOnlyList<Incident> All => _incidents;
        public int Count => _incidents.Count;

        /// <summary>
        /// Record an incident. Retention is trust-gated via the traits passed in;
        /// returns null when the memory is not kept (robot files nothing).
        /// </summary>
        public Incident Record(string subject, string mistakeId, string taskId,
                               HiddenState state, long day, int sessionIndex,
                               bool concealed, Traits traits)
        {
            Guard.NotNull(traits, nameof(traits));
            double roll = _random.NextDouble();
            if (roll > traits.MemoryRetentionChance)
            {
                Logger.Debug(typeof(IncidentMemory),
                    $"Incident '{mistakeId}' not retained (roll {roll:F2}).");
                return null;
            }
            var inc = new Incident(subject, mistakeId, taskId, state, day, sessionIndex, concealed);
            _incidents.Add(inc);
            return inc;
        }

        public IEnumerable<Incident> Unresolved()
        {
            foreach (var i in _incidents) if (!i.Resolved) yield return i;
        }

        public IEnumerable<Incident> ForTask(string taskId)
        {
            foreach (var i in _incidents) if (i.TaskId == taskId) yield return i;
        }

        public IEnumerable<Incident> BySubject(string subject)
        {
            foreach (var i in _incidents)
                if (string.Equals(i.Subject, subject, StringComparison.OrdinalIgnoreCase))
                    yield return i;
        }

        /// <summary>
        /// Pick an incident for a spontaneous callback: old enough to feel like
        /// memory, weighted toward unresolved or lesson-bearing ones. Returns
        /// null if nothing qualifies. Callback chance itself is rolled by caller.
        /// </summary>
        public Incident PickCallbackCandidate(long currentDay, int minAgeDays = 2)
        {
            Incident best = null;
            double bestScore = -1;
            foreach (var i in _incidents)
            {
                long age = currentDay - i.Day;
                if (age < minAgeDays) continue;
                double score = Math.Min(age, 60) / 60.0;          // older memories weigh more
                if (!i.Resolved) score += 0.5;                     // unspoken things surface
                if (i.StateAtTheTime == HiddenState.Aware) score += 0.3; // shame lingers
                if (_random.NextDouble() < 0.35) score += 0.2;     // slight jitter, still seeded
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        public int CountForMistake(string mistakeId)
        {
            int n = 0;
            foreach (var i in _incidents) if (i.MistakeId == mistakeId) n++;
            return n;
        }

        public void MarkResolved(Incident incident)
        {
            if (incident != null) incident.Resolved = true;
        }

        public void Clear() => _incidents.Clear();

        // ---- ISaveable -----------------------------------------------------
        public string SaveId => "memory";

        public void SaveTo(List<string> lines)
        {
            foreach (var i in _incidents)
            {
                lines.Add(LineBasedSerializer.Kv("inc", string.Join("|",
                    LineBasedSerializer.Escape(i.Subject),
                    LineBasedSerializer.Escape(i.MistakeId),
                    LineBasedSerializer.Escape(i.TaskId),
                    i.StateAtTheTime.ToStorageKey(),
                    i.Day.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    i.SessionIndex.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    i.Concealed ? "1" : "0",
                    i.Resolved ? "1" : "0",
                    LineBasedSerializer.Escape(i.LessonId ?? ""))));
            }
        }

        public void LoadFrom(IReadOnlyList<string> lines)
        {
            _incidents.Clear();
            foreach (var raw in lines)
            {
                if (!LineBasedSerializer.TryParseKv(raw, out var k, out var v)) continue;
                if (k != "inc") continue;
                var p = v.Split('|');
                if (p.Length < 8) continue;
                var inc = new Incident(
                    LineBasedSerializer.Unescape(p[0]),
                    LineBasedSerializer.Unescape(p[1]),
                    LineBasedSerializer.Unescape(p[2]),
                    HiddenStateExtensions.FromStorageKey(p[3]),
                    long.Parse(p[4], System.Globalization.CultureInfo.InvariantCulture),
                    int.Parse(p[5], System.Globalization.CultureInfo.InvariantCulture),
                    p[6] == "1")
                {
                    Resolved = p[7] == "1",
                    LessonId = p.Length > 8 ? LineBasedSerializer.Unescape(p[8]) : ""
                };
                _incidents.Add(inc);
            }
        }
    }
}
