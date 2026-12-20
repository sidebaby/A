using System;
using System.Collections.Generic;
using CashEngine.Core;
using Robot.Game.Dialogue;
using Robot.Game.Interventions;
using Robot.Game.Robot;
using Robot.Game.Tasks;

namespace Robot.Game.Session
{
    public enum SessionPhase { Naming, ChooseFirstTask, ReadLog, Intervene, AssignNext, Closed }

    /// <summary>One playable visit: read the log, intervene once, assign a task.</summary>
    public sealed class GameSession
    {
        public IReadOnlyList<LogEntry> Log { get; internal set; } = new List<LogEntry>();
        public bool HasMistakeToResolve { get; internal set; }
        public string PendingConceptId { get; internal set; } = "";
        public SessionPhase Phase { get; internal set; } = SessionPhase.Naming;
    }

    /// <summary>
    /// The whole loop. Composed entirely by injection so tests can drive it
    /// with an in-memory save and a fixed seed.
    /// </summary>
    public sealed class CareGame
    {
        private readonly RobotState _robot;
        private readonly TaskResolver _resolver;
        private readonly InterventionResolver _interventions;
        private readonly LogWriter _logWriter;
        private readonly DialogueDatabase _db;
        private readonly IRandomSource _random;
        private readonly TaskRegistry _registry;
        private readonly EventBus _bus;

        // Rolling visible journal (the player reads the last few entries).
        private readonly List<LogEntry> _journal = new List<LogEntry>();
        private string _assignedTaskId;

        public CareGame(RobotState robot, TaskRegistry registry, TaskResolver resolver,
                        InterventionResolver interventions, LogWriter logWriter,
                        DialogueDatabase db, IRandomSource random, EventBus bus = null)
        {
            _robot = Guard.NotNull(robot, nameof(robot));
            _registry = Guard.NotNull(registry, nameof(registry));
            _resolver = Guard.NotNull(resolver, nameof(resolver));
            _interventions = Guard.NotNull(interventions, nameof(interventions));
            _logWriter = Guard.NotNull(logWriter, nameof(logWriter));
            _db = Guard.NotNull(db, nameof(db));
            _random = Guard.NotNull(random, nameof(random));
            _bus = bus ?? new EventBus();
        }

        public RobotState Robot => _robot;
        public IReadOnlyList<LogEntry> Journal => _journal;
        public string AssignedTaskId => _assignedTaskId;
        public EventBus Bus => _bus;

        // ---- Opening -------------------------------------------------------

        /// <summary>The single opening line. Shown once, before naming.</summary>
        public string GetOpeningLine() => _db.Get(_random, "opening");

        public void NameRobot(string name)
        {
            Guard.NotNullOrWhiteSpace(name, nameof(name));
            _robot.Name = name.Trim();
            if (_robot.Name.Length > 24) _robot.Name = _robot.Name.Substring(0, 24);
        }

        public IReadOnlyList<string> GetOpeningChoices() => new[]
        {
            "Make something", "Learn something", "Tell me what you can do"
        };

        /// <summary>Map one of the three opening choices to a first assigned task.</summary>
        public string ChooseOpening(int choiceIndex)
        {
            switch (choiceIndex)
            {
                case 0: return Assign("wash_cup");           // make
                case 1: return Assign("charge_self");        // learn
                case 2:                                       // show: narrate capabilities
                    _journal.Add(new LogEntry
                    {
                        Day = _robot.Day,
                        Kind = EntryKind.Ambient,
                        Text = CapabilitySentence()
                    });
                    return Assign("water_plant");
                default: throw new ArgumentOutOfRangeException(nameof(choiceIndex));
            }
        }

        private string CapabilitySentence()
        {
            var names = new List<string>();
            foreach (var t in _registry.AllTasks) names.Add(t.Name);
            return "I can do these things. " + string.Join(". ", names) +
                   ". Some of them I do well. I have not determined which.";
        }

        // ---- Task assignment & time passing ---------------------------------

        public string Assign(string taskId)
        {
            var task = _registry.Task(taskId)
                       ?? throw new ArgumentException("Unknown task: " + taskId, nameof(taskId));
            _assignedTaskId = taskId;
            _journal.Add(new LogEntry
            {
                Day = _robot.Day,
                Kind = EntryKind.Ambient,
                Text = _db.GetFormatted(_random, "assigned", ("task", task.Name))
            });
            return taskId;
        }

        /// <summary>
        /// Called when the player returns after `hoursAway`. The robot attempted
        /// the assigned task while gone: new log entries, possibly a mistake,
        /// possibly a memory callback. One decision waits at the end.
        /// </summary>
        public GameSession OpenSession(double hoursAway = 8.0)
        {
            int daysAway = Math.Max(1, (int)Math.Round(hoursAway / 8.0));
            _robot.Day += daysAway;
            _robot.SessionIndex++;

            var session = new GameSession();

            // Ambient life happened while away — volume is trust-gated.
            var ambient = _logWriter.WriteAmbientEntries(_robot, daysAway);
            foreach (var a in ambient) _journal.Add(a);

            // Memory callback from real stored history.
            var cb = _logWriter.TryWriteCallback(_robot);
            if (cb != null) _journal.Add(cb);

            // Resolve the assigned task (default to watering on the very first day).
            string taskId = _assignedTaskId ?? "water_plant";
            var result = _resolver.Resolve(taskId, _robot);
            var entry = _logWriter.WriteTaskEntry(taskId, result, _robot);
            _journal.Add(entry);
            _assignedTaskId = null;

            HasPendingDecision = _robot.HasPending;
            session.HasMistakeToResolve = _robot.HasPending;
            if (_robot.HasPending)
            {
                var m = _registry.Mistake(_robot.PendingMistakeId);
                session.PendingConceptId = m?.Concept ?? _registry.Task(taskId)?.LessonId ?? "";
            }

            session.Log = VisibleLog();
            session.Phase = _robot.HasPending ? SessionPhase.Intervene : SessionPhase.AssignNext;
            _bus.Publish(new SessionOpenedEvent(_robot.SessionIndex, session.Log.Count));
            return session;
        }

        /// <summary>The last 3–6 entries, oldest first. What the player actually reads.</summary>
        public IReadOnlyList<LogEntry> VisibleLog()
        {
            int n = Math.Min(_journal.Count, _robot.Traits.VerbosityBand <= 1 ? 3 : 6);
            return _journal.GetRange(_journal.Count - n, n);
        }

        public bool HasPendingDecision { get; private set; }

        // ---- Intervention ----------------------------------------------------

        public InterventionOutcome Intervene(InterventionType type)
        {
            if (!_robot.HasPending)
                throw new InvalidOperationException("There is nothing to respond to.");
            var outcome = _interventions.Apply(type, _robot, HasPendingDecision ? PeekConcept() : "");
            HasPendingDecision = false;

            // The robot's reply IS the diagnosis feedback. It never says which
            // state it was in; the prose differs enough that the player learns.
            string family = type switch
            {
                InterventionType.Reassure => "reassure." + (outcome.StateWas == HiddenState.Aware ? "aware" : "unaware"),
                InterventionType.Teach => "teach." + (outcome.StateWas == HiddenState.Aware ? "aware" : "unaware"),
                _ => "restrict." + (outcome.StateWas == HiddenState.Aware ? "aware" : "unaware")
            };
            var reply = _db.Get(_random, family);
            if (reply != null)
                _journal.Add(new LogEntry { Day = _robot.Day, Kind = EntryKind.Callback, Text = reply });

            _bus.Publish(new InterventionAppliedEvent(type, outcome.StateWas));
            return outcome;
        }

        private string PeekConcept()
        {
            var m = _registry.Mistake(_robot.PendingMistakeId);
            return m?.Concept ?? "";
        }

        public void CloseSession()
        {
            _bus.Publish(new SessionClosedEvent(_robot.Day));
        }
    }

    // Events published through CashEngine.Core.EventBus for anything that cares.
    public sealed class SessionOpenedEvent
    {
        public int SessionIndex; public int EntryCount;
        public SessionOpenedEvent(int i, int c) { SessionIndex = i; EntryCount = c; }
    }
    public sealed class InterventionAppliedEvent
    {
        public InterventionType Type; public HiddenState StateWas;
        public InterventionAppliedEvent(InterventionType t, HiddenState s) { Type = t; StateWas = s; }
    }
    public sealed class SessionClosedEvent
    {
        public long Day;
        public SessionClosedEvent(long d) { Day = d; }
    }
}
