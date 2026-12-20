// Module diagnostics routing. Destination thresholds remain independent; this
// utility owns no campaign resources and never changes persistence or gameplay.
using System;
using System.IO;
using System.Text;
using MCM.Abstractions.Base.Global;
using ModifiedArmy.Utils;
using TaleWorlds.Library;

namespace ModifiedArmy.Tool
{
    /// <summary>
    /// Severity levels used by the ModifiedArmy message logger.
    /// </summary>
    public enum LogLevel
    {
        Debug = 0,
        Info = 1,
        Notice = 2,
        Warn = 3,
        Error = 4,
        Disabled = 5
    }

    /// <summary>
    /// Routes every ModifiedArmy log event to the file and campaign feed.
    /// Each destination applies its own severity threshold independently.
    /// </summary>
    public static class ModLogger
    {
        /// <summary>Checks both destinations before expensive message construction.</summary>
        public static bool IsEnabled(LogLevel level) =>
            (CurrentScreenMinLogLevel != LogLevel.Disabled && level >= CurrentScreenMinLogLevel) ||
            (CurrentFileMinLogLevel != LogLevel.Disabled && level >= CurrentFileMinLogLevel);

        /// <summary>Checks only the file destination for file-only diagnostics.</summary>
        internal static bool IsFileEnabled(LogLevel level) =>
            CurrentFileMinLogLevel != LogLevel.Disabled && level >= CurrentFileMinLogLevel;

        /// <summary>Optional verbose probes; ordinary decisions and failures bypass this switch.</summary>
        internal static bool DetailedDiagnosticsEnabled { get; set; } = false;
        private static readonly object FileLock = new object();
        private static StreamWriter _fileWriter;
        private static bool _fileLoggerUnavailable;

        private static readonly Color DebugColor =
            new Color(0.6f, 0.95f, 0.7f);
        private static readonly Color InfoColor =
            new Color(0.7f, 0.9f, 1.0f);
        private static readonly Color NoticeColor =
            new Color(1.0f, 1.0f, 0.6f);
        private static readonly Color WarnColor =
            new Color(1.0f, 0.8f, 0.2f);
        private static readonly Color ErrorColor =
            new Color(1.0f, 0.3f, 0.3f);

        /// <summary>
        /// Reads MCM on every call so a changed threshold applies immediately.
        /// Before MCM becomes available, use the fixed Notice threshold.
        /// </summary>
        private static LogLevel CurrentScreenMinLogLevel
        {
            get
            {
                Settings settings = GlobalSettings<Settings>.Instance;
                if (settings != null)
                {
                    return settings.MinLogLevel.SelectedValue;
                }

                return LogLevel.Notice;
            }
        }

        private static LogLevel CurrentFileMinLogLevel
        {
            get
            {
                Settings settings = GlobalSettings<Settings>.Instance;
                return settings?.FileMinLogLevel?.SelectedValue
                    ?? LogLevel.Info;
            }
        }

        public static void Debug(string message, Color? color = null)
        {
            Display(LogLevel.Debug, message, color ?? DebugColor);
        }

        public static void Info(string message, Color? color = null)
        {
            Display(LogLevel.Info, message, color ?? InfoColor);
        }

        public static void Notice(string message, Color? color = null)
        {
            Display(LogLevel.Notice, message, color ?? NoticeColor);
        }

        public static void Warn(string message, Color? color = null)
        {
            Display(LogLevel.Warn, message, color ?? WarnColor);
        }

        public static void Error(string message, Color? color = null)
        {
            Display(LogLevel.Error, message, color ?? ErrorColor);
        }

        public static void FileDebug(string message) =>
            WriteToFile(LogLevel.Debug, message);
        public static void FileInfo(string message) =>
            WriteToFile(LogLevel.Info, message);
        public static void FileWarn(string message) =>
            WriteToFile(LogLevel.Warn, message);
        public static void FileError(string message) =>
            WriteToFile(LogLevel.Error, message);

        /// <summary>Route creation logs through the standard timestamp and severity format.</summary>
        internal static void Creation(LogLevel level, string message, bool fileOnly = false)
        {
            string text = FormatCreationMessage(message);
            if (fileOnly) WriteToFile(level, text);
            else Display(level, text, level == LogLevel.Error ? ErrorColor :
                level == LogLevel.Warn ? WarnColor : level == LogLevel.Debug ? DebugColor : InfoColor);
        }

        /// <summary>Keep localized punctuation and category labels intact, including in file logs.</summary>
        internal static string FormatCreationMessage(string message) =>
            System.Text.RegularExpressions.Regex.Replace(message ?? string.Empty, @"[+＋()（）\r\n\t ]+", " ").Trim();

        private static void Display(
            LogLevel level,
            string message,
            Color color)
        {
            // Always offer the event to both destinations. Each destination
            // decides independently whether its configured threshold accepts it.
            WriteToFile(level, message);

            LogLevel displayThreshold = CurrentScreenMinLogLevel;
            if (displayThreshold == LogLevel.Disabled
                || (int)level < (int)displayThreshold)
            {
                return;
            }

            InformationManager.DisplayMessage(
                new InformationMessage(message, color));
        }

        /// <summary>
        /// Writes through an auto-flushed UTF-8 stream that permits concurrent
        /// readers. File errors are swallowed so logging cannot break campaign
        /// logic.
        /// </summary>
        private static void WriteToFile(LogLevel level, string message)
        {
            LogLevel threshold = CurrentFileMinLogLevel;
            if (_fileLoggerUnavailable
                || threshold == LogLevel.Disabled
                || (int)level < (int)threshold)
            {
                return;
            }

            try
            {
                lock (FileLock)
                {
                    if (_fileWriter == null)
                    {
                        _fileWriter = CreateFileWriter(
                            "ModifiedArmy.log");
                    }

                    string line = string.Format(
                        "[{0:yyyy-MM-dd HH:mm:ss.fff}] [{1}] {2}",
                        DateTime.Now,
                        level,
                        message ?? string.Empty);
                    _fileWriter.WriteLine(line);
                }
            }
            catch
            {
                _fileLoggerUnavailable = true;
            }
        }

        private static StreamWriter CreateFileWriter(string fileName)
        {
            string directory = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.MyDocuments),
                "Mount and Blade II Bannerlord",
                "Configs",
                "ModLogs");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, fileName);
            FileStream stream = new FileStream(
                path,
                FileMode.Append,
                FileAccess.Write,
                FileShare.ReadWrite);
            return new StreamWriter(
                stream,
                new UTF8Encoding(false))
            {
                AutoFlush = true
            };
        }
    }
}
