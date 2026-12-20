using System;
using System.Collections.Generic;
using System.IO;
using CashEngine.Core;
using CashEngine.Persistence;

namespace Robot.Game.Tasks
{
    /// <summary>
    /// Loads task/mistake definitions from simple section files so content
    /// lives outside code and can be rewritten freely. Format:
    ///   #task water_plant
    ///   name=water the plant
    ///   subject=plant
    ///   lesson=soil
    ///   mistakes=overwatered, pot_knocked
    ///   kind=make
    ///   #mistake overwatered
    ///   task=water_plant
    ///   subject=plant
    ///   concept=the soil only drinks what it needs
    ///   consequence=floor is wet
    /// </summary>
    public static class TaskDataLoader
    {
        public static TaskRegistry LoadFromDirectory(string dir)
        {
            Guard.NotNullOrWhiteSpace(dir, nameof(dir));
            var registry = new TaskRegistry();
            foreach (var file in Directory.GetFiles(dir, "*.tasks.txt"))
                LoadInto(registry, File.ReadAllLines(file));
            if (registry.Task("water_plant") == null)
                throw new InvalidOperationException("Task data missing or malformed in " + dir);
            return registry;
        }

        public static TaskRegistry LoadFromText(IEnumerable<string> lines)
        {
            var registry = new TaskRegistry();
            LoadInto(registry, lines);
            return registry;
        }

        private static void LoadInto(TaskRegistry registry, IEnumerable<string> lines)
        {
            TaskDef task = null;
            MistakeDef mistake = null;

            void Commit()
            {
                if (task != null && !string.IsNullOrWhiteSpace(task.Name)) registry.AddTask(task);
                if (mistake != null && !string.IsNullOrWhiteSpace(mistake.Consequence)) registry.AddMistake(mistake);
                task = null;
                mistake = null;
            }

            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";")) continue;

                if (line.StartsWith("#task ", StringComparison.Ordinal))
                {
                    Commit();
                    task = new TaskDef { Id = line.Substring(6).Trim() };
                    continue;
                }
                if (line.StartsWith("#mistake ", StringComparison.Ordinal))
                {
                    Commit();
                    mistake = new MistakeDef { Id = line.Substring(9).Trim() };
                    continue;
                }

                if (!LineBasedSerializer.TryParseKv(line, out var k, out var v)) continue;

                if (task != null)
                {
                    switch (k)
                    {
                        case "name": task.Name = v; break;
                        case "subject": task.Subject = v; break;
                        case "lesson": task.LessonId = v; break;
                        case "kind": task.Kind = v; break;
                        case "mistakes":
                            task.MistakeIds.Clear();
                            foreach (var m in v.Split(','))
                                if (m.Trim().Length > 0) task.MistakeIds.Add(m.Trim());
                            break;
                    }
                }
                else if (mistake != null)
                {
                    switch (k)
                    {
                        case "task": mistake.TaskId = v; break;
                        case "subject": mistake.Subject = v; break;
                        case "concept": mistake.Concept = v; break;
                        case "consequence": mistake.Consequence = v; break;
                    }
                }
            }
            Commit();
        }
    }
}
