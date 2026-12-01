# Excel Table Converter

A comprehensive tool that converts Excel files containing game data into strongly-typed code and JSON files for multiple programming languages. The converter supports C++, C#, Node.js, and Go, providing seamless integration between game data design and code implementation.

## Features

- **Multi-language Support**: Generate code for C++, C#, Node.js, and Go
- **Intelligent Caching**: Only processes changed files for optimal performance
- **Data Validation**: Comprehensive validation including schema, keys, enums, and relationships
- **Inheritance Support**: Table inheritance with polymorphic data loading
- **Type Safety**: Strong typing with nullable type support
- **Scope Management**: Separate data into configurable output partitions (default: server|client)
- **Real-time Processing**: Incremental compilation with error tracking

## Installation & Usage

### Basic Usage
```bash
ExcelTableConverter --dir=<path-to-excel-files> 
                    --lang="c++|c#|node|go"
                    --dsl=<path-to-dsl>
```

### Command Line Options

#### Required Options
- `--dir=<path>` or `-d=<path>`: Input directory containing Excel files
- `--lang=<languages>` or `-l=<languages>`: Target languages (pipe-separated)
- `--dsl=<path>`: DSL configuration file path

#### Optional Configuration Options
- `--namespace=<value>` or `--ns=<value>`: Namespace (dot separated, default: unnamed)
- `--const-namespace=<value>`: Const namespace (dot separated, default: const_value)
- `--enum-namespace=<value>`: Enum namespace (dot separated, default: enum_value)
- `--json-path=<value>`: JSON file path (default: json)
- `--diff-path=<value>`: Diff file path (default: diff)
- `--parent-format=<value>`: Parent table format (default: {0}_attribute)
- `--parent-prop=<value>`: Parent property name (default: parent)
- `--dsl-enum=<value>`: DSL enum name (default: DSL)
- `--additional-headers=<value>`: Additional header files (pipe separated, default: none)
- `--scopes=<value>`: Scope partition names (pipe separated, default: server|client)
- `--help` or `-h`: Show help information

### Examples
```bash
# Generate C++ code only
ExcelTableConverter --dir="../data" --lang="c++" --dsl="dsl.json"

# Generate multiple languages
ExcelTableConverter --dir="../data" --lang="c++|c#|go" --dsl="dsl.json"

# Specify custom namespace
ExcelTableConverter --dir="../data" --lang="c++" --dsl="dsl.json" --ns="my.fb.model"

# Use short options
ExcelTableConverter -d "../data" -l "c++" --dsl="dsl.json" --ns="fb.model"

# Custom configuration
ExcelTableConverter --dir="../data" --lang="c++" --dsl="dsl.json" \
  --ns="fb.model" \
  --const-namespace="const_value" \
  --enum-namespace="enum_value" \
  --additional-headers="my.header.h|another.header.h"
```

## Sheet Annotations

Every sheet must declare its kind with `@` annotations in leading single-cell header rows (before the body). Multiple annotations may share one cell, separated by commas.

| kind | Required | Allowed | Forbidden | Body |
|------|----------|---------|-----------|------|
| `data` | `@kind` | `@based`, `@json` | sheet `@scope`, `@type` | column name / type / scope rows, then data |
| `enum` | `@kind`, `@scope`, `@type` | — | `@based`, `@json` | member name \| value |
| `const` | `@kind` | — | `@based`, `@json`, sheet `@scope`, `@type` | name \| scope \| type \| value |

```text
@kind: enum
@scope: server|client
@type: uint8
MALE      0
FEMALE    1
```

```text
@kind: data
@based: object
@json: item
id       name
uint32   string
server|client server|client
```

```text
@kind: const
ANNOUNCE    server    TimeSpan    00:01:00
```

- `@kind` is required. Legacy `based:` / `json:` without `@` are rejected.
- Enum `@type` must be an integer type (`uint8`, `int`, …). Member values are checked against that range.
- Enum `@scope` controls which model partitions receive the enum. Const/data keep per-row or per-column scope.
- A column or const whose type is an enum must have a scope contained in that enum's `@scope`. DSL parameters that use an enum require the enum to cover every configured scope, because DSL types are emitted into every partition.
- File names are not used to classify sheets. The same workbook may mix data, enum and const sheets. Sheets with the same name still merge across files.

## Excel Sheet Structure

### Basic Data Sheet Layout

| Row | A | B | C | ... |
|-----|---|---|---|-----|
| 1 | `@kind: data` | | | |
| 2 | `@based: ParentTableName` (optional) | | | |
| 3 | `@json: output_filename` (optional) | | | |
| 4 | field1 | field2 | field3 | ... |
| 5 | int | string | float | ... |
| 6 | server | server\|client | client | ... |
| 7+ | data | data | data | ... |

If there is no inheritance, omit `@based` / `@json` and put the field-name row right after `@kind: data`.

### Schema
Three values are required for each column: field name, type, and scope.
Supported types:
- byte, uint8, uint8_t
- sbyte, int8, int8_t
- short, int16, int16_t
- ushort, uint16, uint16_t
- bool
- int, int32, int32_t
- uint, uint32, uint32_t
- long, int64, int64_t
- ulong, uint64, uint64_t
- double
- float
- string
- cron (validated 6-field croncpp cron; emitted as string)
- dsl
- TimeSpan
- DateTime
- DateRange
- point<T>
- size<T>
- range<T>
- [T] (array)
- {K:V} (map)

Add `?` after a type to make it nullable.

### Sheet name merging
Sheets with the same name across files merge into one table. For example `items_weapons.xlsx` and `items_armor.xlsx` both with sheet `Item` become a single `Item` structure.

## Supported Data Types

### Primitive Types
- **Integers**: `byte`, `sbyte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`
- **Floating Point**: `float`, `double`
- **Boolean**: `bool`
- **Text**: `string`
- **Cron**: `cron` - 6-field cron expression (second minute hour day-of-month month day-of-week), compatible with croncpp. Validated at cast/validation time; generated model and JSON type is `string`.
- **Special**: `dsl` (Domain Specific Language references)

### Date/Time Types
- `DateTime` - Specific date and time
- `TimeSpan` - Duration or time interval
- `DateRange` - Range between two dates

### Generic Types
- `point<T>` - 2D coordinate (x, y)
- `size<T>` - Dimensions (width, height)  
- `range<T>` - Value range (min, max)

### Collection Types
- `[T]` - Array of type T
- `{K:V}` - Dictionary/Map with key type K and value type V

### Nullable Types
Add `?` after any type to make it nullable:
- `int?` - Nullable integer
- `string?` - Nullable string
- `[int]?` - Nullable array of integers

## Scope Definitions

Scope names are configurable via `--scopes` (default: `server|client`). They are partition labels, not fixed server/client semantics. Combine multiple scopes with `|`:

- **`server`**: Included only in the `server` output partition
- **`client`**: Included only in the `client` output partition
- **`server|client`**: Included in both partitions

Unknown names and the legacy `common` value are rejected.
## Data Processing Pipeline

### 1. File Discovery
- Scans directory for `*.xlsx` files
- Calculates CRC checksums for change detection

### 2. Incremental Processing
- Only processes files that have changed since last run
- Maintains cache for unchanged files
- Tracks error files for reprocessing

### 3. Data Loading & Merging
- Loads Excel workbooks and sheets
- Reads `@kind` annotations and routes each sheet to data, enum or const loading
- **Merges sheets with identical names across multiple files**

### 4. Validation Pipeline
- **Name Validation**: Ensures consistent naming conventions
- **Schema Validation**: Verifies column definitions and types
- **Key Validation**: Checks primary keys and uniqueness
- **Enum Validation**: Validates enumeration references
- **DSL Validation**: Verifies domain-specific language usage
- **Relation Validation**: Checks foreign key relationships
- **Type Validation**: Ensures data conforms to defined types

### 5. Code Generation
- Generates JSON data files for runtime loading
- Creates strongly-typed classes for each target language
- Produces CRC files for data integrity verification

## Inheritance & Polymorphism

### Defining Inheritance
In your Excel sheet, declare inheritance with annotations:
```
@kind: data
@based: BaseItem
@json: items
```

### Global Static Table Access
All generated code uses a global static `Table` class that provides direct access to all data tables. This eliminates the need for dependency injection and allows tables to be accessed from anywhere in your codebase.

### Code Integration Examples

#### C++ Example
In your C++ application, handle polymorphic loading with hooks:

```cpp
using table = fb::model::table;

// From main.cpp - Item inheritance example
table::item.hook.build = [](const Json::Value& json) -> fb::model::item* {
    auto type = fb::model::build<ITEM_TYPE>(json["type"]);
    switch (type)
    {
    case ITEM_TYPE::WEAPON:
        return fb::model::build<fb::model::weapon*>(json);
    case ITEM_TYPE::ARMOR:
        return fb::model::build<fb::model::armor*>(json);
    case ITEM_TYPE::CONSUME:
        return fb::model::build<fb::model::consume*>(json);
    case ITEM_TYPE::HELMET:
        return fb::model::build<fb::model::helmet*>(json);
    case ITEM_TYPE::RING:
        return fb::model::build<fb::model::ring*>(json);
    case ITEM_TYPE::SHIELD:
        return fb::model::build<fb::model::shield*>(json);
    default:
        return fb::model::build<fb::model::item*>(json);
    }
};

// Load all tables
table::foreach([](fb::model::container& container) {
    container.load();
});

// Access data
auto item = table::item[123];
```

#### C# Example
In your C# application, use the static `Table` class:

```csharp
using Fb.Model;

// Set up Item inheritance hook
Table.Item.Hook.Build = token => {
    var type = token["type"].ToObject<ItemType>();
    switch (type)
    {
        case ItemType.Weapon:
            return token.ToObject<Weapon>();
        case ItemType.Armor:
            return token.ToObject<Armor>();
        case ItemType.Consume:
            return token.ToObject<Consume>();
        // ... other types
        default:
            return token.ToObject<Item>();
    }
};

// Load all tables
foreach (var container in Table.Containers)
{
    container.Load();
}

// Access data
var item = Table.Item[123];
```

#### Go Example
In your Go application, use global table variables:

```go
// Set up Item inheritance hook
model.ItemHook = func(item *model.Item, data json.RawMessage) (model.ItemInterface, error) {
    switch item.Type {
    case model.ITEM_TYPE_WEAPON:
        weapon, err := model.NewWeaponBuilder(nil).Build(data)
        return &weapon, err
    case model.ITEM_TYPE_ARMOR:
        armor, err := model.NewArmorBuilder(nil).Build(data)
        return &armor, err
    // ... other types
    default:
        return item, nil
    }
}

// Load all tables
model.LoadAll(func(percentage float64) {
    log.Printf("Loading: %.2f%%", percentage*100)
})

// Access data
item := model.Item[123]
```

#### Node.js Example
In your Node.js application, use the global `Table` object:

```javascript
const model = require('./model');

// Set up Item inheritance hook
model.Table.itemHook = (item, data) => {
    switch (item.type) {
        case model.enum.ITEM_TYPE.WEAPON:
            return model.WeaponBuilder().build(data);
        case model.enum.ITEM_TYPE.ARMOR:
            return model.ArmorBuilder().build(data);
        // ... other types
        default:
            return item;
    }
};

// Load all tables
await model.Table.load('./json');

// Access data
const item = model.Table.item[123];
```

These hooks allow the model loader to instantiate the correct derived class based on the item type field. All tables are accessible globally through the `Table` class/object without requiring dependency injection.

## Configuration

### DSL Configuration (`dsl.json`)
Defines domain-specific language rules and custom type mappings.

### Command Line Configuration
All configuration options are now available via command line arguments. The tool no longer uses a separate `config.json` file. All settings can be specified using the command line options listed above.

## Output Structure

### Generated Files
```
output/
├── json/
│   ├── server/
│   │   ├── items.json
│   │   ├── npcs.json
│   │   └── Crc.txt
│   └── client/
│       ├── items.json
│       ├── npcs.json
│       └── Crc.txt
├── cpp/
│   ├── item.h
│   ├── npc.h
│   └── ...
├── cs/
│   ├── Item.cs
│   ├── Npc.cs
│   └── ...
└── diff/
    └── changes.txt
```

### CRC Integrity Files
Each scope generates a `Crc.txt` file containing checksums of all JSON files for data integrity verification at runtime.

## Error Handling & Debugging

### Error Tracking
- Failed files are tracked and automatically reprocessed on next run
- Detailed error messages with file and sheet context
- Performance metrics saved to `ElapsedTime.txt`

### Common Issues
1. **Missing Parent Table**: Ensure base tables are defined before derived tables
2. **Type Mismatch**: Verify data conforms to declared column types
3. **Invalid References**: Check that enum and foreign key references exist
4. **Scope Conflicts**: Ensure scope definitions are consistent across related tables

## Best Practices

### File Organization
- Group related data logically (e.g., `items_weapons.xlsx`, `items_armor.xlsx`)
- Use consistent naming conventions for sheets across files
- Declare `@kind` on every sheet; enums need `@scope` and `@type`

### Schema Design
- Define base classes for common properties
- Use appropriate scopes to minimize client data size
- Leverage nullable types for optional fields
- Document complex relationships in sheet comments

### Performance Optimization
- The converter uses intelligent caching - only changed files are reprocessed
- Large datasets are processed in parallel where possible
- Use incremental builds during development

## Troubleshooting

### Build Failures
1. Check console output for specific validation errors
2. Review `ElapsedTime.txt` for performance bottlenecks
3. Verify Excel files are not locked by other applications
4. Ensure all referenced parent tables and enums exist

### Data Inconsistencies
1. Verify CRC files match between builds
2. Check that inheritance hierarchies are properly defined
3. Ensure scope definitions are consistent across related data
4. Validate that all required fields are populated

This tool provides a robust foundation for managing game data with strong typing, validation, and multi-language support, enabling efficient development workflows and reliable data integrity.