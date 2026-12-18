using GestaoDemandas.Domain.Comum;

namespace GestaoDemandas.Domain.Notificacoes;

public enum TipoNotificacao
{
    TicketAtribuido = 1,
    ImpedimentoSinalizado = 2,
    TicketFinalizado = 3,
    NovoComentario = 4,
    TicketReaberto = 5,
    TicketCancelado = 6,
}

/// <summary>Aviso interno entregue na central de notificações (sininho) de um usuário específico.</summary>
public sealed class Notificacao
{
    public const int TamanhoMaximoTitulo = 180;
    public const int TamanhoMaximoMensagem = 500;

    /// <summary>Usado pelo EF Core para materializar a entidade.</summary>
    private Notificacao()
    {
        Titulo = null!;
        Mensagem = null!;
    }

    private Notificacao(
        Guid id,
        Guid destinatarioId,
        TipoNotificacao tipo,
        string titulo,
        string mensagem,
        Guid? ticketId,
        DateTimeOffset criadaEm)
    {
        Id = id;
        DestinatarioId = destinatarioId;
        Tipo = tipo;
        Titulo = titulo;
        Mensagem = mensagem;
        TicketId = ticketId;
        CriadaEm = criadaEm;
    }

    public Guid Id { get; private set; }

    public Guid DestinatarioId { get; private set; }

    public TipoNotificacao Tipo { get; private set; }

    public string Titulo { get; private set; }

    public string Mensagem { get; private set; }

    public Guid? TicketId { get; private set; }

    public DateTimeOffset CriadaEm { get; private set; }

    public DateTimeOffset? LidaEm { get; private set; }

    public bool Lida => LidaEm is not null;

    public static Notificacao Criar(
        Guid destinatarioId,
        TipoNotificacao tipo,
        string titulo,
        string mensagem,
        Guid? ticketId,
        DateTimeOffset agora)
    {
        if (destinatarioId == Guid.Empty)
        {
            throw new DomainException("O destinatário da notificação é obrigatório.");
        }

        if (!Enum.IsDefined(tipo))
        {
            throw new DomainException("Tipo de notificação inválido.");
        }

        if (ticketId == Guid.Empty)
        {
            throw new DomainException("Ticket inválido na notificação.");
        }

        var tituloLimpo = Textos.Obrigatorio(titulo, TamanhoMaximoTitulo, "O título da notificação");
        var mensagemLimpa = Textos.Obrigatorio(mensagem, TamanhoMaximoMensagem, "A mensagem da notificação");

        return new Notificacao(Guid.CreateVersion7(agora), destinatarioId, tipo, tituloLimpo, mensagemLimpa, ticketId, agora);
    }

    public void MarcarComoLida(Guid usuarioId, DateTimeOffset agora)
    {
        if (usuarioId != DestinatarioId)
        {
            throw new DomainException("Somente o destinatário pode marcar a notificação como lida.");
        }

        LidaEm ??= agora;
    }
}
