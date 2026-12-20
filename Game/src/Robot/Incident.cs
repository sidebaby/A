using System;

namespace Robot.Game.Robot
{
    /// <summary>
    /// A specific thing that happened, stored with a timestamp so callbacks
    /// can be generated from real history ("It has been 43 days since the cup")
    /// rather than generic templates.
    /// </summary>
    public sealed class Incident
    {
        /// <summary>e.g. "cup", "plant", "letters" — the noun a callback is anchored to.</summary>
        public string Subject { get; }

        /// <summary>e.g. "spilled_cup" — the mistake type that produced it.</summary>
        public string MistakeId { get; }

        /// <summary>The task that was attempted.</summary>
        public string TaskId { get; }

        /// <summary>Hidden state at the time. Aware incidents may have been concealed.</summary>
        public HiddenState StateAtTheTime { get; }

        /// <summary>Game-day the incident occurred (day counter, not wall clock).</summary>
        public long Day { get; }

        /// <summary>Session index within the save, for ordering.</summary>
        public int SessionIndex { get; }

        /// <summary>True if the robot believed it had successfully hidden this.</summary>
        public bool Concealed { get; set; }

        /// <summary>
        /// True once the player has acknowledged the incident (any intervention
        /// aimed at it). Acknowledged incidents stop being repeated as fresh news
        /// but remain eligible for memory callbacks.
        /// </summary>
        public bool Resolved { get; set; }

        /// <summary>What the robot learned afterwards, if taught (e.g. "grip").</summary>
        public string LessonId { get; set; }

        public Incident(string subject, string mistakeId, string taskId, HiddenState stateAtTheTime,
                        long day, int sessionIndex, bool concealed = false)
        {
            if (string.IsNullOrWhiteSpace(subject)) throw new ArgumentException("subject", nameof(subject));
            Subject = subject;
            MistakeId = mistakeId ?? throw new ArgumentNullException(nameof(mistakeId));
            TaskId = taskId ?? throw new ArgumentNullException(nameof(taskId));
            StateAtTheTime = stateAtTheTime;
            Day = day;
            SessionIndex = sessionIndex;
            Concealed = concealed;
        }

        public override string ToString() =>
            $"Incident[{Subject} {MistakeId} day={Day} state={StateAtTheTime.ToStorageKey()}]";
    }
}
