using System;
using System.Collections.Generic;
using CashEngine.Core;
using Robot.Game.Robot;
using Robot.Game.Tasks;

namespace Robot.Game.Dialogue
{
    public enum EntryKind { TaskSuccess, MistakeUnaware, MistakeAwareLeak, MistakeAwareConcealed, Ambient, Callback }

    public sealed class LogEntry
    {
        public long Day;
        public EntryKind Kind;
        public string Text;
        /// <summary>True when a mistake happened but the text does not admit it. The player must notice.</summary>
        public bool ConcealsSomething;
    }

    /// <summary>
    /// Turns real state (task results, hidden state, memory) into the log the
    /// player reads. Trust controls volume: low trust produces fewer entries
    /// and shorter ones. This is the signal — never annotated.
    /// </summary>
    public sealed class LogWriter
    {
        private readonly DialogueDatabase _db;
        private readonly IRandomSource _random;

        public LogWriter(DialogueDatabase db, IRandomSource random)
        {
            _db = Guard.NotNull(db, nameof(db));
            _random = Guard.NotNull(random, nameof(random));
        }

        /// <summary>Write the entry for a resolved task attempt.</summary>
        public LogEntry WriteTaskEntry(string taskId, TaskResult result, RobotState robot)
        {
            var traits = robot.Traits;
            if (result.Outcome == TaskOutcome.Success)
            {
                // High trust: occasional second sentence of plain observation.
                string text = _db.Get(_random, "ok." + taskId);
                if (traits.VerbosityBand >= 3 && _random.NextDouble() < 0.4)
                {
                    var extra = _db.Get(_random, "extra_ok." + taskId);
                    if (extra != null) text += " " + extra;
                }
                return new LogEntry { Day = robot.Day, Kind = EntryKind.TaskSuccess, Text = TrimToBand(text, traits.VerbosityBand) };
            }

            var m = result.Mistake;
            string family;
            bool conceals = false;
            EntryKind kind;
            switch (robot.PendingState)
            {
                case HiddenState.Unaware:
                    family = "unaware." + m.Id;
                    kind = EntryKind.MistakeUnaware;
                    break;
                default: // Aware
                    if (robot.PendingConcealed)
                    {
                        family = "concealed." + m.Id;
                        kind = EntryKind.MistakeAwareConcealed;
                        conceals = true;
                    }
                    else
                    {
                        family = "aware." + m.Id;
                        kind = EntryKind.MistakeAwareLeak;
                    }
                    break;
            }

            var line = _db.Get(_random, family) ?? ("The " + (m.Subject ?? taskId) + " is affected.");
            return new LogEntry
            {
                Day = robot.Day,
                Kind = kind,
                Text = TrimToBand(line, traits.VerbosityBand),
                ConcealsSomething = conceals
            };
        }

        /// <summary>Filler/ambient entries. Low trust means fewer and clipped.</summary>
        public List<LogEntry> WriteAmbientEntries(RobotState robot, int daysAway)
        {
            var list = new List<LogEntry>();
            int band = robot.Traits.VerbosityBand;
            // Volume falls with trust: this is the "log going quiet" mechanic.
            int count = band switch { 3 => Math.Min(daysAway, 3), 2 => Math.Min(daysAway, 2),
                                      1 => Math.Min(daysAway, 1), _ => 0 };
            for (int i = 0; i < count; i++)
            {
                string family = band <= 1 ? "ambient_quiet" : "ambient";
                var text = _db.Get(_random, family);
                if (text != null)
                    list.Add(new LogEntry { Day = robot.Day, Kind = EntryKind.Ambient, Text = text });
            }
            return list;
        }

        /// <summary>Memory callback from stored history only. Null if nothing qualifies or trust is too low to volunteer.</summary>
        public LogEntry TryWriteCallback(RobotState robot)
        {
            if (_random.NextDouble() > robot.Traits.CallbackChance) return null;
            var inc = robot.Memory.PickCallbackCandidate(robot.Day);
            if (inc == null) return null;

            long days = Math.Max(1, robot.Day - inc.Day);
            var text = _db.GetFormatted(_random, "callback",
                ("subject", inc.Subject),
                ("days", days.ToString()),
                ("old", inc.Day.ToString()));
            if (text == null) return null;
            return new LogEntry { Day = robot.Day, Kind = EntryKind.Callback, Text = text };
        }

        /// <summary>Verbosity shaping: at low bands, keep only the first sentences.</summary>
        private static string TrimToBand(string text, int band)
        {
            if (band >= 3 || string.IsNullOrEmpty(text)) return text;
            int maxSentences = band + 1; // band2->3, band1->2, band0->1
            var parts = new List<string>();
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '.')
                {
                    parts.Add(text.Substring(start, i - start + 1));
                    start = i + 1;
                    while (start < text.Length && text[start] == ' ') start++;
                }
            }
            if (start < text.Length) parts.Add(text.Substring(start));
            int keep = Math.Min(parts.Count, maxSentences);
            return string.Join(" ", parts.GetRange(0, keep)).Trim();
        }
    }
}
