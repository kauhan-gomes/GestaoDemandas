using System.Net;
using System.Net.Http.Json;
using GestaoDemandas.Api.IntegrationTests.Infra;
using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Filiais;
using Shouldly;
using static GestaoDemandas.Api.IntegrationTests.Infra.ClienteApiExtensions;

namespace GestaoDemandas.Api.IntegrationTests.Usuarios;

[Collection(ColecaoBanco.Nome)]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "A factory é descartada em IAsyncLifetime.DisposeAsync (xUnit).")]
public sealed class UsuariosTests(BancoDeTestes banco) : IAsyncLifetime
{
    private ApiFactory _factory = null!;
    private Guid _filialId;

    public async Task InitializeAsync()
    {
        await banco.LimparAsync();
        _factory = new ApiFactory(banco);

        // Filial real gravada no banco (a API de filiais vem na etapa 4b).
        var gestoraSemente = new Ator(Guid.NewGuid(), Papel.Gestora);
        var filial = Filial.Criar(gestoraSemente, "Filial Centro", "America/Sao_Paulo",
            [new Expediente(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(18, 0))], DateTimeOffset.UtcNow);
        await using var db = banco.NovoContexto();
        db.Filiais.Add(filial);
        await db.SaveChangesAsync();
        _filialId = filial.Id;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private object NovoFuncionario(string email = "ana@teste.local", string? senha = null, Guid? filialId = null) => new
    {
        nome = "Ana Souza",
        email,
        papel = "Funcionario",
        filialId = filialId ?? _filialId,
        senhaInicial = senha ?? ApiFactory.GerarSenhaForte(),
    };

    [Fact]
    public async Task GestoraCriaFuncionarioQueDeveTrocarASenhaNoPrimeiroAcesso()
    {
        var (gestora, _) = await _factory.GestoraAutenticadaAsync();
        var senhaInicial = ApiFactory.GerarSenhaForte();

        using var criar = await gestora.PostAsJsonAsync("/api/usuarios", NovoFuncionario(senha: senhaInicial), Json);

        criar.StatusCode.ShouldBe(HttpStatusCode.Created);
        var criado = (await criar.Content.ReadFromJsonAsync<UsuarioResposta>(Json))!;
        criado.Papel.ShouldBe("Funcionario");
        criado.FilialId.ShouldBe(_filialId);
        criado.DeveTrocarSenha.ShouldBeTrue();
        criar.Headers.Location!.ToString().ShouldEndWith($"/api/usuarios/{criado.Id}");

        using var funcionario = _factory.CreateClient();
        var sessao = await funcionario.EntrarComSucessoAsync("ana@teste.local", senhaInicial);
        sessao.Usuario.DeveTrocarSenha.ShouldBeTrue();
    }

    [Fact]
    public async Task FuncionarioNaoAcessaGestaoDeUsuarios()
    {
        var (gestora, _) = await _factory.GestoraAutenticadaAsync();
        var senha = ApiFactory.GerarSenhaForte();
        (await gestora.PostAsJsonAsync("/api/usuarios", NovoFuncionario(senha: senha), Json)).EnsureSuccessStatusCode();
        using var funcionario = _factory.CreateClient();
        var sessao = await funcionario.PrimeiroAcessoAsync("ana@teste.local", senha, ApiFactory.GerarSenhaForte());
        funcionario.ComToken(sessao.TokenAcesso);

        using var listar = await funcionario.GetAsync("/api/usuarios");
        using var criar = await funcionario.PostAsJsonAsync("/api/usuarios", NovoFuncionario("outro@teste.local"), Json);

        listar.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        criar.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task FuncionarioExigeFilialExistenteEGestoraNaoTemFilial()
    {
        var (gestora, _) = await _factory.GestoraAutenticadaAsync();

        using var semFilial = await gestora.PostAsJsonAsync("/api/usuarios", new
        {
            nome = "Sem Filial", email = "sem@teste.local", papel = "Funcionario", filialId = (Guid?)null, senhaInicial = ApiFactory.GerarSenhaForte(),
        }, Json);
        using var filialInexistente = await gestora.PostAsJsonAsync("/api/usuarios", NovoFuncionario("x@teste.local", filialId: Guid.NewGuid()), Json);
        using var gestoraComFilial = await gestora.PostAsJsonAsync("/api/usuarios", new
        {
            nome = "Outra Gestora", email = "g2@teste.local", papel = "Gestora", filialId = _filialId, senhaInicial = ApiFactory.GerarSenhaForte(),
        }, Json);

        semFilial.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        filialInexistente.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        gestoraComFilial.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task EmailDuplicadoRetorna409ESenhaFracaRetorna400()
    {
        var (gestora, _) = await _factory.GestoraAutenticadaAsync();
        (await gestora.PostAsJsonAsync("/api/usuarios", NovoFuncionario(), Json)).EnsureSuccessStatusCode();

        using var duplicado = await gestora.PostAsJsonAsync("/api/usuarios", NovoFuncionario("ANA@teste.local"), Json);
        using var senhaFraca = await gestora.PostAsJsonAsync("/api/usuarios", NovoFuncionario("bia@teste.local", senha: "fraca"), Json);
        using var emailInvalido = await gestora.PostAsJsonAsync("/api/usuarios", NovoFuncionario("nao-e-email"), Json);

        duplicado.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        senhaFraca.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        emailInvalido.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GestoraListaObtemEAlteraUsuarios()
    {
        var (gestora, sessaoGestora) = await _factory.GestoraAutenticadaAsync();
        var criado = (await (await gestora.PostAsJsonAsync("/api/usuarios", NovoFuncionario(), Json)).Content.ReadFromJsonAsync<UsuarioResposta>(Json))!;

        using var alterar = await gestora.PutAsJsonAsync($"/api/usuarios/{criado.Id}", new { nome = "Ana Souza Lima", filialId = _filialId }, Json);
        var lista = await gestora.GetFromJsonAsync<List<UsuarioResposta>>($"/api/usuarios?filialId={_filialId}", Json);
        var obtido = await gestora.GetFromJsonAsync<UsuarioResposta>($"/api/usuarios/{criado.Id}", Json);
        using var inexistente = await gestora.GetAsync($"/api/usuarios/{Guid.NewGuid()}");

        alterar.StatusCode.ShouldBe(HttpStatusCode.OK);
        lista!.ShouldHaveSingleItem().Id.ShouldBe(criado.Id); // a gestora não tem filial
        obtido!.Nome.ShouldBe("Ana Souza Lima");
        inexistente.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        sessaoGestora.Usuario.FilialId.ShouldBeNull();
    }

    [Fact]
    public async Task DesativarImpedeLoginEDerrubaASessaoDoUsuario()
    {
        var (gestora, _) = await _factory.GestoraAutenticadaAsync();
        var senha = ApiFactory.GerarSenhaForte();
        var criado = (await (await gestora.PostAsJsonAsync("/api/usuarios", NovoFuncionario(senha: senha), Json)).Content.ReadFromJsonAsync<UsuarioResposta>(Json))!;
        using var funcionario = _factory.CreateClient(new() { HandleCookies = false, BaseAddress = new Uri("https://localhost") });
        using var login = await funcionario.EntrarAsync("ana@teste.local", senha);
        var refresh = login.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("gd_refresh=", StringComparison.Ordinal)).Split(';')[0];

        using var desativar = await gestora.PostAsync($"/api/usuarios/{criado.Id}/desativar", null);
        desativar.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var novoLogin = await funcionario.EntrarAsync("ana@teste.local", senha);
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/renovar");
        req.Headers.Add("Cookie", refresh);
        using var renovar = await funcionario.SendAsync(req);
        novoLogin.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        renovar.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await gestora.GetFromJsonAsync<List<UsuarioResposta>>("/api/usuarios?ativo=false", Json))!
            .ShouldHaveSingleItem().Id.ShouldBe(criado.Id);

        using var ativar = await gestora.PostAsync($"/api/usuarios/{criado.Id}/ativar", null);
        ativar.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await funcionario.EntrarAsync("ana@teste.local", senha)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GestoraNaoPodeDesativarASiMesma()
    {
        var (gestora, sessao) = await _factory.GestoraAutenticadaAsync();

        using var resposta = await gestora.PostAsync($"/api/usuarios/{sessao.Usuario.Id}/desativar", null);

        resposta.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task RedefinirSenhaObrigaNovaTrocaNoProximoAcesso()
    {
        var (gestora, _) = await _factory.GestoraAutenticadaAsync();
        var senha = ApiFactory.GerarSenhaForte();
        var criado = (await (await gestora.PostAsJsonAsync("/api/usuarios", NovoFuncionario(senha: senha), Json)).Content.ReadFromJsonAsync<UsuarioResposta>(Json))!;
        using var funcionario = _factory.CreateClient();
        await funcionario.PrimeiroAcessoAsync("ana@teste.local", senha, ApiFactory.GerarSenhaForte());
        var redefinida = ApiFactory.GerarSenhaForte();

        using var redefinir = await gestora.PostAsJsonAsync($"/api/usuarios/{criado.Id}/redefinir-senha", new { novaSenha = redefinida }, Json);

        redefinir.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await funcionario.EntrarComSucessoAsync("ana@teste.local", redefinida)).Usuario.DeveTrocarSenha.ShouldBeTrue();
    }

    [Fact]
    public async Task GestoraInicialEhCriadaUmaUnicaVez()
    {
        await using (var primeira = new ApiFactory(banco))
        {
            using var c = primeira.CreateClient();
            (await c.EntrarAsync(ApiFactory.EmailGestora, primeira.SenhaInicialGestora)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        // Nova inicialização com outra senha configurada: não recria nem altera a gestora existente.
        await using var segunda = new ApiFactory(banco);
        using var client = segunda.CreateClient();
        using var resposta = await client.EntrarAsync(ApiFactory.EmailGestora, segunda.SenhaInicialGestora);
        resposta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
