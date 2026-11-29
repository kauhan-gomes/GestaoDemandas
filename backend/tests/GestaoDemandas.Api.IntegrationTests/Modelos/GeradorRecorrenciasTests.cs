using System.Net;
using System.Net.Http.Json;
using GestaoDemandas.Api.IntegrationTests.Infra;
using GestaoDemandas.Application.Recorrencia;
using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Filiais;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;
using GestaoDemandas.Domain.Tickets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using static GestaoDemandas.Api.IntegrationTests.Infra.ClienteApiExtensions;

namespace GestaoDemandas.Api.IntegrationTests.Modelos;

/// <summary>
/// Gerador de recorrências contra o PostgreSQL real, com o relógio controlado (FakeTimeProvider)
/// e modelos com data de criação fixa: o resultado não depende do dia em que o teste roda.
/// </summary>
[Collection(ColecaoBanco.Nome)]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "A factory é descartada em IAsyncLifetime.DisposeAsync (xUnit).")]
public sealed class GeradorRecorrenciasTests(BancoDeTestes banco) : IAsyncLifetime
{
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
    private static readonly Ator Gestora = new(Guid.NewGuid(), Papel.Gestora);
    private static readonly TimeOnly Oito = new(8, 0);
    private static readonly TimeOnly Doze = new(12, 0);
    private static readonly TimeOnly Dezoito = new(18, 0);

    private ApiFactory _factory = null!;

    public async Task InitializeAsync()
    {
        await banco.LimparAsync();
        _factory = new ApiFactory(banco);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    /// <summary>Instante a partir de data e hora locais de São Paulo.</summary>
    private static DateTimeOffset Sp(int ano, int mes, int dia, int hora, int minuto = 0)
    {
        var local = new DateTime(ano, mes, dia, hora, minuto, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, SaoPaulo.GetUtcOffset(local));
    }

    private static Expediente[] SegASex(bool comSabado = false)
    {
        var dias = new List<Expediente>
        {
            new(DayOfWeek.Monday, Oito, Dezoito), new(DayOfWeek.Tuesday, Oito, Dezoito), new(DayOfWeek.Wednesday, Oito, Dezoito),
            new(DayOfWeek.Thursday, Oito, Dezoito), new(DayOfWeek.Friday, Oito, Dezoito),
        };
        if (comSabado)
        {
            dias.Add(new Expediente(DayOfWeek.Saturday, Oito, Doze));
        }

        return [.. dias];
    }

    private async Task<(Guid FilialId, Guid ResponsavelId)> FilialEFuncionarioAsync(string nome = "Filial Centro", bool comSabado = false)
    {
        var filial = Filial.Criar(Gestora, nome, "America/Sao_Paulo", SegASex(comSabado), Sp(2026, 1, 1, 8));
        await using (var db = banco.NovoContexto())
        {
            db.Filiais.Add(filial);
            await db.SaveChangesAsync();
        }

        var responsavelId = Guid.NewGuid();
        await banco.CriarUsuarioAsync(responsavelId, Papel.Funcionario, filial.Id);
        return (filial.Id, responsavelId);
    }

    private async Task<ModeloRecorrente> ModeloAsync(
        Guid filialId,
        Guid responsavelId,
        RegraRecorrencia regra,
        RegraPrazo prazo,
        DateTimeOffset criadoEm,
        DateOnly? dataInicio = null,
        DateOnly? dataFim = null)
    {
        var modelo = ModeloRecorrente.Criar(
            new DadosModelo("Abrir loja", null, Prioridade.Alta, regra, prazo, dataInicio ?? new DateOnly(2026, 1, 1), dataFim),
            filialId, responsavelId, Gestora, criadoEm);
        await using var db = banco.NovoContexto();
        db.ModelosRecorrentes.Add(modelo);
        await db.SaveChangesAsync();
        return modelo;
    }

    private async Task<ResultadoGeracao> GerarAsync(FakeTimeProvider relogio, int janelaDias = 31)
    {
        await using var escopo = _factory.Services.CreateAsyncScope();
        var servico = ActivatorUtilities.CreateInstance<ServicoGeracaoRecorrente>(
            escopo.ServiceProvider, relogio, new OpcoesRecorrencia { JanelaRecuperacaoDias = janelaDias });
        return await servico.GerarPendentesAsync(CancellationToken.None);
    }

    private async Task<List<Ticket>> TicketsDoModeloAsync(Guid modeloId)
    {
        await using var db = banco.NovoContexto();
        return await db.Tickets.AsNoTracking().Where(t => t.ModeloRecorrenteId == modeloId).OrderBy(t => t.ChavePeriodo).ToListAsync();
    }

    [Fact]
    public async Task GeraDiarioEmDiasUteisDesdeACriacaoENaoAntesDoExpedienteDeHoje()
    {
        var (filialId, responsavelId) = await FilialEFuncionarioAsync();
        var modelo = await ModeloAsync(filialId, responsavelId, RegraRecorrencia.Diaria(true), RegraPrazo.FimDoExpediente,
            criadoEm: Sp(2026, 11, 28, 15)); // sábado à tarde

        // Sexta 04/12, 07:00: ainda antes do expediente de hoje.
        var relogio = new FakeTimeProvider(Sp(2026, 12, 4, 7));
        var resultado = await GerarAsync(relogio);

        resultado.TicketsGerados.ShouldBe(4);
        var tickets = await TicketsDoModeloAsync(modelo.Id);
        tickets.Select(t => t.ChavePeriodo).ShouldBe(["2026-11-30", "2026-12-01", "2026-12-02", "2026-12-03"]);
        tickets.ShouldAllBe(t => t.ResponsavelId == responsavelId && t.FilialId == filialId);
        tickets.ShouldAllBe(t => t.Periodicidade == Periodicidade.Diario && t.Status == StatusTicket.Aberto && t.CriadoPorId == null);
        tickets[0].Prazo.ShouldBe(Sp(2026, 11, 30, 18)); // fim do expediente do dia de geração

        // 08:30: o de hoje passa a ser devido.
        relogio.SetUtcNow(Sp(2026, 12, 4, 8, 30));
        (await GerarAsync(relogio)).TicketsGerados.ShouldBe(1);
        (await TicketsDoModeloAsync(modelo.Id)).Select(t => t.ChavePeriodo).ShouldContain("2026-12-04");
    }

    [Fact]
    public async Task RodarVariasVezesNaoDuplica()
    {
        var (filialId, responsavelId) = await FilialEFuncionarioAsync();
        var modelo = await ModeloAsync(filialId, responsavelId, RegraRecorrencia.Diaria(false), RegraPrazo.Indefinido, criadoEm: Sp(2026, 12, 1, 9));
        var relogio = new FakeTimeProvider(Sp(2026, 12, 3, 20));

        var primeira = await GerarAsync(relogio);
        var segunda = await GerarAsync(relogio);
        var terceira = await GerarAsync(relogio);

        primeira.TicketsGerados.ShouldBe(3);
        segunda.TicketsGerados.ShouldBe(0);
        terceira.TicketsGerados.ShouldBe(0);
        (await TicketsDoModeloAsync(modelo.Id)).Count.ShouldBe(3);
    }

    [Fact]
    public async Task ServidorParadoRecuperaSoDentroDaJanela()
    {
        var (filialId, responsavelId) = await FilialEFuncionarioAsync();
        var modelo = await ModeloAsync(filialId, responsavelId, RegraRecorrencia.Diaria(true), RegraPrazo.FimDoExpediente, criadoEm: Sp(2026, 11, 2, 9));

        // Parado desde a criação; acorda sexta 20/11 às 10:00 com janela de 3 dias.
        var resultado = await GerarAsync(new FakeTimeProvider(Sp(2026, 11, 20, 10)), janelaDias: 3);

        resultado.TicketsGerados.ShouldBe(4);
        (await TicketsDoModeloAsync(modelo.Id)).Select(t => t.ChavePeriodo).ShouldBe(["2026-11-17", "2026-11-18", "2026-11-19", "2026-11-20"]);
    }

    [Fact]
    public async Task NaoGeraParaModeloPausadoForaDaVigenciaOuComResponsavelInativo()
    {
        var (filialId, responsavelId) = await FilialEFuncionarioAsync();
        var pausado = await ModeloAsync(filialId, responsavelId, RegraRecorrencia.Diaria(false), RegraPrazo.Indefinido, Sp(2026, 12, 1, 9));
        var encerrado = await ModeloAsync(filialId, responsavelId, RegraRecorrencia.Diaria(false), RegraPrazo.Indefinido, Sp(2026, 10, 1, 9),
            dataFim: new DateOnly(2026, 10, 15)); // vigência terminou antes da janela de recuperação
        var inativoId = Guid.NewGuid();
        await banco.CriarUsuarioAsync(inativoId, Papel.Funcionario, filialId);
        var doInativo = await ModeloAsync(filialId, inativoId, RegraRecorrencia.Diaria(false), RegraPrazo.Indefinido, Sp(2026, 12, 1, 9));
        await using (var db = banco.NovoContexto())
        {
            var m = await db.ModelosRecorrentes.SingleAsync(x => x.Id == pausado.Id);
            m.Pausar(Gestora);
            var u = await db.Users.SingleAsync(x => x.Id == inativoId);
            u.Ativo = false;
            await db.SaveChangesAsync();
        }

        var resultado = await GerarAsync(new FakeTimeProvider(Sp(2026, 12, 3, 20)));

        resultado.ModelosAvaliados.ShouldBe(2); // o pausado nem entra
        resultado.ModelosIgnorados.ShouldBe(1); // responsável inativo
        resultado.Avisos.ShouldContain(a => a.Contains(doInativo.Id.ToString(), StringComparison.Ordinal));
        (await TicketsDoModeloAsync(pausado.Id)).ShouldBeEmpty();
        (await TicketsDoModeloAsync(encerrado.Id)).ShouldBeEmpty(); // vigência terminou antes da janela devida
        (await TicketsDoModeloAsync(doInativo.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task SemanalNoSabadoEMensalNoDia31SeguemOCalendarioDaFilial()
    {
        var (filialId, responsavelId) = await FilialEFuncionarioAsync("Filial Norte", comSabado: true);
        var semanal = await ModeloAsync(filialId, responsavelId, RegraRecorrencia.Semanal(DayOfWeek.Saturday, true), RegraPrazo.FimDoExpediente,
            criadoEm: Sp(2026, 11, 30, 9));
        var mensal = await ModeloAsync(filialId, responsavelId, RegraRecorrencia.Mensal(31, true), RegraPrazo.FimDoPeriodo,
            criadoEm: Sp(2026, 11, 1, 9));

        await GerarAsync(new FakeTimeProvider(Sp(2026, 12, 6, 10))); // domingo

        var doSemanal = (await TicketsDoModeloAsync(semanal.Id)).ShouldHaveSingleItem();
        doSemanal.ChavePeriodo.ShouldBe("2026-W49");
        doSemanal.Prazo.ShouldBe(Sp(2026, 12, 5, 12)); // sábado, fim do expediente de sábado
        var doMensal = (await TicketsDoModeloAsync(mensal.Id)).ShouldHaveSingleItem();
        doMensal.ChavePeriodo.ShouldBe("2026-11"); // 30/11 (novembro não tem 31); dezembro ainda não chegou
        doMensal.Periodicidade.ShouldBe(Periodicidade.Mensal);
    }

    [Fact]
    public async Task GeradoresEmParaleloNaoDuplicamNemFalham()
    {
        var (filialId, responsavelId) = await FilialEFuncionarioAsync();
        var modelos = new List<ModeloRecorrente>();
        for (var i = 0; i < 3; i++)
        {
            modelos.Add(await ModeloAsync(filialId, responsavelId, RegraRecorrencia.Diaria(false), RegraPrazo.Indefinido, Sp(2026, 12, 1, 9)));
        }

        var relogio = new FakeTimeProvider(Sp(2026, 12, 5, 20));
        var resultados = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => GerarAsync(relogio)));

        resultados.Sum(r => r.TicketsGerados).ShouldBe(15); // 3 modelos × 5 dias, gerados uma única vez no total
        foreach (var m in modelos)
        {
            (await TicketsDoModeloAsync(m.Id)).Select(t => t.ChavePeriodo).Distinct().Count().ShouldBe(5);
        }
    }

    [Fact]
    public async Task TicketGeradoTemHistoricoDoSistemaEApareceNaFilaDoResponsavel()
    {
        var (filialId, responsavelId) = await FilialEFuncionarioAsync();
        var modelo = await ModeloAsync(filialId, responsavelId, RegraRecorrencia.Diaria(false), RegraPrazo.Indefinido, Sp(2026, 12, 1, 9));
        await GerarAsync(new FakeTimeProvider(Sp(2026, 12, 1, 20)));

        await using var db = banco.NovoContexto();
        var ticket = await db.Tickets.SingleAsync(t => t.ModeloRecorrenteId == modelo.Id);
        var evento = ticket.Eventos.ShouldHaveSingleItem();
        evento.Tipo.ShouldBe(TipoEventoTicket.Criado);
        evento.AutorId.ShouldBeNull(); // "Sistema"
        ticket.Numero.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task EndpointGerarAgoraEhSoDaGestora()
    {
        var (gestora, _) = await _factory.GestoraAutenticadaAsync();

        using var resposta = await gestora.PostAsync("/api/modelos-recorrentes/gerar-agora", null);

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        var resultado = (await resposta.Content.ReadFromJsonAsync<ResultadoGeracao>(Json))!;
        resultado.ModelosAvaliados.ShouldBe(0);
        gestora.Dispose();
    }

    [Fact]
    public async Task ServicoEmSegundoPlanoGeraAoIniciar()
    {
        // Filial com expediente 00:00–23:59 todos os dias: o ticket de hoje é devido a qualquer hora real.
        var filial = Filial.Criar(Gestora, "Filial 24h", "America/Sao_Paulo",
            Enum.GetValues<DayOfWeek>().Select(d => new Expediente(d, TimeOnly.MinValue, new TimeOnly(23, 59))), DateTimeOffset.UtcNow.AddDays(-5));
        await using (var db = banco.NovoContexto())
        {
            db.Filiais.Add(filial);
            await db.SaveChangesAsync();
        }

        var responsavelId = Guid.NewGuid();
        await banco.CriarUsuarioAsync(responsavelId, Papel.Funcionario, filial.Id);
        var modelo = await ModeloAsync(filial.Id, responsavelId, RegraRecorrencia.Diaria(false), RegraPrazo.Indefinido, DateTimeOffset.UtcNow.AddDays(-2));

        await using var comGerador = new ApiFactory(banco, geradorHabilitado: true);
        _ = comGerador.Services; // inicia o host (e o serviço em segundo plano)

        var gerados = 0;
        for (var tentativa = 0; tentativa < 50 && gerados < 3; tentativa++)
        {
            await Task.Delay(200);
            gerados = (await TicketsDoModeloAsync(modelo.Id)).Count;
        }

        gerados.ShouldBe(3); // anteontem, ontem e hoje
    }
}
