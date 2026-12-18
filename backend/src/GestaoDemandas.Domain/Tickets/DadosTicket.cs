using GestaoDemandas.Domain.Comum;

namespace GestaoDemandas.Domain.Tickets;

/// <summary>Dados editáveis de um ticket, já normalizados e validados.</summary>
public sealed record DadosTicket
{
    public const int TamanhoMaximoTitulo = 150;
    public const int TamanhoMaximoDescricao = 4000;
    public const int TempoEstimadoMinimoMinutos = 5;
    public const int TempoEstimadoMaximoMinutos = 2400;

    public DadosTicket(
        string titulo,
        string? descricao,
        Prioridade prioridade,
        Periodicidade periodicidade,
        DateTimeOffset? prazo,
        IEnumerable<string>? checklist = null,
        int? tempoEstimadoMinutos = null)
    {
        if (!Enum.IsDefined(prioridade))
        {
            throw new DomainException("Prioridade inválida.");
        }

        if (!Enum.IsDefined(periodicidade))
        {
            throw new DomainException("Periodicidade inválida.");
        }

        ValidarTempoEstimado(tempoEstimadoMinutos);

        Titulo = Textos.Obrigatorio(titulo, TamanhoMaximoTitulo, "O título");
        Descricao = Textos.Opcional(descricao, TamanhoMaximoDescricao, "A descrição");
        Prioridade = prioridade;
        Periodicidade = periodicidade;
        Prazo = prazo;
        Checklist = Textos.Checklist(checklist);
        TempoEstimadoMinutos = tempoEstimadoMinutos;
    }

    public string Titulo { get; }

    public string? Descricao { get; }

    public Prioridade Prioridade { get; }

    public Periodicidade Periodicidade { get; }

    /// <summary>Prazo absoluto; null significa prazo indefinido.</summary>
    public DateTimeOffset? Prazo { get; }

    /// <summary>Itens iniciais do checklist (opcional).</summary>
    public IReadOnlyList<string> Checklist { get; }

    /// <summary>Tempo estimado de execução em minutos (5..2400); null quando não estimado.</summary>
    public int? TempoEstimadoMinutos { get; }

    internal static void ValidarTempoEstimado(int? minutos)
    {
        if (minutos is { } m && (m < TempoEstimadoMinimoMinutos || m > TempoEstimadoMaximoMinutos))
        {
            throw new DomainException(
                $"O tempo estimado deve estar entre {TempoEstimadoMinimoMinutos} e {TempoEstimadoMaximoMinutos} minutos.");
        }
    }
}
