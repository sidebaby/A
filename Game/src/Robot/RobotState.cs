using System;
using System.Collections.Generic;
using CashEngine.Core;
using CashEngine.Persistence;

namespace Robot.Game.Robot
{
    /// <summary>
    /// Aggregate root for the robot: name, two-axis traits, the pending hidden
    /// state (set by a mistake, cleared by an intervention), lessons learned,
    /// and memory. Persists via ISaveable so the relationship survives closure.
    /// </summary>
    public sealed class RobotState : ISaveable
    {
        private readonly IncidentMemory _memory;
        private readonly IRandomSource _random;
        private readonly HashSet<string> _lessons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public RobotState(IncidentMemory memory, IRandomSource random, Traits traits = null)
        {
            _memory = Guard.NotNull(memory, nameof(memory));
            _random = Guard.NotNull(random, nameof(random));
            Traits = traits ?? new Traits();
        }

        public string Name { get; set; } = "";
        public bool HasName => !string.IsNullOrWhiteSpace(Name);
        public Traits Traits { get; }
        public IncidentMemory Memory => _memory;

        /// <summary>The mistake currently awaiting the player's reading. Never shown directly.</summary>
        public HiddenState PendingState { get; private set; } = HiddenState.None;
        public string PendingMistakeId { get; private set; } = "";
        public string PendingTaskId { get; private set; } = "";
        public bool PendingConcealed { get; private set; }
        public long Day { get; set; } = 1;
        public int SessionIndex { get; set; } = 0;

        public bool HasPending => PendingState != HiddenState.None;

        /// <summary>How many times restriction has been used on it. Raises concealment.</summary>
        public int RestrictionCount { get; private set; }

        public event Action<HiddenState> PendingStateChanged;

        public bool KnowsLesson(string lessonId) =>
            !string.IsNullOrEmpty(lessonId) && _lessons.Contains(lessonId);

        public void LearnLesson(string lessonId)
        {
            if (!string.IsNullOrEmpty(lessonId)) _lessons.Add(lessonId);
        }

        public IReadOnlyCollection<string> Lessons => _lessons;

        /// <summary>A mistake happened. Decide — from traits and history — whether it sees it.</summary>
        public void EnterMistake(string taskId, string mistakeId, string subject, bool biasTowardAware)
        {
            Guard.NotNullOrWhiteSpace(taskId, nameof(taskId));
            Guard.NotNullOrWhiteSpace(mistakeId, nameof(mistakeId));

            // Awareness model: competence helps perception; a history of being
            // punished for honesty pushes shame inward (aware + concealed);
            // fresh mistakes are more likely to be perceived than old repeated ones.
            double awareChance = 0.35 + 0.45 * Traits.CompetenceValue;
            if (biasTowardAware) awareChance += 0.20;
            awareChance -= 0.08 * Memory.CountForMistake(mistakeId); // repeated blindness deepens
            awareChance = Math.Max(0.05, Math.Min(0.95, awareChance));

            PendingState = _random.NextDouble() < awareChance ? HiddenState.Aware : HiddenState.Unaware;
            PendingMistakeId = mistakeId;
            PendingTaskId = taskId;

            // Aware + low trust (or a history of restriction) -> it hides the evidence.
            double concealChance = PendingState == HiddenState.Aware
                ? Traits.ConcealmentDrive * 0.7 + RestrictionCount * 0.10
                : 0.0;
            PendingConcealed = _random.NextDouble() < concealChance;

            Memory.Record(subject ?? taskId, mistakeId, taskId, PendingState, Day, SessionIndex,
                          PendingConcealed, Traits);

            Logger.Debug(typeof(RobotState),
                $"Mistake '{mistakeId}' -> {PendingState.ToStorageKey()} (concealed={PendingConcealed}).");
            PendingStateChanged?.Invoke(PendingState);
        }

        /// <summary>An intervention was applied to the pending mistake.</summary>
        public void ClearPending()
        {
            PendingState = HiddenState.None;
            PendingMistakeId = "";
            PendingTaskId = "";
            PendingConcealed = false;
            PendingStateChanged?.Invoke(PendingState);
        }

        public void NoteRestriction() => RestrictionCount++;

        // ---- ISaveable -----------------------------------------------------
        public string SaveId => "robot";

        public void SaveTo(List<string> lines)
        {
            lines.Add(LineBasedSerializer.Kv("name", Name));
            lines.Add(LineBasedSerializer.Kv("competence", Traits.CompetenceValue.ToString("R")));
            lines.Add(LineBasedSerializer.Kv("trust", Traits.TrustValue.ToString("R")));
            lines.Add(LineBasedSerializer.Kv("day", Day));
            lines.Add(LineBasedSerializer.Kv("session", SessionIndex));
            lines.Add(LineBasedSerializer.Kv("pending", PendingState.ToStorageKey()));
            lines.Add(LineBasedSerializer.Kv("pendingMistake", PendingMistakeId));
            lines.Add(LineBasedSerializer.Kv("pendingTask", PendingTaskId));
            lines.Add(LineBasedSerializer.Kv("pendingConcealed", PendingConcealed ? "1" : "0"));
            lines.Add(LineBasedSerializer.Kv("restrictions", RestrictionCount));
            foreach (var l in _lessons)
                lines.Add(LineBasedSerializer.Kv("lesson", l));
        }

        public void LoadFrom(IReadOnlyList<string> lines)
        {
            var c = Traits.CompetenceValue;
            var t = Traits.TrustValue;
            var lessons = new List<string>();
            foreach (var raw in lines)
            {
                if (!LineBasedSerializer.TryParseKv(raw, out var k, out var v)) continue;
                switch (k)
                {
                    case "name": Name = v; break;
                    case "competence": double.TryParse(v, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out c); break;
                    case "trust": double.TryParse(v, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out t); break;
                    case "day": long.TryParse(v, out var d); Day = d; break;
                    case "session": int.TryParse(v, out var s); SessionIndex = s; break;
                    case "pending": PendingState = HiddenStateExtensions.FromStorageKey(v); break;
                    case "pendingMistake": PendingMistakeId = v; break;
                    case "pendingTask": PendingTaskId = v; break;
                    case "pendingConcealed": PendingConcealed = v == "1"; break;
                    case "restrictions": int.TryParse(v, out var r); RestrictionCount = r; break;
                    case "lesson": lessons.Add(v); break;
                }
            }
            Traits.Set(c, t);
            _lessons.Clear();
            foreach (var l in lessons) _lessons.Add(l);
        }
    }
}
