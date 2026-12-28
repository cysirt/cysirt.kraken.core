using System.Collections;
using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;

using cysirt.foundation;

namespace cysirt.kraken.core
{
    /// <summary>
    /// Saves all data sets in one SQLite database, each data set in its own transaction: an interrupted collection keeps the
    /// data sets saved before.
    /// </summary>
    internal sealed class CyStorageProviderSqlite : IDisposable
    {
        public const string FileName = CyStorageFileNames.Sqlite;

        // Increased with every change of the mapping or the data types
        public const int SchemaVersion = 1;

        private const string ZipFileExtension = ".zip";

        private readonly string _fileName;
        private readonly bool _compressed;
        private readonly CyStorageSqliteSchema _schema = new(CyJsonContext.Output);
        private readonly Dictionary<Type, CyStorageSqliteDataSet> _dataSets = [];
        private readonly Dictionary<CyStorageSqliteTable, CySqliteStatement> _inserts = [];
        private readonly HashSet<CyStorageSqliteTable> _created = [];

        // The caches of the collection share one object per file
        private readonly Dictionary<object, long> _fileObjects = new(ReferenceEqualityComparer.Instance);
        private readonly List<object> _transactionFileObjects = [];
        private readonly HashSet<object> _pendingFileObjects = new(ReferenceEqualityComparer.Instance);

        private CySqliteDatabase? _database;
        private long _rows;

        private CyStorageProviderSqlite(string fileName, bool compressed, CySqliteDatabase database)
        {
            _fileName = fileName;
            _compressed = compressed;
            _database = database;
        }

        /// <summary>
        /// Creates the database in the output directory, replacing one of a previous collection.
        /// </summary>
        /// <exception cref="CySqliteException">The database cannot be created.</exception>
        public static CyStorageProviderSqlite Create(string directoryName, bool compressed)
        {
            var fileName = Path.Combine(directoryName, FileName);

            File.Delete(fileName);
            File.Delete(fileName + "-journal");

            var provider = new CyStorageProviderSqlite(fileName, compressed, CySqliteDatabase.Create(fileName));

            try
            {
                provider.CreateSchema();
            }
            catch
            {
                provider.Dispose();
                throw;
            }

            CyLog.Information($"Database \"{fileName}\" created (schema version: {SchemaVersion})");

            return provider;
        }

        /// <summary>
        /// Saves a data set in one transaction; nothing of it is saved if it fails.
        /// </summary>
        public void Save(ICyDataContainer container)
        {
            var database = _database ?? throw new ObjectDisposedException(nameof(CyStorageProviderSqlite));
            var timer = Stopwatch.StartNew();

            CyLog.Information($"Saving {container.Name} data to database \"{_fileName}\"");

            var dataSet = GetDataSet(container);

            _rows = 0;
            database.Execute("BEGIN");

            try
            {
                var data = dataSet.GetData(container);

                if (dataSet.Table.Kind == CyStorageSqliteTableKind.DataSet && data is IEnumerable entries)
                {
                    long position = 0;

                    foreach (var entry in entries)
                    {
                        if (entry != null)
                        {
                            InsertRow(dataSet.Table, dataSet.Map, entry, null, position);
                        }

                        position++;
                    }
                }
                else if (data != null)
                {
                    InsertRow(dataSet.Table, dataSet.Map, data, null, null);
                }

                database.Execute("COMMIT");
                _transactionFileObjects.Clear();
            }
            catch
            {
                Rollback();
                throw;
            }

            CyLog.Information($"Saving {container.Name} data to database \"{_fileName}\" completed (duration: \"{timer.ToDuration()}\", rows: {_rows})");
        }

        /// <summary>
        /// Creates the indexes and closes the database; compressed, it is replaced by a zip file.
        /// </summary>
        public void Complete()
        {
            var database = _database ?? throw new ObjectDisposedException(nameof(CyStorageProviderSqlite));
            var timer = Stopwatch.StartNew();

            // For the joins of an analysis: children to their parent, file objects, files by hash
            foreach (var table in _schema.Tables.Where(_created.Contains))
            {
                foreach (var column in table.Columns.Where(column => column.Format is "parent" or "reference" || column.Name == "hashes_sha256"))
                {
                    database.Execute($"CREATE INDEX {CyStorageSqliteTable.Quote($"ix_{table.Name}_{column.Name}")} ON {CyStorageSqliteTable.Quote(table.Name)} ({CyStorageSqliteTable.Quote(column.Name)})");
                }
            }

            Close();

            CyLog.Information($"Database \"{_fileName}\" completed (duration: \"{timer.ToDuration()}\")");

            if (_compressed)
            {
                Compress();
            }
        }

        /// <summary>
        /// Closes and deletes the database, for a cancelled collection.
        /// </summary>
        /// <returns>The number of deleted files.</returns>
        public int Remove()
        {
            Close();

            return (CyStorage.DeleteFile(_fileName) ? 1 : 0) + (CyStorage.DeleteFile(_fileName + "-journal") ? 1 : 0);
        }

        public void Dispose() => Close();

        private void CreateSchema()
        {
            var database = _database!;

            database.Execute("PRAGMA journal_mode = DELETE");
            database.Execute("PRAGMA synchronous = NORMAL");
            database.Execute("PRAGMA cache_size = -65536");

            database.Execute("BEGIN");
            database.Execute("CREATE TABLE \"schema_version\" (\"version\" INTEGER, \"toolVersion\" TEXT)");
            database.Execute("CREATE TABLE \"schema_table\" (\"tableName\" TEXT, \"parentTable\" TEXT, \"kind\" TEXT, \"jsonPath\" TEXT, \"fileObjectKind\" TEXT)");
            database.Execute("CREATE TABLE \"schema_column\" (\"tableName\" TEXT, \"columnName\" TEXT, \"sqlType\" TEXT, \"format\" TEXT, " +
                             "\"referencedTable\" TEXT, \"jsonPath\" TEXT, \"fileObjectKind\" TEXT)");

            using (var version = database.Prepare("INSERT INTO \"schema_version\" VALUES (?1, ?2)"))
            {
                // Like the tool version of meta
                version.Bind(1, SchemaVersion);
                version.Bind(2, Assembly.GetEntryAssembly()?.GetName().Version is { } toolVersion ? $"{toolVersion.Major}.{toolVersion.Minor}.{toolVersion.Build}" : null);
                version.Step();
            }

            var tables = _schema.Tables.ToList();

            CreateTables(tables);
            database.Execute("COMMIT");
            _created.UnionWith(tables);
        }

        // In their own transaction, so they stay if saving the data fails
        private CyStorageSqliteDataSet GetDataSet(ICyDataContainer container)
        {
            var type = container.GetType();

            if (_dataSets.TryGetValue(type, out var dataSet))
            {
                return dataSet;
            }

            var existing = _schema.Tables.Count;

            dataSet = _schema.AddDataSet(container.Name!, type);

            var tables = _schema.Tables.Skip(existing).ToList();

            _database!.Execute("BEGIN");

            try
            {
                CreateTables(tables);
                _database.Execute("COMMIT");
            }
            catch
            {
                Rollback();
                throw;
            }

            _created.UnionWith(tables);
            _dataSets[type] = dataSet;

            return dataSet;
        }

        private void CreateTables(IEnumerable<CyStorageSqliteTable> tables)
        {
            var database = _database!;

            using var tableRow = database.Prepare("INSERT INTO \"schema_table\" VALUES (?1, ?2, ?3, ?4, ?5)");
            using var columnRow = database.Prepare("INSERT INTO \"schema_column\" VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7)");

            foreach (var table in tables)
            {
                database.Execute(table.CreateSql());

                tableRow.Bind(1, table.Name);
                tableRow.Bind(2, table.Parent?.Name);
                tableRow.Bind(3, JsonNamingPolicy.CamelCase.ConvertName(table.Kind.ToString()));
                tableRow.Bind(4, table.JsonPath);
                tableRow.Bind(5, table.FileObjectKind);
                tableRow.Step();
                tableRow.Reset();

                for (var index = 0; index < table.Columns.Count; index++)
                {
                    var column = table.Columns[index];

                    // Per kind of file object, its paths differ (e.g. "file.size" of a module, "size" of a file)
                    var sources = table.RowMaps
                        .SelectMany(map => map.Columns.Where(item => item.Column == index).Select(item => (Path: (string?)item.JsonPath, map.FileObjectKind)))
                        .DefaultIfEmpty(((string?)null, (string?)null));

                    foreach (var (path, fileObjectKind) in sources)
                    {
                        columnRow.Bind(1, table.Name);
                        columnRow.Bind(2, column.Name);
                        columnRow.Bind(3, column.SqlType);
                        columnRow.Bind(4, column.Format);
                        columnRow.Bind(5, column.ReferencedTable);
                        columnRow.Bind(6, path);
                        columnRow.Bind(7, fileObjectKind);
                        columnRow.Step();
                        columnRow.Reset();
                    }
                }
            }
        }

        // The values first: they can insert file objects, also into the same table
        private long InsertRow(CyStorageSqliteTable table, CyStorageSqliteRowMap map, object value, long? parentId, long? position)
        {
            var values = new object?[table.Columns.Count];

            SetStructure(table, values, parentId, position);

            if (table.KindIndex >= 0)
            {
                values[table.KindIndex] = map.FileObjectKind;
            }

            foreach (var column in map.Columns)
            {
                var columnValue = column.Get(value);

                values[column.Column] = columnValue == null ? null : column.Kind switch
                {
                    CyStorageSqliteValueKind.Json => JsonSerializer.Serialize(columnValue, column.JsonType!),
                    CyStorageSqliteValueKind.FileObject => InsertFileObject(columnValue),
                    CyStorageSqliteValueKind.Count => Count(columnValue),
                    _ => columnValue
                };
            }

            var id = Insert(table, values);

            foreach (var child in map.Children)
            {
                if (child.Get(value) is { } children)
                {
                    InsertChildren(child, children, id);
                }
            }

            return id;
        }

        private void InsertChildren(CyStorageSqliteChildMap child, object children, long parentId)
        {
            var table = child.Table;

            switch (table.Kind)
            {
                case CyStorageSqliteTableKind.List:
                {
                    long position = 0;

                    // A missing entry keeps its position, the count of the parent tells the length
                    foreach (var entry in (IEnumerable)children)
                    {
                        if (entry != null)
                        {
                            InsertRow(table, child.Element!, entry, parentId, position);
                        }

                        position++;
                    }

                    break;
                }

                case CyStorageSqliteTableKind.FileObjectList:
                {
                    long position = 0;

                    foreach (var entry in (IEnumerable)children)
                    {
                        var values = new object?[table.Columns.Count];

                        SetStructure(table, values, parentId, position++);
                        values[table.FileObjectIndex] = entry != null ? InsertFileObject(entry) : null;
                        Insert(table, values);
                    }

                    break;
                }

                default:
                {
                    // Dictionaries in the order of the JSON output
                    foreach (DictionaryEntry entry in (IDictionary)children)
                    {
                        var values = new object?[table.Columns.Count];

                        SetStructure(table, values, parentId, null);
                        values[table.KeyIndex] = entry.Key;

                        if (table.Kind == CyStorageSqliteTableKind.FileObjectDictionary)
                        {
                            values[table.FileObjectIndex] = entry.Value != null ? InsertFileObject(entry.Value) : null;
                        }
                        else
                        {
                            values[table.ValueIndex] = entry.Value;
                        }

                        Insert(table, values);
                    }

                    break;
                }
            }
        }

        /// <returns>The id of the file object, once per object.</returns>
        private long? InsertFileObject(object fileObject)
        {
            if (_fileObjects.TryGetValue(fileObject, out var id))
            {
                return id;
            }

            var map = _schema.GetFileObjectMap(fileObject.GetType()) ?? throw new NotSupportedException($"File object of type {fileObject.GetType().Name}");

            // A file object that refers to itself through others
            if (!_pendingFileObjects.Add(fileObject))
            {
                return null;
            }

            try
            {
                id = InsertRow(_schema.FileObjects, map, fileObject, null, null);
            }
            finally
            {
                _pendingFileObjects.Remove(fileObject);
            }

            _fileObjects[fileObject] = id;
            _transactionFileObjects.Add(fileObject);

            return id;
        }

        private static void SetStructure(CyStorageSqliteTable table, object?[] values, long? parentId, long? position)
        {
            if (table.ParentIndex >= 0)
            {
                values[table.ParentIndex] = parentId;
            }

            if (table.PositionIndex >= 0)
            {
                values[table.PositionIndex] = position;
            }
        }

        private long Insert(CyStorageSqliteTable table, object?[] values)
        {
            if (!_inserts.TryGetValue(table, out var statement))
            {
                statement = _database!.Prepare(table.InsertSql());
                _inserts[table] = statement;
            }

            try
            {
                // The id is assigned by SQLite
                for (var index = 1; index < values.Length; index++)
                {
                    Bind(statement, index, values[index]);
                }

                statement.Step();
            }
            finally
            {
                statement.Reset();
            }

            _rows++;

            return _database!.LastInsertRowId;
        }

        private static void Bind(CySqliteStatement statement, int index, object? value)
        {
            switch (value)
            {
                case null:
                    statement.BindNull(index);
                    break;

                // Unpaired surrogates as in the JSON output, SQLite would replace them
                case string text:
                    statement.Bind(index, CyJsonStringConverter.MarkUnpairedSurrogates(text));
                    break;

                case bool flag:
                    statement.Bind(index, flag ? 1 : 0);
                    break;

                // Above 2^63 as its signed equivalent, so joins still match
                case ulong number:
                    statement.Bind(index, unchecked((long)number));
                    break;

                case float or double:
                    statement.Bind(index, Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture));
                    break;

                case Guid guid:
                    statement.Bind(index, guid.ToString("D"));
                    break;

                case byte[] bytes:
                    statement.Bind(index, bytes);
                    break;

                default:
                    statement.Bind(index, Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture));
                    break;
            }
        }

        private static long Count(object value)
        {
            if (value is ICollection collection)
            {
                return collection.Count;
            }

            long count = 0;

            foreach (var _ in (IEnumerable)value)
            {
                count++;
            }

            return count;
        }

        // The file objects of the failed transaction are not in the database
        private void Rollback()
        {
            try
            {
                _database?.Execute("ROLLBACK");
            }
            catch (CySqliteException e)
            {
                CyLog.Warning($"Rollback of database \"{_fileName}\" failed (reason: \"{e.ToMessage()}\")");
            }

            foreach (var fileObject in _transactionFileObjects)
            {
                _fileObjects.Remove(fileObject);
            }

            _transactionFileObjects.Clear();
        }

        private void Close()
        {
            foreach (var statement in _inserts.Values)
            {
                statement.Dispose();
            }

            _inserts.Clear();

            _database?.Dispose();
            _database = null;
        }

        // If zipping fails, the database is kept
        private void Compress()
        {
            var zipFileName = _fileName + ZipFileExtension;
            var timer = Stopwatch.StartNew();

            CyLog.Information($"Compressing database \"{_fileName}\" to zip file \"{zipFileName}\"");

            try
            {
                using (var zipArchive = ZipFile.Open(zipFileName, ZipArchiveMode.Create))
                {
                    zipArchive.CreateEntryFromFile(_fileName, FileName, CompressionLevel.Optimal);
                }

                File.Delete(_fileName);

                CyLog.Information($"Compressing database \"{_fileName}\" to zip file \"{zipFileName}\" completed (duration: \"{timer.ToDuration()}\")");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                CyLog.Warning($"Compressing database \"{_fileName}\" failed, keeping it uncompressed (reason: \"{e.ToMessage()}\")");

                try
                {
                    File.Delete(zipFileName);
                }
                catch (Exception deleteException) when (deleteException is IOException or UnauthorizedAccessException)
                {
                    CyLog.Warning($"Deletion of partial file \"{zipFileName}\" failed (reason: \"{deleteException.ToMessage()}\")");
                }
            }
        }
    }
}
