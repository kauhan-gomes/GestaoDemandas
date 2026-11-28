using System.Net;
using System.Net.Http.Json;
using GestaoDemandas.Api.IntegrationTests.Infra;
using GestaoDemandas.Api.IntegrationTests.Tickets;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static GestaoDemandas.Api.IntegrationTests.Infra.ClienteApiExtensions;

namespace GestaoDemandas.Api.IntegrationTests.Regressao;

/// <summary>Limites de tamanho, caracteres especiais e entradas maliciosas (injeção e XSS).</summary>
[Collection(ColecaoBanco.Nome)]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "O cenário é descartado em IAsyncLifetime.DisposeAsync (xUnit).")]
public sealed class LimitesEEntradasMaliciosasTests(BancoDeTestes banco) : IAsyncLifetime
{
    private CenarioTickets _c = null!;

    public async Task InitializeAsync() => _c = await CenarioTickets.CriarAsync(banco);

    public async Task DisposeAsync() => await _c.DisposeAsync();

    private Task<HttpResponseMessage> CriarTicketAsync(string titulo, string? descricao = null) =>
        _c.Gestora.PostAsJsonAsync("/api/tickets", new
        {
            titulo, descricao, prioridade = "Media", periodicidade = "Avulso", responsavelId = _c.AnaId,
        }, Json);

    public static TheoryData<int, HttpStatusCode> TamanhosDeTitulo() => new()
    {
        { 1, HttpStatusCode.Created },
        { 150, HttpStatusCode.Created },
        { 151, HttpStatusCode.BadRequest },
        { 5000, HttpStatusCode.BadRequest },
    };

    [Theory]
    [MemberData(nameof(TamanhosDeTitulo))]
    public async Task TituloRespeitaOLimiteExato(int tamanho, HttpStatusCode esperado)
    {
        using var resposta = await CriarTicketAsync(new string('a', tamanho));

        resposta.StatusCode.ShouldBe(esperado);
    }

    [Fact]
    public async Task DescricaoEMotivoRespeitamOLimiteExato()
    {
        using var descricao4000 = await CriarTicketAsync("Ok", new string('d', 4000));
        using var descricao4001 = await CriarTicketAsync("Ok", new string('d', 4001));
        descricao4000.StatusCode.ShouldBe(HttpStatusCode.Created);
        descricao4001.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var ticket = await _c.CriarTicketAsync(_c.AnaId);
        using var motivo501 = await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/impedimento", new { motivo = new string('m', 501) }, Json);
        using var motivo500 = await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/impedimento", new { motivo = new string('m', 500) }, Json);
        motivo501.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        motivo500.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("Conferir caixa 💰 — ação nº 1 (ç, ã, é)")]
    [InlineData("中文 العربية עברית")]
    [InlineData("Tab\tseparado")]
    public async Task TextosComUnicodeSaoGravadosELidosSemPerdas(string titulo)
    {
        using var criar = await CriarTicketAsync(titulo);
        criar.StatusCode.ShouldBe(HttpStatusCode.Created);
        var criado = (await criar.Content.ReadFromJsonAsync<TicketResposta>(Json))!;

        var lido = await CenarioTickets.LerAsync(await _c.Gestora.GetAsync($"/api/tickets/{criado.Id}"));

        lido.Titulo.ShouldBe(titulo);
    }

    [Fact]
    public async Task ConteudoComHtmlEhDevolvidoComoTextoJsonENuncaComoHtml()
    {
        const string Xss = "<script>alert('xss')</script><img src=x onerror=alert(1)>";
        using var criar = await CriarTicketAsync(Xss, Xss);
        var criado = (await criar.Content.ReadFromJsonAsync<TicketResposta>(Json))!;

        using var resposta = await _c.Gestora.GetAsync($"/api/tickets/{criado.Id}");

        resposta.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
        resposta.Headers.GetValues("X-Content-Type-Options").ShouldContain("nosniff");
        var bruto = await resposta.Content.ReadAsStringAsync();
        bruto.ShouldNotContain("<script>"); // o JSON escapa < e > (\u003C), não há HTML executável na resposta
        (await resposta.Content.ReadFromJsonAsync<TicketResposta>(Json))!.Titulo.ShouldBe(Xss); // o texto original é preservado
    }

    [Theory]
    [InlineData("'; DROP TABLE tickets; --")]
    [InlineData("\" OR 1=1 --")]
    [InlineData("%' OR '1'='1")]
    [InlineData("_")]
    public async Task TentativasDeInjecaoNaBuscaNaoAfetamOBanco(string busca)
    {
        await _c.CriarTicketAsync(_c.AnaId, titulo: "Ticket legítimo");

        using var resposta = await _c.Gestora.GetAsync($"/api/tickets?busca={Uri.EscapeDataString(busca)}");

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await resposta.Content.ReadFromJsonAsync<PaginaResposta>(Json))!.Total.ShouldBe(0);
        await using var db = banco.NovoContexto();
        (await db.Tickets.CountAsync()).ShouldBe(1); // a tabela continua lá, intacta
    }

    [Fact]
    public async Task IdentificadoresMalformadosNaRotaSaoRejeitados()
    {
        using var naoGuid = await _c.Gestora.GetAsync("/api/tickets/1%20OR%201=1");
        using var dataInvalida = await _c.Gestora.DeleteAsync($"/api/filiais/{_c.FilialId}/datas-sem-expediente/31-02-2026");

        naoGuid.StatusCode.ShouldBe(HttpStatusCode.NotFound); // a rota exige GUID: nem chega ao controller
        dataInvalida.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CorpoJsonMalformadoRetorna400SemDetalhesInternos()
    {
        using var conteudo = new StringContent("{ \"titulo\": ", System.Text.Encoding.UTF8, "application/json");

        using var resposta = await _c.Gestora.PostAsync("/api/tickets", conteudo);

        resposta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await resposta.Content.ReadAsStringAsync()).ShouldNotContain("   at "); // sem stack trace
    }

    [Fact]
    public async Task TamanhoDePaginaNoLimiteEhAceito()
    {
        using var resposta = await _c.Gestora.GetAsync("/api/tickets?tamanhoPagina=100");

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
