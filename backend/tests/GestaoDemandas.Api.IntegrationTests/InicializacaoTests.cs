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

    [Fact]
    public async Task ComSpaEmWwwrootServeJsCssComMimeCorretoEFallbackSomenteForaDeApi()
    {
        var webRoot = Path.Combine(Path.GetTempPath(), $"gd-spa-{Guid.NewGuid():N}");
        Directory.CreateDirectory(webRoot);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(webRoot, "index.html"), "<!doctype html><app-root></app-root>");
            await File.WriteAllTextAsync(Path.Combine(webRoot, "main-TEST.js"), "console.log('ok');");
            await File.WriteAllTextAsync(Path.Combine(webRoot, "styles-TEST.css"), "body { color: black; }");

            await using var factory = new ApiFactory(banco).WithWebHostBuilder(b => b.UseWebRoot(webRoot));
            using var client = factory.CreateClient();

            using var js = await client.GetAsync(new Uri("/main-TEST.js", UriKind.Relative));
            js.StatusCode.ShouldBe(HttpStatusCode.OK);
            js.Content.Headers.ContentType!.MediaType.ShouldBeOneOf("text/javascript", "application/javascript");

            using var css = await client.GetAsync(new Uri("/styles-TEST.css", UriKind.Relative));
            css.StatusCode.ShouldBe(HttpStatusCode.OK);
            css.Content.Headers.ContentType!.MediaType.ShouldBe("text/css");

            using var rotaSpa = await client.GetAsync(new Uri("/dashboard", UriKind.Relative));
            rotaSpa.StatusCode.ShouldBe(HttpStatusCode.OK);
            rotaSpa.Content.Headers.ContentType!.MediaType.ShouldBe("text/html");
            (await rotaSpa.Content.ReadAsStringAsync()).ShouldContain("<app-root>");

            using var rotaApi = await client.GetAsync(new Uri("/api/nao-existe", UriKind.Relative));
            rotaApi.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
        finally
        {
            Directory.Delete(webRoot, recursive: true);
        }
    }
}
