using GestaoDemandas.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GestaoDemandas.Api.IntegrationTests.Infra;

/// <summary>Sobe a API real em memória apontando para o banco de testes.</summary>
public sealed class ApiFactory(BancoDeTestes banco) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testes");
        builder.UseSetting($"ConnectionStrings:{DependencyInjection.ChaveConnectionString}", banco.ConnectionString);
        builder.UseSetting("Database:MigrarNaInicializacao", "false");
    }
}
