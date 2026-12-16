using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using static GateHelper.LogManager;

namespace GateHelper
{
    /// <summary>
    /// 옵션(EnablePerfProfiling)이 ON일 때만 동작하는 무침습(Non-Intrusive) 접속 성능·리소스 프로파일러.
    /// 옵션 OFF 시 즉시 null을 반환해 할당 0 · 오버헤드 0%를 보장하며,
    /// 옵션 ON 시 민감정보(ID/PW/OTP/IP/서버명) 없이 구간별 소요 시간(ms)과 RAM/GDI/User 핸들 추이를 1줄로 기록합니다.
    /// </summary>
    public static class ConnectionProfiler
    {
        public static volatile bool Enabled = false;

        // 현재 진행 중인 서버 접속 세션 참조 (ConnectToServer 내부 세부 구간 계측용, 시그니처 변경 없음)
        private static volatile PerfSession _activeConnectSession;

        public static PerfSession ActiveConnectSession => Enabled ? _activeConnectSession : null;

        public static PerfSession BeginAuth()
        {
            if (!Enabled) return null;
            return new PerfSession("AUTH", isConnectSession: false);
        }

        public static PerfSession BeginConnect(string entryPath)
        {
            if (!Enabled) return null;
            var session = new PerfSession("CONNECT", isConnectSession: true);
            if (!string.IsNullOrEmpty(entryPath))
            {
                session.SetTag("Path", entryPath);
            }
            _activeConnectSession = session;
            return session;
        }

        [DllImport("user32.dll")]
        private static extern uint GetGuiResources(IntPtr hProcess, uint uiFlags);

        private const uint GR_GDIOBJECTS = 0;
        private const uint GR_USEROBJECTS = 1;

        private static string CaptureResourceSnapshot()
        {
            try
            {
                using (var proc = Process.GetCurrentProcess())
                {
                    double memMb = proc.WorkingSet64 / (1024.0 * 1024.0);
                    uint gdi = GetGuiResources(proc.Handle, GR_GDIOBJECTS);
                    uint user = GetGuiResources(proc.Handle, GR_USEROBJECTS);
                    return string.Format(CultureInfo.InvariantCulture, "Mem={0:F1}MB | GDI={1} | User={2}", memMb, gdi, user);
                }
            }
            catch
            {
                return "Mem=N/A";
            }
        }

        public sealed class PerfSession
        {
            private readonly object _lock = new object();
            private readonly string _category;
            private readonly bool _isConnectSession;
            private readonly Stopwatch _totalSw = Stopwatch.StartNew();
            private readonly List<string> _segments = new List<string>(10);
            private bool _completed;

            internal PerfSession(string category, bool isConnectSession)
            {
                _category = category;
                _isConnectSession = isConnectSession;
            }

            public long MarkStart() => _totalSw.ElapsedMilliseconds;

            public void SetTag(string key, string value)
            {
                if (_completed || string.IsNullOrEmpty(key)) return;
                lock (_lock)
                {
                    _segments.Add($"{key}={value}");
                }
            }

            public void RecordStep(string stepName, long startMs, string meta = null)
            {
                if (_completed || string.IsNullOrEmpty(stepName)) return;
                long elapsed = Math.Max(0, _totalSw.ElapsedMilliseconds - startMs);
                string entry = string.IsNullOrEmpty(meta)
                    ? $"{stepName}={elapsed}ms"
                    : $"{stepName}={elapsed}ms({meta})";

                lock (_lock)
                {
                    _segments.Add(entry);
                }
            }

            public string Complete(string result)
            {
                if (_completed) return string.Empty;
                _completed = true;
                _totalSw.Stop();

                if (_isConnectSession && ReferenceEquals(_activeConnectSession, this))
                {
                    _activeConnectSession = null;
                }

                var sb = new StringBuilder(256);
                sb.Append("[PERF][").Append(_category).Append("] ");
                sb.Append("Result=").Append(string.IsNullOrEmpty(result) ? "UNKNOWN" : result);
                sb.Append(" | Total=").Append(_totalSw.ElapsedMilliseconds).Append("ms");

                lock (_lock)
                {
                    for (int i = 0; i < _segments.Count; i++)
                    {
                        sb.Append(" | ").Append(_segments[i]);
                    }
                }

                sb.Append(" | ").Append(CaptureResourceSnapshot());

                string summary = sb.ToString();
                LogMessage(summary, Level.Info, "ConnectionProfiler");
                return summary;
            }
        }
    }
}
