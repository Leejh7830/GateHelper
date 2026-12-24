using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;

namespace GateHelper.Mgmt.ExcelAnalyzer
{
    public static class Util_ExcelAnalyzer
    {
        // 보안·안정성 입력 상한 (실사용 설비 파라미터 엑셀 대비 여유 있게 설정, zip bomb/초대형 시트 프리징 차단)
        public const long MaxExcelFileBytes = 25L * 1024L * 1024L;          // 25 MB
        public const long MaxUncompressedZipBytes = 150L * 1024L * 1024L;   // 150 MB (압축 해제 총합)
        public const int MaxExcelRowCount = 100_000;                        // 100,000 데이터 행

        private static void ValidateExcelFileAndZipLimits(FileStream stream)
        {
            if (stream.Length > MaxExcelFileBytes)
            {
                double sizeMb = stream.Length / (1024.0 * 1024.0);
                double limitMb = MaxExcelFileBytes / (1024.0 * 1024.0);
                throw new InvalidOperationException(
                    $"엑셀 파일 크기({sizeMb:F1}MB)가 허용 상한({limitMb:F0}MB)을 초과했습니다. 파일을 분할하여 분석해 주세요.");
            }

            // .xlsx(ZIP) 압축 해제 팽창(Zip Bomb) 사전 차단: 실제 압축 해제 없이 헤더 메타데이터만 합산
            try
            {
                stream.Position = 0;
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
                {
                    long totalUncompressed = 0;
                    foreach (var entry in archive.Entries)
                    {
                        totalUncompressed += Math.Max(0L, entry.Length);
                        if (totalUncompressed > MaxUncompressedZipBytes)
                        {
                            double uncompressedMb = totalUncompressed / (1024.0 * 1024.0);
                            double limitMb = MaxUncompressedZipBytes / (1024.0 * 1024.0);
                            throw new InvalidOperationException(
                                $"엑셀 내부 압축 해제 크기({uncompressedMb:F1}MB 이상)가 허용 상한({limitMb:F0}MB)을 초과했습니다. 비정상적으로 큰 파일이거나 압축 폭탄일 수 있어 차단했습니다.");
                        }
                    }
                }
            }
            catch (InvalidDataException)
            {
                // 비정상 ZIP 형식은 이후 ClosedXML의 표준 포맷 예외로 안내
            }
            finally
            {
                stream.Position = 0;
            }
        }

        /// <summary>
        /// 엑셀 파일 내의 모든 시트 이름을 반환합니다.
        /// </summary>
        public static List<string> GetSheetNames(string filePath)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException("엑셀 파일을 찾을 수 없습니다.");

            var sheetNames = new List<string>();
            // 클라우드(OneDrive 등) 또는 엑셀이 켜져 있을 때 발생하는 파일 잠금(Lock) 에러 방지
            using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                ValidateExcelFileAndZipLimits(stream);
                using (var workbook = new XLWorkbook(stream))
                {
                    foreach (var ws in workbook.Worksheets)
                    {
                        sheetNames.Add(ws.Name);
                    }
                }
            }
            return sheetNames;
        }

        /// <summary>
        /// 엑셀 파일의 지정된 시트에서 첫 번째 행(Header)을 읽어 반환합니다.
        /// </summary>
        public static List<string> GetHeaders(string filePath, string sheetName)
        {
            var headers = new List<string>();

            if (!File.Exists(filePath))
                throw new FileNotFoundException("엑셀 파일을 찾을 수 없습니다.");

            try
            {
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    ValidateExcelFileAndZipLimits(stream);
                    using (var workbook = new XLWorkbook(stream))
                    {
                        var worksheet = workbook.Worksheets.FirstOrDefault(w => w.Name == sheetName) ?? workbook.Worksheets.FirstOrDefault();
                        if (worksheet == null)
                            throw new Exception("엑셀 파일에 워크시트가 존재하지 않습니다.");

                        var firstRow = worksheet.FirstRowUsed();
                        if (firstRow == null)
                            throw new Exception("엑셀 파일이 비어있습니다.");

                        foreach (var cell in firstRow.CellsUsed())
                        {
                            headers.Add(cell.GetString().Trim());
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"엑셀 헤더 읽기 실패: {ex.Message}");
            }

            return headers;
        }

        /// <summary>
        /// 지정된 컬럼명들을 기반으로 엑셀 전체 데이터를 비동기(Async) 파싱하여 반환합니다.
        /// </summary>
        public static async Task<List<ExcelRowData>> ParseExcelDataAsync(string filePath, string sheetName, string machineColName, string unitColName, string nameColName, string valueColName, string descColName)
        {
            return await Task.Run(() =>
            {
                var resultList = new List<ExcelRowData>();

                if (!File.Exists(filePath))
                    throw new FileNotFoundException("엑셀 파일을 찾을 수 없습니다.");

                try
                {
                    using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        ValidateExcelFileAndZipLimits(stream);
                        using (var workbook = new XLWorkbook(stream))
                        {
                            var worksheet = workbook.Worksheets.FirstOrDefault(w => w.Name == sheetName) ?? workbook.Worksheets.FirstOrDefault();
                            if (worksheet == null)
                                throw new Exception("엑셀 파일에 워크시트가 존재하지 않습니다.");

                            var firstRow = worksheet.FirstRowUsed();
                            if (firstRow == null)
                                throw new Exception("엑셀 파일이 비어있습니다.");

                            // 0. 행 수 상한 사전 확인 (조용히 잘라내지 않고 실제 행 수·상한을 명시해 차단)
                            int usedRowCount = worksheet.RowsUsed().Count();
                            int dataRowCount = Math.Max(0, usedRowCount - 1);
                            if (dataRowCount > MaxExcelRowCount)
                            {
                                throw new InvalidOperationException(
                                    $"엑셀 데이터 행 수({dataRowCount:N0}행)가 허용 상한({MaxExcelRowCount:N0}행)을 초과했습니다. 시트를 분할하여 분석해 주세요.");
                            }

                            // 1. 헤더 인덱스 찾기 (1-based index)
                            int machineColIdx = -1;
                            int unitColIdx = -1;
                            int nameColIdx = -1;
                            int valueColIdx = -1;
                            int descColIdx = -1;

                            foreach (var cell in firstRow.CellsUsed())
                            {
                                string headerText = cell.GetString().Trim();
                                if (headerText == machineColName) machineColIdx = cell.Address.ColumnNumber;
                                if (!string.IsNullOrEmpty(unitColName) && headerText == unitColName) unitColIdx = cell.Address.ColumnNumber;
                                if (headerText == nameColName) nameColIdx = cell.Address.ColumnNumber;
                                if (headerText == valueColName) valueColIdx = cell.Address.ColumnNumber;
                                if (!string.IsNullOrEmpty(descColName) && headerText == descColName) descColIdx = cell.Address.ColumnNumber;
                            }

                            if (machineColIdx == -1) throw new Exception($"호기명 컬럼 '{machineColName}'을(를) 찾을 수 없습니다.");
                            if (nameColIdx == -1) throw new Exception($"변수명 컬럼 '{nameColName}'을(를) 찾을 수 없습니다.");
                            if (valueColIdx == -1) throw new Exception($"설정값 컬럼 '{valueColName}'을(를) 찾을 수 없습니다.");

                            // 2. 데이터 추출 (두 번째 행부터)
                            var rows = worksheet.RowsUsed().Skip(1);
                            foreach (var row in rows)
                            {
                                string rawName = row.Cell(nameColIdx).GetString().Trim();
                                string rawUnit = unitColIdx != -1 ? row.Cell(unitColIdx).GetString().Trim() : "";
                                string finalName = string.IsNullOrEmpty(rawUnit) ? rawName : $"{rawUnit}_{rawName}";

                                var data = new ExcelRowData
                                {
                                    MachineName = row.Cell(machineColIdx).GetString().Trim(),
                                    VariableName = finalName,
                                    Value = row.Cell(valueColIdx).GetString().Trim(),
                                    Description = descColIdx != -1 ? row.Cell(descColIdx).GetString().Trim() : "",
                                    RowIndex = row.RowNumber()
                                };

                                if (!string.IsNullOrEmpty(data.MachineName) && !string.IsNullOrEmpty(data.VariableName))
                                {
                                    resultList.Add(data);
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    throw new Exception($"엑셀 파싱 실패: {ex.Message}");
                }

                return resultList;
            });
        }

        /// <summary>
        /// 추출된 엑셀 데이터와 규칙(시나리오) 목록을 대조하여 무결성을 검증합니다.
        /// </summary>
        public static List<ValidationError> ValidateRules(List<ExcelRowData> excelData, List<RuleProfile> profiles)
        {
            var errors = new List<ValidationError>();

            // 1. 호기명 기준으로 데이터 그룹핑
            var machineDataGroups = excelData.GroupBy(x => x.MachineName).ToDictionary(g => g.Key, g => g.ToList());

            // 2. 각 시나리오(프로필)별로 검사 수행
            foreach (var profile in profiles)
            {
                // 이 프로필에 속한 호기들만 추출
                var mappedMachinesInExcel = profile.MappedMachines.Where(m => machineDataGroups.ContainsKey(m)).ToList();
                if (mappedMachinesInExcel.Count == 0) continue; // 이 규칙에 해당하는 호기가 엑셀에 없으면 패스

                // --- A. 공통값(Common) 검사 ---
                // 규칙에 지정된 공통 변수가 모든 맵핑된 호기에서 똑같은 값을 가지는지 확인
                foreach (var commonVar in profile.CommonVariables)
                {
                    // 기준값 설정 (첫 번째 호기의 값을 기준으로 삼음)
                    string baselineValue = null;
                    string baselineMachine = null;

                    foreach (var machine in mappedMachinesInExcel)
                    {
                        var row = machineDataGroups[machine].FirstOrDefault(x => x.VariableName == commonVar);
                        if (row == null || string.IsNullOrWhiteSpace(row.Value)) 
                        {
                            errors.Add(new ValidationError
                            {
                                MachineName = machine,
                                RuleName = profile.RuleName,
                                VariableName = commonVar,
                                ErrorType = "Missing",
                                ExpectedValue = "공통값 존재해야 함",
                                ActualValue = "누락",
                                Description = "공통값 규칙 위반: 해당 호기에 변수 또는 설정값이 누락되었습니다."
                            });
                            continue;
                        }

                        if (baselineValue == null)
                        {
                            baselineValue = row.Value;
                            baselineMachine = machine;
                            
                            errors.Add(new ValidationError
                            {
                                MachineName = machine,
                                RuleName = profile.RuleName,
                                VariableName = commonVar,
                                ErrorType = "PASS",
                                ExpectedValue = "공통값 일치",
                                ActualValue = row.Value,
                                Description = "정상 (기준값)"
                            });
                        }
                        else
                        {
                            if (row.Value != baselineValue)
                            {
                                errors.Add(new ValidationError
                                {
                                    MachineName = machine,
                                    RuleName = profile.RuleName,
                                    VariableName = commonVar,
                                    ErrorType = "CommonViolation",
                                    ExpectedValue = $"{baselineValue} ({baselineMachine} 기준)",
                                    ActualValue = row.Value,
                                    Description = "공통값 규칙 위반: 다른 호기들과 설정값이 다릅니다."
                                });
                            }
                            else
                            {
                                errors.Add(new ValidationError
                                {
                                    MachineName = machine,
                                    RuleName = profile.RuleName,
                                    VariableName = commonVar,
                                    ErrorType = "PASS",
                                    ExpectedValue = $"{baselineValue} ({baselineMachine} 기준)",
                                    ActualValue = row.Value,
                                    Description = "정상"
                                });
                            }
                        }
                    }
                }

                // --- B. 고유값(Unique) 검사 ---
                // 규칙에 지정된 고유 변수가 호기들끼리 중복되지 않는지 확인
                foreach (var uniqueVar in profile.UniqueVariables)
                {
                    var valueToMachineMap = new Dictionary<string, string>(); // Value -> MachineName

                    foreach (var machine in mappedMachinesInExcel)
                    {
                        var row = machineDataGroups[machine].FirstOrDefault(x => x.VariableName == uniqueVar);
                        if (row == null || string.IsNullOrWhiteSpace(row.Value)) 
                        {
                            errors.Add(new ValidationError
                            {
                                MachineName = machine,
                                RuleName = profile.RuleName,
                                VariableName = uniqueVar,
                                ErrorType = "Missing",
                                ExpectedValue = "고유값 존재해야 함",
                                ActualValue = "누락",
                                Description = "고유값 규칙 위반: 해당 호기에 변수 또는 설정값이 누락되었습니다."
                            });
                            continue;
                        }

                        if (valueToMachineMap.ContainsKey(row.Value))
                        {
                            string conflictedMachine = valueToMachineMap[row.Value];
                            errors.Add(new ValidationError
                            {
                                MachineName = machine,
                                RuleName = profile.RuleName,
                                VariableName = uniqueVar,
                                ErrorType = "UniqueViolation",
                                ExpectedValue = "고유값 (중복 불가)",
                                ActualValue = row.Value,
                                Description = $"고유값 충돌 위반: {conflictedMachine} 호기와 값이 중복됩니다."
                            });
                        }
                        else
                        {
                            valueToMachineMap[row.Value] = machine;
                            errors.Add(new ValidationError
                            {
                                MachineName = machine,
                                RuleName = profile.RuleName,
                                VariableName = uniqueVar,
                                ErrorType = "PASS",
                                ExpectedValue = "고유값 (중복 없음)",
                                ActualValue = row.Value,
                                Description = "정상"
                            });
                        }
                    }
                }
            }

            return errors;
        }
    }
}
