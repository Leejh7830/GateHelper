// =============================================================================
// LogValidator Standalone Verification Harness (Not compiled into GateHelper.csproj)
//
// 실행 방법 (VS2022 Roslyn csc.exe, Release 빌드 후 실행):
//   $csc = "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
//   & $csc /nologo /platform:x86 /r:bin\Release\GateHelper.exe /r:System.dll /r:System.Core.dll /out:bin\Release\__lv_harness.exe LogValidator\Tests\LogValidatorHarness.cs
//   Copy-Item bin\Release\GateHelper.exe.config bin\Release\__lv_harness.exe.config -Force
//   & bin\Release\__lv_harness.exe
//   Remove-Item bin\Release\__lv_harness.exe, bin\Release\__lv_harness.exe.config -Force
//
// 기대 결과: SUMMARY: Passed=65, Failed=0 (ExitCode 0)
// =============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GateHelper.LogValidator.Core;
using GateHelper.LogValidator.Models;
using GateHelper.LogValidator.Services;

class LogValidatorHarness
{
    static int _passed = 0;
    static int _failed = 0;

    static void Assert(bool cond, string name, string detail = "")
    {
        if (cond)
        {
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        else
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name} :: {detail}");
        }
    }

    static RawLogModel Log(int line, string msg, string unit = "SYSTEM", string file = "a.log", int secOffset = 0)
    {
        return new RawLogModel(line, msg, "PLC", file)
        {
            UnitID = unit,
            LogTime = new DateTime(2026, 12, 19, 10, 0, 0).AddSeconds(secOffset)
        };
    }

    static ScenarioStepModel Step(int no, string name, string pat, bool opt = false, double timeout = 0, int groupId = 0, string groupType = "AND")
    {
        return new ScenarioStepModel
        {
            StepNo = no,
            EventName = name,
            MaskingPattern = pat,
            Direction = "TX",
            IsOptional = opt,
            TimeoutSeconds = timeout,
            GroupId = groupId,
            GroupType = groupType
        };
    }

    static ScenarioEvaluator Run(List<RawLogModel> logs, List<ScenarioStepModel> steps)
    {
        var eval = new ScenarioEvaluator { ScenarioName = "Test", Steps = steps };
        new LogValidatorEngine().Validate(logs, new List<ScenarioEvaluator> { eval });
        return eval;
    }

    static void Main()
    {
        // T1: Last 2 steps are AND group (reverse order) -> SUCCESS
        {
            var steps = new List<ScenarioStepModel>
            {
                Step(1, "START", "EVT_START *"),
                Step(2, "END_A", "EVT_END_A *", groupId: 1, groupType: "AND"),
                Step(3, "END_B", "EVT_END_B *", groupId: 1, groupType: "AND"),
            };
            var logs = new List<RawLogModel>
            {
                Log(1, "EVT_START 1", "J1ESTO101", secOffset: 0),
                Log(2, "EVT_END_B 1", "J1ESTO101", secOffset: 1),
                Log(3, "EVT_END_A 1", "J1ESTO101", secOffset: 2),
            };
            var r = Run(logs, steps);
            Assert(r.Status == EvaluationResultStatus.SUCCESS && r.Progress == "1 / 1 PASSED" && r.StepReports.Count == 1 && r.StepReports[0].MatchedLineNumbers.Count == 3,
                "T1_LastStepAndGroup", $"Status={r.Status}, Progress={r.Progress}");
        }

        // T2: Last 2 steps are OR group -> SUCCESS on 1 match
        {
            var steps = new List<ScenarioStepModel>
            {
                Step(1, "START", "EVT_START *"),
                Step(2, "END_A", "EVT_END_A *", groupId: 1, groupType: "OR"),
                Step(3, "END_B", "EVT_END_B *", groupId: 1, groupType: "OR"),
            };
            var logs = new List<RawLogModel>
            {
                Log(1, "EVT_START 1", "J1ESTO101", secOffset: 0),
                Log(2, "EVT_END_B 1", "J1ESTO101", secOffset: 1),
            };
            var r = Run(logs, steps);
            Assert(r.Status == EvaluationResultStatus.SUCCESS && r.Progress == "1 / 1 PASSED",
                "T2_LastStepOrGroup", $"Status={r.Status}, Progress={r.Progress}");
        }

        // T3: First 2 steps are AND group (starts with 2nd member) -> SUCCESS
        {
            var steps = new List<ScenarioStepModel>
            {
                Step(1, "INIT_A", "INIT_A *", groupId: 1, groupType: "AND"),
                Step(2, "INIT_B", "INIT_B *", groupId: 1, groupType: "AND"),
                Step(3, "DONE", "DONE *"),
            };
            var logs = new List<RawLogModel>
            {
                Log(1, "INIT_B 1", "J1ESTO101", secOffset: 0),
                Log(2, "INIT_A 1", "J1ESTO101", secOffset: 1),
                Log(3, "DONE 1", "J1ESTO101", secOffset: 2),
            };
            var r = Run(logs, steps);
            Assert(r.Status == EvaluationResultStatus.SUCCESS && r.Progress == "1 / 1 PASSED",
                "T3_FirstStepAndGroup", $"Status={r.Status}, Progress={r.Progress}");
        }

        // T4: First 2 steps are OR group (starts with 2nd member) -> SUCCESS
        {
            var steps = new List<ScenarioStepModel>
            {
                Step(1, "INIT_A", "INIT_A *", groupId: 1, groupType: "OR"),
                Step(2, "INIT_B", "INIT_B *", groupId: 1, groupType: "OR"),
                Step(3, "DONE", "DONE *"),
            };
            var logs = new List<RawLogModel>
            {
                Log(1, "INIT_B 1", "J1ESTO101", secOffset: 0),
                Log(2, "DONE 1", "J1ESTO101", secOffset: 1),
            };
            var r = Run(logs, steps);
            Assert(r.Status == EvaluationResultStatus.SUCCESS && r.Progress == "1 / 1 PASSED",
                "T4_FirstStepOrGroup", $"Status={r.Status}, Progress={r.Progress}");
        }

        // T5: Optional step with noise logs
        {
            var steps = new List<ScenarioStepModel>
            {
                Step(1, "S1", "S1"),
                Step(2, "OPT", "OPT", opt: true),
                Step(3, "S3", "S3"),
            };
            var logsA = new List<RawLogModel>
            {
                Log(1, "S1", secOffset: 0),
                Log(2, "NOISE_LINE_1", secOffset: 1),
                Log(3, "OPT", secOffset: 2),
                Log(4, "NOISE_LINE_2", secOffset: 3),
                Log(5, "S3", secOffset: 4),
            };
            var rA = Run(logsA, steps);
            Assert(rA.Status == EvaluationResultStatus.SUCCESS && rA.StepReports[0].MatchedLineNumbers.Count == 3,
                "T5a_OptionalAppearsAfterNoise", $"Status={rA.Status}, Matched={rA.StepReports[0].MatchedLineNumbers.Count}");

            var logsB = new List<RawLogModel>
            {
                Log(1, "S1", secOffset: 0),
                Log(2, "NOISE_LINE_1", secOffset: 1),
                Log(3, "S3", secOffset: 2),
            };
            var rB = Run(logsB, steps);
            Assert(rB.Status == EvaluationResultStatus.SUCCESS && rB.StepReports[0].MatchedLineNumbers.Count == 2,
                "T5b_OptionalSkippedOnNextRequired", $"Status={rB.Status}, Matched={rB.StepReports[0].MatchedLineNumbers.Count}");
        }

        // T6: Trailing optional step
        {
            var steps = new List<ScenarioStepModel>
            {
                Step(1, "S1", "S1"),
                Step(2, "OPT_END", "OPT_END", opt: true),
            };
            var logsA = new List<RawLogModel>
            {
                Log(1, "S1", secOffset: 0),
                Log(2, "NOISE", secOffset: 1),
                Log(3, "OPT_END", secOffset: 2),
            };
            var rA = Run(logsA, steps);
            Assert(rA.Status == EvaluationResultStatus.SUCCESS && rA.StepReports[0].MatchedLineNumbers.Count == 2,
                "T6a_TrailingOptionalMatchesAfterNoise", $"Status={rA.Status}, Matched={rA.StepReports[0].MatchedLineNumbers.Count}");

            var logsB = new List<RawLogModel>
            {
                Log(1, "S1", secOffset: 0),
                Log(2, "NOISE", secOffset: 1),
            };
            var rB = Run(logsB, steps);
            Assert(rB.Status == EvaluationResultStatus.SUCCESS && rB.StepReports[0].MatchedLineNumbers.Count == 1,
                "T6b_TrailingOptionalSuccessAtEOF", $"Status={rB.Status}, Matched={rB.StepReports[0].MatchedLineNumbers.Count}");
        }

        // T7: Unit isolation - interleaved A Step1 + B Step2 -> NO false SUCCESS (A cut off at EOF -> INCOMPLETE)
        {
            var steps = new List<ScenarioStepModel>
            {
                Step(1, "S1", "CMD_START *"),
                Step(2, "S2", "CMD_DONE *"),
            };
            var logs = new List<RawLogModel>
            {
                Log(1, "CMD_START A", "J1ESTO101", secOffset: 0),
                Log(2, "CMD_DONE B", "J1ESTO102", secOffset: 1),
            };
            var r = Run(logs, steps);
            Assert(r.Status == EvaluationResultStatus.Ready && r.Progress == "0 / 0 (1 INCOMPLETE)" &&
                   r.StepReports.Count == 1 && r.StepReports[0].StepStatus == ValidatorConstants.STATUS_INCOMPLETE,
                "T7_UnitIsolation_NoFalseSuccess", $"Status={r.Status}, Progress={r.Progress}");
        }

        // T8: Unit isolation - parallel interleaved cycles -> BOTH SUCCESS & tagged
        {
            var steps = new List<ScenarioStepModel>
            {
                Step(1, "S1", "CMD_START *"),
                Step(2, "S2", "CMD_DONE *"),
            };
            var logs = new List<RawLogModel>
            {
                Log(1, "CMD_START A", "J1ESTO101", secOffset: 0),
                Log(2, "CMD_START B", "J1ESTO102", secOffset: 1),
                Log(3, "CMD_DONE B", "J1ESTO102", secOffset: 2),
                Log(4, "CMD_DONE A", "J1ESTO101", secOffset: 3),
            };
            var r = Run(logs, steps);
            bool tagged = r.StepReports.Count == 2 &&
                          r.StepReports[0].StepDisplayHeader.Contains("[J1ESTO102]") &&
                          r.StepReports[1].StepDisplayHeader.Contains("[J1ESTO101]");
            Assert(r.Status == EvaluationResultStatus.SUCCESS && r.Progress == "2 / 2 PASSED" && tagged,
                "T8_UnitIsolation_ParallelSuccess", $"Status={r.Status}, Progress={r.Progress}");
        }

        // T9: Unit cycle with shared SYSTEM log in the middle -> SUCCESS
        {
            var steps = new List<ScenarioStepModel>
            {
                Step(1, "S1", "CMD_START *"),
                Step(2, "SYS", "SYS_ACK"),
                Step(3, "S2", "CMD_DONE *"),
            };
            var logs = new List<RawLogModel>
            {
                Log(1, "CMD_START A", "J1ESTO101", secOffset: 0),
                Log(2, "SYS_ACK", "SYSTEM", secOffset: 1),
                Log(3, "CMD_DONE A", "J1ESTO101", secOffset: 2),
            };
            var r = Run(logs, steps);
            Assert(r.Status == EvaluationResultStatus.SUCCESS && r.Progress == "1 / 1 PASSED",
                "T9_UnitWithSystemLog", $"Status={r.Status}, Progress={r.Progress}");
        }

        // T10: LogPatternMatcher regex escape + empty pattern guard
        {
            var rx = LogPatternMatcher.BuildRegex("[INFO] (A+B) $100 *");
            bool exactOk = LogPatternMatcher.IsMatch(rx, "[INFO] (A+B) $100 OK");
            bool partialNo = !LogPatternMatcher.IsMatch(rx, "PREFIX [INFO] (A+B) $100 OK");
            var emptyRx = LogPatternMatcher.BuildRegex("   ");
            bool emptyNo = emptyRx == null && !LogPatternMatcher.IsMatch(emptyRx, "ANYTHING");
            Assert(exactOk && partialNo && emptyNo, "T10_PatternMatcherEscapeAndEmpty",
                $"exactOk={exactOk}, partialNo={partialNo}, emptyNo={emptyNo}");
        }

        // T11: Empty steps & zero matching cycles -> Ready (0 / 0)
        {
            var rEmpty = Run(new List<RawLogModel> { Log(1, "HELLO") }, new List<ScenarioStepModel>());
            var rZero = Run(new List<RawLogModel> { Log(1, "HELLO") }, new List<ScenarioStepModel> { Step(1, "S1", "NEVER_MATCH") });
            Assert(rEmpty.Status == EvaluationResultStatus.Ready && rEmpty.Progress == "0 / 0" &&
                   rZero.Status == EvaluationResultStatus.Ready && rZero.Progress == "0 / 0",
                "T11_EmptyAndZeroCyclesReady", $"Empty={rEmpty.Status}/{rEmpty.Progress}, Zero={rZero.Status}/{rZero.Progress}");
        }

        // T12: Restart on Line 1 of next file -> failed cycle endLineNo is LastMatchedLineNo (NOT 0)
        {
            var steps = new List<ScenarioStepModel>
            {
                Step(1, "S1", "S1"),
                Step(2, "S2", "S2"),
            };
            var logs = new List<RawLogModel>
            {
                Log(10, "S1", "J1ESTO101", "file1.log", secOffset: 0),
                Log(1, "S1", "J1ESTO101", "file2.log", secOffset: 1),
                Log(2, "S2", "J1ESTO101", "file2.log", secOffset: 2),
            };
            var r = Run(logs, steps);
            bool noZero = r.StepReports.Count == 2 && !r.StepReports[0].StepDisplayHeader.Contains("~ 0)") &&
                          r.StepReports[0].StepDisplayHeader.Contains("Line 10 ~ 10)");
            Assert(r.Progress == "1 / 2 PASSED" && noZero,
                "T12_RestartOnLine1NoZero", $"Progress={r.Progress}, Header0={r.StepReports[0].StepDisplayHeader}");
        }

        // T13: Group Timeout measured from GroupEnteredTime
        {
            var steps = new List<ScenarioStepModel>
            {
                Step(1, "START", "START", timeout: 5),
                Step(2, "G1", "G1", groupId: 1, groupType: "AND"),
                Step(3, "G2", "G2", groupId: 1, groupType: "AND"),
            };
            var logs = new List<RawLogModel>
            {
                Log(1, "START", "J1ESTO101", secOffset: 0),
                Log(2, "G1", "J1ESTO101", secOffset: 3),
                Log(3, "G2", "J1ESTO101", secOffset: 6),
            };
            var r = Run(logs, steps);
            Assert(r.Status == EvaluationResultStatus.FAILED && r.StepReports.Count == 1 &&
                   r.StepReports[0].StepMessage.Contains("[TIMEOUT]"),
                "T13_GroupTimeoutFromEnteredTime", $"Status={r.Status}, Msg={r.StepReports.FirstOrDefault()?.StepMessage}");
        }

        // T14 [P2]: SYSTEM log starts cycle -> Unit log adopts and completes cycle -> SUCCESS
        {
            var steps = new List<ScenarioStepModel>
            {
                Step(1, "SYS_INIT", "SYS_INIT"),
                Step(2, "UNIT_RUN", "UNIT_RUN *"),
                Step(3, "UNIT_END", "UNIT_END *"),
            };
            var logs = new List<RawLogModel>
            {
                Log(1, "SYS_INIT", "SYSTEM", secOffset: 0),
                Log(2, "UNIT_RUN 1", "J1ESTO101", secOffset: 1),
                Log(3, "UNIT_END 1", "J1ESTO101", secOffset: 2),
            };
            var r = Run(logs, steps);
            Assert(r.Status == EvaluationResultStatus.SUCCESS && r.Progress == "1 / 1 PASSED" &&
                   r.StepReports.Count == 1 && r.StepReports[0].StepDisplayHeader.Contains("[J1ESTO101]"),
                "T14_SystemFirstThenUnit", $"Status={r.Status}, Progress={r.Progress}, Header={r.StepReports.FirstOrDefault()?.StepDisplayHeader}");
        }

        // T15~T20: LogParser & LogValidatorService (2차 안정성·성능 테스트)
        string tempDir = Path.Combine(Path.GetTempPath(), "lv_harness_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var parser = new LogParser();

            // T15: Physical LineNo preserved across blank lines + multiple timestamp formats
            string f1 = Path.Combine(tempDir, "lines.log");
            File.WriteAllText(f1, "2026-12-19 10:00:01.100 LINE1\r\n\r\n2026/12/19 10:00:02,200 LINE3\r\n2026-12-19 10:00:03 LINE4\r\n", Encoding.UTF8);
            var parsed1 = parser.ParseLogFile(f1, "PLC", "lines.log");
            Assert(parsed1.Count == 3 && parsed1[0].LineNo == 1 && parsed1[1].LineNo == 3 && parsed1[2].LineNo == 4 &&
                   parsed1[1].LogTime.Second == 2 && parsed1[2].LogTime.Second == 3,
                "T15_ParserPhysicalLineNoAndFormats", $"Count={parsed1.Count}, Lines={string.Join(",", parsed1.Select(x => x.LineNo))}");

            // T16: BOM-less CP949 Korean log fallback
            string fCp949 = Path.Combine(tempDir, "cp949.log");
            File.WriteAllBytes(fCp949, Encoding.GetEncoding(949).GetBytes("2026-12-19 10:00:01.000 설비 정상 완료\r\n"));
            var parsedCp = parser.ParseLogFile(fCp949, "PLC", "cp949.log");
            Assert(parsedCp.Count == 1 && parsedCp[0].LogMessage.Contains("설비 정상 완료"),
                "T16_ParserCp949Fallback", $"Msg={parsedCp.FirstOrDefault()?.LogMessage}");

            // T17: FileShare.ReadWrite - parse while another writer holds file open with ReadWrite share
            string fShared = Path.Combine(tempDir, "shared.log");
            using (var writerFs = new FileStream(fShared, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
            using (var sw = new StreamWriter(writerFs, Encoding.UTF8))
            {
                sw.WriteLine("2026-12-19 10:00:05.000 ACTIVE_WRITE");
                sw.Flush();
                var parsedShared = parser.ParseLogFile(fShared, "PLC", "shared.log");
                Assert(parsedShared.Count == 1 && parsedShared[0].LogMessage.Contains("ACTIVE_WRITE"),
                    "T17_ParserFileShareReadWrite", $"Count={parsedShared.Count}");
            }

            // T18: Service duplicate drop dedup + same-filename disambiguation across folders
            string dirA = Path.Combine(tempDir, "dirA");
            string dirB = Path.Combine(tempDir, "dirB");
            Directory.CreateDirectory(dirA);
            Directory.CreateDirectory(dirB);
            string sameA = Path.Combine(dirA, "app.log");
            string sameB = Path.Combine(dirB, "app.log");
            File.WriteAllText(sameA, "2026-12-19 10:00:01.000 FROM_A\r\n");
            File.WriteAllText(sameB, "2026-12-19 10:00:02.000 FROM_B\r\n");

            var svc = new LogValidatorService();
            var loaded = svc.LoadLogFilesAsync(new[] { dirA, sameA, dirB }).GetAwaiter().GetResult();
            bool disamb = loaded.Count == 2 &&
                          loaded.Any(l => l.SourceFileName == "dirA/app.log") &&
                          loaded.Any(l => l.SourceFileName == "dirB/app.log");
            Assert(disamb, "T18_ServiceDedupAndDisambiguate",
                $"Count={loaded.Count}, Sources={string.Join(",", loaded.Select(x => x.SourceFileName))}");

            // T19: Service partial error isolation (1 exclusively locked file skipped, valid file still loaded)
            string lockedFile = Path.Combine(tempDir, "locked.log");
            File.WriteAllText(lockedFile, "2026-12-19 10:00:01.000 LOCKED\r\n");
            using (var lockFs = new FileStream(lockedFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var partialLoaded = svc.LoadLogFilesAsync(new[] { lockedFile, sameA }).GetAwaiter().GetResult();
                Assert(partialLoaded.Count == 1 && svc.LastLoadWarnings.Count == 1,
                    "T19_ServicePartialErrorIsolation", $"Loaded={partialLoaded.Count}, Warnings={svc.LastLoadWarnings.Count}");
            }

            // T20: Service RunValidationAsync
            string scenDir = Path.Combine(tempDir, "Scenarios");
            Directory.CreateDirectory(scenDir);
            File.WriteAllText(Path.Combine(scenDir, "S1.json"),
                "[{\"StepNo\":1,\"EventName\":\"A\",\"MaskingPattern\":\"*FROM_A\"},{\"StepNo\":2,\"EventName\":\"B\",\"MaskingPattern\":\"*FROM_B\"}]");
            var eval = new ScenarioEvaluator { ScenarioName = "S1" };
            var asyncRes = svc.RunValidationAsync(loaded, new[] { eval }, scenDir).GetAwaiter().GetResult();
            Assert(asyncRes.Count == 1 && asyncRes[0].Status == EvaluationResultStatus.SUCCESS,
                "T20_ServiceRunValidationAsync", $"Status={asyncRes.FirstOrDefault()?.Status}");

            // T21 [Q2 / R2]: SYS_INIT -> UNIT_RUN -> SYS_INIT (restart) must produce exactly 2 reports (1 FAILED restart + 1 INCOMPLETE EOF, NOT 3 zombie reports)
            {
                var steps21 = new List<ScenarioStepModel>
                {
                    Step(1, "SYS_INIT", "SYS_INIT"),
                    Step(2, "UNIT_RUN", "UNIT_RUN *"),
                    Step(3, "UNIT_END", "UNIT_END *"),
                };
                var logs21 = new List<RawLogModel>
                {
                    Log(1, "SYS_INIT", "SYSTEM", secOffset: 0),
                    Log(2, "UNIT_RUN 1", "J1ESTO101", secOffset: 1),
                    Log(3, "SYS_INIT", "SYSTEM", secOffset: 2),
                };
                var r21 = Run(logs21, steps21);
                Assert(r21.Status == EvaluationResultStatus.FAILED && r21.StepReports.Count == 2 &&
                       r21.StepReports[0].StepStatus == ValidatorConstants.STATUS_FAILED &&
                       r21.StepReports[1].StepStatus == ValidatorConstants.STATUS_INCOMPLETE,
                    "T21_SystemAdoptNoZombieDuplicate", $"Status={r21.Status}, Reports={r21.StepReports.Count}");
            }

            // T22 [Q3]: ASCII > 64KB followed by CP949 Korean text detected accurately as CP949
            {
                string fBigCp949 = Path.Combine(tempDir, "big_cp949.log");
                var sb = new StringBuilder();
                for (int i = 0; i < 1500; i++)
                    sb.AppendLine("2026-12-19 10:00:00.000 ASCII_PADDING_LINE_FOR_64KB_BOUNDARY_TEST_1234567890");
                byte[] asciiBytes = Encoding.ASCII.GetBytes(sb.ToString());
                byte[] cp949Tail = Encoding.GetEncoding(949).GetBytes("2026-12-19 10:00:01.000 64KB이후 한글로그 정상\r\n");
                byte[] combinedBytes = new byte[asciiBytes.Length + cp949Tail.Length];
                Buffer.BlockCopy(asciiBytes, 0, combinedBytes, 0, asciiBytes.Length);
                Buffer.BlockCopy(cp949Tail, 0, combinedBytes, asciiBytes.Length, cp949Tail.Length);
                File.WriteAllBytes(fBigCp949, combinedBytes);

                var parsedBig = parser.ParseLogFile(fBigCp949, "PLC", "big_cp949.log");
                Assert(parsedBig.Count == 1501 && parsedBig[1500].LogMessage.Contains("64KB이후 한글로그 정상"),
                    "T22_ParserCp949After64KB", $"Count={parsedBig.Count}, Last={parsedBig.LastOrDefault()?.LogMessage}");
            }

            // T23 [Q5]: Deep same-filename disambiguation (A/x/app.log vs B/x/app.log)
            {
                string dAX = Path.Combine(tempDir, "A", "x");
                string dBX = Path.Combine(tempDir, "B", "x");
                Directory.CreateDirectory(dAX);
                Directory.CreateDirectory(dBX);
                string fAX = Path.Combine(dAX, "app.log");
                string fBX = Path.Combine(dBX, "app.log");
                File.WriteAllText(fAX, "2026-12-19 10:00:01.000 AX\r\n");
                File.WriteAllText(fBX, "2026-12-19 10:00:02.000 BX\r\n");
                var deepLoaded = svc.LoadLogFilesAsync(new[] { fAX, fBX }).GetAwaiter().GetResult();
                bool deepOk = deepLoaded.Count == 2 &&
                              deepLoaded.Any(l => l.SourceFileName == "A/x/app.log") &&
                              deepLoaded.Any(l => l.SourceFileName == "B/x/app.log");
                Assert(deepOk, "T23_ServiceDeepDisambiguate",
                    $"Sources={string.Join(",", deepLoaded.Select(x => x.SourceFileName))}");
            }

            // T24 [Q1]: RunValidationAsync snapshot isolation (clearing original list & original evaluator unaffected)
            {
                var mutableLogs = new List<RawLogModel>(loaded);
                var uiEval = new ScenarioEvaluator { ScenarioName = "S1", Status = EvaluationResultStatus.Ready };
                var task = svc.RunValidationAsync(mutableLogs, new[] { uiEval }, scenDir);
                mutableLogs.Clear(); // Simulate concurrent ResetAllLogData
                var isolatedRes = task.GetAwaiter().GetResult();
                Assert(isolatedRes.Count == 1 && isolatedRes[0].Status == EvaluationResultStatus.SUCCESS && uiEval.StepReports.Count == 0,
                    "T24_AsyncValidationSnapshotIsolation", $"Res={isolatedRes.FirstOrDefault()?.Status}, UiReports={uiEval.StepReports.Count}");
            }

            // T25 [4차 추출 검증]: UnitAnomalyAnalyzer (유닛 추출·부모 호기 기준 이상 탐지)
            {
                var cfg = new LogValidatorConfig();
                var uLogs = new List<RawLogModel>
                {
                    Log(1, "EVT J1ESTO101-101 START"),
                    Log(2, "EVT J1ESTO101-102 RUN"),
                    Log(3, "EVT J1ESTO202 FOREIGN"),
                };
                var groups = UnitAnomalyAnalyzer.AssignAndGroupUnits(uLogs, cfg);
                var anomaly = UnitAnomalyAnalyzer.DetectAnomalies(uLogs);
                Assert(groups.Count == 3 && anomaly.MasterParentId == "J1ESTO101" && anomaly.AnomalyCount == 1,
                    "T25_UnitAnomalyAnalyzerExtracted", $"Groups={groups.Count}, Master={anomaly.MasterParentId}, Anomaly={anomaly.AnomalyCount}");
            }

            // T26 [4차 추출 검증]: ScenarioLadderOps (그룹 분할 차단·고아 그룹 해제·이름 검증)
            {
                var ladder = new List<ScenarioStepModel>
                {
                    Step(1, "A", "A"),
                    Step(2, "G1", "G1", groupId: 1),
                    Step(3, "G2", "G2", groupId: 1),
                    Step(4, "B", "B"),
                };
                bool splits = ScenarioLadderOps.WouldSplitExistingGroup(ladder, 0, 1);
                int jumpUp = ScenarioLadderOps.ComputeMoveUpTargetIndex(ladder, 3);
                ladder.RemoveAt(2); // G2 제거 -> G1 고아 그룹
                ScenarioLadderOps.CleanupOrphanGroups(ladder);
                bool validOk = ScenarioLadderOps.IsValidScenarioName("MyScenario_1") && !ScenarioLadderOps.IsValidScenarioName("../evil");
                Assert(splits && jumpUp == 1 && ladder[1].GroupId == 0 && validOk,
                    "T26_ScenarioLadderOpsExtracted", $"splits={splits}, jumpUp={jumpUp}, orphanGroup={ladder[1].GroupId}, validOk={validOk}");
            }

            // T27 [EOF 경계 표시]: 1개 정상 완료 + 1개 EOF 끊김 -> 마스터 SUCCESS 유지 + Progress에 (+1 INCOMPLETE) 표시
            {
                var steps27 = new List<ScenarioStepModel>
                {
                    Step(1, "S1", "EVT_S1 *"),
                    Step(2, "S2", "EVT_S2 *"),
                };
                var logs27 = new List<RawLogModel>
                {
                    Log(1, "EVT_S1 1", "J1ESTO101", secOffset: 0),
                    Log(2, "EVT_S2 1", "J1ESTO101", secOffset: 1),
                    Log(3, "EVT_S1 2", "J1ESTO101", secOffset: 2),
                };
                var r27 = Run(logs27, steps27);
                Assert(r27.Status == EvaluationResultStatus.SUCCESS &&
                       r27.Progress == "1 / 1 PASSED (+1 INCOMPLETE)" &&
                       r27.StepReports.Count == 2 &&
                       r27.StepReports[0].StepStatus == ValidatorConstants.STATUS_SUCCESS &&
                       r27.StepReports[1].StepStatus == ValidatorConstants.STATUS_INCOMPLETE,
                    "T27_EofBoundaryIncompleteNotFailed", $"Status={r27.Status}, Progress={r27.Progress}");
            }

            // T28 [중간 끊김 유지]: 중간 재시작 및 타임아웃은 여전히 FAILED로 판정
            {
                var steps28 = new List<ScenarioStepModel>
                {
                    Step(1, "S1", "EVT_S1 *", timeout: 5),
                    Step(2, "S2", "EVT_S2 *"),
                };
                var logsRestart = new List<RawLogModel>
                {
                    Log(1, "EVT_S1 1", "J1ESTO101", secOffset: 0),
                    Log(2, "EVT_S1 2", "J1ESTO101", secOffset: 1),
                    Log(3, "EVT_S2 2", "J1ESTO101", secOffset: 2),
                };
                var rRestart = Run(logsRestart, steps28);
                var logsTimeout = new List<RawLogModel>
                {
                    Log(1, "EVT_S1 1", "J1ESTO101", secOffset: 0),
                    Log(2, "EVT_S2 1", "J1ESTO101", secOffset: 10),
                };
                var rTimeout = Run(logsTimeout, steps28);
                Assert(rRestart.Status == EvaluationResultStatus.FAILED && rRestart.StepReports[0].StepStatus == ValidatorConstants.STATUS_FAILED &&
                       rTimeout.Status == EvaluationResultStatus.FAILED && rTimeout.StepReports[0].StepStatus == ValidatorConstants.STATUS_FAILED,
                    "T28_MidCycleRestartAndTimeoutStillFailed", $"Restart={rRestart.Status}, Timeout={rTimeout.Status}");
            }

            // T29 [STO 시나리오 7종 로드 및 I_=TX / O_=RX 방향 정합성 검증]
            {
                string repoScenDir = Path.GetFullPath(Path.Combine("_meta", "Scenarios"));
                if (!Directory.Exists(repoScenDir) || Directory.GetFiles(repoScenDir, "STO_*.json").Length == 0)
                    repoScenDir = Path.GetFullPath(Path.Combine("bin", "Release", "_meta", "Scenarios"));
                var stoFiles = Directory.Exists(repoScenDir)
                    ? Directory.GetFiles(repoScenDir, "STO_*.json")
                    : new string[0];
                bool allOk = stoFiles.Length == 7;
                foreach (var sf in stoFiles)
                {
                    var stList = ScenarioRepository.LoadSteps(sf);
                    if (stList == null || stList.Count == 0) { allOk = false; break; }
                    foreach (var st in stList)
                    {
                        bool isInput = st.MaskingPattern.Contains(":I_") || st.MaskingPattern.Contains("[I_");
                        bool isOutput = st.MaskingPattern.Contains(":O_") || st.MaskingPattern.Contains("[O_");
                        if (isInput && st.Direction != "TX") allOk = false;
                        if (isOutput && st.Direction != "RX") allOk = false;
                    }
                }
                Assert(allOk, "T29_StoScenariosLoadAndDirectionCheck", $"FileCount={stoFiles.Length}");
            }

            // T30 [U1]: Unit A hangs past timeout while Unit B keeps logging until EOF -> Unit A must be FAILED(TIMEOUT), NOT INCOMPLETE
            {
                var steps30 = new List<ScenarioStepModel>
                {
                    Step(1, "S1", "EVT_S1 *", timeout: 10),
                    Step(2, "S2", "EVT_S2 *"),
                };
                var logs30 = new List<RawLogModel>
                {
                    Log(1, "EVT_S1 A", "J1ESTO101", secOffset: 0),
                    Log(2, "EVT_S1 B", "J1ESTO102", secOffset: 5),
                    Log(3, "EVT_S2 B", "J1ESTO102", secOffset: 6),
                    Log(4, "OTHER_NOISE B", "J1ESTO102", secOffset: 60), // EOF at +60s (> 10s timeout for Unit A)
                };
                var r30 = Run(logs30, steps30);
                Assert(r30.Status == EvaluationResultStatus.FAILED &&
                       r30.Progress == "1 / 2 PASSED" &&
                       r30.StepReports.Count == 2 &&
                       r30.StepReports[1].StepStatus == ValidatorConstants.STATUS_FAILED &&
                       r30.StepReports[1].StepMessage.Contains("[TIMEOUT]"),
                    "T30_EofAfterTimeoutIsFailedNotIncomplete", $"Status={r30.Status}, Progress={r30.Progress}, Msg={r30.StepReports.LastOrDefault()?.StepMessage}");
            }

            // T31 [Phase1 Watch-Set]: Out-of-order / skipped step inside Watch-Set -> UnexpectedSignal with expected & actual
            {
                var eval31 = new ScenarioEvaluator
                {
                    ScenarioName = "T31_Seq",
                    Steps = new List<ScenarioStepModel>
                    {
                        Step(1, "S1", "STEP1=1"),
                        Step(2, "S2", "STEP1=2"),
                        Step(3, "S3", "STEP1=3")
                    }
                };
                var logs31 = new List<RawLogModel>
                {
                    Log(1, "STEP1=1", "UNIT-A", secOffset: 0),
                    Log(2, "STEP1=3", "UNIT-A", secOffset: 1), // skipped STEP1=2!
                };
                var res31 = new WatchSetAnalyzer().Analyze(logs31, new List<ScenarioEvaluator> { eval31 });
                var u31 = res31.Anomalies.Where(a => a.Category == AnomalyCategory.UnexpectedSignal).ToList();
                Assert(u31.Count == 1 &&
                       u31[0].LineNo == 2 &&
                       u31[0].UnitId == "UNIT-A" &&
                       (u31[0].ExpectedSignals ?? "").Contains("S2") &&
                       (u31[0].ActualMessage ?? "").Contains("STEP1=3"),
                    "T31_WatchSetUnexpectedOutOfOrder",
                    $"Count={u31.Count}, Expected={u31.FirstOrDefault()?.ExpectedSignals}, Actual={u31.FirstOrDefault()?.ActualMessage}");
            }

            // T32 [Phase1 Watch-Set]: Multiple expected candidates (Optional + next required step) reported together
            {
                var eval32 = new ScenarioEvaluator
                {
                    ScenarioName = "T32_MultiExpected",
                    Steps = new List<ScenarioStepModel>
                    {
                        Step(1, "S1", "SIG_A"),
                        Step(2, "S2_OPT", "SIG_B", opt: true),
                        Step(3, "S3_REQ", "SIG_C"),
                        Step(4, "S4_END", "SIG_D")
                    }
                };
                var logs32 = new List<RawLogModel>
                {
                    Log(1, "SIG_A", "UNIT-A", secOffset: 0),
                    Log(2, "SIG_D", "UNIT-A", secOffset: 1), // neither SIG_B nor SIG_C -> both should be listed
                };
                var res32 = new WatchSetAnalyzer().Analyze(logs32, new List<ScenarioEvaluator> { eval32 });
                var u32 = res32.Anomalies.Where(a => a.Category == AnomalyCategory.UnexpectedSignal).ToList();
                Assert(u32.Count == 1 &&
                       (u32[0].ExpectedSignals ?? "").Contains("S2_OPT") &&
                       (u32[0].ExpectedSignals ?? "").Contains("S3_REQ") &&
                       (u32[0].ExpectedSignals ?? "").Contains(" | "),
                    "T32_WatchSetMultipleExpectedCandidates",
                    $"Count={u32.Count}, Expected={u32.FirstOrDefault()?.ExpectedSignals}");
            }

            // T33 [Phase1 Watch-Set]: Chained unexpected signals in the same cycle suppressed to 1 report
            {
                var eval33 = new ScenarioEvaluator
                {
                    ScenarioName = "T33_ChainSuppress",
                    Steps = new List<ScenarioStepModel>
                    {
                        Step(1, "S1", "EVT_1"),
                        Step(2, "S2", "EVT_2"),
                        Step(3, "S3", "EVT_3"),
                        Step(4, "S4", "EVT_4")
                    }
                };
                var logs33 = new List<RawLogModel>
                {
                    Log(1, "EVT_1", "UNIT-A", secOffset: 0),
                    Log(2, "EVT_3", "UNIT-A", secOffset: 1), // 1st unexpected -> reported
                    Log(3, "EVT_4", "UNIT-A", secOffset: 2), // 2nd chained unexpected -> suppressed
                };
                var res33 = new WatchSetAnalyzer().Analyze(logs33, new List<ScenarioEvaluator> { eval33 });
                var u33 = res33.Anomalies.Where(a => a.Category == AnomalyCategory.UnexpectedSignal).ToList();
                Assert(u33.Count == 1 && u33[0].LineNo == 2,
                    "T33_WatchSetChainedSuppression",
                    $"Count={u33.Count}, Lines={string.Join(",", u33.Select(x => x.LineNo))}");
            }

            // T34 [Phase1 Watch-Set]: Unrelated noise outside Watch-Set is ignored (0 anomalies, normal cycle passes)
            {
                var eval34 = new ScenarioEvaluator
                {
                    ScenarioName = "T34_NoiseIgnored",
                    Steps = new List<ScenarioStepModel>
                    {
                        Step(1, "S1", "EVT_START"),
                        Step(2, "S2", "EVT_END")
                    }
                };
                var logs34 = new List<RawLogModel>
                {
                    Log(1, "HEARTBEAT_PING 0", "UNIT-A", secOffset: 0),
                    Log(2, "EVT_START", "UNIT-A", secOffset: 1),
                    Log(3, "RANDOM_DEBUG_NOISE 999", "UNIT-A", secOffset: 2),
                    Log(4, "EVT_END", "UNIT-A", secOffset: 3),
                    Log(5, "HEARTBEAT_PONG 1", "UNIT-A", secOffset: 4),
                };
                var res34 = new WatchSetAnalyzer().Analyze(logs34, new List<ScenarioEvaluator> { eval34 });
                Assert(res34.TotalAnomalyCount == 0 &&
                       res34.TotalPassedCycles == 1 &&
                       res34.Anomalies.Count == 0,
                    "T34_WatchSetUnrelatedNoiseIgnored",
                    $"TotalAnomaly={res34.TotalAnomalyCount}, Passed={res34.TotalPassedCycles}, Anomalies={res34.Anomalies.Count}");
            }

            // T35 [Phase1 Watch-Set]: SYSTEM unexpected Watch-Set log with 2 active unit contexts -> single report (no duplication)
            {
                var eval35 = new ScenarioEvaluator
                {
                    ScenarioName = "T35_SystemSingle",
                    Steps = new List<ScenarioStepModel>
                    {
                        Step(1, "S1", "SYS_STEP1"),
                        Step(2, "S2", "SYS_STEP2"),
                        Step(3, "S3", "SYS_STEP3")
                    }
                };
                var logs35 = new List<RawLogModel>
                {
                    Log(1, "SYS_STEP1", "UNIT-A", secOffset: 0),
                    Log(2, "SYS_STEP1", "UNIT-B", secOffset: 1),
                    Log(3, "SYS_STEP3", "SYSTEM", secOffset: 2), // SYSTEM unexpected signal while both UNIT-A and UNIT-B wait for SYS_STEP2
                };
                var res35 = new WatchSetAnalyzer().Analyze(logs35, new List<ScenarioEvaluator> { eval35 });
                var u35 = res35.Anomalies.Where(a => a.Category == AnomalyCategory.UnexpectedSignal).ToList();
                Assert(u35.Count == 1 && u35[0].LineNo == 3,
                    "T35_WatchSetSystemLogSingleReport",
                    $"Count={u35.Count}, Units={string.Join(",", u35.Select(x => x.UnitId))}");
            }

            // T36 [X1]: Normal cycles repeating with idle : OFF / : 0 signals between & after cycles -> 0 anomalies
            {
                var eval36 = new ScenarioEvaluator
                {
                    ScenarioName = "T36_IdleOff",
                    Steps = new List<ScenarioStepModel>
                    {
                        Step(1, "REQ_ON", "[I_TRANSFER_REQ] (Boolean) : ON"),
                        Step(2, "REQ_OFF", "[I_TRANSFER_REQ] (Boolean) : OFF")
                    }
                };
                var logs36 = new List<RawLogModel>
                {
                    Log(1, "[I_TRANSFER_REQ] (Boolean) : OFF", "UNIT-A", secOffset: 0), // initial idle OFF
                    Log(2, "[I_TRANSFER_REQ] (Boolean) : ON", "UNIT-A", secOffset: 1),
                    Log(3, "[I_TRANSFER_REQ] (Boolean) : OFF", "UNIT-A", secOffset: 2), // cycle 1 done
                    Log(4, "[I_TRANSFER_REQ] (Boolean) : OFF", "UNIT-A", secOffset: 3), // idle OFF after cycle 1
                    Log(5, "[I_TRANSFER_REQ] (Boolean) : ON", "UNIT-A", secOffset: 4),
                    Log(6, "[I_TRANSFER_REQ] (Boolean) : OFF", "UNIT-A", secOffset: 5), // cycle 2 done
                    Log(7, "[I_TRANSFER_REQ] (Boolean) : OFF", "UNIT-A", secOffset: 6), // idle OFF after cycle 2
                };
                var res36 = new WatchSetAnalyzer().Analyze(logs36, new List<ScenarioEvaluator> { eval36 });
                Assert(res36.TotalAnomalyCount == 0 &&
                       res36.TotalPassedCycles == 2 &&
                       res36.Anomalies.Count == 0,
                    "T36_WatchSetIdleResetOffIgnoredAfterCycles",
                    $"TotalAnomaly={res36.TotalAnomalyCount}, Passed={res36.TotalPassedCycles}, Anomalies={res36.Anomalies.Count}");
            }

            // T37 [X3]: Start-boundary active fragment before first cycle -> Incomplete (boundary, 0 anomaly);
            //           same active fragment while idle AFTER a completed cycle -> UnexpectedSignal
            {
                var eval37 = new ScenarioEvaluator
                {
                    ScenarioName = "T37_StartBoundary",
                    Steps = new List<ScenarioStepModel>
                    {
                        Step(1, "REQ_ON", "[I_REQ] (Boolean) : ON"),
                        Step(2, "ACK_ON", "[O_ACK] (Boolean) : ON")
                    }
                };
                var logs37 = new List<RawLogModel>
                {
                    Log(1, "[O_ACK] (Boolean) : ON", "UNIT-A", secOffset: 0), // start-boundary fragment -> Incomplete
                    Log(2, "[I_REQ] (Boolean) : ON", "UNIT-A", secOffset: 5),
                    Log(3, "[O_ACK] (Boolean) : ON", "UNIT-A", secOffset: 6), // cycle 1 complete
                    Log(4, "[O_ACK] (Boolean) : ON", "UNIT-A", secOffset: 10), // idle active step after seen cycle -> UNEXPECTED
                };
                var res37 = new WatchSetAnalyzer().Analyze(logs37, new List<ScenarioEvaluator> { eval37 });
                var boundary37 = res37.Anomalies.Where(a => a.Category == AnomalyCategory.Incomplete).ToList();
                var unexp37 = res37.Anomalies.Where(a => a.Category == AnomalyCategory.UnexpectedSignal).ToList();
                Assert(res37.TotalPassedCycles == 1 &&
                       boundary37.Count == 1 && boundary37[0].LineNo == 1 &&
                       unexp37.Count == 1 && unexp37[0].LineNo == 4 &&
                       res37.TotalAnomalyCount == 1,
                    "T37_WatchSetStartBoundaryActiveFragmentIsBoundary",
                    $"Passed={res37.TotalPassedCycles}, Boundary={boundary37.Count}, Unexp={unexp37.Count}, TotalAnomaly={res37.TotalAnomalyCount}");
            }

            // T38 [X5 & X6]: Shadow tracker expires timed-out cycle & clears suppression, and SummaryMessage omits raw log payload
            {
                var eval38 = new ScenarioEvaluator
                {
                    ScenarioName = "T38_ShadowTimeout",
                    Steps = new List<ScenarioStepModel>
                    {
                        Step(1, "S1", "SIG_1 *", timeout: 10),
                        Step(2, "S2", "SIG_2 *"),
                        Step(3, "S3", "SIG_3 *")
                    }
                };
                var logs38 = new List<RawLogModel>
                {
                    Log(1, "SIG_1 SECRET_CARRIER_999", "UNIT-A", secOffset: 0),
                    Log(2, "SIG_3 SECRET_CARRIER_999", "UNIT-A", secOffset: 2),  // unexpected during cycle 1 -> suppressed
                    Log(3, "SIG_2 SECRET_CARRIER_999", "UNIT-A", secOffset: 60), // >10s timeout -> old cycle expired, S2 NOT silently consumed!
                };
                var res38 = new WatchSetAnalyzer().Analyze(logs38, new List<ScenarioEvaluator> { eval38 });
                var unexp38 = res38.Anomalies.Where(a => a.Category == AnomalyCategory.UnexpectedSignal).ToList();
                var timeout38 = res38.Anomalies.Where(a => a.Category == AnomalyCategory.Timeout).ToList();
                bool noRawLeak = unexp38.All(a => !(a.SummaryMessage ?? "").Contains("SECRET_CARRIER_999"));
                Assert(timeout38.Count == 1 &&
                       unexp38.Count == 2 &&
                       unexp38[0].LineNo == 2 &&
                       unexp38[1].LineNo == 3 &&
                       noRawLeak,
                    "T38_WatchSetShadowTimeoutResetsCycleAndSuppression",
                    $"Timeout={timeout38.Count}, Unexp={unexp38.Count}, Lines={string.Join(",", unexp38.Select(x => x.LineNo))}, NoRawLeak={noRawLeak}");
            }

            // T39 [X7]: SYSTEM-started cycle adopted by first matching unit log -> 0 anomalies, 1 passed cycle
            {
                var eval39 = new ScenarioEvaluator
                {
                    ScenarioName = "T39_SystemAdopt",
                    Steps = new List<ScenarioStepModel>
                    {
                        Step(1, "S1", "ADOPT_1"),
                        Step(2, "S2", "ADOPT_2"),
                        Step(3, "S3", "ADOPT_3")
                    }
                };
                var logs39 = new List<RawLogModel>
                {
                    Log(1, "ADOPT_1", "SYSTEM", secOffset: 0),
                    Log(2, "ADOPT_2", "UNIT-A", secOffset: 1),
                    Log(3, "ADOPT_3", "UNIT-A", secOffset: 2),
                };
                var res39 = new WatchSetAnalyzer().Analyze(logs39, new List<ScenarioEvaluator> { eval39 });
                Assert(res39.TotalAnomalyCount == 0 &&
                       res39.TotalPassedCycles == 1 &&
                       res39.Anomalies.Count == 0,
                    "T39_WatchSetSystemAdoptNoFalseUnexpected",
                    $"TotalAnomaly={res39.TotalAnomalyCount}, Passed={res39.TotalPassedCycles}, Anomalies={res39.Anomalies.Count}");
            }

            // T40 [Y1]: Declarative idle-reset (step IsIdleReset=true + custom IdleResetPatterns) works on non-STK format
            {
                var s2 = Step(2, "SIG_LOW", "FLAG=LOW");
                s2.IsIdleReset = true;
                var eval40 = new ScenarioEvaluator
                {
                    ScenarioName = "T40_CustomIdleReset",
                    Steps = new List<ScenarioStepModel>
                    {
                        Step(1, "SIG_HIGH", "FLAG=HIGH"),
                        s2
                    }
                };
                var logs40 = new List<RawLogModel>
                {
                    Log(1, "FLAG=HIGH", "EQ-01", secOffset: 0),
                    Log(2, "FLAG=LOW", "EQ-01", secOffset: 1),
                    Log(3, "FLAG=LOW", "EQ-01", secOffset: 2), // idle reset declared via IsIdleReset=true
                };
                var customRules40 = new LogValidatorRuleConfig { IdleResetPatterns = new List<string>() };
                var res40 = new WatchSetAnalyzer().Analyze(logs40, new List<ScenarioEvaluator> { eval40 }, default, customRules40);
                Assert(res40.TotalAnomalyCount == 0 && res40.TotalPassedCycles == 1,
                    "T40_Y1_DeclarativeIdleResetNonStkFormat",
                    $"TotalAnomaly={res40.TotalAnomalyCount}, Passed={res40.TotalPassedCycles}");
            }

            // T41 [Y2]: Generic PortRole direction violation (InOnly gets OUT, OutOnly gets IN, Unassigned ignored)
            {
                var rules41 = new LogValidatorRuleConfig
                {
                    InEventPatterns = new List<string> { "*EVT_LOAD_DONE*" },
                    OutEventPatterns = new List<string> { "*EVT_UNLOAD_DONE*" },
                    PortRoles = new List<PortRoleRule>
                    {
                        new PortRoleRule { UnitIdPattern = "EQ-IN-*", Role = PortRole.InOnly },
                        new PortRoleRule { UnitIdPattern = "EQ-OUT-*", Role = PortRole.OutOnly }
                    }
                };
                var logs41 = new List<RawLogModel>
                {
                    Log(1, "EVT_LOAD_DONE", "EQ-IN-01", secOffset: 0),    // valid IN
                    Log(2, "EVT_UNLOAD_DONE", "EQ-IN-01", secOffset: 1),  // VIOLATION on InOnly
                    Log(3, "EVT_UNLOAD_DONE", "EQ-OUT-01", secOffset: 2), // valid OUT
                    Log(4, "EVT_LOAD_DONE", "EQ-OUT-01", secOffset: 3),   // VIOLATION on OutOnly
                    Log(5, "EVT_LOAD_DONE", "EQ-UNASSIGNED-99", secOffset: 4), // ignored
                };
                var res41 = new WatchSetAnalyzer().Analyze(logs41, new List<ScenarioEvaluator>(), default, rules41);
                var dir41 = res41.Anomalies.Where(a => a.Category == AnomalyCategory.DirectionViolation).ToList();
                Assert(dir41.Count == 2 &&
                       res41.DirectionViolationCount == 2 &&
                       res41.TotalAnomalyCount == 2 &&
                       dir41[0].LineNo == 2 &&
                       dir41[1].LineNo == 4,
                    "T41_Y2_PortDirectionViolationDetection",
                    $"DirCount={dir41.Count}, TotalAnomaly={res41.TotalAnomalyCount}");
            }

            // T42 [Y2]: Split inventory — Fixed (InOnly/OutOnly) separated from Bidirectional (MP/MGV)
            {
                var rules42 = new LogValidatorRuleConfig
                {
                    InEventPatterns = new List<string> { "*CARRIER_ARRIVED*" },
                    OutEventPatterns = new List<string> { "*CARRIER_DEPARTED*" },
                    PortRoles = new List<PortRoleRule>
                    {
                        new PortRoleRule { UnitIdPattern = "PORT-A", Role = PortRole.InOnly },
                        new PortRoleRule { UnitIdPattern = "PORT-B", Role = PortRole.OutOnly },
                        new PortRoleRule { UnitIdPattern = "PORT-C", Role = PortRole.Bidirectional }
                    }
                };
                var logs42 = new List<RawLogModel>
                {
                    Log(1, "CARRIER_ARRIVED", "PORT-A", secOffset: 0),
                    Log(2, "CARRIER_ARRIVED", "PORT-A", secOffset: 1),
                    Log(3, "CARRIER_ARRIVED", "PORT-A", secOffset: 2),
                    Log(4, "CARRIER_DEPARTED", "PORT-B", secOffset: 3),
                    Log(5, "CARRIER_ARRIVED", "PORT-C", secOffset: 4),
                    Log(6, "CARRIER_DEPARTED", "PORT-C", secOffset: 5),
                    Log(7, "CARRIER_ARRIVED", "PORT-C", secOffset: 6),
                    Log(8, "CARRIER_DEPARTED", "PORT-C", secOffset: 7),
                };
                var res42 = new WatchSetAnalyzer().Analyze(logs42, new List<ScenarioEvaluator>(), default, rules42);
                Assert(res42.TotalAnomalyCount == 0 &&
                       res42.Inventory.IsConfigured &&
                       res42.Inventory.FixedInCount == 3 &&
                       res42.Inventory.FixedOutCount == 1 &&
                       res42.Inventory.NetFixedInventory == 2 &&
                       res42.Inventory.BidirectionalInCount == 2 &&
                       res42.Inventory.BidirectionalOutCount == 2,
                    "T42_Y2_SplitInventoryFixedVsBidirectional",
                    $"Fixed={res42.Inventory.FixedInCount}/{res42.Inventory.FixedOutCount}, Bi={res42.Inventory.BidirectionalInCount}/{res42.Inventory.BidirectionalOutCount}");
            }

            // T43 [Y2]: Pre-existing carrier leaving OutOnly without prior IN in log window -> boundary count, 0 anomalies
            {
                var rules43 = new LogValidatorRuleConfig
                {
                    InEventPatterns = new List<string> { "*EVT_IN*" },
                    OutEventPatterns = new List<string> { "*EVT_OUT*" },
                    PortRoles = new List<PortRoleRule>
                    {
                        new PortRoleRule { UnitIdPattern = "P-OUT", Role = PortRole.OutOnly }
                    }
                };
                var logs43 = new List<RawLogModel>
                {
                    Log(1, "EVT_OUT", "P-OUT", secOffset: 0),
                    Log(2, "EVT_OUT", "P-OUT", secOffset: 5),
                };
                var res43 = new WatchSetAnalyzer().Analyze(logs43, new List<ScenarioEvaluator>(), default, rules43);
                Assert(res43.TotalAnomalyCount == 0 &&
                       res43.Inventory.FixedOutCount == 2 &&
                       res43.Inventory.BoundaryPreExistingOutCount == 2,
                    "T43_Y2_BoundaryPreExistingOutNotFailure",
                    $"Anom={res43.TotalAnomalyCount}, PreExisting={res43.Inventory.BoundaryPreExistingOutCount}");
            }

            // T44 [Y2]: Opt-in SlotCapacity=1 detects duplicate IN; default SlotCapacity=0 does not
            {
                var rules44 = new LogValidatorRuleConfig
                {
                    InEventPatterns = new List<string> { "*EVT_IN*" },
                    OutEventPatterns = new List<string> { "*EVT_OUT*" },
                    PortRoles = new List<PortRoleRule>
                    {
                        new PortRoleRule { UnitIdPattern = "P-CAP1", Role = PortRole.Bidirectional, SlotCapacity = 1 },
                        new PortRoleRule { UnitIdPattern = "P-CAP0", Role = PortRole.Bidirectional, SlotCapacity = 0 }
                    }
                };
                var logs44 = new List<RawLogModel>
                {
                    Log(1, "EVT_IN", "P-CAP1", secOffset: 0),
                    Log(2, "EVT_IN", "P-CAP1", secOffset: 1), // capacity overflow
                    Log(3, "EVT_IN", "P-CAP0", secOffset: 2),
                    Log(4, "EVT_IN", "P-CAP0", secOffset: 3), // SlotCapacity=0 -> allowed
                };
                var res44 = new WatchSetAnalyzer().Analyze(logs44, new List<ScenarioEvaluator>(), default, rules44);
                Assert(res44.DirectionViolationCount == 1 &&
                       res44.Anomalies[0].LineNo == 2,
                    "T44_Y2_OptionalSlotCapacityEnforcement",
                    $"DirViol={res44.DirectionViolationCount}, Line={res44.Anomalies.FirstOrDefault()?.LineNo}");
            }

            // T45 [Y3]: Unrecognized timestamp format & all-SYSTEM units are surfaced in ValidationRunResult (no silent failure)
            {
                string y3File = Path.Combine(tempDir, "y3_unknown_format.log");
                File.WriteAllLines(y3File, new[]
                {
                    "2026-12-19T10:00:01.123 [EQ-CUSTOM] ISO_TS_OK",
                    "NO_TIMESTAMP_HERE [EQ-CUSTOM] FALLBACK_LINE_1",
                    "12:34:56 [EQ-CUSTOM] FALLBACK_LINE_2"
                }, Encoding.UTF8);

                var parsed45 = new LogParser().ParseLogFile(y3File, "PLC", "y3_unknown_format.log");
                var res45 = new WatchSetAnalyzer().Analyze(parsed45, new List<ScenarioEvaluator>());
                Assert(parsed45.Count == 3 &&
                       parsed45[0].HasValidTimestamp &&
                       !parsed45[1].HasValidTimestamp &&
                       !parsed45[2].HasValidTimestamp &&
                       res45.TimestampFallbackCount == 2 &&
                       res45.AllUnitsUnidentified,
                    "T45_Y3_ParseTimestampFallbackAndUnidentifiedUnits",
                    $"Count={parsed45.Count}, TsFallback={res45.TimestampFallbackCount}, AllSys={res45.AllUnitsUnidentified}");
            }

            // T46 [Z1]: InOnly port with SlotCapacity=1 does NOT produce false capacity overflow on repeated IN
            {
                var rules46 = new LogValidatorRuleConfig
                {
                    InEventPatterns = new List<string> { "*EVT_IN*" },
                    OutEventPatterns = new List<string> { "*EVT_OUT*" },
                    PortRoles = new List<PortRoleRule>
                    {
                        new PortRoleRule { UnitIdPattern = "P-IN-1", Role = PortRole.InOnly, SlotCapacity = 1 }
                    }
                };
                var logs46 = new List<RawLogModel>
                {
                    Log(1, "EVT_IN", "P-IN-1", secOffset: 0),
                    Log(2, "EVT_IN", "P-IN-1", secOffset: 5),
                    Log(3, "EVT_IN", "P-IN-1", secOffset: 10),
                };
                var res46 = new WatchSetAnalyzer().Analyze(logs46, new List<ScenarioEvaluator>(), default, rules46);
                Assert(res46.DirectionViolationCount == 0 && res46.Inventory.FixedInCount == 3,
                    "T46_Z1_InOnlyDoesNotTriggerCapacityOverflow",
                    $"DirViol={res46.DirectionViolationCount}, FixedIn={res46.Inventory.FixedInCount}");
            }

            // T47 [Z3]: 50% multiline detail lines do NOT trigger timestamp format warning, while 0% valid timestamps DO
            {
                string multiFile = Path.Combine(tempDir, "z3_multiline.log");
                File.WriteAllLines(multiFile, new[]
                {
                    "2026-12-19 10:00:01.000 [EQ-01] LINE_1",
                    "   detail continuation line 1",
                    "2026-12-19 10:00:02.000 [EQ-01] LINE_2",
                    "   detail continuation line 2"
                }, Encoding.UTF8);
                var parsedMulti = new LogParser().ParseLogFile(multiFile, "PLC", "z3_multiline.log");
                var resMulti = new WatchSetAnalyzer().Analyze(parsedMulti, new List<ScenarioEvaluator>());

                string badFile = Path.Combine(tempDir, "z3_allbad.log");
                File.WriteAllLines(badFile, new[]
                {
                    "10:00:01 NO_DATE_1",
                    "10:00:02 NO_DATE_2",
                    "10:00:03 NO_DATE_3"
                }, Encoding.UTF8);
                var parsedBad = new LogParser().ParseLogFile(badFile, "PLC", "z3_allbad.log");
                var resBad = new WatchSetAnalyzer().Analyze(parsedBad, new List<ScenarioEvaluator>());

                Assert(!resMulti.HasTimestampFormatWarning && resMulti.TimestampFallbackCount == 2 &&
                       resBad.HasTimestampFormatWarning && resBad.TimestampFallbackCount == 3,
                    "T47_Z3_NormalMultilineLogsDoNotTriggerTimestampWarning",
                    $"MultiWarn={resMulti.HasTimestampFormatWarning}, BadWarn={resBad.HasTimestampFormatWarning}");
            }

            // T48 [Z4]: Running-minimum tracks pre-existing OUT boundary even when later IN makes net positive
            {
                var rules48 = new LogValidatorRuleConfig
                {
                    InEventPatterns = new List<string> { "*EVT_IN*" },
                    OutEventPatterns = new List<string> { "*EVT_OUT*" },
                    PortRoles = new List<PortRoleRule>
                    {
                        new PortRoleRule { UnitIdPattern = "P-IN", Role = PortRole.InOnly },
                        new PortRoleRule { UnitIdPattern = "P-OUT", Role = PortRole.OutOnly }
                    }
                };
                var logs48 = new List<RawLogModel>
                {
                    Log(1, "EVT_OUT", "P-OUT", secOffset: 0), // running net = -1
                    Log(2, "EVT_OUT", "P-OUT", secOffset: 1), // running net = -2 (min = -2)
                    Log(3, "EVT_IN", "P-IN", secOffset: 2),   // running net = -1
                    Log(4, "EVT_IN", "P-IN", secOffset: 3),   // running net = 0
                    Log(5, "EVT_IN", "P-IN", secOffset: 4),   // running net = +1
                };
                var res48 = new WatchSetAnalyzer().Analyze(logs48, new List<ScenarioEvaluator>(), default, rules48);
                Assert(res48.TotalAnomalyCount == 0 &&
                       res48.Inventory.NetFixedInventory == 1 &&
                       res48.Inventory.BoundaryPreExistingOutCount == 2,
                    "T48_Z4_RunningMinBoundaryPreExistingOut",
                    $"Net={res48.Inventory.NetFixedInventory}, Boundary={res48.Inventory.BoundaryPreExistingOutCount}");
            }

            // T49 [Preset Pack]: STO preset discovery & one-click apply extracts 7 scenario files + generic rules
            {
                var presetSvc = new PresetPackService();
                var presets = presetSvc.ListAvailablePresets();
                string presetDir = Path.Combine(tempDir, "preset_out");
                var targetRules = LogValidatorRuleConfig.CreateDefault();
                var applyRes = presetSvc.ApplyPreset("STO", presetDir, targetRules, overwriteExistingFiles: false, overwriteExistingRules: false);
                Assert(presets.Any(p => p.Id == "STO") &&
                       applyRes.AddedFiles.Count == 7 &&
                       applyRes.RulesApplied &&
                       targetRules.HasPortLifecycleRules &&
                       Directory.GetFiles(presetDir, "STO_*.json").Length == 7,
                    "T49_PresetPackDiscoveryAndApply",
                    $"Presets={presets.Count}, Added={applyRes.AddedFiles.Count}, RulesApplied={applyRes.RulesApplied}");
            }

            // T50 [Preset Pack]: Never silently overwrites user-modified files or custom rules when overwrite=false
            {
                var presetSvc = new PresetPackService();
                string presetDir = Path.Combine(tempDir, "preset_no_overwrite");
                var rulesFirst = LogValidatorRuleConfig.CreateDefault();
                presetSvc.ApplyPreset("STO", presetDir, rulesFirst, overwriteExistingFiles: false, overwriteExistingRules: false);

                string customFile = Path.Combine(presetDir, "STO_Carrier_IN_Normal.json");
                File.WriteAllText(customFile, "USER_CUSTOM_CONTENT", Encoding.UTF8);

                var applySecond = presetSvc.ApplyPreset("STO", presetDir, rulesFirst, overwriteExistingFiles: false, overwriteExistingRules: false);
                string afterContent = File.ReadAllText(customFile, Encoding.UTF8);
                Assert(applySecond.SkippedFiles.Count == 7 &&
                       applySecond.AddedFiles.Count == 0 &&
                       applySecond.RulesSkipped &&
                       afterContent == "USER_CUSTOM_CONTENT",
                    "T50_PresetPackNeverSilentlyOverwritesUserFiles",
                    $"Skipped={applySecond.SkippedFiles.Count}, RulesSkipped={applySecond.RulesSkipped}, Preserved={afterContent == "USER_CUSTOM_CONTENT"}");
            }

            // T51 [AA1 / AB1]: STO preset port-role bands (3xx=InOnly, 4xx=OutOnly, 2xx=Bidirectional, 101=main unassigned) count IN/OUT accurately
            {
                var presetSvc = new PresetPackService();
                var stoRules = LogValidatorRuleConfig.CreateDefault();
                presetSvc.ApplyPreset("STO", null, stoRules, overwriteExistingFiles: false, overwriteExistingRules: true);

                var logs51 = new List<RawLogModel>
                {
                    Log(1, "2026-12-19 10:00:01.000 [EQP_A-301] [I_CARRIER_IN_COMPLETE] (Boolean) : ON", "EQP_A-301", secOffset: 0),
                    Log(2, "2026-12-19 10:00:02.000 [EQP_A-302] [I_CARRIER_IN_COMPLETE] (Boolean) : ON", "EQP_A-302", secOffset: 1),
                    Log(3, "2026-12-19 10:00:03.000 [EQP_A-401] [I_CARRIER_REMOVE_COMPLETE] (Boolean) : ON", "EQP_A-401", secOffset: 2),
                    Log(4, "2026-12-19 10:00:04.000 [EQP_A-402] [I_CARRIER_REMOVE_COMPLETE] (Boolean) : ON", "EQP_A-402", secOffset: 3),
                    Log(5, "2026-12-19 10:00:05.000 [EQP_A-201] [I_CARRIER_IN_COMPLETE] (Boolean) : ON", "EQP_A-201", secOffset: 4),
                    Log(6, "2026-12-19 10:00:06.000 [EQP_A-201] [I_CARRIER_REMOVE_COMPLETE] (Boolean) : ON", "EQP_A-201", secOffset: 5),
                    Log(7, "2026-12-19 10:00:07.000 [EQP_A-101] [I_CARRIER_IN_COMPLETE] (Boolean) : ON", "EQP_A-101", secOffset: 6), // main unit unassigned
                };
                var res51 = new WatchSetAnalyzer().Analyze(logs51, new List<ScenarioEvaluator>(), default, stoRules);
                Assert(res51.TotalAnomalyCount == 0 &&
                       res51.Inventory.IsConfigured &&
                       res51.Inventory.FixedInCount == 2 &&
                       res51.Inventory.FixedOutCount == 2 &&
                       res51.Inventory.BidirectionalInCount == 1 &&
                       res51.Inventory.BidirectionalOutCount == 1,
                    "T51_AA1_StoPresetInventoryMatchesPortBands",
                    $"Anom={res51.TotalAnomalyCount}, Fixed={res51.Inventory.FixedInCount}/{res51.Inventory.FixedOutCount}, Bi={res51.Inventory.BidirectionalInCount}/{res51.Inventory.BidirectionalOutCount}");
            }

            // T52 [AA3]: Custom IdleResetPatterns alone is detected as conflict & protected from silent overwrite
            {
                var presetSvc = new PresetPackService();
                var customIdleRules = LogValidatorRuleConfig.CreateDefault();
                customIdleRules.IdleResetPatterns = new List<string> { "*=LOW" };

                bool conflict = presetSvc.HasExistingDataConflict("STO", null, customIdleRules);
                var res52 = presetSvc.ApplyPreset("STO", null, customIdleRules, overwriteExistingFiles: false, overwriteExistingRules: false);
                Assert(conflict &&
                       res52.RulesSkipped &&
                       customIdleRules.IdleResetPatterns.Count == 1 &&
                       customIdleRules.IdleResetPatterns[0] == "*=LOW",
                    "T52_AA3_CustomIdleResetOnlyProtectedFromOverwrite",
                    $"Conflict={conflict}, Skipped={res52.RulesSkipped}, Patterns={string.Join(",", customIdleRules.IdleResetPatterns)}");
            }

            // T53 [Recent History]: MRU dedup, MaxEntries=10 cap, and ClearAll
            {
                string histJson = Path.Combine(tempDir, "hist_mru.json");
                var histSvc = new LogValidatorHistoryService(histJson);
                for (int i = 0; i < 12; i++)
                {
                    string f = Path.Combine(tempDir, $"h_{i}.log");
                    File.WriteAllText(f, "line", Encoding.UTF8);
                    histSvc.RecordSession(new[] { f }, tempDir, new[] { "STO_Carrier_IN_Normal" });
                }
                var entriesAfter12 = histSvc.LoadEntries();
                // Re-record h_5 -> should move to top without duplicating
                string f5 = Path.Combine(tempDir, "h_5.log");
                histSvc.RecordSession(new[] { f5 }, tempDir, new[] { "STO_Carrier_IN_Normal" });
                var entriesAfterDup = histSvc.LoadEntries();
                histSvc.ClearAll();
                var entriesAfterClear = histSvc.LoadEntries();

                Assert(entriesAfter12.Count == LogValidatorHistoryService.MaxEntries &&
                       entriesAfterDup.Count == LogValidatorHistoryService.MaxEntries &&
                       entriesAfterDup[0].Files[0].FilePath.EndsWith("h_5.log") &&
                       entriesAfterClear.Count == 0,
                    "T53_HistoryServiceMruDedupAndClear",
                    $"After12={entriesAfter12.Count}, Top={entriesAfterDup.FirstOrDefault()?.Files?.FirstOrDefault()?.FilePath}, AfterClear={entriesAfterClear.Count}");
            }

            // T54 [Recent History]: Pre-click probe detects AllMissing and PartialMissing accurately
            {
                string histJson = Path.Combine(tempDir, "hist_missing.json");
                var histSvc = new LogValidatorHistoryService(histJson);
                string fKeep = Path.Combine(tempDir, "keep.log");
                string fGone1 = Path.Combine(tempDir, "gone1.log");
                string fGone2 = Path.Combine(tempDir, "gone2.log");
                File.WriteAllText(fKeep, "ok", Encoding.UTF8);
                File.WriteAllText(fGone1, "gone1", Encoding.UTF8);
                File.WriteAllText(fGone2, "gone2", Encoding.UTF8);

                histSvc.RecordSession(new[] { fGone2 }, tempDir, new string[0]);
                histSvc.RecordSession(new[] { fKeep, fGone1 }, tempDir, new string[0]);

                File.Delete(fGone1);
                File.Delete(fGone2);

                var probes = histSvc.ProbeAllAsync().GetAwaiter().GetResult();
                var partial = probes[0];
                var allMissing = probes[1];
                Assert(partial.Status == HistoryAvailabilityStatus.PartialMissing &&
                       partial.ExistingPaths.Count == 1 &&
                       partial.MissingPaths.Count == 1 &&
                       partial.BuildDisplayLine().StartsWith("[일부 누락 1/2]") &&
                       allMissing.Status == HistoryAvailabilityStatus.AllMissing &&
                       allMissing.BuildDisplayLine().StartsWith("[파일 없음]"),
                    "T54_HistoryProbeAllMissingAndPartialMissing",
                    $"Partial={partial.Status}, AllMissing={allMissing.Status}");
            }

            // T55 [Recent History]: Pre-click probe detects modified file at same path via LastWriteTimeUtc
            {
                string histJson = Path.Combine(tempDir, "hist_mod.json");
                var histSvc = new LogValidatorHistoryService(histJson);
                string fMod = Path.Combine(tempDir, "same_path.log");
                File.WriteAllText(fMod, "v1", Encoding.UTF8);
                histSvc.RecordSession(new[] { fMod }, tempDir, new string[0]);

                File.WriteAllText(fMod, "v2_updated", Encoding.UTF8);
                File.SetLastWriteTimeUtc(fMod, DateTime.UtcNow.AddMinutes(5));

                var probes = histSvc.ProbeAllAsync().GetAwaiter().GetResult();
                Assert(probes.Count == 1 &&
                       probes[0].Status == HistoryAvailabilityStatus.AllAvailableModified &&
                       probes[0].ModifiedPaths.Count == 1 &&
                       probes[0].BuildDisplayLine().StartsWith("[파일 변경됨]"),
                    "T55_HistoryProbeModifiedFileDetection",
                    $"Status={probes.FirstOrDefault()?.Status}, Line={probes.FirstOrDefault()?.BuildDisplayLine()}");
            }

            // T56 [UnitTemplateRepository]: Save, reload, delete, and re-register same name
            {
                string tplPath = Path.Combine(tempDir, "unit_templates.json");
                var list = new List<UnitTemplateModel>
                {
                    new UnitTemplateModel { EventName = "LOAD_REQ", MaskingPattern = "LOAD_REQ=ON" },
                    new UnitTemplateModel { EventName = "LOAD_ACK", MaskingPattern = "LOAD_ACK=ON" }
                };
                UnitTemplateRepository.SaveTemplates(list, tplPath);

                var loadedTpl = UnitTemplateRepository.LoadTemplates(tplPath);
                loadedTpl.RemoveAll(t => t.EventName == "LOAD_REQ");
                UnitTemplateRepository.SaveTemplates(loadedTpl, tplPath);

                var afterDelete = UnitTemplateRepository.LoadTemplates(tplPath);
                afterDelete.Add(new UnitTemplateModel { EventName = "LOAD_REQ", MaskingPattern = "LOAD_REQ=UPDATED" });
                UnitTemplateRepository.SaveTemplates(afterDelete, tplPath);

                var reRegistered = UnitTemplateRepository.LoadTemplates(tplPath);
                var reqCard = reRegistered.FirstOrDefault(t => t.EventName == "LOAD_REQ");
                Assert(loadedTpl.Count == 1 &&
                       reRegistered.Count == 2 &&
                       reqCard != null &&
                       reqCard.MaskingPattern == "LOAD_REQ=UPDATED",
                    "T56_UnitTemplateRepositorySaveLoadDeleteAndReRegister",
                    $"AfterDelete={afterDelete.Count}, ReReg={reRegistered.Count}, Pattern={reqCard?.MaskingPattern}");
            }

            // T57 [ScenarioLadderOps.ValidateSteps]: Empty MaskingPattern (Error) + Orphan 1-member group (Warning)
            {
                var steps = new List<ScenarioStepModel>
                {
                    Step(1, "EMPTY_PAT", "   ", groupId: 0),
                    Step(2, "ORPHAN_GRP", "SIGNAL=ON", groupId: 3)
                };
                var issues = ScenarioLadderOps.ValidateSteps(steps);
                bool hasEmptyErr = issues.Any(i => i.Severity == ScenarioIssueSeverity.Error && i.StepNo == 1);
                bool hasOrphanWarn = issues.Any(i => i.Severity == ScenarioIssueSeverity.Warning && i.StepNo == 2 && i.Message.Contains("Group #3"));
                Assert(hasEmptyErr && hasOrphanWarn,
                    "T57_ScenarioValidateStepsEmptyPatternAndOrphanGroup",
                    $"Count={issues.Count}, Details={string.Join(" | ", issues.Select(i => i.Message))}");
            }

            // T58 [ScenarioLadderOps.ValidateSteps]: Non-contiguous group + Step 1 Optional + Last step Timeout
            {
                var steps = new List<ScenarioStepModel>
                {
                    Step(1, "FIRST_OPT", "A=1", opt: true, groupId: 1),
                    Step(2, "MIDDLE", "B=1", groupId: 0),
                    Step(3, "SPLIT_LAST", "C=1", timeout: 5.0, groupId: 1)
                };
                var issues = ScenarioLadderOps.ValidateSteps(steps);
                bool hasSplit = issues.Any(i => i.Severity == ScenarioIssueSeverity.Warning && i.Message.Contains("Group #1") && i.Message.Contains("분리"));
                bool hasFirstOpt = issues.Any(i => i.Severity == ScenarioIssueSeverity.Warning && i.StepNo == 1 && i.Message.Contains("Optional"));
                bool hasLastTimeout = issues.Any(i => i.Severity == ScenarioIssueSeverity.Warning && i.StepNo == 3 && i.Message.Contains("Timeout"));
                Assert(hasSplit && hasFirstOpt && hasLastTimeout && issues.All(i => i.Severity == ScenarioIssueSeverity.Warning),
                    "T58_ScenarioValidateStepsSplitGroupFirstOptLastTimeout",
                    $"Count={issues.Count}, Details={string.Join(" | ", issues.Select(i => i.Message))}");
            }

            // T59 [ScenarioLadderOps.ValidateSteps]: Valid scenario with contiguous AND group produces 0 issues
            {
                var steps = new List<ScenarioStepModel>
                {
                    Step(1, "START", "REQ=ON", timeout: 3.0, groupId: 0),
                    Step(2, "PAR_A", "ACK_A=ON", groupId: 1),
                    Step(3, "PAR_B", "ACK_B=ON", groupId: 1),
                    Step(4, "DONE", "COMPLETE=ON", groupId: 0)
                };
                var issues = ScenarioLadderOps.ValidateSteps(steps);
                Assert(issues.Count == 0,
                    "T59_ScenarioValidateStepsCleanStoScenariosZeroErrors",
                    $"Issues={issues.Count}");
            }

            // T60 [ScenarioLadderOps.ResolveSaveDirectory]: Subfolder pass-through vs default fallback
            {
                string subDir = Path.Combine(tempDir, "SubGroup");
                Directory.CreateDirectory(subDir);
                string defaultDir = Path.Combine(tempDir, "DefaultRoot");
                string resolvedSub = ScenarioLadderOps.ResolveSaveDirectory(subDir, defaultDir);
                string resolvedNull = ScenarioLadderOps.ResolveSaveDirectory(null, defaultDir);
                Assert(string.Equals(resolvedSub, subDir, StringComparison.OrdinalIgnoreCase) &&
                       string.Equals(resolvedNull, defaultDir, StringComparison.OrdinalIgnoreCase),
                    "T60_ScenarioLadderOpsResolveSaveDirectorySubfolder",
                    $"Sub={resolvedSub}, Null={resolvedNull}");
            }

            // T61 [F1: UnitTemplateRepository]: Save failure returns false and populates errorMessage
            {
                string dirAsFile = Path.Combine(tempDir, "cannot_write_as_file_dir");
                Directory.CreateDirectory(dirAsFile);
                var list = new List<UnitTemplateModel>
                {
                    new UnitTemplateModel { EventName = "EVT_FAIL", MaskingPattern = "EVT_FAIL=1" }
                };
                bool saved = UnitTemplateRepository.SaveTemplates(list, out string errMsg, dirAsFile);
                Assert(!saved && !string.IsNullOrWhiteSpace(errMsg),
                    "T61_UnitTemplateRepositorySaveFailureReturnsError",
                    $"Saved={saved}, Err={errMsg}");
            }

            // T62 [G1: ScenarioLadderOps.IsInsideScenariosDirectory]: External file is excluded from rename-delete
            {
                string scenRoot = Path.Combine(tempDir, "Scenarios");
                string scenSub = Path.Combine(scenRoot, "GroupA");
                string extDir = Path.Combine(tempDir, "ExternalFolder");
                Directory.CreateDirectory(scenSub);
                Directory.CreateDirectory(extDir);

                bool insideRoot = ScenarioLadderOps.IsInsideScenariosDirectory(Path.Combine(scenRoot, "A.json"), scenRoot);
                bool insideSub = ScenarioLadderOps.IsInsideScenariosDirectory(Path.Combine(scenSub, "B.json"), scenRoot);
                bool outside = ScenarioLadderOps.IsInsideScenariosDirectory(Path.Combine(extDir, "A.json"), scenRoot);
                Assert(insideRoot && insideSub && !outside,
                    "T62_ExternalScenarioPathNotInsideScenariosDirectory",
                    $"Root={insideRoot}, Sub={insideSub}, Outside={outside}");
            }

            // T63 [SEC9: LogPatternMatcher]: 200ms timeout configured, consecutive wildcards collapsed, timeout returns false safely
            {
                var defaultRx = LogPatternMatcher.BuildRegex("A***B");
                bool hasTimeout = defaultRx != null && defaultRx.MatchTimeout == LogPatternMatcher.DefaultMatchTimeout;
                bool collapseOk = defaultRx != null &&
                                  LogPatternMatcher.BuildRegexPattern("A***B") == "^A.*?B$" &&
                                  LogPatternMatcher.IsMatch(defaultRx, "A12345B") &&
                                  !LogPatternMatcher.IsMatch(defaultRx, "A12345C");

                string hostilePattern = "*a*a*a*a*a*a*a*a*a*a*a*a*a*a*a*a*a*a*a*a*b";
                string longNonMatch = new string('a', 4000) + "c";
                var tightRx = LogPatternMatcher.BuildRegex(hostilePattern, TimeSpan.FromMilliseconds(5));
                bool safeFalse = !LogPatternMatcher.IsMatch(tightRx, longNonMatch);

                Assert(hasTimeout && collapseOk && safeFalse,
                    "T63_Sec9PatternMatcherTimeoutAndWildcardCollapse",
                    $"HasTimeout={hasTimeout}, CollapseOk={collapseOk}, SafeFalse={safeFalse}");
            }
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }

        Console.WriteLine($"SUMMARY: Passed={_passed}, Failed={_failed}");
        Environment.Exit(_failed == 0 ? 0 : 1);
    }
}
