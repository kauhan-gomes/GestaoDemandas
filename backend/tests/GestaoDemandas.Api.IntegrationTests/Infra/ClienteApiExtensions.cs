using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shouldly;

namespace GestaoDemandas.Api.IntegrationTests.Infra;

public sealed record UsuarioResposta(Guid Id, string Nome, string Email, string Papel, Guid? FilialId, bool Ativo, bool DeveTrocarSenha);

public sealed record SessaoResposta(string TokenAcesso, DateTimeOffset TokenAcessoExpiraEm, UsuarioResposta Usuario);

/// <summary>Atalhos HTTP para os testes (chamadas reais à API em memória).</summary>
public static class ClienteApiExtensions
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static Task<HttpResponseMessage> EntrarAsync(this HttpClient client, string email, string senha) =>
        client.PostAsJsonAsync("/api/auth/entrar", new { email, senha }, Json);

    public static async Task<SessaoResposta> EntrarComSucessoAsync(this HttpClient client, string email, string senha)
    {
        using var resposta = await client.EntrarAsync(email, senha);
        resposta.StatusCode.ShouldBe(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<SessaoResposta>(Json))!;
    }

    public static async Task<SessaoResposta> TrocarSenhaComSucessoAsync(this HttpClient client, string token, string atual, string nova)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/trocar-senha")
        {
            Content = JsonContent.Create(new { senhaAtual = atual, novaSenha = nova }, options: Json),
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resposta = await client.SendAsync(req);
        resposta.StatusCode.ShouldBe(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<SessaoResposta>(Json))!;
    }

    /// <summary>Primeiro acesso completo: entra com a senha provisória e define a senha definitiva.</summary>
    public static async Task<SessaoResposta> PrimeiroAcessoAsync(this HttpClient client, string email, string senhaProvisoria, string novaSenha)
    {
        var provisoria = await client.EntrarComSucessoAsync(email, senhaProvisoria);
        return await client.TrocarSenhaComSucessoAsync(provisoria.TokenAcesso, senhaProvisoria, novaSenha);
    }

    public static async Task<(HttpClient Client, SessaoResposta Sessao)> GestoraAutenticadaAsync(this ApiFactory factory)
    {
        var client = factory.CreateClient();
        var sessao = await client.PrimeiroAcessoAsync(ApiFactory.EmailGestora, factory.SenhaInicialGestora, ApiFactory.GerarSenhaForte());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sessao.TokenAcesso);
        return (client, sessao);
    }

    public static HttpClient ComToken(this HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
