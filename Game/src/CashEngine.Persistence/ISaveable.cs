namespace CashEngine.Persistence
{
    /// <summary>
    /// Anything that can flatten its state to / restore it from a list of
    /// plain text lines. Line format is decided by the implementer; the
    /// serializer only handles file layout and escaping.
    /// </summary>
    public interface ISaveable
    {
        /// <summary>Stable id used as the section header in save files.</summary>
        string SaveId { get; }

        /// <summary>Write current state as serialized lines (no trailing newline).</summary>
        void SaveTo(System.Collections.Generic.List<string> lines);

        /// <summary>Restore state from previously saved lines. Must tolerate unknown/extra lines.</summary>
        void LoadFrom(System.Collections.Generic.IReadOnlyList<string> lines);
    }
}
