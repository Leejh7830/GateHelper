using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace GateHelper
{
    internal class LogManager
    {
        private static readonly object _logLock = new object();
        private static readonly string LogDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Log");
        private static string _currentLogFilePath;

        public enum Level
        {
            Info,
            Error,
            Warning,
            Critical
        }

        public static void InitializeLogFile()
        {
            lock (_logLock)
            {
                CreateLogDirectoryIfNotExistsLocked();
                _currentLogFilePath = GetLogFilePath();
                CreateLogFileIfNotExistsLocked(_currentLogFilePath);
            }
        }

        // Message 단순 로그 (스레드 안전)
        public static void LogMessage(string message, Level level, [CallerMemberName] string memberName = "")
        {
            lock (_logLock)
            {
                EnsureLogFileLocked();

                try
                {
                    using (StreamWriter writer = File.AppendText(_currentLogFilePath))
                    {
                        writer.WriteLine($"[{DateTime.Now}] [{GetLogLevelString(level)}] {memberName} :: {message}");
                        writer.WriteLine("-------------------------------------------------------------------------------");
                    }
                }
                catch (Exception logEx)
                {
                    Console.WriteLine($"로그 기록 오류: {logEx.Message}");
                }
            }

            try
            {
                Dashboard.DashboardManager.RecordLogEntry(level, memberName, message);
            }
            catch { }
        }

        // 오류 발생 로그 (스레드 안전, 재귀 호출 원천 차단)
        public static void LogException(Exception ex, Level level, [CallerMemberName] string memberName = "")
        {
            if (ex == null) return;

            lock (_logLock)
            {
                EnsureLogFileLocked();

                try
                {
                    using (StreamWriter writer = File.AppendText(_currentLogFilePath))
                    {
                        writer.WriteLine($"[{DateTime.Now}] [{GetLogLevelString(level)}] {memberName}, :: {ex.Message}");
                        writer.WriteLine($"예외 타입: {ex.GetType()}");
                        writer.WriteLine(ex.StackTrace);
                        writer.WriteLine("-------------------------------------------------------------------------------");
                    }
                }
                catch (Exception logEx)
                {
                    Console.WriteLine($"예외 로그 기록 오류: {logEx.Message}");
                }
            }

            try
            {
                Dashboard.DashboardManager.RecordLogEntry(level, memberName, ex.Message);
            }
            catch { }
        }

        private static void EnsureLogFileLocked()
        {
            CreateLogDirectoryIfNotExistsLocked();
            string newLogFilePath = GetLogFilePath();
            if (newLogFilePath != _currentLogFilePath || !File.Exists(_currentLogFilePath))
            {
                _currentLogFilePath = newLogFilePath;
                CreateLogFileIfNotExistsLocked(_currentLogFilePath);
            }
        }

        private static string GetLogFilePath()
        {
            return Path.Combine(LogDirectory, $"Trace_{DateTime.Now:yyyyMMdd}.log");
        }

        private static void CreateLogDirectoryIfNotExistsLocked()
        {
            if (!Directory.Exists(LogDirectory))
            {
                try
                {
                    Directory.CreateDirectory(LogDirectory);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"로그 디렉토리 생성 오류: {ex.Message}");
                }
            }
        }

        private static void CreateLogFileIfNotExistsLocked(string logFilePath)
        {
            if (!File.Exists(logFilePath))
            {
                try
                {
                    File.Create(logFilePath).Dispose();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"로그 파일 생성 오류: {ex.Message}");
                }
            }
        }

        private static string GetLogLevelString(Level level)
        {
            switch (level)
            {
                case Level.Info: return "INFO";
                case Level.Error: return "ERROR";
                case Level.Warning: return "WARNING";
                case Level.Critical: return "CRITICAL";
                default: return "UNKNOWN";
            }
        }

        public static void OpenLogFile()
        {
            string pathToOpen;
            lock (_logLock)
            {
                EnsureLogFileLocked();
                pathToOpen = _currentLogFilePath;
            }

            try
            {
                System.Diagnostics.Process.Start(pathToOpen);
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, $"Failed to open log file: {pathToOpen}");
                MessageBox.Show($"Failed to open log file.\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
