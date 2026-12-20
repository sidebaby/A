using System;

namespace CashEngine.Core
{
    public enum LogLevel { Debug = 0, Info = 1, Warn = 2, Error = 3 }

    /// <summary>
    /// Static logger facade with an injectable sink so tests can capture output
    /// and production code can route wherever it likes. No Unity.
    /// </summary>
    public static class Logger
    {
        public static LogLevel MinLevel = LogLevel.Info;
        public static Action<LogLevel, string, string> Sink = DefaultSink;

        public static void Log(LogLevel level, Type source, string message)
        {
            if (level < MinLevel) return;
            var name = source != null ? source.Name : "Global";
            Sink?.Invoke(level, name, message);
        }

        public static void Debug(Type source, string message) => Log(LogLevel.Debug, source, message);
        public static void Info(Type source, string message) => Log(LogLevel.Info, source, message);
        public static void Warn(Type source, string message) => Log(LogLevel.Warn, source, message);
        public static void Error(Type source, string message) => Log(LogLevel.Error, source, message);

        private static void DefaultSink(LogLevel level, string source, string message)
        {
            Console.WriteLine($"[{level}] {source}: {message}");
        }
    }
}
