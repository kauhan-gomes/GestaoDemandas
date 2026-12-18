using GestaoDemandas.Application.Tickets;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Tickets;
using Microsoft.EntityFrameworkCore;

namespace GestaoDemandas.Infrastructure.Persistencia.Repositorios;

internal sealed class RepositorioTickets(AppDbContext db) : IRepositorioTickets
{
    private const string PropriedadeVersao = "Versao";

    public Task<Ticket?> ObterAsync(Guid id, CancellationToken ct) =>
        db.Tickets.AsSplitQuery().SingleOrDefaultAsync(t => t.Id == id, ct);

    public void Adicionar(Ticket ticket) => db.Tickets.Add(ticket);

    public uint Versao(Ticket ticket) => db.Entry(ticket).Property<uint>(PropriedadeVersao).CurrentValue;

    public void ExigirVersao(Ticket ticket, uint versao) =>
        db.Entry(ticket).Property<uint>(PropriedadeVersao).OriginalValue = versao;

    public async Task<IReadOnlySet<string>> ChavesGeradasAsync(Guid modeloId, IReadOnlyCollection<string> chaves, CancellationToken ct) =>
        (await db.Tickets.AsNoTracking()
            .Where(t => t.ModeloRecorrenteId == modeloId && chaves.Contains(t.ChavePeriodo!))
            .Select(t => t.ChavePeriodo!)
            .ToListAsync(ct)
            .ConfigureAwait(false))
        .ToHashSet(StringComparer.Ordinal);

    public async Task<IReadOnlyList<Ticket>> EmExecucaoAtivaDoResponsavelAsync(Guid responsavelId, Guid excetoTicketId, CancellationToken ct)
    {
        var candidatos = await db.Tickets.AsSplitQuery()
            .Where(t => t.ResponsavelId == responsavelId && t.Id != excetoTicketId && t.Status == StatusTicket.EmAndamento)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        return candidatos.Where(t => !t.EmPausa).ToList();
    }
}

internal sealed class ConsultaPessoas(AppDbContext db) : IConsultaPessoas
{
    public Task<ResponsavelInfo?> ResponsavelAsync(Guid usuarioId, CancellationToken ct) =>
        (from u in db.Users.AsNoTracking()
         where u.Id == usuarioId
         join f in db.Filiais.AsNoTracking() on u.FilialId equals f.Id into filiais
         from f in filiais.DefaultIfEmpty()
         select new ResponsavelInfo(u.Id, u.Nome, u.Papel, u.Ativo, u.FilialId, f != null && f.Ativa))
        .SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, string>> NomesUsuariosAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        ids.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nome, ct).ConfigureAwait(false);

    public Task<string?> NomeFilialAsync(Guid filialId, CancellationToken ct) =>
        db.Filiais.AsNoTracking().Where(f => f.Id == filialId).Select(f => f.Nome).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Guid>> IdsGestorasAtivasAsync(CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .Where(u => u.Ativo && u.Papel == Papel.Gestora)
            .Select(u => u.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);
}
