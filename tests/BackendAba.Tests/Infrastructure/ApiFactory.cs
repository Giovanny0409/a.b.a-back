using BackendAba.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace BackendAba.Tests.Infrastructure;

/// <summary>
/// Levanta la API completa (Program.cs) en memoria, con su AppDbContext sobre una base propia copiada de la
/// plantilla de <see cref="PostgresFixture"/>. El arranque aplica las migraciones y la siembra sobre esa
/// base, nunca sobre la de desarrollo.
/// </summary>
public sealed class ApiFactory(PostgresFixture postgres, params IInterceptor[] interceptors) : WebApplicationFactory<Program>
{
    private readonly string connectionString = postgres.CreateDatabase();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();
            services.AddDbContext<AppDbContext>(options =>
            {
                AppDbContext.Configure(options, connectionString);
                options.AddInterceptors(interceptors);
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            postgres.DropDatabase(connectionString);
        }
    }
}

internal static class ServiceCollectionExtensions
{
    public static void RemoveAll<T>(this IServiceCollection services)
    {
        foreach (var descriptor in services.Where(descriptor => descriptor.ServiceType == typeof(T)).ToList())
        {
            services.Remove(descriptor);
        }
    }
}
