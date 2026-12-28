using System.Text.Json.Serialization.Metadata;

namespace cysirt.kraken.core
{
    internal enum CyStorageSqliteTableKind
    {
        /// <summary>Rows are the entries of a data set.</summary>
        DataSet,

        /// <summary>One row: a data set that is one object (e.g. meta).</summary>
        DataSetObject,

        /// <summary>The shared table of the file objects, one row per file.</summary>
        FileObject,

        /// <summary>Rows are the objects of a list in the parent row.</summary>
        List,

        /// <summary>Rows are the file objects of a list in the parent row.</summary>
        FileObjectList,

        /// <summary>Rows are the entries of a dictionary in the parent row.</summary>
        Dictionary,

        /// <summary>Rows are the file objects of a dictionary in the parent row.</summary>
        FileObjectDictionary
    }

    internal enum CyStorageSqliteValueKind
    {
        Value,

        /// <summary>A list of values as JSON text.</summary>
        Json,

        /// <summary>Id of the row in the file object table.</summary>
        FileObject,

        /// <summary>Number of entries of a list or dictionary in a child table, null if it has none.</summary>
        Count
    }

    /// <param name="Format">E.g. "boolean", "unsigned", "json", "count", "reference"; null for plain values.</param>
    internal sealed record CyStorageSqliteColumn(string Name, string SqlType, string? Format, string? ReferencedTable);

    /// <summary>
    /// A column filled from a property, <see cref="JsonPath"/> relative to the object of the row (e.g. "account.name").
    /// </summary>
    internal sealed record CyStorageSqliteColumnMap(int Column, string JsonPath, Func<object, object?> Get, CyStorageSqliteValueKind Kind, JsonTypeInfo? JsonType);

    /// <summary>
    /// A child table filled from a list or dictionary of the row; <see cref="Element"/> maps the objects of a list.
    /// </summary>
    internal sealed record CyStorageSqliteChildMap(CyStorageSqliteTable Table, Func<object, object?> Get, CyStorageSqliteRowMap? Element);

    /// <summary>
    /// How an object of a type fills a row and the child tables.
    /// </summary>
    internal sealed class CyStorageSqliteRowMap(Type type, string? fileObjectKind)
    {
        public Type Type { get; } = type;

        /// <summary>E.g. "module", only in the file object table.</summary>
        public string? FileObjectKind { get; } = fileObjectKind;

        public List<CyStorageSqliteColumnMap> Columns { get; } = [];

        public List<CyStorageSqliteChildMap> Children { get; } = [];
    }

    internal sealed class CyStorageSqliteTable
    {
        public const string IdColumn = "_id";
        public const string ParentColumn = "_parentId";
        public const string PositionColumn = "_position";
        public const string KindColumn = "_kind";
        public const string KeyColumn = "key";
        public const string ValueColumn = "value";
        public const string FileObjectColumn = "fileObject";

        public CyStorageSqliteTable(string name, CyStorageSqliteTableKind kind, CyStorageSqliteTable? parent, string? jsonPath, string? fileObjectKind)
        {
            Name = name;
            Kind = kind;
            Parent = parent;
            JsonPath = jsonPath;
            FileObjectKind = fileObjectKind;

            AddColumn(IdColumn, "INTEGER", "id", null);

            if (parent != null)
            {
                ParentIndex = AddColumn(ParentColumn, "INTEGER", "parent", parent.Name);
            }

            if (kind is CyStorageSqliteTableKind.DataSet or CyStorageSqliteTableKind.List or CyStorageSqliteTableKind.FileObjectList)
            {
                PositionIndex = AddColumn(PositionColumn, "INTEGER", "position", null);
            }
        }

        public string Name { get; }

        public CyStorageSqliteTableKind Kind { get; }

        public CyStorageSqliteTable? Parent { get; }

        /// <summary>Property of the parent row (e.g. "configuration.settings"); the data set name for a data set.</summary>
        public string? JsonPath { get; }

        /// <summary>The kind of file object whose property <see cref="JsonPath"/> is, for children of the file object table.</summary>
        public string? FileObjectKind { get; }

        public List<CyStorageSqliteColumn> Columns { get; } = [];

        /// <summary>One per type, several in the file object table; none in tables of file objects and dictionaries.</summary>
        public List<CyStorageSqliteRowMap> RowMaps { get; } = [];

        // Indexes of the structural columns, -1 if the table has none
        public int ParentIndex { get; } = -1;
        public int PositionIndex { get; } = -1;
        public int KindIndex { get; set; } = -1;
        public int KeyIndex { get; set; } = -1;
        public int ValueIndex { get; set; } = -1;
        public int FileObjectIndex { get; set; } = -1;

        /// <summary>
        /// Adds a column, or returns the existing one of the same name and type (file objects of several kinds).
        /// </summary>
        /// <exception cref="NotSupportedException">A column of the same name has another type.</exception>
        public int AddColumn(string name, string sqlType, string? format, string? referencedTable)
        {
            var column = new CyStorageSqliteColumn(name, sqlType, format, referencedTable);
            var index = Columns.FindIndex(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));

            if (index < 0)
            {
                Columns.Add(column);
                return Columns.Count - 1;
            }

            return Columns[index] == column ? index : throw new NotSupportedException($"Column \"{name}\" of table \"{Name}\" with different types");
        }

        public string CreateSql() =>
            $"CREATE TABLE {Quote(Name)} ({string.Join(", ", Columns.Select((column, index) => index == 0
                ? $"{Quote(column.Name)} INTEGER PRIMARY KEY"
                : $"{Quote(column.Name)} {column.SqlType}" + (column.ReferencedTable != null ? $" REFERENCES {Quote(column.ReferencedTable)}({Quote(IdColumn)})" : "")))})";

        // Without the id, the parameter numbers are the column indexes
        public string InsertSql() =>
            $"INSERT INTO {Quote(Name)} ({string.Join(", ", Columns.Skip(1).Select(column => Quote(column.Name)))}) " +
            $"VALUES ({string.Join(", ", Enumerable.Range(1, Columns.Count - 1).Select(index => $"?{index}"))})";

        public static string Quote(string name) => $"\"{name.Replace("\"", "\"\"")}\"";
    }

    /// <summary>
    /// The tables of the SQLite output, generated from the JSON contracts: the same names and values as in JSON.
    /// </summary>
    /// <remarks>
    /// A nested object becomes columns of its parent row, its path as prefix (e.g. "account_name"); a list of objects or a
    /// dictionary a child table, with a column of its count in the parent row; a list of values a column with JSON text; a
    /// file object a row of the shared file object table, its own file merged into it.
    /// </remarks>
    internal sealed class CyStorageSqliteSchema
    {
        public const string FileObjectTable = "file_object";

        private static readonly Func<object, object?> Self = value => value;

        private readonly CyJsonContext _context;
        private readonly List<CyStorageSqliteTable> _tables = [];
        private readonly Dictionary<Type, CyStorageSqliteRowMap> _fileObjects = [];

        public CyStorageSqliteSchema(CyJsonContext context)
        {
            _context = context;

            // First, the data sets refer to it
            FileObjects = AddTable(FileObjectTable, CyStorageSqliteTableKind.FileObject, null, null, null);
            FileObjects.KindIndex = FileObjects.AddColumn(CyStorageSqliteTable.KindColumn, "TEXT", "kind", null);

            var polymorphism = GetTypeInfo(typeof(ICyDataFileSystemObject)).PolymorphismOptions
                ?? throw new NotSupportedException("File objects without derived types");

            foreach (var derivedType in polymorphism.DerivedTypes.Select(item => item.DerivedType))
            {
                var map = new CyStorageSqliteRowMap(derivedType, GetFileObjectKind(derivedType));

                AddProperties(FileObjects, map, derivedType, "", "", Self, isFileObject: true, []);

                FileObjects.RowMaps.Add(map);
                _fileObjects[derivedType] = map;
            }
        }

        public IReadOnlyList<CyStorageSqliteTable> Tables => _tables;

        public CyStorageSqliteTable FileObjects { get; }

        /// <summary>Null for a type that is not a registered file object.</summary>
        public CyStorageSqliteRowMap? GetFileObjectMap(Type type) => _fileObjects.GetValueOrDefault(type);

        /// <summary>
        /// Adds the tables of a data set; the new tables are the last ones of <see cref="Tables"/>.
        /// </summary>
        /// <exception cref="NotSupportedException">A type cannot be mapped (e.g. recursive).</exception>
        public CyStorageSqliteDataSet AddDataSet(string name, Type containerType)
        {
            var data = GetTypeInfo(containerType).Properties.Single(property => property.Name == "data");
            var dataType = Nullable.GetUnderlyingType(data.PropertyType) ?? data.PropertyType;
            var dataInfo = GetTypeInfo(dataType);
            var tableName = name.Replace('-', '_');

            CyStorageSqliteTable table;
            Type rowType;

            if (dataInfo.Kind == JsonTypeInfoKind.Enumerable && dataInfo.ElementType is { } elementType && !IsValue(elementType) && !IsFileObject(elementType))
            {
                table = AddTable(tableName, CyStorageSqliteTableKind.DataSet, null, name, null);
                rowType = elementType;
            }
            else if (dataInfo.Kind == JsonTypeInfoKind.Object)
            {
                table = AddTable(tableName, CyStorageSqliteTableKind.DataSetObject, null, name, null);
                rowType = dataType;
            }
            else
            {
                throw new NotSupportedException($"Data of data set \"{name}\" is neither an object nor a list of objects");
            }

            var map = new CyStorageSqliteRowMap(rowType, null);

            AddProperties(table, map, rowType, "", "", Self, isFileObject: false, []);
            table.RowMaps.Add(map);

            return new CyStorageSqliteDataSet(table, map, data.Get ?? throw new NotSupportedException("Data without getter"));
        }

        // Nested objects add their columns to the same row, lists and dictionaries child tables
        private void AddProperties(CyStorageSqliteTable table, CyStorageSqliteRowMap map, Type type, string columnPrefix, string pathPrefix,
                                   Func<object, object?> get, bool isFileObject, HashSet<Type> active)
        {
            if (!active.Add(type))
            {
                throw new NotSupportedException($"Recursive type {type.Name}");
            }

            foreach (var property in GetTypeInfo(type).Properties)
            {
                if (property.Get is not { } propertyGet)
                {
                    continue;
                }

                var propertyType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                var column = columnPrefix + property.Name;
                var path = pathPrefix + property.Name;
                var getValue = Compose(get, propertyGet);

                // The own file of a file object (e.g. of a module) is the file object itself
                if (isFileObject && propertyType == typeof(ICyDataFile))
                {
                    AddProperties(table, map, propertyType, columnPrefix, path + ".", getValue, isFileObject: false, active);
                    continue;
                }

                if (IsValue(propertyType))
                {
                    map.Columns.Add(new(table.AddColumn(column, GetSqlType(propertyType), GetFormat(propertyType), null), path, getValue, CyStorageSqliteValueKind.Value, null));
                    continue;
                }

                if (IsFileObject(propertyType))
                {
                    map.Columns.Add(new(table.AddColumn(column, "INTEGER", "reference", FileObjectTable), path, getValue, CyStorageSqliteValueKind.FileObject, null));
                    continue;
                }

                var info = GetTypeInfo(propertyType);
                var fileObjectKind = table.Kind == CyStorageSqliteTableKind.FileObject ? map.FileObjectKind : null;

                switch (info.Kind)
                {
                    case JsonTypeInfoKind.Object:
                        AddProperties(table, map, propertyType, column + "_", path + ".", getValue, isFileObject: false, active);
                        break;

                    case JsonTypeInfoKind.Enumerable when info.ElementType is { } element && IsValue(Nullable.GetUnderlyingType(element) ?? element):
                        map.Columns.Add(new(table.AddColumn(column, "TEXT", "json", null), path, getValue, CyStorageSqliteValueKind.Json, info));
                        break;

                    case JsonTypeInfoKind.Enumerable when info.ElementType is { } element && IsFileObject(element):
                    {
                        AddCount(table, map, column, path, getValue);

                        var child = AddTable($"{table.Name}_{column}", CyStorageSqliteTableKind.FileObjectList, table, path, fileObjectKind);
                        child.FileObjectIndex = child.AddColumn(CyStorageSqliteTable.FileObjectColumn, "INTEGER", "reference", FileObjectTable);
                        map.Children.Add(new(child, getValue, null));
                        break;
                    }

                    case JsonTypeInfoKind.Enumerable when info.ElementType is { } element:
                    {
                        AddCount(table, map, column, path, getValue);

                        var child = AddTable($"{table.Name}_{column}", CyStorageSqliteTableKind.List, table, path, fileObjectKind);
                        var elementMap = new CyStorageSqliteRowMap(element, null);

                        AddProperties(child, elementMap, element, "", "", Self, isFileObject: false, active);
                        child.RowMaps.Add(elementMap);
                        map.Children.Add(new(child, getValue, elementMap));
                        break;
                    }

                    case JsonTypeInfoKind.Dictionary when info.KeyType == typeof(string) && info.ElementType is { } element:
                    {
                        var valueType = Nullable.GetUnderlyingType(element) ?? element;
                        var isFileObjectValue = IsFileObject(valueType);

                        if (!isFileObjectValue && !IsValue(valueType))
                        {
                            throw new NotSupportedException($"Dictionary \"{path}\" of {type.Name} with values of type {valueType.Name}");
                        }

                        AddCount(table, map, column, path, getValue);

                        var child = AddTable($"{table.Name}_{column}",
                            isFileObjectValue ? CyStorageSqliteTableKind.FileObjectDictionary : CyStorageSqliteTableKind.Dictionary, table, path, fileObjectKind);

                        child.KeyIndex = child.AddColumn(CyStorageSqliteTable.KeyColumn, "TEXT", "key", null);

                        if (isFileObjectValue)
                        {
                            child.FileObjectIndex = child.AddColumn(CyStorageSqliteTable.FileObjectColumn, "INTEGER", "reference", FileObjectTable);
                        }
                        else
                        {
                            child.ValueIndex = child.AddColumn(CyStorageSqliteTable.ValueColumn, GetSqlType(valueType), GetFormat(valueType), null);
                        }

                        map.Children.Add(new(child, getValue, null));
                        break;
                    }

                    default:
                        throw new NotSupportedException($"Property \"{path}\" of {type.Name} of type {propertyType.Name}");
                }
            }

            active.Remove(type);
        }

        private static void AddCount(CyStorageSqliteTable table, CyStorageSqliteRowMap map, string column, string path, Func<object, object?> getValue) =>
            map.Columns.Add(new(table.AddColumn(column, "INTEGER", "count", null), path, getValue, CyStorageSqliteValueKind.Count, null));

        private CyStorageSqliteTable AddTable(string name, CyStorageSqliteTableKind kind, CyStorageSqliteTable? parent, string? jsonPath, string? fileObjectKind)
        {
            if (_tables.Any(table => string.Equals(table.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new NotSupportedException($"Table \"{name}\" exists already");
            }

            var table = new CyStorageSqliteTable(name, kind, parent, jsonPath, fileObjectKind);

            _tables.Add(table);

            return table;
        }

        private JsonTypeInfo GetTypeInfo(Type type) => _context.GetTypeInfo(type) ?? throw new NotSupportedException($"No JSON contract of {type.Name}");

        private static Func<object, object?> Compose(Func<object, object?> outer, Func<object, object?> inner) =>
            ReferenceEquals(outer, Self) ? inner : value => outer(value) is { } parent ? inner(parent) : null;

        private static bool IsFileObject(Type type) => typeof(ICyDataFileSystemObject).IsAssignableFrom(type);

        // E.g. "module" of CyDataModule, "shellLink" of CyDataShellLink
        private static string GetFileObjectKind(Type type)
        {
            var name = type.Name.StartsWith("CyData", StringComparison.Ordinal) ? type.Name["CyData".Length..] : type.Name;

            return char.ToLowerInvariant(name[0]) + name[1..];
        }

        private static bool IsValue(Type type) =>
            type == typeof(string) || type == typeof(bool) || type == typeof(Guid) || type == typeof(byte[]) || type.IsEnum ||
            type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(ushort) ||
            type == typeof(int) || type == typeof(uint) || type == typeof(long) || type == typeof(ulong) ||
            type == typeof(float) || type == typeof(double);

        private static string GetSqlType(Type type) =>
            type == typeof(string) || type == typeof(Guid) ? "TEXT" :
            type == typeof(byte[]) ? "BLOB" :
            type == typeof(float) || type == typeof(double) ? "REAL" :
            "INTEGER";

        // Values that SQLite stores in another type than JSON
        private static string? GetFormat(Type type) =>
            type == typeof(bool) ? "boolean" :
            type == typeof(ulong) ? "unsigned" :
            null;
    }

    /// <param name="GetData">The data of the container: the list of entries or the object.</param>
    internal sealed record CyStorageSqliteDataSet(CyStorageSqliteTable Table, CyStorageSqliteRowMap Map, Func<object, object?> GetData);
}
