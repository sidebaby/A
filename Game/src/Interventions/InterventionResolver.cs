using System;
using CashEngine.Core;
using Robot.Game.Robot;

namespace Robot.Game.Interventions
{
    public enum InterventionType { Reassure, Teach, Restrict }

    /// <summary>
    /// Applies the intervention matrix. The matrix is real but never shown:
    ///
    ///               | AWARE              | UNAWARE
    ///   Reassure    | Trust ++           | Trust + (mistake will repeat)
    ///   Teach       | Trust -            | Competence ++
    ///   Restrict    | Trust --, hides+   | Trust - (learns fear)
    ///
    /// Side effects encoded here:
    ///  - Teach on AWARE also installs the lesson (it already knew; competence
    ///    still benefits) but costs trust because it reads as accusation.
    ///  - Restrict on AWARE raises future concealment (robot.NoteRestriction).
    ///  - Every intervention resolves the pending incident in memory.
    /// </summary>
    public sealed class InterventionResolver
    {
        // Tuned magnitudes. Doubles on [0,1] scale.
        public const double ReassureTrustAware = 0.14;    // Trust ↑↑
        public const double ReassureTrustUnaware = 0.08;  // Trust ↑
        public const double TeachTrustAware = -0.07;      // Trust ↓
        public const double TeachCompUnaware = 0.16;      // Competence ↑↑
        public const double RestrictTrustAware = -0.18;   // Trust ↓↓
        public const double RestrictTrustUnaware = -0.09; // Trust ↓
        public const double LessonBonus = 0.05;           // small carry when lesson installed

        public InterventionOutcome Apply(InterventionType type, RobotState robot, string conceptId)
        {
            Guard.NotNull(robot, nameof(robot));
            var state = robot.PendingState;
            if (state == HiddenState.None)
                throw new InvalidOperationException("No pending mistake to intervene on.");

            double trustDelta = 0, compDelta = 0;
            bool concealedHarder = false;
            bool lessonInstalled = false;

            switch (type)
            {
                case InterventionType.Reassure:
                    trustDelta = state == HiddenState.Aware ? ReassureTrustAware : ReassureTrustUnaware;
                    break;

                case InterventionType.Teach:
                    if (state == HiddenState.Aware)
                    {
                        trustDelta = TeachTrustAware;
                        compDelta = LessonBonus; // it knew already
                    }
                    else
                    {
                        compDelta = TeachCompUnaware;
                    }
                    if (!string.IsNullOrEmpty(conceptId))
                    {
                        robot.LearnLesson(conceptId);
                        lessonInstalled = true;
                    }
                    break;

                case InterventionType.Restrict:
                    trustDelta = state == HiddenState.Aware ? RestrictTrustAware : RestrictTrustUnaware;
                    if (state == HiddenState.Aware) concealedHarder = true;
                    robot.NoteRestriction();
                    break;
            }

            if (trustDelta != 0) robot.Traits.AddTrust(trustDelta);
            if (compDelta != 0) robot.Traits.AddCompetence(compDelta);

            // Resolve the incident in memory regardless of choice.
            foreach (var inc in robot.Memory.Unresolved())
            {
                if (inc.MistakeId == robot.PendingMistakeId)
                {
                    robot.Memory.MarkResolved(inc);
                    if (lessonInstalled && inc.StateAtTheTime == HiddenState.Unaware)
                        inc.LessonId = conceptId;
                    break;
                }
            }

            var outcome = new InterventionOutcome
            {
                StateWas = state,
                Type = type,
                TrustDelta = trustDelta,
                CompetenceDelta = compDelta,
                ConcealedHarder = concealedHarder,
                LessonInstalled = lessonInstalled
            };
            robot.ClearPending();
            return outcome;
        }
    }

    public sealed class InterventionOutcome
    {
        public HiddenState StateWas;
        public InterventionType Type;
        public double TrustDelta;
        public double CompetenceDelta;
        public bool ConcealedHarder;
        public bool LessonInstalled;
    }
}
