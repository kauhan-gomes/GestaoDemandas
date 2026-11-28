using GestaoDemandas.Infrastructure;
using GestaoDemandas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Respawn;

namespace GestaoDemandas.Api.IntegrationTests.Infra;

/// <summary>
/// Banco PostgreSQL REAL de testes (gestao_demandas_test). Aplica as migrations uma vez
/// e limpa todas as tabelas entre os testes. Sem mocks e sem banco em memória.
/// </summary>
public sealed class BancoDeTestes : IAsyncLifetime
{
    private Respawner? _respawner;

    public BancoDeTestes()
    {
        var configuracao = new ConfigurationBuilder()
            .AddUserSecrets(typeof(Program).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();

        ConnectionString = configuracao.GetConnectionString("Testes") is { Length: > 0 } cs
            ? cs
            : throw new InvalidOperationException(
                "ConnectionStrings:Testes não configurada. Rode backend/scripts/setup-db-local.ps1 " +
                "ou defina a variável de ambiente ConnectionStrings__Testes.");
    }

    public string ConnectionString { get; }

    public AppDbContext NovoContexto() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options);

    public async Task InitializeAsync()
    {
        await using (var db = NovoContexto())
        {
            await db.Database.MigrateAsync();
        }

        await using var conexao = new NpgsqlConnection(ConnectionString);
        await conexao.OpenAsync();
        _respawner = await Respawner.CreateAsync(conexao, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = ["__EFMigrationsHistory"],
        });
    }

    public async Task LimparAsync()
    {
        await using var conexao = new NpgsqlConnection(ConnectionString);
        await conexao.OpenAsync();
        await _respawner!.ResetAsync(conexao);
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

/// <summary>Todos os testes que usam o banco rodam em série, na mesma coleção.</summary>
[CollectionDefinition(Nome)]
public sealed class ColecaoBanco : ICollectionFixture<BancoDeTestes>
{
    public const string Nome = "Banco";
}
