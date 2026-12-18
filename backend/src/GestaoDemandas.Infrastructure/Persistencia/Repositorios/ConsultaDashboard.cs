using GestaoDemandas.Application.Dashboard;
using GestaoDemandas.Domain.Calendario;
using Microsoft.EntityFrameworkCore;

namespace GestaoDemandas.Infrastructure.Persistencia.Repositorios;

internal sealed class ConsultaDashboard(AppDbContext db) : IConsultaDashboard
{
    public async Task<DadosDashboardBrutos> ConsultarAsync(FiltroDashboard filtro, CancellationToken ct)
    {
        var query = db.Tickets.AsNoTracking().AsQueryable();

        if (filtro.FilialId is { } filialId)
        {
            query = query.Where(t => t.FilialId == filialId);
        }

        if (filtro.ResponsavelId is { } responsavelId)
        {
            query = query.Where(t => t.ResponsavelId == responsavelId);
        }

        if (filtro.De is { } de)
        {
            var deUtc = de.ToUniversalTime();
            query = query.Where(t => (t.Prazo ?? t.CriadoEm) >= deUtc);
        }

        if (filtro.Ate is { } ate)
        {
            var ateUtc = ate.ToUniversalTime();
            query = query.Where(t => (t.Prazo ?? t.CriadoEm) <= ateUtc);
        }

        var tickets = await query
            .Select(t => new TicketDashboardBruto(
                t.Status,
                t.Prazo,
                t.IniciadoEm,
                t.FinalizadoEm,
                t.FilialId,
                t.ResponsavelId,
                t.Impedimentos
                    .OrderBy(i => i.InicioEm)
                    .Select(i => new ImpedimentoBruto(i.Motivo, i.InicioEm, i.FimEm))
                    .ToList(),
                t.Pausas
                    .OrderBy(p => p.InicioEm)
                    .Select(p => new PausaBruta(p.InicioEm, p.FimEm))
                    .ToList(),
                t.TempoEstimadoMinutos))
            .ToListAsync(ct)
            .ConfigureAwait(false);

        if (tickets.Count == 0)
        {
            return new DadosDashboardBrutos(
                tickets,
                new Dictionary<Guid, string>(),
                new Dictionary<Guid, CalendarioFilial>(),
                new Dictionary<Guid, string>());
        }

        var filialIds = tickets.Select(t => t.FilialId).Distinct().ToList();
        var usuarioIds = tickets.Select(t => t.ResponsavelId).Distinct().ToList();

        var filiais = await db.Filiais.AsNoTracking()
            .Where(f => filialIds.Contains(f.Id))
            .ToListAsync(ct)
            .ConfigureAwait(false);

        var nomesFiliais = filiais.ToDictionary(f => f.Id, f => f.Nome);
        var calendariosFiliais = filiais.ToDictionary(f => f.Id, f => f.Calendario());

        var nomesUsuarios = await db.Users.AsNoTracking()
            .Where(u => usuarioIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Nome, ct)
            .ConfigureAwait(false);

        return new DadosDashboardBrutos(tickets, nomesFiliais, calendariosFiliais, nomesUsuarios);
    }
}
