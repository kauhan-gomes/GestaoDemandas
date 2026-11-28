using System.Net;
using GestaoDemandas.Api.IntegrationTests.Infra;
using Shouldly;

namespace GestaoDemandas.Api.IntegrationTests;

[Collection(ColecaoBanco.Nome)]
public sealed class HealthCheckTests(BancoDeTestes banco)
{
    [Fact]
    public async Task GetHealthRetornaHealthyQuandoOBancoResponde()
    {
        await using var factory = new ApiFactory(banco);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("Healthy");
    }
}
