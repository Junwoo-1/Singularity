#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace StarForger.Editor
{
    /// <summary>
    /// 쉼표(,), 큰따옴표(""), 줄바꿈(\r\n, \n)이 포함된 다국어(한글) 필드를 깨짐 없이 읽고 쓸 수 있는
    /// RFC-4180 호환 상태 머신 CSV 파서 및 작성기입니다.
    /// UTF-8(BOM 유무 모두 대응) 읽기 및 헤더 이름 기반 컬럼 매핑을 지원합니다.
    /// </summary>
    public static class CsvParser
    {
        /// <summary>
        /// 파싱된 CSV 테이블 데이터(헤더 인덱스 매핑 + 각 데이터 행의 원본 줄 번호)를 보유합니다.
        /// </summary>
        public sealed class CsvTable
        {
            public readonly List<string> Headers;
            public readonly List<CsvRow> Rows;
            private readonly Dictionary<string, int> _headerIndexMap;

            public CsvTable(List<string> headers, List<CsvRow> rows)
            {
                Headers = headers ?? new List<string>();
                Rows = rows ?? new List<CsvRow>();
                _headerIndexMap = new Dictionary<string, int>(Headers.Count, StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < Headers.Count; i++)
                {
                    string normalized = NormalizeHeader(Headers[i]);
                    if (!string.IsNullOrEmpty(normalized) && !_headerIndexMap.ContainsKey(normalized))
                    {
                        _headerIndexMap.Add(normalized, i);
                    }
                }
            }

            /// <summary>지정된 헤더 컬럼(또는 별칭)이 존재하는지 여부를 반환합니다.</summary>
            public bool HasColumn(string primaryName, params string[] aliases)
            {
                return TryResolveColumnIndex(primaryName, aliases, out _);
            }

            /// <summary>헤더 이름(대소문자 무시, 별칭 지원)으로 행의 값을 안전하게 조회합니다.</summary>
            public string GetValue(CsvRow row, string primaryName, params string[] aliases)
            {
                if (row == null || !TryResolveColumnIndex(primaryName, aliases, out int colIndex))
                {
                    return string.Empty;
                }

                return colIndex >= 0 && colIndex < row.Fields.Count
                    ? row.Fields[colIndex]
                    : string.Empty;
            }

            private bool TryResolveColumnIndex(string primaryName, string[] aliases, out int columnIndex)
            {
                if (!string.IsNullOrEmpty(primaryName)
                    && _headerIndexMap.TryGetValue(NormalizeHeader(primaryName), out columnIndex))
                {
                    return true;
                }

                if (aliases != null)
                {
                    for (int i = 0; i < aliases.Length; i++)
                    {
                        string alias = aliases[i];
                        if (!string.IsNullOrEmpty(alias)
                            && _headerIndexMap.TryGetValue(NormalizeHeader(alias), out columnIndex))
                        {
                            return true;
                        }
                    }
                }

                columnIndex = -1;
                return false;
            }

            private static string NormalizeHeader(string header)
            {
                return string.IsNullOrEmpty(header) ? string.Empty : header.Trim();
            }
        }

        /// <summary>
        /// 원본 파일의 시작 줄 번호(1-based)와 파싱된 필드 목록을 담는 CSV 행 객체입니다.
        /// </summary>
        public sealed class CsvRow
        {
            public readonly int LineNumber;
            public readonly List<string> Fields;

            public CsvRow(int lineNumber, List<string> fields)
            {
                LineNumber = lineNumber;
                Fields = fields;
            }
        }

        /// <summary>
        /// 파일 경로에서 UTF-8(BOM 유무 자동 감지)으로 CSV를 읽어 CsvTable로 파싱합니다.
        /// </summary>
        public static CsvTable ParseFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                throw new FileNotFoundException($"CSV 파일을 찾을 수 없습니다: {filePath}", filePath);
            }

            string content = File.ReadAllText(filePath, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false));
            return Parse(content);
        }

        /// <summary>
        /// 문자열 형태의 CSV 원본을 RFC-4180 상태 머신으로 파싱합니다.
        /// 선행 UTF-8 BOM(\uFEFF), 따옴표 내부 쉼표·줄바꿈·이중 따옴표(""), 빈 줄 및 주석 줄(#)을 안전하게 처리합니다.
        /// </summary>
        public static CsvTable Parse(string rawContent)
        {
            if (string.IsNullOrEmpty(rawContent))
            {
                return new CsvTable(new List<string>(), new List<CsvRow>());
            }

            // UTF-8 BOM 제거
            int startIndex = rawContent.Length > 0 && rawContent[0] == '\uFEFF' ? 1 : 0;

            List<CsvRow> rawRows = new List<CsvRow>(64);
            List<string> currentFields = new List<string>(16);
            StringBuilder fieldBuilder = new StringBuilder(128);

            bool inQuotes = false;
            int currentLine = 1;
            int rowStartLine = 1;
            bool rowHasContent = false;

            for (int i = startIndex; i < rawContent.Length; i++)
            {
                char c = rawContent[i];

                if (inQuotes)
                {
                    if (c == '"')
                    {
                        // RFC-4180: 따옴표 내부의 연속 큰따옴표("")는 리터럴 큰따옴표(") 1개로 디코딩
                        if (i + 1 < rawContent.Length && rawContent[i + 1] == '"')
                        {
                            fieldBuilder.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        if (c == '\r')
                        {
                            fieldBuilder.Append('\n');
                            if (i + 1 < rawContent.Length && rawContent[i + 1] == '\n')
                            {
                                i++;
                            }
                            currentLine++;
                        }
                        else if (c == '\n')
                        {
                            fieldBuilder.Append('\n');
                            currentLine++;
                        }
                        else
                        {
                            fieldBuilder.Append(c);
                        }
                    }

                    continue;
                }

                // 따옴표 외부 상태
                if (c == '"' && fieldBuilder.Length == 0)
                {
                    inQuotes = true;
                    rowHasContent = true;
                }
                else if (c == ',')
                {
                    currentFields.Add(fieldBuilder.ToString());
                    fieldBuilder.Clear();
                    rowHasContent = true;
                }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < rawContent.Length && rawContent[i + 1] == '\n')
                    {
                        i++;
                    }

                    if (rowHasContent || fieldBuilder.Length > 0 || currentFields.Count > 0)
                    {
                        currentFields.Add(fieldBuilder.ToString());
                        fieldBuilder.Clear();

                        if (!IsBlankOrCommentRow(currentFields))
                        {
                            rawRows.Add(new CsvRow(rowStartLine, currentFields));
                            currentFields = new List<string>(16);
                        }
                        else
                        {
                            currentFields.Clear();
                        }
                    }

                    currentLine++;
                    rowStartLine = currentLine;
                    rowHasContent = false;
                }
                else
                {
                    fieldBuilder.Append(c);
                    rowHasContent = true;
                }
            }

            // 파일 끝에 줄바꿈 없이 끝난 마지막 행 처리
            if (rowHasContent || fieldBuilder.Length > 0 || currentFields.Count > 0)
            {
                currentFields.Add(fieldBuilder.ToString());
                if (!IsBlankOrCommentRow(currentFields))
                {
                    rawRows.Add(new CsvRow(rowStartLine, currentFields));
                }
            }

            if (rawRows.Count == 0)
            {
                return new CsvTable(new List<string>(), new List<CsvRow>());
            }

            List<string> headers = rawRows[0].Fields;
            List<CsvRow> dataRows = new List<CsvRow>(Math.Max(0, rawRows.Count - 1));
            for (int r = 1; r < rawRows.Count; r++)
            {
                dataRows.Add(rawRows[r]);
            }

            return new CsvTable(headers, dataRows);
        }

        /// <summary>
        /// RFC-4180 규칙에 따라 쉼표, 따옴표, 줄바꿈이 포함된 셀 문자열을 안전하게 이스케이프합니다.
        /// </summary>
        public static string EscapeField(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            bool needsQuotes = value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0
                || value[0] == ' '
                || value[value.Length - 1] == ' ';

            if (!needsQuotes)
            {
                return value;
            }

            StringBuilder sb = new StringBuilder(value.Length + 8);
            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '"')
                {
                    sb.Append("\"\"");
                }
                else
                {
                    sb.Append(c);
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        /// <summary>
        /// 헤더와 행 목록을 Windows Excel에서 한글이 깨지지 않는 UTF-8(BOM 포함) CSV 파일로 저장합니다.
        /// </summary>
        public static void WriteFileWithUtf8Bom(string filePath, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string>> rows)
        {
            string directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            StringBuilder sb = new StringBuilder(Math.Max(1024, (rows != null ? rows.Count : 0) * 180));
            AppendRow(sb, headers);

            if (rows != null)
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    AppendRow(sb, rows[i]);
                }
            }

            UTF8Encoding utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
            File.WriteAllText(filePath, sb.ToString(), utf8WithBom);
        }

        private static void AppendRow(StringBuilder sb, IReadOnlyList<string> fields)
        {
            if (fields == null)
            {
                return;
            }

            for (int i = 0; i < fields.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(',');
                }

                sb.Append(EscapeField(fields[i]));
            }

            sb.Append("\r\n");
        }

        private static bool IsBlankOrCommentRow(List<string> fields)
        {
            if (fields == null || fields.Count == 0)
            {
                return true;
            }

            bool allEmpty = true;
            for (int i = 0; i < fields.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(fields[i]))
                {
                    allEmpty = false;
                    break;
                }
            }

            if (allEmpty)
            {
                return true;
            }

            string firstTrimmed = fields[0] != null ? fields[0].TrimStart() : string.Empty;
            return firstTrimmed.StartsWith("#", StringComparison.Ordinal);
        }
    }
}
#endif
