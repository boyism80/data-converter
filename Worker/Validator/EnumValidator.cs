using ExcelTableConverter.Model;
using System.Globalization;

namespace ExcelTableConverter.Worker.Validator
{
    public class EnumValidator : ParallelWorker<SourceEnum, bool>
    {
        private readonly Dictionary<string, Dictionary<string, EnumExpression>> _merge = new Dictionary<string, Dictionary<string, EnumExpression>>();

        public EnumValidator(Context ctx) : base(ctx)
        {

        }

        protected override IEnumerable<SourceEnum> OnReady()
        {
            foreach (var g in Context.Source.Enum.SelectMany(x => x.Value).GroupBy(x => x.Table))
            {
                var table = g.Key;
                var merge = new Dictionary<string, EnumExpression>();
                foreach (var x in g.Select(x => x.Values))
                {
                    foreach (var (k, v) in x)
                        merge.Add(k, v);
                }

                _merge.Add(table, merge);
            }

            foreach (var sources in Context.Source.Enum.Values)
            {
                foreach (var source in sources)
                    yield return source;
            }
        }

        protected override IEnumerable<bool> OnWork(SourceEnum value)
        {
            var members = _merge[value.Table];
            foreach (var (name, expression) in value.Values)
            {
                expression.Validate(value.Table, members, value);
                var number = expression.Evaluate(token => Resolve(value.Table, members, token, value), value.Table, value);
                SheetAnnotation.ValidateEnumValue(value.Type, number, value);
            }

            yield return true;
        }

        private static int Resolve(string enumName, Dictionary<string, EnumExpression> members, string token, IExcelFileTrackable tracker)
        {
            if (members.TryGetValue(token, out var expression))
                return expression.Evaluate(inner => Resolve(enumName, members, inner, tracker), enumName, tracker);

            if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return int.Parse(token.AsSpan(2), NumberStyles.HexNumber);

            return int.Parse(token, CultureInfo.InvariantCulture);
        }

        protected override void OnWorked(SourceEnum input, bool output, int percent)
        {
            Logger.Write("열거형 구문을 검사중입니다.");
            base.OnWorked(input, output, percent);
        }

        protected override IReadOnlyList<bool> OnFinish(IReadOnlyList<bool> output)
        {
            Logger.Complete("열거형 구문을 검사했습니다.");
            return base.OnFinish(output);
        }
    }
}
