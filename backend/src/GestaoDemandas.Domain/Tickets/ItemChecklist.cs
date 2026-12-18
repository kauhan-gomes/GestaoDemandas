namespace GestaoDemandas.Domain.Tickets;

/// <summary>Subtarefa (item de checklist) pertencente a um ticket.</summary>
public sealed class ItemChecklist
{
    public const int TamanhoMaximoTitulo = 200;
    public const int QuantidadeMaximaItens = 30;

    /// <summary>Usado pelo EF Core para materializar a entidade.</summary>
    private ItemChecklist()
    {
        Titulo = null!;
    }

    internal ItemChecklist(int ordem, string titulo, DateTimeOffset criadoEm)
    {
        Id = Guid.CreateVersion7(criadoEm);
        Ordem = ordem;
        Titulo = titulo;
    }

    public Guid Id { get; private set; }

    public int Ordem { get; private set; }

    public string Titulo { get; private set; }

    public bool Concluido { get; private set; }

    public DateTimeOffset? ConcluidoEm { get; private set; }

    public Guid? ConcluidoPorId { get; private set; }

    internal void DefinirEstado(bool concluido, Guid atorId, DateTimeOffset agora)
    {
        Concluido = concluido;
        ConcluidoEm = concluido ? agora : null;
        ConcluidoPorId = concluido ? atorId : null;
    }

    internal void Reordenar(int novaOrdem) => Ordem = novaOrdem;
}
