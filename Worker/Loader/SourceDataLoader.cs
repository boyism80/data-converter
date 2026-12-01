using ExcelTableConverter.Model;
using NPOI.SS.UserModel;
using NPOI.XSSF.UserModel;
using System.Collections;

namespace ExcelTableConverter.Worker.Loader
{
    public class SourceDataLoader : ParallelSheetLoader<SourceSheetData>
    {
        public SourceDataLoader(Context ctx, IReadOnlyList<Sheet> sheets) : base(ctx, sheets)
        {
        }

        private IReadOnlyDictionary<int, ICell> ReadLineUntilValid(IEnumerator enumerator, out int row, Func<IReadOnlyDictionary<int, ICell>, bool> predicate = null)
        {
            while (true)
            {
                if (enumerator.MoveNext() == false)
                {
                    row = 0;
                    return null;
                }

                var sheetRow = enumerator.Current as XSSFRow;
                var line = ReadLine(sheetRow);
                if (SheetAnnotation.IsAnnotationRow(line))
                    continue;

                if (line.Count > 0)
                {
                    if (predicate == null || predicate.Invoke(line))
                    {
                        row = sheetRow.RowNum;
                        return line;
                    }
                }
            }
        }

        protected override IEnumerable<SourceSheetData> OnWork(Sheet sheet)
        {
            var annotation = sheet.Annotation ?? throw new LogicException($"{sheet.FullName}에 어노테이션이 없습니다.", sheet);
            var enumerator = sheet.Source.GetRowEnumerator();
            var names = ReadLineUntilValid(enumerator, out _);
            var types = ReadLineUntilValid(enumerator, out _);
            var scopes = ReadLineUntilValid(enumerator, out _);
            var columns = new Dictionary<int, SourceDataColumns>();

            foreach (var col in names.Keys)
            {
                columns.Add(col, new SourceDataColumns
                {
                    Name = names[col].StringCellValue,
                    Type = types[col].StringCellValue,
                    Scope = Context.Configuration.ParseScope(scopes[col].StringCellValue),
                    Bold = names[col].CellStyle.GetFont(sheet.Parent.Source).IsBold,
                });
            }

            while (true)
            {
                var line = ReadLineUntilValid(enumerator, out var row);
                if (line == null)
                    break;

                foreach (var col in line.Keys)
                {
                    if (columns.TryGetValue(col, out var column) == false)
                        continue;

                    var value = GetValue(line[col], column.Type);
                    if (value == null)
                        continue;

                    column.RowValuePairs.Add(row, value);
                }
            }

            yield return new SourceSheetData
            {
                Parent = sheet,
                Columns = new SourceColumns(columns.Values),
                Based = annotation.Based,
                Json = annotation.Json ?? sheet.Name,
            };
        }

        protected override void OnWorked(Sheet input, SourceSheetData output, int percent)
        {
            if (Context.Source.Data.TryGetValue(input.Parent.FileName, out var datas) == false)
            {
                datas = new List<SourceSheetData>();
                Context.Source.Data.Add(input.Parent.FileName, datas);
            }
            datas.Add(output);
            Logger.Write($"데이터 테이블을 읽었습니다. - {input.SheetName}");
        }

        protected override IReadOnlyList<SourceSheetData> OnFinish(IReadOnlyList<SourceSheetData> output)
        {
            Logger.Complete("데이터 테이블을 읽었습니다.");
            return base.OnFinish(output);
        }
    }
}
