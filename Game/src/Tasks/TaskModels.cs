using System.Collections.Generic;

namespace Robot.Game.Tasks
{
    /// <summary>Data-only definitions loaded from files. Logic never embeds prose.</summary>
    public sealed class TaskDef
    {
        public string Id;
        public string Name;          // "water the plant"
        public string Subject;       // "plant" — anchors memory callbacks
        public string LessonId;      // concept a Teach can install, e.g. "soil"
        public List<string> MistakeIds = new List<string>();
        public string Kind;          // make | learn | show
    }

    public sealed class MistakeDef
    {
        public string Id;            // "spilled_cup"
        public string TaskId;
        public string Subject;       // "cup"
        public string Concept;       // what teaching would convey: "grip"
        public string Consequence;   // physical truth, used by log writer: "cup on floor"
    }

    public sealed class TaskRegistry
    {
        private readonly Dictionary<string, TaskDef> _tasks =
            new Dictionary<string, TaskDef>(System.StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, MistakeDef> _mistakes =
            new Dictionary<string, MistakeDef>(System.StringComparer.OrdinalIgnoreCase);

        public void AddTask(TaskDef t) => _tasks[t.Id] = t;
        public void AddMistake(MistakeDef m) => _mistakes[m.Id] = m;

        public TaskDef Task(string id) => _tasks.TryGetValue(id, out var t) ? t : null;
        public MistakeDef Mistake(string id) => _mistakes.TryGetValue(id, out var m) ? m : null;
        public IEnumerable<TaskDef> AllTasks => _tasks.Values;
        public IEnumerable<MistakeDef> AllMistakes => _mistakes.Values;
    }
}
