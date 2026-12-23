
using Microsoft.Data.Sqlite;

namespace CacheAsidePattern;

internal sealed class SqliteProductRepository : IProductRepository
{
    private readonly string _connectionString;

    private long _readCount;

    public long ReadCount => Interlocked.Read(ref _readCount);

    public SqliteProductRepository(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        string fullPath = Path.GetFullPath(databasePath);

        Directory.CreateDirectory(
            Path.GetDirectoryName(fullPath)!);

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();

        Initialize();
    }

    private void Initialize()
    {
        using var connection = new SqliteConnection(
            _connectionString);

        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = """
            CREATE TABLE IF NOT EXISTS products (
                id TEXT PRIMARY KEY NOT NULL,
                name TEXT NOT NULL,
                price_minor_units INTEGER NOT NULL
                    CHECK (price_minor_units >= 0)
            );
            """;

        command.ExecuteNonQuery();
    }

    public Product? GetById(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        Interlocked.Increment(ref _readCount);

        using var connection = new SqliteConnection(
            _connectionString);

        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT id, name, price_minor_units
            FROM products
            WHERE id = $id;
            """;

        command.Parameters.AddWithValue("$id", id);

        using var reader = command.ExecuteReader();

        if (!reader.Read())
        {
            return null;
        }

        return new Product(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetInt64(2));
    }

    public void Upsert(Product product)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentException.ThrowIfNullOrWhiteSpace(product.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(product.Name);

        ArgumentOutOfRangeException.ThrowIfNegative(
            product.PriceInMinorUnits);

        using var connection = new SqliteConnection(
            _connectionString);

        connection.Open();

        using var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO products (
                id,
                name,
                price_minor_units
            )
            VALUES (
                $id,
                $name,
                $price
            )
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                price_minor_units = excluded.price_minor_units;
            """;

        command.Parameters.AddWithValue("$id", product.Id);
        command.Parameters.AddWithValue("$name", product.Name);
        command.Parameters.AddWithValue(
            "$price", product.PriceInMinorUnits);

        command.ExecuteNonQuery();
    }
}
