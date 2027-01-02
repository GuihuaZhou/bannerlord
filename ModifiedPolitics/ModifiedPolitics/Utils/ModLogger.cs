// Module diagnostics own the file stream. Scoped buffers retain only text/counters and never retain campaign objects.
// Unscoped records still auto-flush; scoped UI operations batch complete records and flush warnings immediately.
using System;
using System.IO;
using System.Text;
using MCM.Abstractions.Base.Global;
using ModifiedPolitics.Utils;
using TaleWorlds.Library;

namespace ModifiedPolitics.Tool
{
    /// <summary>
    /// Severity levels used by the ModifiedPolitics message logger.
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
    /// Displays messages emitted by ModifiedPolitics without sharing
    /// ModifiedArmy's logging threshold.
    /// </summary>
    public static class ModLogger
    {
        private static readonly object FileLock = new object();
        private static StreamWriter _fileWriter;
        private static bool _fileLoggerUnavailable;
        [ThreadStatic] private static FileLogBatch _activeBatch;

        /// <summary>Batch one synchronous operation. Every accepted record is flushed at its boundary or a bounded chunk.</summary>
        internal static FileBatchScope BeginFileBatch() => new FileBatchScope();

        /// <summary>Publish a diagnostic boundary without ending its enclosing interaction; never propagate a file failure.</summary>
        internal static void FlushFileBatch()
        { try { _activeBatch?.Flush(); } catch { _fileLoggerUnavailable = true; } }

        /// <summary>Account for localization separately from file I/O; this does not enable or generate any record.</summary>
        internal static void RecordLocalization(long ticks)
        {
            if (_activeBatch == null) return;
            _activeBatch.LocalizationTicks += ticks; _activeBatch.LocalizationCalls++;
        }

        internal sealed class FileBatchScope : IDisposable
        {
            private readonly FileLogBatch _parent;
            private bool _disposed;
            internal FileLogBatch Buffer { get; }
            internal FileBatchScope()
            {
                _parent = _activeBatch;
                try { _parent?.Flush(); } catch { _fileLoggerUnavailable = true; }
                Buffer = new FileLogBatch(WriteFileContent); _activeBatch = Buffer;
            }
            internal void Flush()
            { try { Buffer.Flush(); } catch { _fileLoggerUnavailable = true; } }
            public void Dispose()
            {
                if (_disposed) return;
                try { Flush(); } finally { _activeBatch = _parent; _disposed = true; }
            }
        }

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

        private static LogLevel CurrentMinLogLevel
        {
            get
            {
                Settings settings = GlobalSettings<Settings>.Instance;
                return settings?.MinLogLevel.SelectedValue ?? LogLevel.Notice;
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
        public static void FileNotice(string message) => WriteToFile(LogLevel.Notice, message);

        public static void FileInfo(string message) =>
            WriteToFile(LogLevel.Info, message);
        public static void FileWarn(string message) =>
            WriteToFile(LogLevel.Warn, message);
        public static void FileError(string message) =>
            WriteToFile(LogLevel.Error, message);

        private static void Display(
            LogLevel level,
            string message,
            Color color)
        {
            WriteToFile(level, message);

            LogLevel displayThreshold = CurrentMinLogLevel;
            if (displayThreshold == LogLevel.Disabled
                || (int)level < (int)displayThreshold)
            {
                return;
            }

            InformationManager.DisplayMessage(
                new InformationMessage(message, color));
        }

        /// <summary>Lets callers skip expensive detail formatting when the file would discard the entry.</summary>
        internal static bool CanWriteToFile(LogLevel level) =>
            !_fileLoggerUnavailable && AllowsFileLevel(GlobalSettings<Settings>.Instance, level);

        // Use one settings snapshot for both the master switch and the severity threshold.
        internal static bool AllowsFileLevel(Settings settings, LogLevel level)
        {
            LogLevel threshold = settings?.FileMinLogLevel?.SelectedValue ?? LogLevel.Info;
            return (settings?.EnableFileLogging ?? true) && threshold != LogLevel.Disabled
                && (int)level >= (int)threshold;
        }

        /// <summary>
        /// Writes through an auto-flushed UTF-8 stream that permits concurrent
        /// readers. This keeps diagnostics readable while the game is running.
        /// Any file failure is isolated from campaign execution.
        /// </summary>
        private static void WriteToFile(LogLevel level, string message)
        {
            if (!CanWriteToFile(level))
            {
                return;
            }

            try
            {
                string line = string.Format(
                    "[{0:yyyy-MM-dd HH:mm:ss.fff}] [{1}] {2}",
                    DateTime.Now,
                    level,
                    message ?? string.Empty);
                if (_activeBatch != null) _activeBatch.Append(line, level >= LogLevel.Warn);
                else WriteFileContent(line + Environment.NewLine);
            }
            catch
            {
                _fileLoggerUnavailable = true;
            }
        }

        /// <summary>Serialize complete text chunks through the existing auto-flushed stream without filtering them again.</summary>
        private static void WriteFileContent(string text)
        {
            lock (FileLock)
            {
                if (_fileLoggerUnavailable) return;
                if (_fileWriter == null) _fileWriter = CreateFileWriter("ModifiedPolitics.log");
                _fileWriter.Write(text);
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
