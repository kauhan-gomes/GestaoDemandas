using System.Globalization;
using GestaoDemandas.Application.Tickets;
using GestaoDemandas.Domain.Tickets;
using Microsoft.EntityFrameworkCore;

namespace GestaoDemandas.Infrastructure.Persistencia.Repositorios;

internal sealed class ConsultaTickets(AppDbContext db) : IConsultaTickets
{
    public async Task<Pagina<TicketResumoDto>> ListarAsync(FiltroTickets filtro, DateTimeOffset agora, CancellationToken ct)
    {
        var consulta = Filtrar(db.Tickets.AsNoTracking(), filtro, agora);
        var total = await consulta.CountAsync(ct).ConfigureAwait(false);

        var linhas = await consulta
            .OrderBy(t => t.Prazo != null && t.Prazo < agora && t.Status != StatusTicket.Concluido && t.Status != StatusTicket.Cancelado ? 0 : 1)
            .ThenByDescending(t => t.Prioridade == Prioridade.Urgente ? 4
                : t.Prioridade == Prioridade.Alta ? 3
                : t.Prioridade == Prioridade.Media ? 2 : 1)
            .ThenBy(t => t.Prazo == null ? 1 : 0)
            .ThenBy(t => t.Prazo)
            .ThenByDescending(t => t.Numero)
            .Skip((filtro.Pagina - 1) * filtro.TamanhoPagina)
            .Take(filtro.TamanhoPagina)
            .Join(db.Users, t => t.ResponsavelId, u => u.Id, (t, u) => new { t, ResponsavelNome = u.Nome })
            .Join(db.Filiais, x => x.t.FilialId, f => f.Id, (x, f) => new
            {
                x.t.Id,
                x.t.Numero,
                x.t.Titulo,
                x.t.Status,
                x.t.Prioridade,
                x.t.Periodicidade,
                x.t.Prazo,
                x.t.FilialId,
                FilialNome = f.Nome,
                x.t.ResponsavelId,
                x.ResponsavelNome,
                x.t.IniciadoEm,
                x.t.FinalizadoEm,
                x.t.CriadoEm,
                x.t.TempoEstimadoMinutos,
                ChecklistTotal = x.t.Checklist.Count,
                ChecklistConcluidos = x.t.Checklist.Count(i => i.Concluido),
                Pausas = x.t.Pausas.Select(p => new { p.InicioEm, p.FimEm }).ToList(),
                Impedimentos = x.t.Impedimentos.Select(i => new { i.InicioEm, i.FimEm }).ToList(),
            })
            .ToListAsync(ct)
            .ConfigureAwait(false);

        // O Join pode reordenar no SQL: reaplica a ordem da página em memória (no máximo 100 itens).
        var itens = linhas
            .Select(l =>
            {
                var emPausa = l.Status == StatusTicket.EmAndamento && l.Pausas.Any(p => p.FimEm is null);
                var minutosPausados = CalcularMinutosAcumulados(l.IniciadoEm, l.Pausas.Select(p => (p.InicioEm, p.FimEm)), l.Impedimentos.Select(i => (i.InicioEm, i.FimEm)));
                var pausaAtualInicio = l.Status == StatusTicket.EmAndamento
                    ? l.Pausas.FirstOrDefault(p => p.FimEm is null)?.InicioEm
                    : l.Status == StatusTicket.EmImpedimento && l.IniciadoEm is not null
                        ? l.Impedimentos.FirstOrDefault(i => i.FimEm is null)?.InicioEm
                        : null;

                return new TicketResumoDto(
                    l.Id, l.Numero, CodigoTicket.De(l.Numero), l.Titulo, l.Status, l.Prioridade, l.Periodicidade, l.Prazo,
                    l.Prazo is { } prazo && prazo < agora && l.Status is not (StatusTicket.Concluido or StatusTicket.Cancelado),
                    l.FilialId, l.FilialNome, l.ResponsavelId, l.ResponsavelNome, l.IniciadoEm, l.FinalizadoEm, l.CriadoEm,
                    l.ChecklistTotal, l.ChecklistConcluidos, emPausa, l.TempoEstimadoMinutos, minutosPausados, pausaAtualInicio);
            })
            .OrderBy(i => i.Atrasado ? 0 : 1)
            .ThenByDescending(i => (int)i.Prioridade)
            .ThenBy(i => i.Prazo is null ? 1 : 0)
            .ThenBy(i => i.Prazo)
            .ThenByDescending(i => i.Numero)
            .ToList();

        return new Pagina<TicketResumoDto>(itens, filtro.Pagina, filtro.TamanhoPagina, total);
    }

    private static IQueryable<Ticket> Filtrar(IQueryable<Ticket> consulta, FiltroTickets filtro, DateTimeOffset agora)
    {
        if (filtro.Status is { Count: > 0 } status)
        {
            consulta = consulta.Where(t => status.Contains(t.Status));
        }

        if (filtro.Prioridades is { Count: > 0 } prioridades)
        {
            consulta = consulta.Where(t => prioridades.Contains(t.Prioridade));
        }

        if (filtro.Periodicidades is { Count: > 0 } periodicidades)
        {
            consulta = consulta.Where(t => periodicidades.Contains(t.Periodicidade));
        }

        if (filtro.FilialId is { } filialId)
        {
            consulta = consulta.Where(t => t.FilialId == filialId);
        }

        if (filtro.ResponsavelId is { } responsavelId)
        {
            consulta = consulta.Where(t => t.ResponsavelId == responsavelId);
        }

        if (filtro.De is { } de)
        {
            consulta = consulta.Where(t => (t.Prazo ?? t.CriadoEm) >= de);
        }

        if (filtro.Ate is { } ate)
        {
            consulta = consulta.Where(t => (t.Prazo ?? t.CriadoEm) <= ate);
        }

        if (filtro.Atrasados)
        {
            consulta = consulta.Where(t =>
                t.Prazo != null && t.Prazo < agora && t.Status != StatusTicket.Concluido && t.Status != StatusTicket.Cancelado);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Busca))
        {
            consulta = AplicarBusca(consulta, filtro.Busca.Trim());
        }

        return consulta;
    }

    /// <summary>Busca pelo código (TK-000123 ou só o número) ou por trecho do título (ILIKE com curingas escapados).</summary>
    private static IQueryable<Ticket> AplicarBusca(IQueryable<Ticket> consulta, string busca)
    {
        var semPrefixo = busca.StartsWith("TK-", StringComparison.OrdinalIgnoreCase) ? busca[3..] : busca;
        if (long.TryParse(semPrefixo, NumberStyles.None, CultureInfo.InvariantCulture, out var numero))
        {
            return consulta.Where(t => t.Numero == numero || EF.Functions.ILike(t.Titulo, $"%{Escapar(busca)}%", @"\"));
        }

        var padrao = $"%{Escapar(busca)}%";
        return consulta.Where(t => EF.Functions.ILike(t.Titulo, padrao, @"\"));
    }

    private static int CalcularMinutosAcumulados(
        DateTimeOffset? iniciadoEm,
        IEnumerable<(DateTimeOffset Inicio, DateTimeOffset? Fim)> pausas,
        IEnumerable<(DateTimeOffset Inicio, DateTimeOffset? Fim)> impedimentos)
    {
        if (iniciadoEm is not { } inicio)
        {
            return 0;
        }

        var totalSegundos = 0.0;
        foreach (var (ini, fimOpt) in pausas.Concat(impedimentos))
        {
            if (fimOpt is { } fim && fim > inicio)
            {
                var de = ini > inicio ? ini : inicio;
                if (fim > de)
                {
                    totalSegundos += (fim - de).TotalSeconds;
                }
            }
        }

        return (int)Math.Round(totalSegundos / 60.0, MidpointRounding.AwayFromZero);
    }

    private static string Escapar(string texto) =>
        texto.Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
}
