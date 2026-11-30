using System.Net;
using System.Net.Http.Json;
using GestaoDemandas.Api.IntegrationTests.Infra;
using Shouldly;
using static GestaoDemandas.Api.IntegrationTests.Infra.ClienteApiExtensions;
using static GestaoDemandas.Api.IntegrationTests.Tickets.CenarioTickets;

namespace GestaoDemandas.Api.IntegrationTests.Tickets;

public sealed record TicketResumoResposta(
    Guid Id,
    long Numero,
    string Codigo,
    string Titulo,
    string Status,
    string Prioridade,
    string Periodicidade,
    DateTimeOffset? Prazo,
    bool Atrasado,
    Guid FilialId,
    string FilialNome,
    Guid ResponsavelId,
    string ResponsavelNome,
    DateTimeOffset CriadoEm);

public sealed record PaginaResposta(List<TicketResumoResposta> Itens, int Pagina, int TamanhoPagina, int Total, int TotalPaginas);

[Collection(ColecaoBanco.Nome)]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "O cenário é descartado em IAsyncLifetime.DisposeAsync (xUnit).")]
public sealed class TicketsListagemTests(BancoDeTestes banco) : IAsyncLifetime
{
    private CenarioTickets _c = null!;

    public async Task InitializeAsync() => _c = await CenarioTickets.CriarAsync(banco);

    public async Task DisposeAsync() => await _c.DisposeAsync();

    private async Task<TicketResposta> CriarAsync(Guid responsavelId, string titulo, string prioridade, DateTimeOffset? prazo = null)
    {
        using var resposta = await _c.Gestora.PostAsJsonAsync("/api/tickets", new
        {
            titulo, prioridade, periodicidade = "Avulso", prazo, responsavelId,
        }, Json);
        resposta.StatusCode.ShouldBe(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<TicketResposta>(Json))!;
    }

    private static async Task<PaginaResposta> ListarAsync(HttpClient client, string url)
    {
        using var resposta = await client.GetAsync(url);
        resposta.StatusCode.ShouldBe(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<PaginaResposta>(Json))!;
    }

    [Fact]
    public async Task FuncionarioSoVeOsPropriosTicketsMesmoPedindoOsDeOutro()
    {
        await CriarAsync(_c.AnaId, "Da Ana", "Media");
        await CriarAsync(_c.BrunoId, "Do Bruno", "Media");

        var semFiltro = await ListarAsync(_c.Ana, "/api/tickets");
        var pedindoDoBruno = await ListarAsync(_c.Ana, $"/api/tickets?responsavelId={_c.BrunoId}");

        semFiltro.Itens.ShouldHaveSingleItem().Titulo.ShouldBe("Da Ana");
        pedindoDoBruno.Itens.ShouldHaveSingleItem().Titulo.ShouldBe("Da Ana");
    }

    [Fact]
    public async Task GestoraVeTodosEFiltraPorResponsavelStatusPrioridadeEFilial()
    {
        var urgente = await CriarAsync(_c.AnaId, "Urgente da Ana", "Urgente");
        await CriarAsync(_c.AnaId, "Baixa da Ana", "Baixa");
        await CriarAsync(_c.BrunoId, "Do Bruno", "Alta");
        await LerAsync(await _c.Ana.PostAsync($"/api/tickets/{urgente.Id}/iniciar", null));

        (await ListarAsync(_c.Gestora, "/api/tickets")).Total.ShouldBe(3);
        (await ListarAsync(_c.Gestora, $"/api/tickets?responsavelId={_c.BrunoId}")).Itens.ShouldHaveSingleItem().Titulo.ShouldBe("Do Bruno");
        (await ListarAsync(_c.Gestora, "/api/tickets?status=EmAndamento")).Itens.ShouldHaveSingleItem().Id.ShouldBe(urgente.Id);
        (await ListarAsync(_c.Gestora, "/api/tickets?status=Aberto&status=EmAndamento")).Total.ShouldBe(3);
        (await ListarAsync(_c.Gestora, "/api/tickets?prioridade=Baixa&prioridade=Alta")).Total.ShouldBe(2);
        (await ListarAsync(_c.Gestora, $"/api/tickets?filialId={_c.FilialId}")).Total.ShouldBe(3);
        (await ListarAsync(_c.Gestora, $"/api/tickets?filialId={Guid.NewGuid()}")).Total.ShouldBe(0);

        var item = (await ListarAsync(_c.Gestora, $"/api/tickets?responsavelId={_c.BrunoId}")).Itens[0];
        item.ResponsavelNome.ShouldBe("Bruno");
        item.FilialNome.ShouldBe("Filial Centro");
        item.Codigo.ShouldBe($"TK-{item.Numero:D6}");
    }

    [Fact]
    public async Task FiltroDeAtrasadosTrazSoVencidosNaoConcluidos()
    {
        var vencido = await CriarAsync(_c.AnaId, "Vencido", "Media", DateTimeOffset.UtcNow.AddDays(1));
        var vencidoConcluido = await CriarAsync(_c.AnaId, "Vencido mas concluído", "Media", DateTimeOffset.UtcNow.AddDays(1));
        await CriarAsync(_c.AnaId, "No prazo", "Media", DateTimeOffset.UtcNow.AddDays(1));
        await CriarAsync(_c.AnaId, "Sem prazo", "Media");
        await LerAsync(await _c.Ana.PostAsync($"/api/tickets/{vencidoConcluido.Id}/iniciar", null));
        await LerAsync(await _c.Ana.PostAsJsonAsync($"/api/tickets/{vencidoConcluido.Id}/finalizar", new { resolucao = "Finalizado após conferência." }, Json));
        await banco.VencerPrazoAsync(vencido.Id, TimeSpan.FromHours(2));
        await banco.VencerPrazoAsync(vencidoConcluido.Id, TimeSpan.FromHours(2));

        var atrasados = await ListarAsync(_c.Gestora, "/api/tickets?atrasados=true");

        var unico = atrasados.Itens.ShouldHaveSingleItem();
        unico.Id.ShouldBe(vencido.Id);
        unico.Atrasado.ShouldBeTrue();
    }

    [Fact]
    public async Task MinhaFilaTrazSoPendentesOrdenadosPorAtrasoPrioridadeEPrazo()
    {
        var semPrazoUrgente = await CriarAsync(_c.AnaId, "Urgente sem prazo", "Urgente");
        var altaPrazoLonge = await CriarAsync(_c.AnaId, "Alta prazo longe", "Alta", DateTimeOffset.UtcNow.AddDays(5));
        var altaPrazoPerto = await CriarAsync(_c.AnaId, "Alta prazo perto", "Alta", DateTimeOffset.UtcNow.AddDays(1));
        var baixaAtrasada = await CriarAsync(_c.AnaId, "Baixa atrasada", "Baixa", DateTimeOffset.UtcNow.AddDays(1));
        var concluido = await CriarAsync(_c.AnaId, "Concluído", "Urgente");
        var cancelado = await CriarAsync(_c.AnaId, "Cancelado", "Urgente");
        await CriarAsync(_c.BrunoId, "Do Bruno", "Urgente");
        await banco.VencerPrazoAsync(baixaAtrasada.Id, TimeSpan.FromMinutes(30));
        await LerAsync(await _c.Ana.PostAsync($"/api/tickets/{concluido.Id}/iniciar", null));
        await LerAsync(await _c.Ana.PostAsJsonAsync($"/api/tickets/{concluido.Id}/finalizar", new { resolucao = "Atividade finalizada." }, Json));
        await LerAsync(await _c.Gestora.PostAsJsonAsync($"/api/tickets/{cancelado.Id}/cancelar", new { motivo = "Não precisa" }, Json));
        await LerAsync(await _c.Ana.PostAsJsonAsync($"/api/tickets/{altaPrazoLonge.Id}/impedimento", new { motivo = "Aguardando peça" }, Json));

        var fila = await ListarAsync(_c.Ana, "/api/tickets/minha-fila");

        fila.Itens.Select(i => i.Id).ShouldBe([baixaAtrasada.Id, semPrazoUrgente.Id, altaPrazoPerto.Id, altaPrazoLonge.Id]);
        fila.Itens.Single(i => i.Id == altaPrazoLonge.Id).Status.ShouldBe("EmImpedimento");
    }

    [Fact]
    public async Task PaginacaoRetornaTotaisEValidaLimites()
    {
        for (var i = 1; i <= 5; i++)
        {
            await CriarAsync(_c.AnaId, $"Ticket {i}", "Media");
        }

        var pagina1 = await ListarAsync(_c.Gestora, "/api/tickets?pagina=1&tamanhoPagina=2");
        var pagina3 = await ListarAsync(_c.Gestora, "/api/tickets?pagina=3&tamanhoPagina=2");
        using var tamanhoGrande = await _c.Gestora.GetAsync("/api/tickets?tamanhoPagina=101");
        using var paginaZero = await _c.Gestora.GetAsync("/api/tickets?pagina=0");

        pagina1.Itens.Count.ShouldBe(2);
        pagina1.Total.ShouldBe(5);
        pagina1.TotalPaginas.ShouldBe(3);
        pagina3.Itens.ShouldHaveSingleItem();
        pagina1.Itens.Select(i => i.Id).ShouldNotContain(pagina3.Itens[0].Id);
        tamanhoGrande.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        paginaZero.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task FiltroPorPeriodoUsaOPrazo()
    {
        var hoje = DateTimeOffset.UtcNow;
        await CriarAsync(_c.AnaId, "Prazo amanhã", "Media", hoje.AddDays(1));
        await CriarAsync(_c.AnaId, "Prazo em 10 dias", "Media", hoje.AddDays(10));

        var de = Uri.EscapeDataString(hoje.ToString("O"));
        var ate = Uri.EscapeDataString(hoje.AddDays(3).ToString("O"));
        var periodo = await ListarAsync(_c.Gestora, $"/api/tickets?de={de}&ate={ate}");
        using var invertido = await _c.Gestora.GetAsync($"/api/tickets?de={ate}&ate={de}");

        periodo.Itens.ShouldHaveSingleItem().Titulo.ShouldBe("Prazo amanhã");
        invertido.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BuscaPorTituloECodigo()
    {
        await CriarAsync(_c.AnaId, "Conferir cofre", "Media");
        var caixa = await CriarAsync(_c.AnaId, "Fechar caixa", "Media");
        await CriarAsync(_c.AnaId, "100% conferido", "Media");

        (await ListarAsync(_c.Gestora, "/api/tickets?busca=CAIXA")).Itens.ShouldHaveSingleItem().Id.ShouldBe(caixa.Id);
        (await ListarAsync(_c.Gestora, $"/api/tickets?busca={caixa.Codigo}")).Itens.ShouldHaveSingleItem().Id.ShouldBe(caixa.Id);
        (await ListarAsync(_c.Gestora, $"/api/tickets?busca={Uri.EscapeDataString("%")}")).Itens.ShouldHaveSingleItem().Titulo.ShouldBe("100% conferido");
    }

    [Fact]
    public async Task FiltroComValorInvalidoRetorna400()
    {
        using var statusInvalido = await _c.Gestora.GetAsync("/api/tickets?status=Voando");

        statusInvalido.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
