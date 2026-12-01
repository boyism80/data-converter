using ExcelTableConverter.Configuration;
using ExcelTableConverter.Model;
using System.Text.RegularExpressions;

namespace ExcelTableConverter.Worker.Validator
{
    public class RelationTypeValidationData
    {
        public IExcelFileTrackable Tracker { get; set; }
        public string Name { get; set; }
        public string Type { get; set; }
        public uint Scope { get; set; }
    }

    public class RelationTypeValidator : ParallelWorker<RelationTypeValidationData, bool>
    {
        private static readonly Regex _geometry = new(@"^(point|size|range|area)(<(?<e>.+)>)?$", RegexOptions.Compiled);

        public RelationTypeValidator(Context ctx) : base(ctx)
        {
        }

        protected override IEnumerable<RelationTypeValidationData> OnReady()
        {
            var queue = new Queue<RelationTypeValidationData>();
            foreach (var sourceConst in Context.Source.Const.SelectMany(x => x.Value))
            {
                queue.Enqueue(new RelationTypeValidationData
                {
                    Tracker = sourceConst,
                    Name = sourceConst.Name,
                    Type = sourceConst.Type,
                    Scope = sourceConst.Scope
                });
            }

            foreach (var sourceData in Context.Source.Data.SelectMany(x => x.Value))
            {
                foreach (var column in sourceData.Columns)
                {
                    queue.Enqueue(new RelationTypeValidationData
                    {
                        Tracker = sourceData,
                        Name = column.Name,
                        Type = column.Type,
                        Scope = column.Scope
                    });
                }
            }

            while (queue.TryDequeue(out var rvd))
            {
                var columnType = ColumnType.Parse(rvd.Type);
                if (columnType.Relation != null)
                {
                    yield return rvd;
                }
                else if (Context.Completed.Enum.ContainsKey(columnType.Naked))
                {
                    yield return rvd;
                }
                else if (DataType.IsArray(rvd.Type, out var e))
                {
                    queue.Enqueue(new RelationTypeValidationData
                    {
                        Tracker = rvd.Tracker,
                        Name = rvd.Name,
                        Type = e,
                        Scope = rvd.Scope,
                    });
                }
                else if (DataType.IsMap(rvd.Type, out var mapKey, out var mapValue))
                {
                    queue.Enqueue(new RelationTypeValidationData
                    {
                        Tracker = rvd.Tracker,
                        Name = rvd.Name,
                        Type = mapKey,
                        Scope = rvd.Scope,
                    });

                    queue.Enqueue(new RelationTypeValidationData
                    {
                        Tracker = rvd.Tracker,
                        Name = rvd.Name,
                        Type = mapValue,
                        Scope = rvd.Scope,
                    });
                }
                else if (_geometry.Match(columnType.Naked) is { Success: true } geometry)
                {
                    var element = geometry.Groups["e"].Success ? geometry.Groups["e"].Value : "uint";
                    queue.Enqueue(new RelationTypeValidationData
                    {
                        Tracker = rvd.Tracker,
                        Name = rvd.Name,
                        Type = element,
                        Scope = rvd.Scope,
                    });
                }
            }
        }

        protected override IEnumerable<bool> OnWork(RelationTypeValidationData value)
        {
            var columnType = ColumnType.Parse(value.Type);
            if (Context.Completed.Enum.TryGetValue(columnType.Naked, out var enumData))
            {
                if (AppConfiguration.ContainsScope(enumData.Scope, value.Scope) == false)
                {
                    throw new LogicException(
                        $"{value.Name}의 스코프({Context.Configuration.FormatScope(value.Scope)})가 열거형 {columnType.Naked}의 스코프({Context.Configuration.FormatScope(enumData.Scope)})에 포함되지 않습니다.",
                        value.Tracker);
                }

                yield return true;
                yield break;
            }

            var tableName = columnType.RelationTable ?? throw new LogicException("알 수 없는 에러", value.Tracker);
            var columnName = columnType.RelationColumn;

            if (Context.Completed.Schema.ContainsKey(tableName) == false)
                throw new LogicException($"{tableName}는 정의되지 않은 테이블입니다.", value.Tracker);

            if (Context.Completed.Schema.KeyTableNames.Contains(tableName) == false)
                throw new LogicException($"{tableName}는 키가 존재하지 않는 테이블입니다.", value.Tracker);

            if (string.IsNullOrEmpty(columnName) == false)
            {
                if (Context.Completed.Schema.ContainsColumn(tableName, columnName) == false)
                    throw new LogicException($"{tableName}에 {columnName} 컬럼이 존재하지 않습니다.", value.Tracker);
            }

            yield return true;
        }

        protected override void OnError(RelationTypeValidationData input, Exception e, IExcelFileTrackable tracker = null)
        {
            base.OnError(input, e, tracker);
        }

        protected override void OnWorked(RelationTypeValidationData input, bool output, int percent)
        {
            var columnType = ColumnType.Parse(input.Type);
            var label = columnType.Relation ?? columnType.Naked;
            Logger.Write($"참조 타입을 검사했습니다. - {label}");
        }

        protected override IReadOnlyList<bool> OnFinish(IReadOnlyList<bool> output)
        {
            Logger.Complete($"참조 타입을 검사했습니다.");
            return base.OnFinish(output);
        }
    }
}
