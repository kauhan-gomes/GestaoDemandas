using System.Net;
using System.Net.Http.Json;
using GestaoDemandas.Api.IntegrationTests.Infra;
using Shouldly;
using static GestaoDemandas.Api.IntegrationTests.Infra.ClienteApiExtensions;

namespace GestaoDemandas.Api.IntegrationTests.Filiais;

public sealed record ExpedienteResposta(string Dia, TimeOnly Inicio, TimeOnly Fim);

public sealed record DataSemExpedienteResposta(DateOnly Data, string Descricao);

public sealed record FilialResposta(
    Guid Id,
    string Nome,
    string FusoHorario,
    bool Ativa,
    List<ExpedienteResposta>? Expedientes,
    List<DataSemExpedienteResposta>? DatasSemExpediente);

[Collection(ColecaoBanco.Nome)]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "A factory é descartada em IAsyncLifetime.DisposeAsync (xUnit).")]
public sealed class FiliaisTests(BancoDeTestes banco) : IAsyncLifetime
{
    private ApiFactory _factory = null!;
    private HttpClient _gestora = null!;

    public async Task InitializeAsync()
    {
        await banco.LimparAsync();
        _factory = new ApiFactory(banco);
        (_gestora, _) = await _factory.GestoraAutenticadaAsync();
    }

    public async Task DisposeAsync()
    {
        _gestora.Dispose();
        await _factory.DisposeAsync();
    }

    private static object[] SegundaASabado() =>
    [
        new { dia = "Monday", inicio = "08:00", fim = "18:00" },
        new { dia = "Tuesday", inicio = "08:00", fim = "18:00" },
        new { dia = "Wednesday", inicio = "08:00", fim = "18:00" },
        new { dia = "Thursday", inicio = "08:00", fim = "18:00" },
        new { dia = "Friday", inicio = "08:00", fim = "18:00" },
        new { dia = "Saturday", inicio = "08:00", fim = "12:00" },
    ];

    private async Task<FilialResposta> CriarAsync(string nome = "Filial Centro", object[]? expedientes = null)
    {
        using var resposta = await _gestora.PostAsJsonAsync("/api/filiais", new { nome, expedientes = expedientes ?? SegundaASabado() }, Json);
        resposta.StatusCode.ShouldBe(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<FilialResposta>(Json))!;
    }

    [Fact]
    public async Task GestoraCriaFilialComSabadoEFusoPadraoEObtemODetalhe()
    {
        var criada = await CriarAsync();

        var detalhe = await _gestora.GetFromJsonAsync<FilialResposta>($"/api/filiais/{criada.Id}", Json);

        detalhe!.Nome.ShouldBe("Filial Centro");
        detalhe.FusoHorario.ShouldBe("America/Sao_Paulo");
        detalhe.Ativa.ShouldBeTrue();
        detalhe.Expedientes!.Count.ShouldBe(6);
        detalhe.Expedientes.Single(e => e.Dia == "Saturday").Fim.ShouldBe(new TimeOnly(12, 0));
        detalhe.DatasSemExpediente.ShouldBeEmpty();
    }

    [Fact]
    public async Task NomeDuplicadoSemDiferenciarMaiusculasRetorna409()
    {
        await CriarAsync("Filial Centro");

        using var resposta = await _gestora.PostAsJsonAsync("/api/filiais", new { nome = "FILIAL centro", expedientes = SegundaASabado() }, Json);

        resposta.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ExpedienteEFusoInvalidosSaoRejeitados()
    {
        using var inicioAposFim = await _gestora.PostAsJsonAsync("/api/filiais", new
        {
            nome = "Filial A", expedientes = new[] { new { dia = "Monday", inicio = "18:00", fim = "08:00" } },
        }, Json);
        using var diaRepetido = await _gestora.PostAsJsonAsync("/api/filiais", new
        {
            nome = "Filial B",
            expedientes = new[] { new { dia = "Monday", inicio = "08:00", fim = "12:00" }, new { dia = "Monday", inicio = "13:00", fim = "18:00" } },
        }, Json);
        using var semExpediente = await _gestora.PostAsJsonAsync("/api/filiais", new { nome = "Filial C", expedientes = Array.Empty<object>() }, Json);
        using var fusoInvalido = await _gestora.PostAsJsonAsync("/api/filiais", new { nome = "Filial D", fusoHorario = "Lua/Base", expedientes = SegundaASabado() }, Json);
        using var semNome = await _gestora.PostAsJsonAsync("/api/filiais", new { nome = "", expedientes = SegundaASabado() }, Json);

        inicioAposFim.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        diaRepetido.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        semExpediente.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        fusoInvalido.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        semNome.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GestoraRenomeiaEAlteraOExpediente()
    {
        var filial = await CriarAsync();

        using var renomear = await _gestora.PutAsJsonAsync($"/api/filiais/{filial.Id}", new { nome = "Filial Norte" }, Json);
        using var expediente = await _gestora.PutAsJsonAsync($"/api/filiais/{filial.Id}/expediente", new
        {
            expedientes = new[] { new { dia = "Monday", inicio = "09:00", fim = "17:00" } },
        }, Json);

        renomear.StatusCode.ShouldBe(HttpStatusCode.OK);
        expediente.StatusCode.ShouldBe(HttpStatusCode.OK);
        var detalhe = await _gestora.GetFromJsonAsync<FilialResposta>($"/api/filiais/{filial.Id}", Json);
        detalhe!.Nome.ShouldBe("Filial Norte");
        var unico = detalhe.Expedientes.ShouldHaveSingleItem();
        unico.Dia.ShouldBe("Monday");
        unico.Inicio.ShouldBe(new TimeOnly(9, 0));
    }

    [Fact]
    public async Task RenomearParaNomeDeOutraFilialRetorna409MasMantemOProprioNome()
    {
        var a = await CriarAsync("Filial A");
        await CriarAsync("Filial B");

        using var conflito = await _gestora.PutAsJsonAsync($"/api/filiais/{a.Id}", new { nome = "Filial B" }, Json);
        using var mesmoNome = await _gestora.PutAsJsonAsync($"/api/filiais/{a.Id}", new { nome = "Filial A" }, Json);

        conflito.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        mesmoNome.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DatasSemExpedienteSaoAdicionadasERemovidas()
    {
        var filial = await CriarAsync();

        using var adicionar = await _gestora.PostAsJsonAsync($"/api/filiais/{filial.Id}/datas-sem-expediente", new { data = "2026-12-25", descricao = "Natal" }, Json);
        using var duplicada = await _gestora.PostAsJsonAsync($"/api/filiais/{filial.Id}/datas-sem-expediente", new { data = "2026-12-25", descricao = "Natal" }, Json);
        adicionar.StatusCode.ShouldBe(HttpStatusCode.OK);
        duplicada.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await _gestora.GetFromJsonAsync<FilialResposta>($"/api/filiais/{filial.Id}", Json))!
            .DatasSemExpediente.ShouldHaveSingleItem().Descricao.ShouldBe("Natal");

        using var remover = await _gestora.DeleteAsync($"/api/filiais/{filial.Id}/datas-sem-expediente/2026-12-25");
        using var removerDeNovo = await _gestora.DeleteAsync($"/api/filiais/{filial.Id}/datas-sem-expediente/2026-12-25");
        remover.StatusCode.ShouldBe(HttpStatusCode.OK);
        removerDeNovo.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await _gestora.GetFromJsonAsync<FilialResposta>($"/api/filiais/{filial.Id}", Json))!.DatasSemExpediente.ShouldBeEmpty();
    }

    [Fact]
    public async Task DesativarFiltraNaListagemEImpedeNovosFuncionarios()
    {
        var ativa = await CriarAsync("Filial Ativa");
        var inativa = await CriarAsync("Filial Inativa");

        using var desativar = await _gestora.PostAsync($"/api/filiais/{inativa.Id}/desativar", null);
        desativar.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var ativas = await _gestora.GetFromJsonAsync<List<FilialResposta>>("/api/filiais?ativa=true", Json);
        var todas = await _gestora.GetFromJsonAsync<List<FilialResposta>>("/api/filiais", Json);
        ativas!.ShouldHaveSingleItem().Id.ShouldBe(ativa.Id);
        todas!.Select(f => f.Nome).ShouldBe(["Filial Ativa", "Filial Inativa"]);

        using var funcionario = await _gestora.PostAsJsonAsync("/api/usuarios", new
        {
            nome = "Bia", email = "bia@teste.local", papel = "Funcionario", filialId = inativa.Id, senhaInicial = ApiFactory.GerarSenhaForte(),
        }, Json);
        funcionario.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var ativar = await _gestora.PostAsync($"/api/filiais/{inativa.Id}/ativar", null);
        ativar.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _gestora.GetFromJsonAsync<List<FilialResposta>>("/api/filiais?ativa=true", Json))!.Count.ShouldBe(2);
    }

    [Fact]
    public async Task FilialInexistenteRetorna404()
    {
        using var obter = await _gestora.GetAsync($"/api/filiais/{Guid.NewGuid()}");
        using var renomear = await _gestora.PutAsJsonAsync($"/api/filiais/{Guid.NewGuid()}", new { nome = "X" }, Json);

        obter.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        renomear.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task FuncionarioNaoAcessaFiliais()
    {
        var filial = await CriarAsync();
        var senha = ApiFactory.GerarSenhaForte();
        (await _gestora.PostAsJsonAsync("/api/usuarios", new
        {
            nome = "Caio", email = "caio@teste.local", papel = "Funcionario", filialId = filial.Id, senhaInicial = senha,
        }, Json)).EnsureSuccessStatusCode();
        using var funcionario = _factory.CreateClient();
        funcionario.ComToken((await funcionario.PrimeiroAcessoAsync("caio@teste.local", senha, ApiFactory.GerarSenhaForte())).TokenAcesso);

        using var listar = await funcionario.GetAsync("/api/filiais");
        using var obterPorId = await funcionario.GetAsync($"/api/filiais/{filial.Id}");
        using var criar = await funcionario.PostAsJsonAsync("/api/filiais", new { nome = "Filial X", expedientes = SegundaASabado() }, Json);

        listar.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        obterPorId.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        criar.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Porém pode consultar o expediente e feriados da própria filial para o calendário.
        var minha = await funcionario.GetFromJsonAsync<FilialResposta>("/api/filiais/minha", Json);
        minha.ShouldNotBeNull();
        minha.Id.ShouldBe(filial.Id);
        minha.Expedientes!.ShouldContain(e => e.Dia == "Saturday");

        // Gestora sem filial vinculada recebe 404.
        using var minhaGestora = await _gestora.GetAsync("/api/filiais/minha");
        minhaGestora.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
