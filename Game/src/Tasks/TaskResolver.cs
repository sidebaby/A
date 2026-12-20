using System;
using CashEngine.Core;
using Robot.Game.Robot;

namespace Robot.Game.Tasks
{
    public enum TaskOutcome { Success, Mistake }

    /// <summary>What a task attempt produced. The truth the log must reflect.</summary>
    public sealed class TaskResult
    {
        public TaskOutcome Outcome;
        public string TaskId;
        public MistakeDef Mistake;      // null on success
        public bool TaughtBefore;       // lesson already installed -> fewer repeats
    }

    /// <summary>
    /// Resolves an assigned task into success or mistake. Failure chance falls
    /// as Competence rises and as the specific lesson is learned — teaching
    /// actually prevents the mistake from recurring; reassurance does not.
    /// </summary>
    public sealed class TaskResolver
    {
        private readonly TaskRegistry _registry;
        private readonly IRandomSource _random;

        // Base failure odds per task, before competence/lesson adjustment.
        private const double BaseFailure = 0.45;

        public TaskResolver(TaskRegistry registry, IRandomSource random)
        {
            _registry = Guard.NotNull(registry, nameof(registry));
            _random = Guard.NotNull(random, nameof(random));
        }

        public TaskResult Resolve(string taskId, RobotState robot)
        {
            Guard.NotNull(robot, nameof(robot));
            var task = _registry.Task(taskId)
                       ?? throw new ArgumentException("Unknown task: " + taskId, nameof(taskId));

            double failChance = BaseFailure
                                * (1.0 - 0.7 * robot.Traits.CompetenceValue);
            bool taught = robot.KnowsLesson(task.LessonId);
            if (taught) failChance *= 0.35;

            // A little task-specific flavour so tasks don't feel identical.
            switch (task.Id)
            {
                case "feed_cat": failChance *= 1.10; break;   // cats are worse than they look
                case "charge_self": failChance *= 0.85; break; // it cares about its own cables
            }

            var result = new TaskResult { TaskId = taskId, TaughtBefore = taught };

            if (_random.NextDouble() >= failChance)
            {
                result.Outcome = TaskOutcome.Success;
                Logger.Debug(typeof(TaskResolver), $"Task '{taskId}' succeeded.");
                return result;
            }

            if (task.MistakeIds.Count == 0)
            {
                result.Outcome = TaskOutcome.Success;
                return result;
            }

            // Pick a mistake the robot hasn't exhausted; prefer unlearned ones.
            string pickId = null;
            foreach (var m in task.MistakeIds)
            {
                var def = _registry.Mistake(m);
                if (def == null) continue;
                if (robot.KnowsLesson(def.Concept)) continue;
                if (pickId == null || _random.NextDouble() < 0.5) pickId = m;
            }
            pickId ??= _registry.Mistake(task.MistakeIds[0]) != null
                ? task.MistakeIds[_random.Next(0, task.MistakeIds.Count)]
                : task.MistakeIds[0];

            var mistake = _registry.Mistake(pickId);
            result.Outcome = TaskOutcome.Mistake;
            result.Mistake = mistake ?? new MistakeDef
            {
                Id = pickId,
                TaskId = taskId,
                Subject = task.Subject,
                Concept = task.LessonId,
                Consequence = "something is out of place"
            };

            // biasTowardAware: some mistakes are loud enough to notice.
            bool loud = mistake?.Consequence != null &&
                        (mistake.Consequence.Contains("broken") ||
                         mistake.Consequence.Contains("on the floor"));
            robot.EnterMistake(taskId, result.Mistake.Id, result.Mistake.Subject ?? task.Subject, loud);

            Logger.Debug(typeof(TaskResolver), $"Task '{taskId}' failed with '{result.Mistake.Id}'.");
            return result;
        }
    }
}
