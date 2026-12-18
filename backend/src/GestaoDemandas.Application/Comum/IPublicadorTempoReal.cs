namespace GestaoDemandas.Application.Comum;

/// <summary>Publica eventos em tempo real após a confirmação transacional no banco (implementado via SignalR na API).</summary>
public interface IPublicadorTempoReal
{
    Task PublicarTicketAlteradoAsync(Guid ticketId, IReadOnlyCollection<Guid> usuariosAfetados, CancellationToken ct);

    Task PublicarNotificacoesAsync(IReadOnlyCollection<Guid> destinatarios, CancellationToken ct);
}

public sealed class PublicadorTempoRealNulo : IPublicadorTempoReal
{
    public static readonly PublicadorTempoRealNulo Instancia = new();

    public Task PublicarTicketAlteradoAsync(Guid ticketId, IReadOnlyCollection<Guid> usuariosAfetados, CancellationToken ct) =>
        Task.CompletedTask;

    public Task PublicarNotificacoesAsync(IReadOnlyCollection<Guid> destinatarios, CancellationToken ct) =>
        Task.CompletedTask;
}
