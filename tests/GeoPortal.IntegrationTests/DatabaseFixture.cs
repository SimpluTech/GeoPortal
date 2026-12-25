using System.Net;
using System.Net.Sockets;
using GeoPortal.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Testcontainers.PostgreSql;

namespace GeoPortal.IntegrationTests;

[CollectionDefinition(Name)]
public sealed class PostgreSqlCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Isolated PostgreSQL";
}

public sealed class DatabaseFixture : IAsyncLifetime
{
    public const string Image = "postgis/postgis:18-3.7@sha256:324d407ed74cdd21902734dcd4ff635c3e448bd349d7f87e1e0f930291fa154a";
    private readonly PostgreSqlContainer _container;

    public string Password { get; } = Guid.NewGuid().ToString("N");

    public DatabaseFixture() : this(stablePort: false) { }

    internal DatabaseFixture(bool stablePort)
    {
        var builder = new PostgreSqlBuilder(Image)
            .WithDatabase("geoportal_test_admin")
            .WithUsername("geoportal_test")
            .WithPassword(Password)
            .WithLabel("org.simplutech.geoportal.test", "postgis");
        if (stablePort)
        {
            // Reserve a test port dynamically, then pin that mapping through stop/start.
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            Assert.NotEqual(5435, port);
            builder = builder.WithPortBinding(port, 5432);
        }
        _container = builder.Build();
    }

    public async Task InitializeAsync()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        try
        {
            await _container.StartAsync(deadline.Token);
            await using var connection = new NpgsqlConnection(ConnectionFor("geoportal_test_admin"));
            await connection.OpenAsync(deadline.Token);
            await using var readiness = new NpgsqlCommand("SELECT 1", connection);
            Assert.Equal(1, await readiness.ExecuteScalarAsync(deadline.Token));
        }
        catch (Exception error)
        {
            await DisposeAsync();
            throw new InvalidOperationException(
                "Required integration tests could not start their isolated PostgreSQL container. Check Docker access and the image pull.",
                error);
        }
    }

    public async Task<string> CreateDatabaseAsync(string? targetMigration = null)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var name = $"geoportal_test_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(ConnectionFor("geoportal_test_admin")))
        {
            await connection.OpenAsync(deadline.Token);
            await using var createDatabase = new NpgsqlCommand($"CREATE DATABASE \"{name}\" TEMPLATE template0", connection);
            await createDatabase.ExecuteNonQueryAsync(deadline.Token);
        }

        var settings = ConnectionFor(name);
        await using var context = new GeoPortalDbContext(new DbContextOptionsBuilder<GeoPortalDbContext>()
            .UseNpgsql(settings, options => options.UseNetTopologySuite()).Options);
        if (targetMigration is null)
            await context.Database.MigrateAsync(deadline.Token);
        else
            await context.Database.MigrateAsync(targetMigration, deadline.Token);

        return settings;
    }

    public async Task<TestApplication> CreateApplicationAsync(IInterceptor? interceptor = null, int maxFileBytes = 128)
    {
        var settings = await CreateDatabaseAsync();
        var application = new TestApplication(settings, interceptor, maxFileBytes);
        try
        {
            await using var scope = application.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<GeoPortalDbContext>();
            var configured = new NpgsqlConnectionStringBuilder(database.Database.GetConnectionString());
            var isolated = new NpgsqlConnectionStringBuilder(settings);
            Assert.Equal((isolated.Host, isolated.Port, isolated.Database, isolated.Username),
                (configured.Host, configured.Port, configured.Database, configured.Username));
            Assert.Equal(maxFileBytes, scope.ServiceProvider.GetRequiredService<GeoPortal.Application.Options.UploadOptions>().MaxFileBytes);
            var storage = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<GeoPortal.Application.Options.StorageOptions>>();
            Assert.Equal(application.StorageRoot, storage.Value.UploadRootPath);
            return application;
        }
        catch
        {
            await application.DisposeAsync();
            throw;
        }
    }

    private string ConnectionFor(string database)
    {
        var connection = new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = database,
            Timeout = 3,
            CommandTimeout = 5,
            // Each case uses a different database and pool on the same disposable server.
            ConnectionIdleLifetime = 5,
            ConnectionPruningInterval = 1
        };
        Assert.NotEqual(5435, connection.Port);
        Assert.StartsWith("geoportal_test_", connection.Database);
        return connection.ConnectionString;
    }

    public async Task PauseAsync()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await _container.PauseAsync(deadline.Token);
    }

    public async Task ResumeAsync()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await _container.UnpauseAsync(deadline.Token);
    }

    public async Task RestartAsync(CancellationToken cancellationToken)
    {
        var port = _container.GetMappedPublicPort(5432);
        await _container.StopAsync(cancellationToken);
        await _container.StartAsync(cancellationToken);
        Assert.Equal(port, _container.GetMappedPublicPort(5432));
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(45));
}

public sealed class TestApplication(string connection, IInterceptor? interceptor, int maxFileBytes = 128) : WebApplicationFactory<Program>
{
    private readonly DirectoryInfo _storage = Directory.CreateTempSubdirectory("geoportal-integration-");
    private readonly IInterceptor? _interceptor = interceptor;

    public string StorageRoot => _storage.FullName;
    public string ConnectionString => connection;

    private Dictionary<string, string?> Settings => new()
    {
        ["ConnectionStrings:DefaultConnection"] = connection,
        ["Storage:UploadRootPath"] = StorageRoot,
        ["Uploads:MaxFileBytes"] = maxFileBytes.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["Uploads:AllowedExtensions:0"] = ".geojson",
        ["Uploads:AllowedExtensions:1"] = ".gpkg",
        ["Uploads:AllowedExtensions:2"] = ".dxf"
    };

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(Settings));
        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(Settings));
        if (_interceptor is not null)
            builder.ConfigureTestServices(services => services.AddDbContext<GeoPortalDbContext>(
                options => options.AddInterceptors(_interceptor)));
    }

    public override async ValueTask DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            _storage.Delete(recursive: true);
        }
    }
}
