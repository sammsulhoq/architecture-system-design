using Microsoft.Data.Sqlite;

namespace BloomFilterDemo;

internal sealed class SqliteProductRepository
    : IProductRepository
{
    private readonly string _connectionString;

    private long _readCount;

    public long ReadCount =>
        Interlocked.Read(ref _readCount);

    public SqliteProductRepository(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            databasePath);

        var fullPath = Path.GetFullPath(databasePath);

        Directory.CreateDirectory(
            Path.GetDirectoryName(fullPath)!);

        _connectionString =
            new SqliteConnectionStringBuilder
            {
                DataSource = fullPath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = false
            }.ToString();

        Initialize();
    }

    private void Initialize()
    {
        using var connection =
            new SqliteConnection(_connectionString);

        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = """
            CREATE TABLE IF NOT EXISTS products
            (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL
            );
            """;

        command.ExecuteNonQuery();
    }

    public Product? GetById(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        Interlocked.Increment(ref _readCount);

        using var connection =
            new SqliteConnection(_connectionString);

        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT id, name
            FROM products
            WHERE id = $id;
            """;

        command.Parameters.AddWithValue("$id", id);

        using var reader = command.ExecuteReader();

        return reader.Read()
            ? new Product(
                reader.GetString(0),
                reader.GetString(1))
            : null;
    }

    public void Upsert(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            product.Id);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            product.Name);

        using var connection =
            new SqliteConnection(_connectionString);

        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO products (id, name)
            VALUES ($id, $name)
            ON CONFLICT(id)
            DO UPDATE SET name = excluded.name;
            """;

        command.Parameters.AddWithValue(
            "$id", product.Id);

        command.Parameters.AddWithValue(
            "$name", product.Name);

        command.ExecuteNonQuery();
    }

    public IReadOnlyList<string> GetAllIds()
    {
        var ids = new List<string>();

        using var connection =
            new SqliteConnection(_connectionString);

        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT id FROM products;
            """;

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            ids.Add(reader.GetString(0));
        }

        return ids;
    }
}