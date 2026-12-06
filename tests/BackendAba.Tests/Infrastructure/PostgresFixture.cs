using BackendAba.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Testcontainers.PostgreSql;

namespace BackendAba.Tests.Infrastructure;

/// <summary>
/// Un PostgreSQL desechable por corrida, compartido por todas las clases de prueba (colección
/// <see cref="PostgresCollection"/>). Migra una sola vez la base plantilla, y cada prueba recibe una copia
/// propia de ella: nunca se toca la base de desarrollo.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private const string TemplateDatabase = "aba_template";

    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async Task InitializeAsync()
    {
        await container.StartAsync();
        Execute($"CREATE DATABASE {TemplateDatabase}");

        var templateConnection = ConnectionStringFor(TemplateDatabase);
        await using (var db = CreateContext(templateConnection))
        {
            await db.Database.MigrateAsync();
        }

        // CREATE DATABASE ... TEMPLATE falla si alguien sigue conectado a la plantilla.
        ClearPool(templateConnection);
    }

    public Task DisposeAsync() => container.DisposeAsync().AsTask();

    /// <summary>Crea una base nueva copiada de la plantilla ya migrada y devuelve su cadena de conexión.</summary>
    public string CreateDatabase()
    {
        var name = $"t_{Guid.NewGuid():N}";
        Execute($"CREATE DATABASE {name} TEMPLATE {TemplateDatabase}");
        return ConnectionStringFor(name);
    }

    public void DropDatabase(string connectionString)
    {
        ClearPool(connectionString);
        var name = new NpgsqlConnectionStringBuilder(connectionString).Database;
        Execute($"DROP DATABASE IF EXISTS {name} WITH (FORCE)");
    }

    public static AppDbContext CreateContext(string connectionString, params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContext.Configure(options, connectionString);
        options.AddInterceptors(interceptors);
        return new AppDbContext(options.Options);
    }

    private string ConnectionStringFor(string database) =>
        new NpgsqlConnectionStringBuilder(container.GetConnectionString()) { Database = database }.ConnectionString;

    private void Execute(string sql)
    {
        using var connection = new NpgsqlConnection(container.GetConnectionString());
        connection.Open();
        using var command = new NpgsqlCommand(sql, connection);
        command.ExecuteNonQuery();
    }

    private static void ClearPool(string connectionString)
    {
        using var connection = new NpgsqlConnection(connectionString);
        NpgsqlConnection.ClearPool(connection);
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "PostgreSQL";
}
