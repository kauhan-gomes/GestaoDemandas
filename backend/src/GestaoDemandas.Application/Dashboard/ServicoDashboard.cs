using GestaoDemandas.Application.Comum;
using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Tickets;

namespace GestaoDemandas.Application.Dashboard;

/// <summary>
/// Calcula os indicadores operacionais do Dashboard: contagens por status, atrasados,
/// % no prazo, tempo médio corrido e tempo médio útil líquido (descontando fora de expediente e impedimentos),
/// top motivos de impedimento e quebras por filial e por responsável.
/// Funcionário só enxerga os próprios dados (escopo forçado).
/// </summary>
public sealed class ServicoDashboard(IConsultaDashboard consulta, TimeProvider tempo)
{
    private const int LimiteTopMotivos = 5;

    public async Task<DashboardDto> ObterAsync(Ator ator, FiltroDashboard filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ator);
        ArgumentNullException.ThrowIfNull(filtro);

        if (filtro.De is { } de && filtro.Ate is { } ate && ate < de)
        {
            throw new ValidacaoException(new Dictionary<string, string[]>
            {
                ["ate"] = ["A data final deve ser igual ou posterior à data inicial."],
            });
        }

        // Controle de acesso: funcionário só consulta os próprios tickets, ignorando filtros de filial/responsável.
        var efetivo = ator.EhGestora
            ? filtro
            : filtro with { FilialId = null, ResponsavelId = ator.Id };

        var dados = await consulta.ConsultarAsync(efetivo, ct).ConfigureAwait(false);
        var agora = tempo.GetUtcNow();

        var abertos = 0;
        var emAndamento = 0;
        var emImpedimento = 0;
        var concluidos = 0;
        var cancelados = 0;
        var atrasados = 0;
        var concluidosComPrazo = 0;
        var concluidosNoPrazo = 0;

        var totalMinutosCorridos = 0.0;
        var totalMinutosUteis = 0.0;
        var amostrasExecucao = 0;
        var tempoEstimadoTotalMinutos = 0;
        var totalEstimadoAmostras = 0.0;
        var amostrasEstimadas = 0;

        foreach (var t in dados.Tickets)
        {
            if (t.Status != StatusTicket.Cancelado && t.TempoEstimadoMinutos is { } est && est > 0)
            {
                tempoEstimadoTotalMinutos += est;
                totalEstimadoAmostras += est;
                amostrasEstimadas++;
            }

            switch (t.Status)
            {
                case StatusTicket.Aberto: abertos++; break;
                case StatusTicket.EmAndamento: emAndamento++; break;
                case StatusTicket.EmImpedimento: emImpedimento++; break;
                case StatusTicket.Concluido: concluidos++; break;
                case StatusTicket.Cancelado: cancelados++; break;
            }

            if (EstaAtrasado(t, agora))
            {
                atrasados++;
            }

            if (t.Status == StatusTicket.Concluido)
            {
                if (t.Prazo is { } prazo && t.FinalizadoEm is { } fimPrazo)
                {
                    concluidosComPrazo++;
                    if (fimPrazo <= prazo)
                    {
                        concluidosNoPrazo++;
                    }
                }

                if (t.IniciadoEm is { } inicio && t.FinalizadoEm is { } fim && fim >= inicio)
                {
                    amostrasExecucao++;
                    totalMinutosCorridos += (fim - inicio).TotalMinutes;

                    if (dados.CalendariosFiliais.TryGetValue(t.FilialId, out var calendario))
                    {
                        var intervalosDescontados = t.Impedimentos
                            .Select(i => (i.InicioEm, i.FimEm ?? fim))
                            .Concat((t.Pausas ?? []).Select(p => (p.InicioEm, p.FimEm ?? fim)))
                            .ToList();
                        var liquido = CalculadoraTempoExecucao.CalcularTempoUtilLiquido(inicio, fim, calendario, intervalosDescontados);
                        totalMinutosUteis += liquido.TotalMinutes;
                    }
                    else
                    {
                        totalMinutosUteis += (fim - inicio).TotalMinutes;
                    }
                }
            }
        }

        double? percentualNoPrazo = concluidosComPrazo > 0
            ? Math.Round(100.0 * concluidosNoPrazo / concluidosComPrazo, 1, MidpointRounding.AwayFromZero)
            : null;

        double? mediaCorrido = amostrasExecucao > 0
            ? Math.Round(totalMinutosCorridos / amostrasExecucao, 1, MidpointRounding.AwayFromZero)
            : null;

        double? mediaUtil = amostrasExecucao > 0
            ? Math.Round(totalMinutosUteis / amostrasExecucao, 1, MidpointRounding.AwayFromZero)
            : null;

        double? mediaEstimada = amostrasEstimadas > 0
            ? Math.Round(totalEstimadoAmostras / amostrasEstimadas, 1, MidpointRounding.AwayFromZero)
            : null;

        var topMotivos = dados.Tickets
            .SelectMany(t => t.Impedimentos)
            .Where(i => !string.IsNullOrWhiteSpace(i.Motivo))
            .GroupBy(i => i.Motivo.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new MotivoImpedimentoResumoDto(g.First().Motivo.Trim(), g.Count()))
            .OrderByDescending(m => m.Quantidade)
            .ThenBy(m => m.Motivo, StringComparer.OrdinalIgnoreCase)
            .Take(LimiteTopMotivos)
            .ToList();

        var porFilial = ator.EhGestora
            ? Agrupar(dados.Tickets, t => t.FilialId, dados.NomesFiliais, agora)
            : [];

        var porResponsavel = ator.EhGestora
            ? Agrupar(dados.Tickets, t => t.ResponsavelId, dados.NomesUsuarios, agora)
            : [];

        return new DashboardDto(
            dados.Tickets.Count,
            abertos,
            emAndamento,
            emImpedimento,
            concluidos,
            cancelados,
            atrasados,
            concluidosComPrazo,
            concluidosNoPrazo,
            percentualNoPrazo,
            mediaCorrido,
            mediaUtil,
            topMotivos,
            porFilial,
            porResponsavel,
            tempoEstimadoTotalMinutos,
            mediaEstimada);
    }

    private static bool EstaAtrasado(TicketDashboardBruto t, DateTimeOffset agora) =>
        t.Prazo is { } prazo && prazo < agora && t.Status is not (StatusTicket.Concluido or StatusTicket.Cancelado);

    private static List<ResumoPorGrupoDto> Agrupar(
        IReadOnlyList<TicketDashboardBruto> tickets,
        Func<TicketDashboardBruto, Guid> seletorId,
        IReadOnlyDictionary<Guid, string> nomes,
        DateTimeOffset agora) =>
        tickets
            .GroupBy(seletorId)
            .Select(g => new ResumoPorGrupoDto(
                g.Key,
                nomes.GetValueOrDefault(g.Key, "—"),
                g.Count(),
                g.Count(t => t.Status == StatusTicket.Concluido),
                g.Count(t => EstaAtrasado(t, agora)),
                g.Count(t => t.Status == StatusTicket.EmImpedimento),
                g.Count(t => t.Status == StatusTicket.EmAndamento),
                g.Where(t => t.Status is not (StatusTicket.Concluido or StatusTicket.Cancelado))
                    .Sum(t => t.TempoEstimadoMinutos ?? 0)))
            .OrderByDescending(r => r.Atrasados)
            .ThenByDescending(r => r.Total)
            .ThenBy(r => r.Nome, StringComparer.OrdinalIgnoreCase)
            .ToList();
}
