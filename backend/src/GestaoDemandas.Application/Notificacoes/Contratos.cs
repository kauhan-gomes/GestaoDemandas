using GestaoDemandas.Domain.Notificacoes;

namespace GestaoDemandas.Application.Notificacoes;

public interface IRepositorioNotificacoes
{
    void Adicionar(Notificacao notificacao);

    Task<Notificacao?> ObterAsync(Guid id, CancellationToken ct);

    Task<ResumoNotificacoesDto> ListarDoUsuarioAsync(Guid usuarioId, int limite, CancellationToken ct);

    Task MarcarTodasComoLidasAsync(Guid usuarioId, DateTimeOffset agora, CancellationToken ct);
}

public sealed record NotificacaoDto(
    Guid Id,
    TipoNotificacao Tipo,
    string Titulo,
    string Mensagem,
    Guid? TicketId,
    DateTimeOffset CriadaEm,
    DateTimeOffset? LidaEm);

public sealed record ResumoNotificacoesDto(int NaoLidas, IReadOnlyList<NotificacaoDto> Itens);
