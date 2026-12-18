using GestaoDemandas.Application.Notificacoes;
using GestaoDemandas.Domain.Notificacoes;
using Microsoft.EntityFrameworkCore;

namespace GestaoDemandas.Infrastructure.Persistencia.Repositorios;

internal sealed class RepositorioNotificacoes(AppDbContext db) : IRepositorioNotificacoes
{
    public void Adicionar(Notificacao notificacao) => db.Notificacoes.Add(notificacao);

    public Task<Notificacao?> ObterAsync(Guid id, CancellationToken ct) =>
        db.Notificacoes.SingleOrDefaultAsync(n => n.Id == id, ct);

    public async Task<ResumoNotificacoesDto> ListarDoUsuarioAsync(Guid usuarioId, int limite, CancellationToken ct)
    {
        var naoLidas = await db.Notificacoes.AsNoTracking()
            .CountAsync(n => n.DestinatarioId == usuarioId && n.LidaEm == null, ct)
            .ConfigureAwait(false);

        var itens = await db.Notificacoes.AsNoTracking()
            .Where(n => n.DestinatarioId == usuarioId)
            .OrderByDescending(n => n.CriadaEm)
            .ThenByDescending(n => n.Id)
            .Take(limite)
            .Select(n => new NotificacaoDto(n.Id, n.Tipo, n.Titulo, n.Mensagem, n.TicketId, n.CriadaEm, n.LidaEm))
            .ToListAsync(ct)
            .ConfigureAwait(false);

        return new ResumoNotificacoesDto(naoLidas, itens);
    }

    public Task MarcarTodasComoLidasAsync(Guid usuarioId, DateTimeOffset agora, CancellationToken ct) =>
        db.Notificacoes
            .Where(n => n.DestinatarioId == usuarioId && n.LidaEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.LidaEm, agora), ct);
}
