using ExcelTableConverter.Configuration;
using NPOI.SS.UserModel;
using NPOI.XSSF.UserModel;
using System.Text.RegularExpressions;

namespace ExcelTableConverter.Model
{
    public enum SheetKind
    {
        Data,
        Enum,
        Const,
    }

    public class SheetAnnotation
    {
        private static readonly Regex _legacy = new(@"^(based|json)\s*:", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex _annotation = new(@"@(?<key>kind|based|json|scope|type)\s*:\s*(?<value>[^,@]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly HashSet<string> _integerTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "byte", "uint8", "uint8_t",
            "sbyte", "int8", "int8_t",
            "short", "int16", "int16_t",
            "ushort", "uint16", "uint16_t",
            "int", "int32", "int32_t",
            "uint", "uint32", "uint32_t",
            "long", "int64", "int64_t",
            "ulong", "uint64", "uint64_t",
        };

        public SheetKind Kind { get; private init; }
        public string Based { get; private init; }
        public string Json { get; private init; }
        public uint Scope { get; private init; }
        public string Type { get; private init; }

        public static SheetAnnotation Parse(Sheet sheet, AppConfiguration config)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (XSSFRow row in sheet.Source)
            {
                var line = ReadCells(row);
                if (line.Count == 0)
                    continue;

                if (TryReadAnnotations(line, sheet, out var parsed) == false)
                    break;

                foreach (var (key, value) in parsed)
                {
                    if (values.ContainsKey(key))
                        throw new LogicException($"{sheet.FullName}에 @{key}가 중복 정의되었습니다.", sheet);

                    values.Add(key, value);
                }
            }

            if (values.ContainsKey("kind") == false)
                throw new LogicException($"{sheet.FullName}에 @kind가 없습니다.", sheet);

            var kind = values["kind"].Trim().ToLowerInvariant() switch
            {
                "data" => SheetKind.Data,
                "enum" => SheetKind.Enum,
                "const" => SheetKind.Const,
                var unknown => throw new LogicException($"{sheet.FullName}의 @kind 값 '{unknown}'은 지원하지 않습니다.", sheet),
            };

            return kind switch
            {
                SheetKind.Data => ParseData(sheet, values),
                SheetKind.Enum => ParseEnum(sheet, values, config),
                _ => ParseConst(sheet, values),
            };
        }

        public static bool IsAnnotationRow(IReadOnlyDictionary<int, ICell> line)
        {
            return TryReadAnnotations(line, null, out _);
        }

        public static void ValidateIntegerType(string type, IExcelFileTrackable tracker)
        {
            var column = ColumnType.Parse(type);
            if (column.Nullable)
                throw new LogicException($"열거형 @type에 nullable 타입({type})은 사용할 수 없습니다.", tracker);

            if (_integerTypes.Contains(column.Naked) == false)
                throw new LogicException($"열거형 @type '{type}'은 정수 타입이 아닙니다.", tracker);
        }

        public static void ValidateEnumValue(string type, int value, IExcelFileTrackable tracker)
        {
            var naked = ColumnType.Parse(type).Naked.ToLowerInvariant();
            switch (naked)
            {
                case "byte" or "uint8" or "uint8_t":
                    if (value < 0 || value > byte.MaxValue)
                        throw new LogicException($"{value}는 {type} 범위를 벗어납니다.", tracker);
                    break;
                case "sbyte" or "int8" or "int8_t":
                    if (value < sbyte.MinValue || value > sbyte.MaxValue)
                        throw new LogicException($"{value}는 {type} 범위를 벗어납니다.", tracker);
                    break;
                case "short" or "int16" or "int16_t":
                    if (value < short.MinValue || value > short.MaxValue)
                        throw new LogicException($"{value}는 {type} 범위를 벗어납니다.", tracker);
                    break;
                case "ushort" or "uint16" or "uint16_t":
                    if (value < 0 || value > ushort.MaxValue)
                        throw new LogicException($"{value}는 {type} 범위를 벗어납니다.", tracker);
                    break;
                case "int" or "int32" or "int32_t":
                    break;
                case "uint" or "uint32" or "uint32_t":
                    if (value < 0)
                        throw new LogicException($"{value}는 {type} 범위를 벗어납니다.", tracker);
                    break;
                case "long" or "int64" or "int64_t":
                    break;
                case "ulong" or "uint64" or "uint64_t":
                    if (value < 0)
                        throw new LogicException($"{value}는 {type} 범위를 벗어납니다.", tracker);
                    break;
                default:
                    throw new LogicException($"열거형 @type '{type}'은 정수 타입이 아닙니다.", tracker);
            }
        }

        private static SheetAnnotation ParseData(Sheet sheet, Dictionary<string, string> values)
        {
            Reject(sheet, values, "scope", "type");
            values.TryGetValue("based", out var based);
            values.TryGetValue("json", out var json);
            return new SheetAnnotation
            {
                Kind = SheetKind.Data,
                Based = based,
                Json = json,
            };
        }

        private static SheetAnnotation ParseEnum(Sheet sheet, Dictionary<string, string> values, AppConfiguration config)
        {
            Reject(sheet, values, "based", "json");
            if (values.ContainsKey("scope") == false)
                throw new LogicException($"{sheet.FullName}에 @scope가 없습니다.", sheet);

            if (values.ContainsKey("type") == false)
                throw new LogicException($"{sheet.FullName}에 @type이 없습니다.", sheet);

            uint scope;
            try
            {
                scope = config.ParseScope(values["scope"]);
            }
            catch (ArgumentException e)
            {
                throw new LogicException($"{sheet.FullName}의 @scope가 올바르지 않습니다. ({e.Message})", sheet);
            }

            var type = values["type"].Trim();
            ValidateIntegerType(type, sheet);
            return new SheetAnnotation
            {
                Kind = SheetKind.Enum,
                Scope = scope,
                Type = type,
            };
        }

        private static SheetAnnotation ParseConst(Sheet sheet, Dictionary<string, string> values)
        {
            Reject(sheet, values, "based", "json", "scope", "type");
            return new SheetAnnotation { Kind = SheetKind.Const };
        }

        private static void Reject(Sheet sheet, Dictionary<string, string> values, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (values.ContainsKey(key))
                    throw new LogicException($"{sheet.FullName}의 @kind에서는 @{key}를 사용할 수 없습니다.", sheet);
            }
        }

        private static bool TryReadAnnotations(IReadOnlyDictionary<int, ICell> line, Sheet sheet, out List<KeyValuePair<string, string>> parsed)
        {
            parsed = null;
            if (line.Count != 1 || line.TryGetValue(0, out var cell) == false)
                return false;

            if (cell.CellType != CellType.String && !(cell.CellType == CellType.Formula && cell.CachedFormulaResultType == CellType.String))
                return false;

            var text = cell.StringCellValue?.Trim();
            if (string.IsNullOrEmpty(text))
                return false;

            if (_legacy.IsMatch(text))
                throw new LogicException($"'{text}'는 더 이상 지원하지 않습니다. @based/@json을 사용하세요.", sheet);

            if (text.Contains('@') == false)
                return false;

            parsed = new List<KeyValuePair<string, string>>();
            var index = 0;
            while (index < text.Length)
            {
                while (index < text.Length && (char.IsWhiteSpace(text[index]) || text[index] == ','))
                    index++;

                if (index >= text.Length)
                    break;

                var match = _annotation.Match(text, index);
                if (match.Success == false || match.Index != index)
                    throw new LogicException($"어노테이션 형식이 올바르지 않습니다. ({text})", sheet);

                parsed.Add(new KeyValuePair<string, string>(match.Groups["key"].Value.ToLowerInvariant(), match.Groups["value"].Value.Trim()));
                index = match.Index + match.Length;
            }

            return parsed.Count > 0;
        }

        private static IReadOnlyDictionary<int, ICell> ReadCells(XSSFRow row)
        {
            if (row == null)
                return new Dictionary<int, ICell>();

            var first = row.GetCell(0, MissingCellPolicy.RETURN_BLANK_AS_NULL);
            if (first != null && first.CellType == CellType.String && first.StringCellValue.StartsWith("#"))
                return new Dictionary<int, ICell>();

            var result = new Dictionary<int, ICell>();
            for (int col = 0; col < row.LastCellNum; col++)
            {
                var cell = row.GetCell(col, MissingCellPolicy.RETURN_BLANK_AS_NULL);
                if (cell == null || cell.CellType == CellType.Blank)
                    continue;

                if (cell.CellType == CellType.String && cell.StringCellValue.StartsWith("#"))
                    continue;

                result.Add(col, cell);
            }

            return result;
        }
    }
}
