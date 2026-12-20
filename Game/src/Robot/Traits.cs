using System;
using CashEngine.Core;

namespace Robot.Game.Robot
{
    /// <summary>
    /// The two axes of the relationship. They are independent by design:
    /// a capable robot that hides things, and a clumsy robot that tells you
    /// everything, are both valid states. Neither is "losing".
    /// Stored as doubles in [0,1] for smooth deltas; exposed as 0..100.
    /// </summary>
    public sealed class Traits
    {
        public const double Min = 0.0;
        public const double Max = 1.0;

        private double _competence;
        private double _trust;

        public Traits(double competence = 0.35, double trust = 0.60)
        {
            _competence = Clamp(competence);
            _trust = Clamp(trust);
        }

        public event Action<double, double> Changed;

        public double CompetenceValue => _competence;
        public double TrustValue => _trust;
        public int Competence => (int)Math.Round(_competence * 100);
        public int Trust => (int)Math.Round(_trust * 100);

        public void AddCompetence(double delta)
        {
            _competence = Clamp(_competence + delta);
            Changed?.Invoke(_competence, _trust);
        }

        public void AddTrust(double delta)
        {
            _trust = Clamp(_trust + delta);
            Changed?.Invoke(_competence, _trust);
        }

        public void Set(double competence, double trust)
        {
            _competence = Clamp(competence);
            _trust = Clamp(trust);
            Changed?.Invoke(_competence, _trust);
        }

        private static double Clamp(double v) => v < Min ? Min : (v > Max ? Max : v);

        /// <summary>
        /// How much the robot writes per entry. THE central signal:
        /// low trust means the log goes quiet. Sentences per entry band.
        /// Never surfaced directly to the player — it only shapes prose.
        /// </summary>
        public int VerbosityBand
        {
            get
            {
                if (_trust >= 0.75) return 3; // talkative
                if (_trust >= 0.45) return 2; // normal
                if (_trust >= 0.25) return 1; // clipped
                return 0;                     // withholding
            }
        }

        /// <summary>Chance an incident gets recorded at all. Low trust erases memories.</summary>
        public double MemoryRetentionChance => 0.35 + 0.65 * _trust;

        /// <summary>Chance the robot volunteers a memory callback when eligible.</summary>
        public double CallbackChance => 0.15 + 0.75 * _trust;

        /// <summary>Chance an aware mistake is concealed rather than leaked.</summary>
        public double ConcealmentDrive => 1.0 - _trust;

        public override string ToString() => $"C:{Competence} T:{Trust}";
    }
}
