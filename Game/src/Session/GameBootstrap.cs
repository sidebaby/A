using System;
using System.Collections.Generic;
using System.IO;
using CashEngine.Core;
using CashEngine.Persistence;
using Robot.Game.Dialogue;
using Robot.Game.Interventions;
using Robot.Game.Robot;
using Robot.Game.Tasks;

namespace Robot.Game.Session
{
    /// <summary>
    /// Composition root. Wires everything with constructor injection, hooks
    /// the journal to the game loop, and owns save/load of the relationship.
    /// </summary>
    public sealed class GameBootstrap : IDisposable
    {
        public const string DefaultSlot = "robot";

        public SeededRandom Random { get; }
        public EventBus Bus { get; }
        public TaskRegistry Registry { get; }
        public DialogueDatabase Dialogue { get; }
        public IncidentMemory Memory { get; }
        public Traits Traits { get; }
        public RobotState Robot { get; }
        public LogWriter LogWriter { get; }
        public JournalStore Journal { get; }
        public CareGame Game { get; }
        public SaveSystem Saves { get; }

        private readonly ISaveStorage _storage;
        private readonly ServiceRegistry _services = new ServiceRegistry();

        public GameBootstrap(string dataDir = null, ISaveStorage storage = null, int? seed = null)
        {
            Logger.MinLevel = LogLevel.Warn; // a game console shouldn't print engine chatter

            Random = SeededRandom.FromSeedOrDefault(seed ?? 20261220);
            Bus = new EventBus();

            // Data: prefer files, fall back to embedded defaults resolved next to the exe.
            dataDir ??= LocateDataDir();
            Registry = dataDir != null ? TaskDataLoader.LoadFromDirectory(dataDir) : throw new DirectoryNotFoundException("Data directory not found.");
            Dialogue = DialogueDatabase.LoadFromDirectory(dataDir);

            Memory = new IncidentMemory(Random);
            Traits = new Traits(competence: 0.35, trust: 0.60);
            Robot = new RobotState(Memory, Random, Traits);

            var resolver = new TaskResolver(Registry, Random);
            var interventions = new InterventionResolver();
            LogWriter = new LogWriter(Dialogue, Random);
            Journal = new JournalStore();
            Game = new CareGame(Robot, Registry, resolver, interventions, LogWriter, Dialogue, Random, Bus);

            _storage = storage ?? new FileSaveStorage(Path.Combine(Environment.CurrentDirectory, "saves"));
            Saves = new SaveSystem(_storage);
            Saves.Register(Robot);
            Saves.Register(Memory);
            Saves.Register(Journal);

            _services.Register(Bus); // convenience only; nothing depends on it

            // Keep the persisted journal in sync with the in-memory one.
            SyncJournal();
        }

        private static string LocateDataDir()
        {
            var probes = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "Data"),
                Path.Combine(Directory.GetCurrentDirectory(), "Data"),
                Path.Combine(Directory.GetCurrentDirectory(), "..", "Data"),
                "/workspace/Game/Data"
            };
            foreach (var p in probes)
                if (Directory.Exists(p)) return p;
            return null;
        }

        public void SyncJournal()
        {
            Journal.ReplaceWith(Game.Journal);
        }

        public bool HasSave(string slot = DefaultSlot) => Saves.SlotExists(slot);

        public bool Load(string slot = DefaultSlot)
        {
            if (!Saves.Load(slot)) return false;
            SyncJournal();
            return true;
        }

        public void Save(string slot = DefaultSlot)
        {
            SyncJournal();
            Saves.Save(slot);
        }

        public ServiceRegistry Services => _services;

        public void Dispose() { }
    }
}
