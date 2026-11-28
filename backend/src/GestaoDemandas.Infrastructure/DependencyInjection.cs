using GestaoDemandas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GestaoDemandas.Infrastructure;

public static class DependencyInjection
{
    public const string ChaveConnectionString = "Default";

    public static IServiceCollection AdicionarInfraestrutura(this IServiceCollection services)
    {
        // A connection string é lida ao criar o DbContext (e não no registro), para respeitar
        // a configuração final do host, inclusive a dos testes de integração.
        services.AddDbContext<AppDbContext>((provider, options) =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString(ChaveConnectionString);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    $"ConnectionStrings:{ChaveConnectionString} não configurada (use dotnet user-secrets em dev ou variável de ambiente).");
            }

            options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
        });

        services.AddHealthChecks().AddDbContextCheck<AppDbContext>("banco");
        return services;
    }

    /// <summary>Aplica as migrations pendentes. Usado na inicialização quando Database:MigrarNaInicializacao = true.</summary>
    public static async Task MigrarBancoAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
    }
}
