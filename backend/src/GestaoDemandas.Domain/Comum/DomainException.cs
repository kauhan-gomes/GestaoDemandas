namespace GestaoDemandas.Domain.Comum;

/// <summary>Violação de uma regra de negócio do domínio (integrada ao kernel Kauhan.Backend.Domain).</summary>
public sealed class DomainException : Kauhan.Backend.Domain.DomainException
{
    public DomainException()
    {
    }

    public DomainException(string message)
        : base(message)
    {
    }

    public DomainException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
