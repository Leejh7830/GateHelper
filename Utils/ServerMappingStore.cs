using ClosedXML.Excel;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static GateHelper.LogManager;

namespace GateHelper
{
    /// <summary>
    /// 서버 매핑 엑셀(ServerMappingMaster.xlsx) 로드·검증·정규화·자연정렬·검색을 전담하는 책임 클래스.
    /// (Util.cs에서 책임 분리, 기존 Util.* 호출부는 얇은 위임으로 100% 하위 호환)
    /// </summary>
    public static class ServerMappingStore
    {
        private sealed class ServerMappingRow
        {
            public int RowNumber { get; set; }
            public string TargetServer { get; set; }
            public string NormalizedTargetServer { get; set; }
            public string ProcessName { get; set; }
            public string SearchableProcessName { get; set; }
            public string NormalizedSearchableProcessName { get; set; }
            public List<string> Keywords { get; set; } = new List<string>();
            public List<string> NormalizedKeywords { get; set; } = new List<string>();
            public List<string> DisplayKeywords { get; set; } = new List<string>();
        }

        // #21 + G2: 수천·수만 행 더미 파일 사전 차단 상한 (실제 규모 수십~수백 행 대비 여유 확보)
        public const long MaxServerMappingFileBytes = 5L * 1024 * 1024;
        public const int MaxServerMappingRows = 2000;
        public const int MaxKeywordsPerRow = 30;
        public const int MaxCellTextLength = 200;

        private static readonly object _mappingCacheLock = new object();
        private static Dictionary<string, string> _serverMappingCache =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> _serverMappingNormalizedCache =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> _serverMappingServerCache =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<ServerMappingRow> _serverMappingRows =
            new List<ServerMappingRow>();
        private static bool _hasLoadedMappingOnce = false;
        private static string _lastMappingFilePath = string.Empty;
        private static DateTime _lastMappingWriteUtc = DateTime.MinValue;
        private static long _lastMappingFileLength = -1;
        private static Util.ServerMappingValidationReport _pendingValidationReport = null;
        private static string _pendingValidationFileVersion = string.Empty;
        private static string _lastShownValidationFileVersion = string.Empty;
        public static Util.ServerMappingValidationReport LastMappingValidationReport { get; private set; } = new Util.ServerMappingValidationReport();

        /// <summary>
        /// #19: 호기(키워드) 또는 공정명 중 하나라도 있는 유효 행 수 반환 (둘 다 있는 행도 1건)
        /// </summary>
        public static int ServerMappingCount
        {
            get
            {
                lock (_mappingCacheLock)
                {
                    return _serverMappingRows.Count;
                }
            }
        }

        /// <summary>
        /// 매핑 마스터 엑셀 파일의 존재 여부를 확인하고 없으면 자동 생성합니다.
        /// (3열 표준: TargetServer | Keywords | Process — 기존 2열 파일과 100% 하위 호환)
        /// </summary>
        public static string EnsureMappingFileExists()
        {
            // 이미 존재하는 Util의 폴더 생성/경로 반환 메서드 재사용
            string metaPath = Util.CreateMetaFolderAndGetPath();
            string filePath = Path.Combine(metaPath, "ServerMappingMaster.xlsx");

            try
            {
                // 엑셀 파일이 없으면 새 템플릿 생성
                if (!File.Exists(filePath))
                {
                    using (var workbook = new XLWorkbook())
                    {
                        var worksheet = workbook.Worksheets.Add("MappingMaster");

                        // 표준 가이드 컬럼 작성 (기존 2열 습관 보존을 위해 Process를 3열에 배치)
                        worksheet.Cell(1, 1).Value = "TargetServer";
                        worksheet.Cell(1, 2).Value = "Keywords";
                        worksheet.Cell(1, 3).Value = "Process";

                        // 샘플 데이터 주입
                        worksheet.Cell(2, 1).Value = "Server_C";
                        worksheet.Cell(2, 2).Value = "FSTO_01, 사과, apple";
                        worksheet.Cell(2, 3).Value = "assembly lens #1";

                        worksheet.Columns().AdjustToContents();
                        workbook.SaveAs(filePath);
                    }
                    LogMessage("[생성] 매핑 마스터 기본 템플릿 파일이 _meta에 생성되었습니다.", Level.Info);
                }
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "매핑 마스터 파일 무결성 체크 중 예외 발생");
            }

            return filePath;
        }

        /// <summary>
        /// #4: 일반 공백·탭·전각 공백(U+3000) 등 모든 유니코드 공백을 단일 공백으로 축약하고 소문자화합니다.
        /// </summary>
        internal static string NormalizeSpacing(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;

            var sb = new System.Text.StringBuilder(text.Length);
            bool inSpace = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (char.IsWhiteSpace(ch))
                {
                    if (sb.Length > 0) inSpace = true;
                }
                else
                {
                    if (inSpace)
                    {
                        sb.Append(' ');
                        inSpace = false;
                    }
                    sb.Append(char.ToLowerInvariant(ch));
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// F3 추가 요구 2: 숫자 구간을 수치로 비교하는 자연 정렬 비교자 (#4 < #5 < #12 < #13, 04/4 안정 타이브레이크)
        /// </summary>
        internal static int NaturalCompare(string a, string b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (string.IsNullOrEmpty(a)) return string.IsNullOrEmpty(b) ? 0 : -1;
            if (string.IsNullOrEmpty(b)) return 1;

            int ia = 0, ib = 0;
            int lenA = a.Length, lenB = b.Length;

            while (ia < lenA && ib < lenB)
            {
                bool digA = char.IsDigit(a[ia]);
                bool digB = char.IsDigit(b[ib]);

                if (digA && digB)
                {
                    int startA = ia;
                    while (ia < lenA && char.IsDigit(a[ia])) ia++;
                    int startB = ib;
                    while (ib < lenB && char.IsDigit(b[ib])) ib++;

                    int nzA = startA;
                    while (nzA < ia - 1 && a[nzA] == '0') nzA++;
                    int nzB = startB;
                    while (nzB < ib - 1 && b[nzB] == '0') nzB++;

                    int sigLenA = ia - nzA;
                    int sigLenB = ib - nzB;
                    if (sigLenA != sigLenB)
                        return sigLenA.CompareTo(sigLenB);

                    for (int k = 0; k < sigLenA; k++)
                    {
                        int dCmp = a[nzA + k].CompareTo(b[nzB + k]);
                        if (dCmp != 0) return dCmp;
                    }

                    // 수치가 같으면 원래 자릿수(앞자리 0 개수)로 안정 비교
                    int rawLenA = ia - startA;
                    int rawLenB = ib - startB;
                    if (rawLenA != rawLenB)
                        return rawLenA.CompareTo(rawLenB);
                }
                else
                {
                    char ca = char.ToUpperInvariant(a[ia]);
                    char cb = char.ToUpperInvariant(b[ib]);
                    if (ca != cb) return ca.CompareTo(cb);
                    ia++;
                    ib++;
                }
            }

            if (ia < lenA) return 1;
            if (ib < lenB) return -1;
            return string.Compare(a, b, StringComparison.Ordinal);
        }

        private static void ShowMappingValidationUi(Util.ServerMappingValidationReport report)
        {
            if (report == null) return;

            if (report.HasErrors)
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"서버 매핑 엑셀 검증 결과: 오류 {report.Errors.Count}건, 경고 {report.Warnings.Count}건");
                sb.AppendLine();
                sb.AppendLine("[오류 - 수정 필요]");
                foreach (var err in report.Errors.Take(10))
                    sb.AppendLine($"• {err}");
                if (report.Errors.Count > 10)
                    sb.AppendLine($"...외 오류 {report.Errors.Count - 10}건 (상세 내역은 로그 참조)");

                if (report.HasWarnings)
                {
                    sb.AppendLine();
                    sb.AppendLine("[경고 - 확인 권장]");
                    foreach (var warn in report.Warnings.Take(5))
                        sb.AppendLine($"• {warn}");
                    if (report.Warnings.Count > 5)
                        sb.AppendLine($"...외 경고 {report.Warnings.Count - 5}건 (상세 내역은 로그 참조)");
                }

                MessageBox.Show(sb.ToString().Trim(), "서버 매핑 검증 리포트", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (report.HasWarnings)
            {
                string preview = string.Join("\n", report.Warnings.Take(2));
                if (report.Warnings.Count > 2) preview += $"\n...외 {report.Warnings.Count - 2}건 (로그 참조)";
                ToastNotification.Show(preview, $"매핑 확인 ({report.Warnings.Count}건)", ToastIcon.Info, 4200);
            }
        }

        /// <summary>
        /// #7: 검색 입력 중에 미뤄둔 매핑 검증 리포트(모달/토스트)를 입력 종료 시점에 1회만 표시합니다.
        /// </summary>
        public static void FlushPendingMappingValidationReport()
        {
            Util.ServerMappingValidationReport toShow = null;
            lock (_mappingCacheLock)
            {
                if (_pendingValidationReport != null &&
                    !string.Equals(_pendingValidationFileVersion, _lastShownValidationFileVersion, StringComparison.OrdinalIgnoreCase))
                {
                    toShow = _pendingValidationReport;
                    _lastShownValidationFileVersion = _pendingValidationFileVersion;
                }
                _pendingValidationReport = null;
                _pendingValidationFileVersion = string.Empty;
            }

            if (toShow != null)
            {
                ShowMappingValidationUi(toShow);
            }
        }

        /// <summary>
        /// 매핑 엑셀 파일의 수정 시각/크기 변경을 감지하여, 변경된 경우에만 행 단위(TargetServer/Keywords/Process)로 메모리에 재적재합니다.
        /// 1열 세로 병합을 지원하며, 행 번호 기반 검증 리포트(오류/경고 분리)를 1회 표시(또는 입력 중 미루기)합니다.
        /// </summary>
        public static bool LoadServerMappingCache(bool forceReload = false, bool showUiPopup = true, bool deferUiPopup = false)
        {
            return LoadServerMappingCacheFromFile(EnsureMappingFileExists(), forceReload, showUiPopup, deferUiPopup);
        }

        internal static bool LoadServerMappingCacheFromFile(string filePath, bool forceReload = false, bool showUiPopup = true, bool deferUiPopup = false)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                LogMessage("[캐시 로드 실패] 매핑 파일이 존재하지 않습니다.", Level.Error);
                return false;
            }

            DateTime writeUtc;
            long fileLen;
            try
            {
                var fi = new FileInfo(filePath);
                writeUtc = fi.LastWriteTimeUtc;
                fileLen = fi.Length;
            }
            catch
            {
                writeUtc = DateTime.MinValue;
                fileLen = -1;
            }

            string fileVersion = $"{filePath}|{writeUtc.Ticks}|{fileLen}";

            lock (_mappingCacheLock)
            {
                // 유효 행 0건이어도 같은 파일 버전이면 재로드/반복 팝업 원천 차단
                if (!forceReload &&
                    _hasLoadedMappingOnce &&
                    string.Equals(_lastMappingFilePath, filePath, StringComparison.OrdinalIgnoreCase) &&
                    writeUtc == _lastMappingWriteUtc &&
                    fileLen == _lastMappingFileLength)
                {
                    return false;
                }
            }

            var report = new Util.ServerMappingValidationReport();

            // G2: XLWorkbook 파싱 전에 파일 크기 상한을 먼저 검사해 초대형 더미 파일의 메모리·파싱 부하를 원천 차단
            if (fileLen > MaxServerMappingFileBytes)
            {
                double sizeMb = fileLen / (1024.0 * 1024.0);
                double limitMb = MaxServerMappingFileBytes / (1024.0 * 1024.0);
                string capMsg = $"매핑 엑셀 파일 크기({sizeMb:F1}MB)가 허용 상한({limitMb:F0}MB)을 초과하여 열기 전에 차단했습니다. 기존 정상 캐시를 유지합니다.";
                report.Errors.Add(capMsg);
                LogMessage($"[매핑 상한 차단] {capMsg}", Level.Warning);

                lock (_mappingCacheLock)
                {
                    _hasLoadedMappingOnce = true;
                    _lastMappingFilePath = filePath;
                    _lastMappingWriteUtc = writeUtc;
                    _lastMappingFileLength = fileLen;
                    LastMappingValidationReport = report;
                    if (showUiPopup && deferUiPopup)
                    {
                        _pendingValidationReport = report;
                        _pendingValidationFileVersion = fileVersion;
                    }
                    else if (showUiPopup)
                    {
                        _lastShownValidationFileVersion = fileVersion;
                        _pendingValidationReport = null;
                        _pendingValidationFileVersion = string.Empty;
                    }
                }

                if (showUiPopup && !deferUiPopup)
                {
                    ShowMappingValidationUi(report);
                }
                return false;
            }

            var newCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var newNormCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var newServerCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var newRows = new List<ServerMappingRow>();

            // 중복/검증 추적용 인덱스
            var termFirstRow = new Dictionary<string, Tuple<string, int>>(StringComparer.OrdinalIgnoreCase);
            var exactRowSignatureFirstRow = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var normalizedTermToRaw = new Dictionary<string, Tuple<string, int>>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    using (var workbook = new XLWorkbook(stream))
                    {
                        var worksheet = workbook.Worksheet(1);
                        var usedRange = worksheet.RangeUsed();
                        if (usedRange != null)
                        {
                            // #21 + G2: 4열 이후 메모 열을 제외한 1~3열(매핑 열) 사용 범위만으로 행 수 상한 판정
                            int headerRowNum = usedRange.FirstRowUsed().WorksheetRow().RowNumber();
                            int mappingLastRowNum = headerRowNum;
                            for (int col = 1; col <= 3; col++)
                            {
                                var lastColCell = worksheet.Column(col).LastCellUsed();
                                if (lastColCell != null && lastColCell.Address.RowNumber > mappingLastRowNum)
                                {
                                    mappingLastRowNum = lastColCell.Address.RowNumber;
                                }
                            }
                            int estimatedDataRows = Math.Max(0, mappingLastRowNum - headerRowNum);
                            if (estimatedDataRows > MaxServerMappingRows)
                            {
                                string capMsg = $"매핑 엑셀 1~3열 행 수({estimatedDataRows:N0}행)가 허용 상한({MaxServerMappingRows:N0}행)을 초과하여 로드를 차단했습니다. 기존 정상 캐시를 유지합니다.";
                                report.Errors.Add(capMsg);
                                LogMessage($"[매핑 상한 차단] {capMsg}", Level.Warning);

                                lock (_mappingCacheLock)
                                {
                                    // 기존 정상 캐시가 있으면 유지하고, 같은 파일 버전으로 반복 차단 팝업만 방지
                                    _hasLoadedMappingOnce = true;
                                    _lastMappingFilePath = filePath;
                                    _lastMappingWriteUtc = writeUtc;
                                    _lastMappingFileLength = fileLen;
                                    LastMappingValidationReport = report;
                                    if (showUiPopup && deferUiPopup)
                                    {
                                        _pendingValidationReport = report;
                                        _pendingValidationFileVersion = fileVersion;
                                    }
                                    else if (showUiPopup)
                                    {
                                        _lastShownValidationFileVersion = fileVersion;
                                        _pendingValidationReport = null;
                                        _pendingValidationFileVersion = string.Empty;
                                    }
                                }

                                if (showUiPopup && !deferUiPopup)
                                {
                                    ShowMappingValidationUi(report);
                                }
                                return false;
                            }

                            // 1) 명시적 1열 세로 병합만 수집 (다중 열/2~3열/헤더 포함 병합은 지원 안 함 오류 보고)
                            var mergedServerByRow = new Dictionary<int, string>();
                            int maxMergedRow = 1;
                            foreach (var merged in worksheet.MergedRanges)
                            {
                                int c1 = merged.RangeAddress.FirstAddress.ColumnNumber;
                                int c2 = merged.RangeAddress.LastAddress.ColumnNumber;
                                int r1 = merged.RangeAddress.FirstAddress.RowNumber;
                                int r2 = merged.RangeAddress.LastAddress.RowNumber;

                                // 매핑에 관여하지 않는 4열 이후(메모/비고 열 등) 병합은 검사 제외
                                if (c1 > 3) continue;

                                if (c1 == 1 && c2 == 1 && r1 >= 2 && r2 >= r1)
                                {
                                    // 병합 범위 자체도 상한 초과 방어
                                    if (r2 - headerRowNum > MaxServerMappingRows)
                                    {
                                        string capMsg = $"1열 병합 범위({r1}~{r2}행)가 허용 상한({MaxServerMappingRows:N0}행)을 초과합니다.";
                                        report.Errors.Add(capMsg);
                                        LogMessage($"[매핑 상한 차단] {capMsg}", Level.Warning);
                                        continue;
                                    }

                                    string serverVal = worksheet.Cell(r1, 1).GetValue<string>().Trim();
                                    for (int r = r1; r <= r2; r++)
                                    {
                                        mergedServerByRow[r] = serverVal;
                                    }
                                    if (r2 > maxMergedRow) maxMergedRow = r2;
                                }
                                else
                                {
                                    string addr = merged.RangeAddress.ToStringRelative();
                                    string msg = $"[{r1}~{r2}행] 지원하지 않는 병합({addr}): 1열(TargetServer) 세로 병합만 지원합니다.";
                                    report.Errors.Add(msg);
                                    LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                }
                            }

                            // 2) 헤더 판별 (기본 2열 Keywords, 3열 Process — 2열이 Process여도 자동 인식)
                            int lastRowNum = Math.Max(mappingLastRowNum, maxMergedRow);
                            int kwCol = 2;
                            int procCol = 3;
                            string h2 = worksheet.Cell(headerRowNum, 2).GetValue<string>().Trim();
                            string h3 = worksheet.Cell(headerRowNum, 3).GetValue<string>().Trim();
                            bool hasProcessHeader =
                                h2.Equals("Process", StringComparison.OrdinalIgnoreCase) ||
                                h2.Equals("공정", StringComparison.OrdinalIgnoreCase) ||
                                h2.Equals("공정명", StringComparison.OrdinalIgnoreCase) ||
                                h3.Equals("Process", StringComparison.OrdinalIgnoreCase) ||
                                h3.Equals("공정", StringComparison.OrdinalIgnoreCase) ||
                                h3.Equals("공정명", StringComparison.OrdinalIgnoreCase);

                            if (h2.Equals("Process", StringComparison.OrdinalIgnoreCase) ||
                                h2.Equals("공정", StringComparison.OrdinalIgnoreCase) ||
                                h2.Equals("공정명", StringComparison.OrdinalIgnoreCase) ||
                                h3.Equals("Keywords", StringComparison.OrdinalIgnoreCase))
                            {
                                procCol = 2;
                                kwCol = 3;
                            }

                            var pendingEmptyProcessRows = new List<int>();
                            bool anyRowHasProcess = false;

                            // 3) 행 단위 순회 (실제 엑셀 행 번호 기준)
                            for (int rowNum = headerRowNum + 1; rowNum <= lastRowNum; rowNum++)
                            {
                                bool isMergedServerRow = mergedServerByRow.TryGetValue(rowNum, out string mergedSrv);
                                string rawServer = isMergedServerRow
                                    ? mergedSrv
                                    : worksheet.Cell(rowNum, 1).GetValue<string>().Trim();
                                string keywordsToken = worksheet.Cell(rowNum, kwCol).GetValue<string>().Trim();
                                string processName = worksheet.Cell(rowNum, procCol).GetValue<string>().Trim();

                                bool hasServer = !string.IsNullOrEmpty(rawServer);
                                bool hasKw = !string.IsNullOrEmpty(keywordsToken);
                                bool hasProc = !string.IsNullOrEmpty(processName);

                                // 완전히 빈 구분 행(병합 아님)은 무시
                                if (!hasServer && !hasKw && !hasProc && !isMergedServerRow)
                                    continue;

                                // 오류: 병합 아닌데 서버명(1열)이 비어 있음 (위 행 자동 이어받기 금지)
                                if (!hasServer)
                                {
                                    string msg = isMergedServerRow
                                        ? $"[{rowNum}행] 병합된 1열의 서버명이 비어 있습니다."
                                        : $"[{rowNum}행] 서버명(1열)이 비어 있습니다 (병합되지 않은 빈 칸은 자동 이어받지 않습니다).";
                                    report.Errors.Add(msg);
                                    LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                    continue;
                                }

                                // #21: 극단적 셀 길이 방어
                                if (rawServer.Length > MaxCellTextLength || processName.Length > MaxCellTextLength)
                                {
                                    string msg = $"[{rowNum}행] 서버명 또는 공정명이 허용 길이({MaxCellTextLength}자)를 초과하여 건너뛰었습니다.";
                                    report.Errors.Add(msg);
                                    LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                    continue;
                                }

                                // 오류: 서버만 있고 호기·공정 둘 다 비어 있음
                                if (!hasKw && !hasProc)
                                {
                                    string msg = $"[{rowNum}행] '{rawServer}' 행의 호기/키워드와 공정명이 모두 비어 있습니다.";
                                    report.Errors.Add(msg);
                                    LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                    continue;
                                }

                                if (hasProc) anyRowHasProcess = true;

                                // 경고: 호기·공정 한쪽만 비어 있음
                                if (!hasKw && hasProc)
                                {
                                    report.Warnings.Add($"[{rowNum}행] 호기/키워드가 비어 있습니다 (공정명만 입력됨).");
                                }
                                else if (hasKw && !hasProc)
                                {
                                    pendingEmptyProcessRows.Add(rowNum);
                                }

                                // 키워드 파싱 (#21: 행당 키워드 수/길이 상한 적용)
                                var parsedKeywords = new List<string>();
                                if (hasKw)
                                {
                                    bool kwCapWarned = false;
                                    foreach (string kw in keywordsToken.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                                    {
                                        string trimmed = kw.Trim();
                                        if (string.IsNullOrEmpty(trimmed)) continue;
                                        if (trimmed.Length > MaxCellTextLength)
                                        {
                                            report.Errors.Add($"[{rowNum}행] 키워드가 허용 길이({MaxCellTextLength}자)를 초과하여 제외되었습니다.");
                                            continue;
                                        }
                                        if (parsedKeywords.Count >= MaxKeywordsPerRow)
                                        {
                                            if (!kwCapWarned)
                                            {
                                                report.Errors.Add($"[{rowNum}행] 키워드 수가 행당 상한({MaxKeywordsPerRow}개)을 초과하여 초과분은 제외되었습니다.");
                                                kwCapWarned = true;
                                            }
                                            break;
                                        }
                                        parsedKeywords.Add(trimmed);
                                    }
                                }

                                // 완전 동일 행 중복 감지 (자동 정리: 첫 행만 유지)
                                string exactSig = $"{rawServer.ToLowerInvariant()}|{processName.ToLowerInvariant()}|{string.Join(",", parsedKeywords.Select(k => k.ToLowerInvariant()))}";
                                if (exactRowSignatureFirstRow.TryGetValue(exactSig, out int firstExactRow))
                                {
                                    report.DeduplicatedExactRowCount++;
                                    string msg = $"[{rowNum}행] {firstExactRow}행과 완전히 동일한 중복 행입니다 (자동으로 1건만 반영).";
                                    report.Errors.Add(msg);
                                    LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                    continue;
                                }
                                exactRowSignatureFirstRow[exactSig] = rowNum;

                                string normServer = NormalizeSpacing(rawServer);
                                var rowEntry = new ServerMappingRow
                                {
                                    RowNumber = rowNum,
                                    TargetServer = rawServer,
                                    NormalizedTargetServer = normServer,
                                    ProcessName = processName,
                                    SearchableProcessName = processName,
                                    NormalizedSearchableProcessName = hasProc ? NormalizeSpacing(processName) : string.Empty
                                };

                                if (!string.IsNullOrEmpty(normServer) && !newServerCache.ContainsKey(normServer))
                                {
                                    newServerCache[normServer] = rawServer;
                                }

                                // 1) 공정명 등록 및 중복/표기 검사
                                if (hasProc)
                                {
                                    string normProc = rowEntry.NormalizedSearchableProcessName;
                                    if (!termFirstRow.TryGetValue(processName, out var existing))
                                    {
                                        termFirstRow[processName] = Tuple.Create(rawServer, rowNum);
                                        newCache[processName] = rawServer;
                                        if (!string.IsNullOrEmpty(normProc) && !newNormCache.ContainsKey(normProc))
                                        {
                                            newNormCache[normProc] = rawServer;
                                        }
                                    }
                                    else if (!string.Equals(existing.Item1, rawServer, StringComparison.OrdinalIgnoreCase))
                                    {
                                        string msg = $"[{rowNum}행] 공정명 '{processName}'이(가) {existing.Item2}행 [{existing.Item1}]과(와) 다른 서버 [{rawServer}]에 중복 등록됨 (먼저 적힌 행 우선).";
                                        report.Errors.Add(msg);
                                        LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                        // #20: 검색 우선순위(먼저 적힌 행 우선)는 유지하되, 표시용 ProcessName은 비우지 않음
                                        rowEntry.SearchableProcessName = string.Empty;
                                        rowEntry.NormalizedSearchableProcessName = string.Empty;
                                    }
                                    else
                                    {
                                        string msg = $"[{rowNum}행] 같은 서버 [{rawServer}] 내 공정명 '{processName}'이(가) {existing.Item2}행과 중복됩니다.";
                                        report.Errors.Add(msg);
                                        LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                    }

                                    CheckNormalizedSpacing(processName, rowNum, normalizedTermToRaw, report);
                                }

                                // 2) 키워드 등록 및 중복/표기 검사
                                var seenInRow = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                                foreach (string displayKeyword in parsedKeywords)
                                {
                                    if (!seenInRow.Add(displayKeyword))
                                    {
                                        report.Errors.Add($"[{rowNum}행] 같은 행 내 키워드 '{displayKeyword}'이(가) 중복되었습니다.");
                                        continue;
                                    }

                                    // G1: 다른 서버 중복으로 검색에서 제외되더라도 표시·서버명 검색용 원본 키워드는 보존
                                    rowEntry.DisplayKeywords.Add(displayKeyword);

                                    string normKw = NormalizeSpacing(displayKeyword);
                                    if (!termFirstRow.TryGetValue(displayKeyword, out var existing))
                                    {
                                        termFirstRow[displayKeyword] = Tuple.Create(rawServer, rowNum);
                                        newCache[displayKeyword] = rawServer;
                                        if (!string.IsNullOrEmpty(normKw) && !newNormCache.ContainsKey(normKw))
                                        {
                                            newNormCache[normKw] = rawServer;
                                        }
                                        rowEntry.Keywords.Add(displayKeyword);
                                        rowEntry.NormalizedKeywords.Add(normKw);
                                    }
                                    else if (!string.Equals(existing.Item1, rawServer, StringComparison.OrdinalIgnoreCase))
                                    {
                                        string msg = $"[{rowNum}행] 키워드 '{displayKeyword}'이(가) {existing.Item2}행 [{existing.Item1}]과(와) 다른 서버 [{rawServer}]에 중복 등록됨 (먼저 적힌 행 우선).";
                                        report.Errors.Add(msg);
                                        LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                    }
                                    else
                                    {
                                        string msg = $"[{rowNum}행] 같은 서버 [{rawServer}] 내 키워드 '{displayKeyword}'이(가) {existing.Item2}행과 중복됩니다.";
                                        report.Errors.Add(msg);
                                        LogMessage($"[매핑 검증 오류] {msg}", Level.Warning);
                                        rowEntry.Keywords.Add(displayKeyword);
                                        rowEntry.NormalizedKeywords.Add(normKw);
                                    }

                                    CheckNormalizedSpacing(displayKeyword, rowNum, normalizedTermToRaw, report);
                                }

                                // G1: 공정명·키워드가 모두 다른 서버와 중복이어도 표시·서버명 검색(#5)·행 수(#19)에서 누락되지 않도록 행 유지
                                if (!string.IsNullOrEmpty(rowEntry.ProcessName) || rowEntry.DisplayKeywords.Count > 0)
                                {
                                    newRows.Add(rowEntry);
                                }
                            }

                            // 구버전 2열 파일(Process 헤더도 없고 공정명도 전 행 비어있음)에서는 공정명 빈칸 경고를 남발하지 않음
                            if ((hasProcessHeader || anyRowHasProcess) && pendingEmptyProcessRows.Count > 0)
                            {
                                foreach (int r in pendingEmptyProcessRows)
                                {
                                    report.Warnings.Add($"[{r}행] 공정명이 비어 있습니다 (호기/키워드만 입력됨).");
                                }
                            }
                        }
                    }
                }

                report.LoadedRowCount = newRows.Count;

                lock (_mappingCacheLock)
                {
                    _serverMappingCache = newCache;
                    _serverMappingNormalizedCache = newNormCache;
                    _serverMappingServerCache = newServerCache;
                    _serverMappingRows.Clear();
                    _serverMappingRows.AddRange(newRows);
                    _hasLoadedMappingOnce = true;
                    _lastMappingFilePath = filePath;
                    _lastMappingWriteUtc = writeUtc;
                    _lastMappingFileLength = fileLen;
                    LastMappingValidationReport = report;

                    if (showUiPopup && (report.HasErrors || report.HasWarnings))
                    {
                        if (deferUiPopup)
                        {
                            if (!string.Equals(_lastShownValidationFileVersion, fileVersion, StringComparison.OrdinalIgnoreCase))
                            {
                                _pendingValidationReport = report;
                                _pendingValidationFileVersion = fileVersion;
                            }
                        }
                        else
                        {
                            _lastShownValidationFileVersion = fileVersion;
                            _pendingValidationReport = null;
                            _pendingValidationFileVersion = string.Empty;
                        }
                    }
                    else if (!report.HasErrors && !report.HasWarnings)
                    {
                        _pendingValidationReport = null;
                        _pendingValidationFileVersion = string.Empty;
                    }
                }

                LogMessage($"[캐시 로드 완료] 매핑 파일 적재 완료 ({newRows.Count}행, 용어 {newCache.Count}건, 오류 {report.Errors.Count}건, 경고 {report.Warnings.Count}건).", Level.Info);
                foreach (var w in report.Warnings)
                {
                    LogMessage($"[매핑 검증 경고] {w}", Level.Info);
                }

                // 파일 변경 시 1회만 검증 리포트 표시 (입력 중이면 deferUiPopup=true로 미뤘다가 입력 종료 시 표시)
                if (showUiPopup && !deferUiPopup)
                {
                    ShowMappingValidationUi(report);
                }

                return true;
            }
            catch (Exception ex)
            {
                LogException(ex, Level.Error, "서버 매핑 엑셀 파일 캐싱 중 치명적 오류 발생");
                return false;
            }
        }

        private static void CheckNormalizedSpacing(
            string rawTerm,
            int rowNum,
            Dictionary<string, Tuple<string, int>> normalizedTermToRaw,
            Util.ServerMappingValidationReport report)
        {
            string norm = NormalizeSpacing(rawTerm);
            if (string.IsNullOrEmpty(norm)) return;

            if (normalizedTermToRaw.TryGetValue(norm, out var prev))
            {
                if (!string.Equals(prev.Item1, rawTerm, StringComparison.OrdinalIgnoreCase))
                {
                    report.Warnings.Add($"[{rowNum}행] {prev.Item2}행과 공백/표기 차이 확인 필요: '{prev.Item1}' ↔ '{rawTerm}'");
                }
            }
            else
            {
                normalizedTermToRaw[norm] = Tuple.Create(rawTerm, rowNum);
            }
        }

        /// <summary>
        /// 입력된 호기명·키워드·공정명 또는 서버명(#5)을 기반으로 메모리에서 타겟 서버명을 찾아 반환합니다.
        /// #4: 연속 공백·탭·전각 공백 정규화 비교를 지원합니다.
        /// </summary>
        public static string SearchServerByKeyword(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword)) return string.Empty;

            string cleanKeyword = keyword.Trim();
            string normKeyword = NormalizeSpacing(cleanKeyword);
            lock (_mappingCacheLock)
            {
                if (_serverMappingCache.TryGetValue(cleanKeyword, out string targetServer))
                {
                    return targetServer;
                }
                if (!string.IsNullOrEmpty(normKeyword) &&
                    _serverMappingNormalizedCache.TryGetValue(normKeyword, out string normTargetServer))
                {
                    return normTargetServer;
                }
                if (!string.IsNullOrEmpty(normKeyword) &&
                    _serverMappingServerCache.TryGetValue(normKeyword, out string directServer))
                {
                    return directServer;
                }
            }

            return string.Empty; // 검색 결과 없음
        }

        private static int GetNormalizedMatchRank(string normalizedText, string normalizedQuery)
        {
            if (string.IsNullOrEmpty(normalizedText) || string.IsNullOrEmpty(normalizedQuery)) return -1;
            if (string.Equals(normalizedText, normalizedQuery, StringComparison.Ordinal)) return 0;
            if (normalizedText.StartsWith(normalizedQuery, StringComparison.Ordinal)) return 1;
            if (normalizedText.IndexOf(normalizedQuery, StringComparison.Ordinal) >= 0) return 2;
            return -1;
        }

        private static string GetMatchedFieldSortKey(Util.ServerMappingCandidate c)
        {
            switch (c.MatchedField)
            {
                case Util.ServerMappingMatchField.Process:
                    return !string.IsNullOrEmpty(c.ProcessName) ? c.ProcessName : c.DisplayKeyword;
                case Util.ServerMappingMatchField.Keyword:
                    return !string.IsNullOrEmpty(c.DisplayKeyword) ? c.DisplayKeyword : c.ProcessName;
                case Util.ServerMappingMatchField.Server:
                    return c.TargetServer ?? string.Empty;
                default:
                    return !string.IsNullOrEmpty(c.ProcessName) ? c.ProcessName : c.DisplayKeyword;
            }
        }

        /// <summary>
        /// 실시간 드롭다운 필터링: 입력 문자열(공백 정규화)이 공정명·키워드·서버명(#5)에 포함된 매핑 후보를
        /// 매칭 등급 → 결정 필드 자연 정렬 → 나머지 필드 자연 정렬 → 서버명 → 원본 행 번호 순으로 반환합니다.
        /// maxResults &lt;= 0이면 상한 없이 매칭 후보 전체를 반환합니다(F3 추가 요구 3).
        /// </summary>
        public static List<Util.ServerMappingCandidate> FilterServerMappings(string query, int maxResults = 0)
        {
            var result = new List<Util.ServerMappingCandidate>();
            string nq = NormalizeSpacing(query);
            if (string.IsNullOrEmpty(nq)) return result;

            List<ServerMappingRow> snapshot;
            lock (_mappingCacheLock)
            {
                snapshot = new List<ServerMappingRow>(_serverMappingRows);
            }

            var scored = new List<Tuple<int, int, Util.ServerMappingCandidate>>();
            for (int i = 0; i < snapshot.Count; i++)
            {
                var row = snapshot[i];
                int procRank = GetNormalizedMatchRank(row.NormalizedSearchableProcessName, nq);

                int bestKwRank = int.MaxValue;
                string bestKw = null;
                for (int k = 0; k < row.Keywords.Count; k++)
                {
                    int r = GetNormalizedMatchRank(row.NormalizedKeywords[k], nq);
                    if (r >= 0 && r < bestKwRank)
                    {
                        bestKwRank = r;
                        bestKw = row.Keywords[k];
                    }
                }

                int srvRank = GetNormalizedMatchRank(row.NormalizedTargetServer, nq);

                bool procMatched = procRank >= 0;
                bool kwMatched = bestKw != null;
                bool srvMatched = srvRank >= 0;
                if (!procMatched && !kwMatched && !srvMatched) continue;

                string primaryKw = row.Keywords.Count > 0
                    ? row.Keywords[0]
                    : (row.DisplayKeywords.Count > 0 ? row.DisplayKeywords[0] : string.Empty);
                int finalRank;
                string selectedText;
                string displayKw;
                Util.ServerMappingMatchField matchedField;

                int effProcRank = procMatched ? procRank : int.MaxValue;
                int effKwRank = kwMatched ? bestKwRank : int.MaxValue;
                int effSrvRank = srvMatched ? srvRank : int.MaxValue;

                if (effProcRank <= effKwRank && effProcRank <= effSrvRank)
                {
                    finalRank = effProcRank;
                    selectedText = row.SearchableProcessName;
                    displayKw = primaryKw;
                    matchedField = Util.ServerMappingMatchField.Process;
                }
                else if (effKwRank <= effSrvRank)
                {
                    finalRank = effKwRank;
                    selectedText = bestKw;
                    displayKw = bestKw;
                    matchedField = Util.ServerMappingMatchField.Keyword;
                }
                else
                {
                    finalRank = effSrvRank;
                    selectedText = !string.IsNullOrEmpty(row.ProcessName)
                        ? row.ProcessName
                        : (!string.IsNullOrEmpty(primaryKw) ? primaryKw : row.TargetServer);
                    displayKw = primaryKw;
                    matchedField = Util.ServerMappingMatchField.Server;
                }

                scored.Add(Tuple.Create(finalRank, row.RowNumber, new Util.ServerMappingCandidate
                {
                    TargetServer = row.TargetServer,
                    ProcessName = row.ProcessName ?? string.Empty,
                    PrimaryKeyword = primaryKw,
                    DisplayKeyword = displayKw ?? string.Empty,
                    SelectedText = selectedText,
                    MatchedField = matchedField
                }));
            }

            scored.Sort((a, b) =>
            {
                int cmp = a.Item1.CompareTo(b.Item1);
                if (cmp != 0) return cmp;

                cmp = NaturalCompare(GetMatchedFieldSortKey(a.Item3), GetMatchedFieldSortKey(b.Item3));
                if (cmp != 0) return cmp;

                cmp = NaturalCompare(a.Item3.ProcessName, b.Item3.ProcessName);
                if (cmp != 0) return cmp;

                cmp = NaturalCompare(a.Item3.DisplayKeyword, b.Item3.DisplayKeyword);
                if (cmp != 0) return cmp;

                cmp = NaturalCompare(a.Item3.TargetServer, b.Item3.TargetServer);
                if (cmp != 0) return cmp;

                return a.Item2.CompareTo(b.Item2);
            });

            int take = (maxResults > 0) ? Math.Min(maxResults, scored.Count) : scored.Count;
            for (int i = 0; i < take; i++)
            {
                result.Add(scored[i].Item3);
            }
            return result;
        }
    }
}
