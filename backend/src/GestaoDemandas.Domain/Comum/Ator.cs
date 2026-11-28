namespace GestaoDemandas.Domain.Comum;

/// <summary>Usuário autenticado que executa uma ação no domínio.</summary>
public sealed record Ator
{
    public Ator(Guid id, Papel papel)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("Ator inválido.");
        }

        if (!Enum.IsDefined(papel))
        {
            throw new DomainException("Papel inválido.");
        }

        Id = id;
        Papel = papel;
    }

    public Guid Id { get; }

    public Papel Papel { get; }

    public bool EhGestora => Papel == Papel.Gestora;

    internal void GarantirGestora(string acao)
    {
        if (!EhGestora)
        {
            throw new DomainException($"Somente a gestora pode {acao}.");
        }
    }
}
