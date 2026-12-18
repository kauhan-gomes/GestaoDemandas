using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;

namespace GestaoDemandas.Domain.Tickets;

/// <summary>Dados configuráveis de um modelo recorrente, já validados.</summary>
public sealed record DadosModelo
{
    public DadosModelo(
        string titulo,
        string? descricao,
        Prioridade prioridade,
        RegraRecorrencia regra,
        RegraPrazo regraPrazo,
        DateOnly dataInicio,
        DateOnly? dataFim,
        IEnumerable<string>? checklist = null,
        int? tempoEstimadoMinutos = null)
    {
        ArgumentNullException.ThrowIfNull(regra);
        ArgumentNullException.ThrowIfNull(regraPrazo);

        if (!Enum.IsDefined(prioridade))
        {
            throw new DomainException("Prioridade inválida.");
        }

        if (dataFim < dataInicio)
        {
            throw new DomainException("A data final da vigência deve ser igual ou posterior à inicial.");
        }

        DadosTicket.ValidarTempoEstimado(tempoEstimadoMinutos);

        Titulo = Textos.Obrigatorio(titulo, DadosTicket.TamanhoMaximoTitulo, "O título");
        Descricao = Textos.Opcional(descricao, DadosTicket.TamanhoMaximoDescricao, "A descrição");
        Prioridade = prioridade;
        Regra = regra;
        RegraPrazo = regraPrazo;
        DataInicio = dataInicio;
        DataFim = dataFim;
        Checklist = Textos.Checklist(checklist);
        TempoEstimadoMinutos = tempoEstimadoMinutos;
    }

    public string Titulo { get; }

    public string? Descricao { get; }

    public Prioridade Prioridade { get; }

    public RegraRecorrencia Regra { get; }

    public RegraPrazo RegraPrazo { get; }

    public DateOnly DataInicio { get; }

    public DateOnly? DataFim { get; }

    public IReadOnlyList<string> Checklist { get; }

    public int? TempoEstimadoMinutos { get; }
}
