namespace GestaoDemandas.Domain.Tickets;

/// <summary>Período em que o ticket ficou impedido (algo bloqueava a conclusão ou se aguardava algo).</summary>
public sealed class Impedimento
{
    /// <summary>Usado pelo EF Core para materializar a entidade.</summary>
    private Impedimento()
    {
        Motivo = null!;
    }

    internal Impedimento(string motivo, DateTimeOffset inicioEm)
    {
        Id = Guid.CreateVersion7(inicioEm);
        Motivo = motivo;
        InicioEm = inicioEm;
    }

    public Guid Id { get; private set; }

    public string Motivo { get; private set; }

    public DateTimeOffset InicioEm { get; private set; }

    public DateTimeOffset? FimEm { get; private set; }

    public bool EmAberto => FimEm is null;

    internal void Encerrar(DateTimeOffset fimEm) => FimEm = fimEm;
}
