using System.Net;
using System.Net.Http.Json;
using GestaoDemandas.Api.IntegrationTests.Infra;
using GestaoDemandas.Api.IntegrationTests.Tickets;
using GestaoDemandas.Application.Dashboard;
using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Filiais;
using GestaoDemandas.Domain.Tickets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using static GestaoDemandas.Api.IntegrationTests.Infra.ClienteApiExtensions;

namespace GestaoDemandas.Api.IntegrationTests.Dashboard;

[Collection(ColecaoBanco.Nome)]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "O cenário é descartado em IAsyncLifetime.DisposeAsync (xUnit).")]
public sealed class DashboardTests(BancoDeTestes banco) : IAsyncLifetime
{
    private static readonly TimeSpan Brt = TimeSpan.FromHours(-3);
    private CenarioTickets _c = null!;

    public async Task InitializeAsync() => _c = await CenarioTickets.CriarAsync(banco);

    public async Task DisposeAsync() => await _c.DisposeAsync();

    private static DateTimeOffset Br(int ano, int mes, int dia, int hora, int min = 0) =>
        new(ano, mes, dia, hora, min, 0, Brt);

    [Fact]
    public async Task SemTicketsRetornaZerosEMediasNulas()
    {
        var dto = await _c.Gestora.GetFromJsonAsync<DashboardDto>("/api/dashboard", Json);

        dto.ShouldNotBeNull();
        dto.Total.ShouldBe(0);
        dto.Abertos.ShouldBe(0);
        dto.Atrasados.ShouldBe(0);
        dto.PercentualNoPrazo.ShouldBeNull();
        dto.TempoMedioCorridoMinutos.ShouldBeNull();
        dto.TempoMedioUtilLiquidoMinutos.ShouldBeNull();
        dto.TopMotivosImpedimento.ShouldBeEmpty();
        dto.PorFilial.ShouldBeEmpty();
        dto.PorResponsavel.ShouldBeEmpty();
    }

    [Fact]
    public async Task CalculaContagensAtrasadosPercentualNoPrazoTopMotivosEQuebras()
    {
        var filial2Resp = await _c.Gestora.PostAsJsonAsync("/api/filiais", new
        {
            nome = "Filial Sul",
            expedientes = new[]
            {
                new { dia = "Monday", inicio = "08:00", fim = "18:00" },
                new { dia = "Tuesday", inicio = "08:00", fim = "18:00" },
                new { dia = "Wednesday", inicio = "08:00", fim = "18:00" },
                new { dia = "Thursday", inicio = "08:00", fim = "18:00" },
                new { dia = "Friday", inicio = "08:00", fim = "18:00" },
            },
        });
        filial2Resp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var filial2 = await filial2Resp.Content.ReadFromJsonAsync<IdDto>(Json);

        var carlaResp = await _c.Gestora.PostAsJsonAsync("/api/usuarios", new
        {
            nome = "Carla",
            email = "carla.dash@teste.local",
            papel = "Funcionario",
            filialId = filial2!.Id,
            senhaInicial = ApiFactory.GerarSenhaForte(),
        });
        carlaResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var carla = await carlaResp.Content.ReadFromJsonAsync<IdDto>(Json);

        // 1) Ana: concluído no prazo com impedimento "Falta sistema".
        var t1 = await _c.CriarTicketAsync(_c.AnaId, titulo: "T1", prazo: DateTimeOffset.UtcNow.AddHours(4));
        (await _c.Ana.PostAsync($"/api/tickets/{t1.Id}/iniciar", null)).EnsureSuccessStatusCode();
        (await _c.Ana.PostAsJsonAsync($"/api/tickets/{t1.Id}/impedimento", new { motivo = "Falta sistema" })).EnsureSuccessStatusCode();
        (await _c.Ana.PostAsync($"/api/tickets/{t1.Id}/retomar", null)).EnsureSuccessStatusCode();
        (await _c.Ana.PostAsJsonAsync($"/api/tickets/{t1.Id}/finalizar", new { resolucao = "Serviço concluído no prazo." })).EnsureSuccessStatusCode();

        // 2) Ana: em impedimento atrasado com mesmo motivo (case-insensitive).
        var t2 = await _c.CriarTicketAsync(_c.AnaId, titulo: "T2", prazo: DateTimeOffset.UtcNow.AddHours(2));
        (await _c.Ana.PostAsJsonAsync($"/api/tickets/{t2.Id}/impedimento", new { motivo = "falta sistema" })).EnsureSuccessStatusCode();
        await banco.VencerPrazoAsync(t2.Id, TimeSpan.FromHours(2));

        // 3) Bruno: cancelado (não conta como atrasado).
        var t3 = await _c.CriarTicketAsync(_c.BrunoId, titulo: "T3", prazo: DateTimeOffset.UtcNow.AddHours(2));
        (await _c.Gestora.PostAsJsonAsync($"/api/tickets/{t3.Id}/cancelar", new { motivo = "Duplicado" })).EnsureSuccessStatusCode();

        // 4) Carla (Filial Sul): aberto sem prazo.
        await _c.CriarTicketAsync(carla!.Id, titulo: "T4", prazo: null);

        var dto = await _c.Gestora.GetFromJsonAsync<DashboardDto>("/api/dashboard", Json);

        dto.ShouldNotBeNull();
        dto.Total.ShouldBe(4);
        dto.Abertos.ShouldBe(1);
        dto.EmImpedimento.ShouldBe(1);
        dto.Concluidos.ShouldBe(1);
        dto.Cancelados.ShouldBe(1);
        dto.Atrasados.ShouldBe(1);
        dto.ConcluidosComPrazo.ShouldBe(1);
        dto.ConcluidosNoPrazo.ShouldBe(1);
        dto.PercentualNoPrazo.ShouldBe(100.0);
        dto.TopMotivosImpedimento.ShouldHaveSingleItem();
        dto.TopMotivosImpedimento[0].Quantidade.ShouldBe(2);
        dto.PorFilial.Count.ShouldBe(2);
        dto.PorResponsavel.Count.ShouldBe(3);

        // Funcionária Ana vê apenas os 2 tickets dela, mesmo tentando passar filial/responsável de colegas.
        var dtoAna = await _c.Ana.GetFromJsonAsync<DashboardDto>(
            $"/api/dashboard?filialId={filial2.Id}&responsavelId={carla.Id}", Json);

        dtoAna.ShouldNotBeNull();
        dtoAna.Total.ShouldBe(2);
        dtoAna.Concluidos.ShouldBe(1);
        dtoAna.EmImpedimento.ShouldBe(1);
        dtoAna.PorFilial.ShouldBeEmpty();
        dtoAna.PorResponsavel.ShouldBeEmpty();
    }

    [Fact]
    public async Task CalculaTempoCorridoETempoUtilLiquidoDescontandoForaDeExpedienteEImpedimento()
    {
        // Segunda 16:00 → terça 10:00 (impedimento terça 08:30–09:00).
        // Tempo corrido = 18h = 1080 min; tempo útil líquido = 2h + 2h - 0h30 = 210 min.
        var relogio = new FakeTimeProvider(Br(2026, 12, 1, 12, 0));
        var gestoraAtor = new Ator(Guid.NewGuid(), Papel.Gestora);

        var filial = Filial.Criar(
            gestoraAtor,
            "Filial Tempo",
            "America/Sao_Paulo",
            [
                new Expediente(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(18, 0)),
                new Expediente(DayOfWeek.Tuesday, new TimeOnly(8, 0), new TimeOnly(18, 0)),
            ],
            Br(2026, 11, 30, 8, 0));

        await using (var db = banco.NovoContexto())
        {
            db.Filiais.Add(filial);
            await db.SaveChangesAsync();
        }

        var respId = Guid.CreateVersion7();
        await banco.CriarUsuarioAsync(respId, Papel.Funcionario, filial.Id);
        var respAtor = new Ator(respId, Papel.Funcionario);

        var ticket = Ticket.CriarAvulso(
            new DadosTicket("Fechamento noturno", null, Prioridade.Alta, Periodicidade.Avulso, Br(2026, 12, 1, 11, 0), tempoEstimadoMinutos: 180),
            filial.Id,
            respId,
            gestoraAtor,
            Br(2026, 11, 30, 15, 0));
        ticket.Iniciar(respAtor, Br(2026, 11, 30, 16, 0));
        ticket.Pausar(respAtor, Br(2026, 11, 30, 17, 0));
        ticket.RetomarPausa(respAtor, Br(2026, 11, 30, 17, 30));
        ticket.SinalizarImpedimento(respAtor, "Aguardando aprovação", Br(2026, 12, 1, 8, 30));
        ticket.Retomar(respAtor, Br(2026, 12, 1, 9, 0));
        ticket.Finalizar(respAtor, "Fechamento realizado com sucesso.", Br(2026, 12, 1, 10, 0));

        await using (var db = banco.NovoContexto())
        {
            db.Tickets.Add(ticket);
            await db.SaveChangesAsync();
        }

        using var scope = _c.Factory.Services.CreateScope();
        var consulta = scope.ServiceProvider.GetRequiredService<IConsultaDashboard>();
        var servico = new ServicoDashboard(consulta, relogio);
        var dto = await servico.ObterAsync(gestoraAtor, new FiltroDashboard(null, null, filial.Id, null), CancellationToken.None);

        dto.Concluidos.ShouldBe(1);
        dto.PercentualNoPrazo.ShouldBe(100.0);
        dto.TempoMedioCorridoMinutos.ShouldBe(1080.0);
        dto.TempoMedioUtilLiquidoMinutos.ShouldBe(180.0);
        dto.TempoEstimadoTotalMinutos.ShouldBe(180);
        dto.TempoMedioEstimadoMinutos.ShouldBe(180.0);
    }

    [Fact]
    public async Task PeriodoInvertidoRetorna400()
    {
        var resp = await _c.Gestora.GetAsync("/api/dashboard?de=2026-12-10T00:00:00Z&ate=2026-12-01T00:00:00Z");
        resp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private sealed record IdDto(Guid Id);
}
