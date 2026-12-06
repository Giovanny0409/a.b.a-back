using BackendAba.Data;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BackendAba.Tests.Infrastructure;

/// <summary>
/// Base propia de una prueba, copiada de la plantilla migrada de <see cref="PostgresFixture"/>. Se borra
/// al terminar la prueba.
/// </summary>
public sealed class TestDatabase(PostgresFixture postgres) : IDisposable
{
    private readonly string connectionString = postgres.CreateDatabase();

    public AppDbContext CreateContext(params IInterceptor[] interceptors) =>
        PostgresFixture.CreateContext(connectionString, interceptors);

    public void Dispose() => postgres.DropDatabase(connectionString);
}
