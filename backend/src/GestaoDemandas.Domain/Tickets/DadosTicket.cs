using GestaoDemandas.Domain.Comum;

namespace GestaoDemandas.Domain.Tickets;

/// <summary>Dados editáveis de um ticket, já normalizados e validados.</summary>
public sealed record DadosTicket
{
    public const int TamanhoMaximoTitulo = 150;
    public const int TamanhoMaximoDescricao = 4000;

    public DadosTicket(
        string titulo,
        string? descricao,
        Prioridade prioridade,
        Periodicidade periodicidade,
        DateTimeOffset? prazo,
        IEnumerable<string>? checklist = null)
    {
        if (!Enum.IsDefined(prioridade))
        {
            throw new DomainException("Prioridade inválida.");
        }

        if (!Enum.IsDefined(periodicidade))
        {
            throw new DomainException("Periodicidade inválida.");
        }

        Titulo = Textos.Obrigatorio(titulo, TamanhoMaximoTitulo, "O título");
        Descricao = Textos.Opcional(descricao, TamanhoMaximoDescricao, "A descrição");
        Prioridade = prioridade;
        Periodicidade = periodicidade;
        Prazo = prazo;
        Checklist = Textos.Checklist(checklist);
    }

    public string Titulo { get; }

    public string? Descricao { get; }

    public Prioridade Prioridade { get; }

    public Periodicidade Periodicidade { get; }

    /// <summary>Prazo absoluto; null significa prazo indefinido.</summary>
    public DateTimeOffset? Prazo { get; }

    /// <summary>Itens iniciais do checklist (opcional).</summary>
    public IReadOnlyList<string> Checklist { get; }
}
