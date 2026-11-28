namespace GestaoDemandas.Domain.Tickets;

/// <summary>
/// Registro imutável de auditoria de um ticket (somente inserção).
/// Guarda quem fez, quando, o motivo (quando exigido) e os valores antes/depois.
/// </summary>
public sealed class EventoTicket
{
    /// <summary>Usado pelo EF Core para materializar a entidade.</summary>
    private EventoTicket()
    {
        Antes = null!;
        Depois = null!;
    }

    internal EventoTicket(
        TipoEventoTicket tipo,
        Guid? autorId,
        DateTimeOffset em,
        string? motivo,
        IReadOnlyDictionary<string, string?> antes,
        IReadOnlyDictionary<string, string?> depois)
    {
        Id = Guid.CreateVersion7(em);
        Tipo = tipo;
        AutorId = autorId;
        Em = em;
        Motivo = motivo;
        Antes = antes;
        Depois = depois;
    }

    public Guid Id { get; private set; }

    public TipoEventoTicket Tipo { get; private set; }

    /// <summary>Usuário que executou a ação; null quando gerado pelo sistema.</summary>
    public Guid? AutorId { get; private set; }

    public DateTimeOffset Em { get; private set; }

    public string? Motivo { get; private set; }

    public IReadOnlyDictionary<string, string?> Antes { get; private set; }

    public IReadOnlyDictionary<string, string?> Depois { get; private set; }
}
