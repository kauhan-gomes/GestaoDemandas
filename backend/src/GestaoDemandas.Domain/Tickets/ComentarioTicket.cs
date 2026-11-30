namespace GestaoDemandas.Domain.Tickets;

/// <summary>Registro de andamento ou observação feito pelo responsável ou pela gestora no ticket.</summary>
public sealed class ComentarioTicket
{
    /// <summary>Usado pelo EF Core para materializar a entidade.</summary>
    private ComentarioTicket()
    {
        Texto = null!;
    }

    internal ComentarioTicket(Guid autorId, string texto, DateTimeOffset em)
    {
        Id = Guid.CreateVersion7(em);
        AutorId = autorId;
        Texto = texto;
        Em = em;
    }

    public Guid Id { get; private set; }

    public Guid AutorId { get; private set; }

    public string Texto { get; private set; }

    public DateTimeOffset Em { get; private set; }
}
