using System.Net;
using GestaoDemandas.Api.IntegrationTests.Infra;
using GestaoDemandas.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace GestaoDemandas.Api.IntegrationTests;

[Collection(ColecaoBanco.Nome)]
public sealed class InicializacaoTests(BancoDeTestes banco)
{
    [Fact]
    public async Task ComMigracaoNaInicializacaoAApiSobeEAplicaMigrationsDeFormaIdempotente()
    {
        await using var factory = new ApiFactory(banco).WithWebHostBuilder(b =>
            b.UseSetting("Database:MigrarNaInicializacao", "true"));
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SemConnectionStringOContextoFalhaComMensagemClara()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testes"); // fora de Development: não carrega user-secrets
            b.UseSetting("ConnectionStrings:Default", "");
            b.UseSetting("Database:MigrarNaInicializacao", "false");
            b.UseSetting("Jwt:Emissor", "testes");
            b.UseSetting("Jwt:Audiencia", "testes");
            b.UseSetting("Jwt:ChaveAssinatura", Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
        });
        using var scope = factory.Services.CreateScope();

        var erro = Should.Throw<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<AppDbContext>());

        erro.Message.ShouldContain("ConnectionStrings:Default");
    }
}
