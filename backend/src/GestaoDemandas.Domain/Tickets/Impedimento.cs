namespace GestaoDemandas.Domain.Tickets;

/// <summary>Período em que o ticket ficou impedido (algo bloqueava a conclusão ou se aguardava algo).</summary>
public sealed class Impedimento
{
    internal Impedimento(string motivo, DateTimeOffset inicioEm)
    {
        Id = Guid.CreateVersion7(inicioEm);
        Motivo = motivo;
        InicioEm = inicioEm;
    }

    public Guid Id { get; }

    public string Motivo { get; }

    public DateTimeOffset InicioEm { get; }

    public DateTimeOffset? FimEm { get; private set; }

    public bool EmAberto => FimEm is null;

    internal void Encerrar(DateTimeOffset fimEm) => FimEm = fimEm;
}
