using GateHelper.LogValidator.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GateHelper.LogValidator.Core
{
    public class LogParser
    {
        private static readonly Regex _timeRegex = new Regex(
            @"\d{4}[-/]\d{2}[-/]\d{2}\s\d{2}:\d{2}:\d{2}(?:[.,]\d{3})?",
            RegexOptions.Compiled
        );

        private static readonly string[] _timeFormats = new[]
        {
            "yyyy-MM-dd HH:mm:ss.fff",
            "yyyy/MM/dd HH:mm:ss.fff",
            "yyyy-MM-dd HH:mm:ss,fff",
            "yyyy/MM/dd HH:mm:ss,fff",
            "yyyy-MM-dd HH:mm:ss",
            "yyyy/MM/dd HH:mm:ss"
        };

        public Task<List<RawLogModel>> ParseLogFileAsync(string filePath, string logType, string sourceFileName)
        {
            return Task.Run(() => ParseLogFile(filePath, logType, sourceFileName));
        }

        public List<RawLogModel> ParseLogFile(string filePath, string logType, string sourceFileName)
        {
            var list = new List<RawLogModel>();
            if (!File.Exists(filePath)) return list;

            Encoding encoding = DetectEncoding(filePath);
            int physicalLineNo = 0;
            DateTime lastParsedTime = DateTime.MinValue;

            // FileShare.ReadWrite: 설비/프로세스가 현재 기록 중인 로그 파일도 잠금 충돌 없이 읽기
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(fs, encoding, detectEncodingFromByteOrderMarks: true))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    // [Muse LV5] 빈 줄 포함 물리 줄 번호를 먼저 증가시켜 보고 줄 번호와 실제 파일 줄 번호 1:1 일치
                    physicalLineNo++;
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    var model = ParseLine(line, physicalLineNo, logType, lastParsedTime, sourceFileName);

                    if (model.LogTime != lastParsedTime)
                        lastParsedTime = model.LogTime;

                    list.Add(model);
                }
            }

            return list;
        }

        private RawLogModel ParseLine(string line, int lineNo, string logType, DateTime fallbackTime, string sourceFileName)
        {
            var model = new RawLogModel(lineNo, line, logType, sourceFileName)
            {
                LogTime = fallbackTime
            };

            Match match = _timeRegex.Match(line);
            if (match.Success &&
                DateTime.TryParseExact(
                    match.Value,
                    _timeFormats,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime parsed))
            {
                model.LogTime = parsed;
            }

            return model;
        }

        private static Encoding DetectEncoding(string filePath)
        {
            byte[] sample = new byte[65536];
            int bytesRead;
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                bytesRead = fs.Read(sample, 0, sample.Length);
            }

            if (bytesRead >= 2 && sample[0] == 0xFF && sample[1] == 0xFE) return Encoding.Unicode;
            if (bytesRead >= 2 && sample[0] == 0xFE && sample[1] == 0xFF) return Encoding.BigEndianUnicode;
            if (bytesRead >= 3 && sample[0] == 0xEF && sample[1] == 0xBB && sample[2] == 0xBF) return Encoding.UTF8;

            // BOM이 없는 경우 엄격한 UTF-8 디코딩 검증 → 실패 시 CP949(EUC-KR) 폴백
            if (bytesRead > 0)
            {
                // 샘플 끝부분에서 멀티바이트 UTF-8 문자가 잘렸을 수 있으므로 마지막 불완전 시퀀스(최대 3바이트) 제외
                int checkLen = TrimTrailingIncompleteUtf8(sample, bytesRead);
                if (checkLen > 0)
                {
                    try
                    {
                        var strictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
                        strictUtf8.GetString(sample, 0, checkLen);
                        return Encoding.UTF8;
                    }
                    catch (DecoderFallbackException)
                    {
                        return Encoding.GetEncoding(949);
                    }
                }
            }

            return Encoding.UTF8;
        }

        private static int TrimTrailingIncompleteUtf8(byte[] buffer, int length)
        {
            if (length < buffer.Length) return length;
            int idx = length - 1;
            int back = 0;
            while (idx >= 0 && back < 3 && (buffer[idx] & 0xC0) == 0x80)
            {
                idx--;
                back++;
            }
            if (idx >= 0 && (buffer[idx] & 0x80) != 0)
            {
                byte lead = buffer[idx];
                int expected = (lead & 0xE0) == 0xC0 ? 2 :
                               (lead & 0xF0) == 0xE0 ? 3 :
                               (lead & 0xF8) == 0xF0 ? 4 : 1;
                if (length - idx < expected)
                    return idx;
            }
            return length;
        }
    }
}
