using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GestaoDemandas.Api.IntegrationTests.Infra;
using Shouldly;
using static GestaoDemandas.Api.IntegrationTests.Infra.ClienteApiExtensions;

namespace GestaoDemandas.Api.IntegrationTests.Autenticacao;

[Collection(ColecaoBanco.Nome)]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "A factory é descartada em IAsyncLifetime.DisposeAsync (xUnit).")]
public sealed class AutenticacaoTests(BancoDeTestes banco) : IAsyncLifetime
{
    private ApiFactory _factory = null!;

    public async Task InitializeAsync()
    {
        await banco.LimparAsync();
        _factory = new ApiFactory(banco);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task GestoraInicialEntraComSenhaProvisoriaERecebeCookieDeRefreshSeguro()
    {
        using var client = _factory.CreateClient();

        using var resposta = await client.EntrarAsync(ApiFactory.EmailGestora, _factory.SenhaInicialGestora);

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        var sessao = (await resposta.Content.ReadFromJsonAsync<SessaoResposta>(Json))!;
        sessao.TokenAcesso.ShouldNotBeNullOrWhiteSpace();
        sessao.Usuario.Papel.ShouldBe("Gestora");
        sessao.Usuario.DeveTrocarSenha.ShouldBeTrue();
        sessao.TokenAcessoExpiraEm.ShouldBeLessThanOrEqualTo(DateTimeOffset.UtcNow.AddMinutes(15).AddSeconds(5));

        var cookie = resposta.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("gd_refresh=", StringComparison.Ordinal));
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("secure", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
        cookie.ShouldContain("path=/api/auth", Case.Insensitive);
        (await resposta.Content.ReadAsStringAsync()).ShouldNotContain("refresh", Case.Insensitive); // refresh só no cookie
    }

    [Fact]
    public async Task SenhaErradaEEmailInexistenteRetornamOMesmo401Generico()
    {
        using var client = _factory.CreateClient();

        using var senhaErrada = await client.EntrarAsync(ApiFactory.EmailGestora, "Senha-Errada-123");
        using var emailInexistente = await client.EntrarAsync("ninguem@teste.local", "Senha-Errada-123");

        senhaErrada.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        emailInexistente.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var problemaSenha = await senhaErrada.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>(Json);
        var problemaEmail = await emailInexistente.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>(Json);
        problemaSenha!.Title.ShouldBe(problemaEmail!.Title); // não revela se o e-mail existe
        problemaSenha.Detail.ShouldBe(problemaEmail.Detail);
        problemaSenha.Detail.ShouldBe("E-mail ou senha inválidos, ou conta temporariamente bloqueada.");
    }

    [Fact]
    public async Task ContaBloqueiaAposCincoTentativasErradas()
    {
        using var client = _factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            using var r = await client.EntrarAsync(ApiFactory.EmailGestora, "Senha-Errada-123");
            r.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var comSenhaCorreta = await client.EntrarAsync(ApiFactory.EmailGestora, _factory.SenhaInicialGestora);

        comSenhaCorreta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task EntradaExigeEmailESenhaValidos()
    {
        using var client = _factory.CreateClient();

        using var resposta = await client.EntrarAsync("nao-e-email", "");

        resposta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ComSenhaProvisoriaSoAcessaTrocaDeSenhaEDadosProprios()
    {
        using var client = _factory.CreateClient();
        var sessao = await client.EntrarComSucessoAsync(ApiFactory.EmailGestora, _factory.SenhaInicialGestora);
        client.ComToken(sessao.TokenAcesso);

        using var eu = await client.GetAsync("/api/auth/eu");
        using var usuarios = await client.GetAsync("/api/usuarios");

        eu.StatusCode.ShouldBe(HttpStatusCode.OK);
        usuarios.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task TrocaDeSenhaLiberaOAcessoEInvalidaASenhaAntiga()
    {
        using var client = _factory.CreateClient();
        var novaSenha = ApiFactory.GerarSenhaForte();

        var sessao = await client.PrimeiroAcessoAsync(ApiFactory.EmailGestora, _factory.SenhaInicialGestora, novaSenha);
        sessao.Usuario.DeveTrocarSenha.ShouldBeFalse();
        client.ComToken(sessao.TokenAcesso);
        using var usuarios = await client.GetAsync("/api/usuarios");
        usuarios.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var antiga = await client.EntrarAsync(ApiFactory.EmailGestora, _factory.SenhaInicialGestora);
        antiga.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.EntrarComSucessoAsync(ApiFactory.EmailGestora, novaSenha)).Usuario.DeveTrocarSenha.ShouldBeFalse();
    }

    [Fact]
    public async Task TrocaDeSenhaRejeitaSenhaFracaESenhaAtualErrada()
    {
        using var client = _factory.CreateClient();
        var sessao = await client.EntrarComSucessoAsync(ApiFactory.EmailGestora, _factory.SenhaInicialGestora);
        client.ComToken(sessao.TokenAcesso);

        using var fraca = await client.PostAsJsonAsync("/api/auth/trocar-senha", new { senhaAtual = _factory.SenhaInicialGestora, novaSenha = "123" }, Json);
        using var atualErrada = await client.PostAsJsonAsync("/api/auth/trocar-senha", new { senhaAtual = "Errada-12345", novaSenha = ApiFactory.GerarSenhaForte() }, Json);

        fraca.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        atualErrada.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using var mesmaSenha = await client.PostAsJsonAsync("/api/auth/trocar-senha", new { senhaAtual = _factory.SenhaInicialGestora, novaSenha = _factory.SenhaInicialGestora }, Json);
        mesmaSenha.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task RenovarRotacionaORefreshTokenEReusoDerrubaTodasAsSessoes()
    {
        using var client = ClienteSemCookies();
        using var login = await client.EntrarAsync(ApiFactory.EmailGestora, _factory.SenhaInicialGestora);
        var original = RefreshDaResposta(login);

        using var primeira = await RenovarAsync(client, original);
        primeira.StatusCode.ShouldBe(HttpStatusCode.OK);
        var novo = RefreshDaResposta(primeira);
        novo.ShouldNotBe(original);

        // Atacante reaproveita o refresh token antigo (já usado): bloqueado...
        using var reuso = await RenovarAsync(client, original);
        reuso.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // ...e a sessão legítima também é derrubada por segurança.
        using var legitimo = await RenovarAsync(client, novo);
        legitimo.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RenovarSemCookieOuComTokenInventadoRetorna401()
    {
        using var client = ClienteSemCookies();

        using var semCookie = await client.PostAsync("/api/auth/renovar", null);
        using var inventado = await RenovarAsync(client, "token-inventado");

        semCookie.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        inventado.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SairRevogaORefreshTokenEApagaOCookie()
    {
        using var client = ClienteSemCookies();
        using var login = await client.EntrarAsync(ApiFactory.EmailGestora, _factory.SenhaInicialGestora);
        var refresh = RefreshDaResposta(login);

        using var sairReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/sair");
        sairReq.Headers.Add("Cookie", $"gd_refresh={refresh}");
        using var sair = await client.SendAsync(sairReq);
        sair.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        sair.Headers.GetValues("Set-Cookie").ShouldContain(c => c.StartsWith("gd_refresh=;", StringComparison.Ordinal));

        using var renovar = await RenovarAsync(client, refresh);
        renovar.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
    [Fact]
    public async Task SemTokenOuComTokenAdulteradoRetorna401()
    {
        using var client = _factory.CreateClient();
        var sessao = await client.EntrarComSucessoAsync(ApiFactory.EmailGestora, _factory.SenhaInicialGestora);

        using var semToken = await client.GetAsync("/api/auth/eu");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sessao.TokenAcesso[..^4] + "AAAA");
        using var adulterado = await client.GetAsync("/api/auth/eu");

        semToken.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        adulterado.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task LimiteDeRequisicoesNaAutenticacaoRetorna429()
    {
        await using var factory = new ApiFactory(banco, limiteAutenticacaoPorMinuto: 3);
        using var client = factory.CreateClient();

        var status = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
        {
            using var r = await client.EntrarAsync("ninguem@teste.local", "Senha-Errada-123");
            status.Add(r.StatusCode);
        }

        status[^1].ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task RespostasTemCabecalhosDeSeguranca()
    {
        using var client = _factory.CreateClient();

        using var resposta = await client.GetAsync("/health");

        resposta.Headers.GetValues("X-Content-Type-Options").ShouldContain("nosniff");
        resposta.Headers.GetValues("X-Frame-Options").ShouldContain("DENY");
        resposta.Headers.GetValues("Referrer-Policy").ShouldContain("no-referrer");
    }

    private HttpClient ClienteSemCookies() =>
        _factory.CreateClient(new() { HandleCookies = false, BaseAddress = new Uri("https://localhost") });

    private static string RefreshDaResposta(HttpResponseMessage resposta)
    {
        var cookie = resposta.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("gd_refresh=", StringComparison.Ordinal));
        return cookie["gd_refresh=".Length..cookie.IndexOf(';', StringComparison.Ordinal)];
    }

    private static Task<HttpResponseMessage> RenovarAsync(HttpClient client, string refresh)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/renovar");
        req.Headers.Add("Cookie", $"gd_refresh={refresh}");
        return client.SendAsync(req);
    }
}
