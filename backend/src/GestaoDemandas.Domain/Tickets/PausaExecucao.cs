namespace GestaoDemandas.Domain.Tickets;

/// <summary>Período em que a execução de um ticket em andamento foi pausada (troca de foco ou pausa voluntária).</summary>
public sealed class PausaExecucao
{
    /// <summary>Usado pelo EF Core para materializar a entidade.</summary>
    private PausaExecucao()
    {
    }

    internal PausaExecucao(DateTimeOffset inicioEm, string? observacao = null)
    {
        Id = Guid.CreateVersion7(inicioEm);
        InicioEm = inicioEm;
        Observacao = observacao;
    }

    public Guid Id { get; private set; }

    public DateTimeOffset InicioEm { get; private set; }

    public DateTimeOffset? FimEm { get; private set; }

    public string? Observacao { get; private set; }

    public bool EmAberto => FimEm is null;

    internal void Encerrar(DateTimeOffset fimEm) => FimEm = fimEm;
}
