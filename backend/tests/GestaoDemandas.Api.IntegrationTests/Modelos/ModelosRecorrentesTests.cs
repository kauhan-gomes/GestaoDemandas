using System.Net;
using System.Net.Http.Json;
using GestaoDemandas.Api.IntegrationTests.Infra;
using GestaoDemandas.Api.IntegrationTests.Tickets;
using Shouldly;
using static GestaoDemandas.Api.IntegrationTests.Infra.ClienteApiExtensions;

namespace GestaoDemandas.Api.IntegrationTests.Modelos;

public sealed record ModeloResposta(
    Guid Id,
    string Titulo,
    string? Descricao,
    string Prioridade,
    string Frequencia,
    string? DiaSemana,
    int? DiaMes,
    bool SomenteDiasUteis,
    string TipoPrazo,
    int? PrazoDias,
    TimeOnly? PrazoHora,
    bool PrazoEmDiasUteis,
    DateOnly DataInicio,
    DateOnly? DataFim,
    bool Ativo,
    Guid FilialId,
    string FilialNome,
    Guid ResponsavelId,
    string ResponsavelNome);

public sealed record PreviaResposta(string ChavePeriodo, DateOnly DataGeracao, DateTimeOffset InstanteGeracao, DateTimeOffset? Prazo);

[Collection(ColecaoBanco.Nome)]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "O cenário é descartado em IAsyncLifetime.DisposeAsync (xUnit).")]
public sealed class ModelosRecorrentesTests(BancoDeTestes banco) : IAsyncLifetime
{
    private CenarioTickets _c = null!;

    public async Task InitializeAsync() => _c = await CenarioTickets.CriarAsync(banco);

    public async Task DisposeAsync() => await _c.DisposeAsync();

    private object Modelo(
        string frequencia = "Diaria",
        string? diaSemana = null,
        int? diaMes = null,
        bool somenteDiasUteis = true,
        string tipoPrazo = "FimDoExpediente",
        int? prazoDias = null,
        string? prazoHora = null,
        Guid? responsavelId = null,
        string dataInicio = "2026-12-01",
        string? dataFim = null) => new
        {
            titulo = "Abrir loja",
            descricao = "Checklist de abertura",
            prioridade = "Alta",
            frequencia,
            diaSemana,
            diaMes,
            somenteDiasUteis,
            tipoPrazo,
            prazoDias,
            prazoHora,
            prazoEmDiasUteis = false,
            dataInicio,
            dataFim,
            responsavelId = responsavelId ?? _c.AnaId,
        };

    private async Task<ModeloResposta> CriarAsync(object corpo)
    {
        using var r = await _c.Gestora.PostAsJsonAsync("/api/modelos-recorrentes", corpo, Json);
        r.StatusCode.ShouldBe(HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<ModeloResposta>(Json))!;
    }

    [Fact]
    public async Task GestoraCriaModeloComFilialDoResponsavelEObtemODetalhe()
    {
        var criado = await CriarAsync(Modelo(frequencia: "Semanal", diaSemana: "Friday", tipoPrazo: "FimDoPeriodo"));

        var detalhe = await _c.Gestora.GetFromJsonAsync<ModeloResposta>($"/api/modelos-recorrentes/{criado.Id}", Json);

        detalhe!.Frequencia.ShouldBe("Semanal");
        detalhe.DiaSemana.ShouldBe("Friday");
        detalhe.TipoPrazo.ShouldBe("FimDoPeriodo");
        detalhe.Ativo.ShouldBeTrue();
        detalhe.FilialId.ShouldBe(_c.FilialId);
        detalhe.FilialNome.ShouldBe("Filial Centro");
        detalhe.ResponsavelNome.ShouldBe("Ana");
        detalhe.DataInicio.ShouldBe(new DateOnly(2026, 12, 1));
    }

    [Fact]
    public async Task CombinacoesInvalidasDeRecorrenciaEPrazoSaoRejeitadas()
    {
        var invalidos = new[]
        {
            Modelo(frequencia: "Semanal"),                                  // semanal sem dia da semana
            Modelo(frequencia: "Mensal"),                                   // mensal sem dia do mês
            Modelo(frequencia: "Mensal", diaMes: 32),                       // dia do mês fora de 1–31
            Modelo(frequencia: "Diaria", diaSemana: "Monday"),              // diária com dia da semana
            Modelo(tipoPrazo: "Relativo"),                                  // relativo sem dias/hora
            Modelo(tipoPrazo: "FimDoPeriodo", prazoDias: 2),                // dias em prazo que não usa
            Modelo(dataInicio: "2026-12-10", dataFim: "2026-12-01"),        // vigência invertida
            Modelo(responsavelId: _c.GestoraId),                            // responsável não é funcionário
        };

        foreach (var corpo in invalidos)
        {
            using var r = await _c.Gestora.PostAsJsonAsync("/api/modelos-recorrentes", corpo, Json);
            r.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity, await r.Content.ReadAsStringAsync());
        }

        using var frequenciaInexistente = await _c.Gestora.PostAsJsonAsync("/api/modelos-recorrentes", new
        {
            titulo = "X", prioridade = "Alta", frequencia = "Anual", tipoPrazo = "Indefinido", dataInicio = "2026-12-01", responsavelId = _c.AnaId,
        }, Json);
        frequenciaInexistente.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PreviaMostraAsProximasGeracoesNoCalendarioDaFilial()
    {
        // Filial Centro do cenário só tem expediente às segundas (08:00–18:00).
        using var r = await _c.Gestora.PostAsJsonAsync("/api/modelos-recorrentes/previa",
            Modelo(somenteDiasUteis: true, tipoPrazo: "FimDoExpediente", dataInicio: "2030-12-01"), Json);

        r.StatusCode.ShouldBe(HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
        var previa = (await r.Content.ReadFromJsonAsync<List<PreviaResposta>>(Json))!;
        previa.Count.ShouldBe(5);
        previa.Select(p => p.DataGeracao).ShouldBe(
        [
            new DateOnly(2030, 12, 2), new DateOnly(2030, 12, 9), new DateOnly(2030, 12, 16), new DateOnly(2030, 12, 23), new DateOnly(2030, 12, 30),
        ]);
        previa[0].InstanteGeracao.UtcDateTime.ShouldBe(new DateTime(2030, 12, 2, 11, 0, 0, DateTimeKind.Utc));  // 08:00 em SP
        previa[0].Prazo!.Value.UtcDateTime.ShouldBe(new DateTime(2030, 12, 2, 21, 0, 0, DateTimeKind.Utc));     // 18:00 em SP
    }

    [Fact]
    public async Task PreviaRespeitaODataFimEPrazoIndefinido()
    {
        using var r = await _c.Gestora.PostAsJsonAsync("/api/modelos-recorrentes/previa",
            Modelo(somenteDiasUteis: false, tipoPrazo: "Indefinido", dataInicio: "2030-12-01", dataFim: "2030-12-03"), Json);

        var previa = (await r.Content.ReadFromJsonAsync<List<PreviaResposta>>(Json))!;
        previa.Select(p => p.ChavePeriodo).ShouldBe(["2030-12-01", "2030-12-02", "2030-12-03"]);
        previa.ShouldAllBe(p => p.Prazo == null);
    }

    [Fact]
    public async Task GestoraAtualizaReatribuiPausaEAtiva()
    {
        var criado = await CriarAsync(Modelo());

        using var atualizar = await _c.Gestora.PutAsJsonAsync($"/api/modelos-recorrentes/{criado.Id}", new
        {
            titulo = "Fechar loja", descricao = (string?)null, prioridade = "Urgente", frequencia = "Mensal", diaMes = 31,
            somenteDiasUteis = true, tipoPrazo = "Relativo", prazoDias = 2, prazoHora = "17:30", prazoEmDiasUteis = true,
            dataInicio = "2027-01-01", dataFim = "2027-12-31",
        }, Json);
        atualizar.StatusCode.ShouldBe(HttpStatusCode.OK, await atualizar.Content.ReadAsStringAsync());
        var atualizado = (await atualizar.Content.ReadFromJsonAsync<ModeloResposta>(Json))!;
        atualizado.Titulo.ShouldBe("Fechar loja");
        atualizado.DiaMes.ShouldBe(31);
        atualizado.PrazoHora.ShouldBe(new TimeOnly(17, 30));
        atualizado.DataFim.ShouldBe(new DateOnly(2027, 12, 31));

        var reatribuido = (await (await _c.Gestora.PostAsJsonAsync($"/api/modelos-recorrentes/{criado.Id}/reatribuir", new { responsavelId = _c.BrunoId }, Json))
            .Content.ReadFromJsonAsync<ModeloResposta>(Json))!;
        reatribuido.ResponsavelNome.ShouldBe("Bruno");

        (await _c.Gestora.PostAsync($"/api/modelos-recorrentes/{criado.Id}/pausar", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _c.Gestora.GetFromJsonAsync<ModeloResposta>($"/api/modelos-recorrentes/{criado.Id}", Json))!.Ativo.ShouldBeFalse();
        (await _c.Gestora.PostAsync($"/api/modelos-recorrentes/{criado.Id}/ativar", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _c.Gestora.GetFromJsonAsync<ModeloResposta>($"/api/modelos-recorrentes/{criado.Id}", Json))!.Ativo.ShouldBeTrue();
    }

    [Fact]
    public async Task ListagemFiltraPorResponsavelEAtivo()
    {
        var daAna = await CriarAsync(Modelo());
        var doBruno = await CriarAsync(Modelo(responsavelId: _c.BrunoId));
        (await _c.Gestora.PostAsync($"/api/modelos-recorrentes/{doBruno.Id}/pausar", null)).EnsureSuccessStatusCode();

        var todos = await _c.Gestora.GetFromJsonAsync<List<ModeloResposta>>("/api/modelos-recorrentes", Json);
        var ativos = await _c.Gestora.GetFromJsonAsync<List<ModeloResposta>>("/api/modelos-recorrentes?ativo=true", Json);
        var doBrunoLista = await _c.Gestora.GetFromJsonAsync<List<ModeloResposta>>($"/api/modelos-recorrentes?responsavelId={_c.BrunoId}", Json);

        todos!.Count.ShouldBe(2);
        ativos!.ShouldHaveSingleItem().Id.ShouldBe(daAna.Id);
        doBrunoLista!.ShouldHaveSingleItem().Id.ShouldBe(doBruno.Id);
    }

    [Fact]
    public async Task FuncionarioNaoAcessaModelosEInexistenteRetorna404()
    {
        using var listar = await _c.Ana.GetAsync("/api/modelos-recorrentes");
        using var criar = await _c.Ana.PostAsJsonAsync("/api/modelos-recorrentes", Modelo(), Json);
        using var inexistente = await _c.Gestora.GetAsync($"/api/modelos-recorrentes/{Guid.NewGuid()}");

        listar.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        criar.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        inexistente.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
