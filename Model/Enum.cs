using Newtonsoft.Json;

namespace ExcelTableConverter.Model
{
    public class SourceEnum : IExcelFileTrackable
    {
        private string _fileName, _sheetName;

        public string Table { get; set; }
        public Dictionary<string, EnumExpression> Values { get; set; }
        public uint Scope { get; set; }
        public string Type { get; set; }
        public string FileName
        {
            get => Parent?.FileName ?? _fileName;
            set => _fileName = value;
        }
        public string SheetName
        {
            get => Parent?.SheetName ?? _sheetName;
            set => _sheetName = value;
        }
        [JsonIgnore] public Sheet Parent { get; set; }
    }

    public class EnumData
    {
        public string Name { get; set; }
        public uint Scope { get; set; }
        public string Type { get; set; }
        public Dictionary<string, EnumExpression> Values { get; set; }
    }
}
