using GestaoDemandas.Application.Comum;
using Microsoft.AspNetCore.SignalR;

namespace GestaoDemandas.Api.TempoReal;

internal sealed class PublicadorSignalR(IHubContext<DemandasHub> hub) : IPublicadorTempoReal
{
    public Task PublicarTicketAlteradoAsync(Guid ticketId, IReadOnlyCollection<Guid> usuariosAfetados, CancellationToken ct)
    {
        var grupos = usuariosAfetados
            .Where(id => id != Guid.Empty)
            .Distinct()
            .Select(DemandasHub.GrupoUsuario)
            .Append(DemandasHub.GrupoGestoras)
            .ToList();

        return hub.Clients.Groups(grupos).SendAsync(DemandasHub.EventoTicketAlterado, new { ticketId }, ct);
    }

    public Task PublicarNotificacoesAsync(IReadOnlyCollection<Guid> destinatarios, CancellationToken ct)
    {
        var grupos = destinatarios
            .Where(id => id != Guid.Empty)
            .Distinct()
            .Select(DemandasHub.GrupoUsuario)
            .ToList();

        return grupos.Count == 0
            ? Task.CompletedTask
            : hub.Clients.Groups(grupos).SendAsync(DemandasHub.EventoNotificacoesAtualizadas, ct);
    }
}
