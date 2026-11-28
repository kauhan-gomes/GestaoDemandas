using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using GestaoDemandas.Api.IntegrationTests.Infra;
using Shouldly;

namespace GestaoDemandas.Api.IntegrationTests.Regressao;

/// <summary>
/// Regressão de contrato: o documento OpenAPI gerado precisa ser idêntico à "foto" versionada.
/// Mudou rota, campo, tipo ou obrigatoriedade? O teste falha até a mudança ser revisada.
/// Para aprovar uma mudança intencional: defina ATUALIZAR_CONTRATO=1, rode os testes e versione o arquivo.
/// </summary>
[Collection(ColecaoBanco.Nome)]
public sealed class ContratoApiTests(BancoDeTestes banco)
{
    private static readonly JsonSerializerOptions Indentado = new() { WriteIndented = true };

    [Fact]
    public async Task ContratoOpenApiNaoMudouSemRevisao()
    {
        await using var factory = new ApiFactory(banco);
        using var client = factory.CreateClient();

        using var resposta = await client.GetAsync("/openapi/v1.json");
        resposta.EnsureSuccessStatusCode();
        var atual = Normalizar(await resposta.Content.ReadAsStringAsync());

        var caminho = CaminhoDaFoto();
        if (Environment.GetEnvironmentVariable("ATUALIZAR_CONTRATO") == "1" || !File.Exists(caminho))
        {
            var existia = File.Exists(caminho);
            await File.WriteAllTextAsync(caminho, atual);
            existia.ShouldBeTrue($"Foto do contrato criada em {caminho}. Revise e versione o arquivo.");
            return;
        }

        var esperado = Normalizar(await File.ReadAllTextAsync(caminho));
        atual.ShouldBe(esperado,
            "O contrato da API mudou. Se a mudança for intencional, rode com ATUALIZAR_CONTRATO=1 e versione contrato-openapi.v1.json.");
    }

    /// <summary>Remove o que depende do ambiente (servidores) e padroniza a formatação.</summary>
    private static string Normalizar(string json)
    {
        var documento = JsonNode.Parse(json)!.AsObject();
        documento.Remove("servers");
        return documento.ToJsonString(Indentado).ReplaceLineEndings("\n") + "\n";
    }

    private static string CaminhoDaFoto([CallerFilePath] string arquivoFonte = "") =>
        Path.Combine(Path.GetDirectoryName(arquivoFonte)!, "contrato-openapi.v1.json");
}
