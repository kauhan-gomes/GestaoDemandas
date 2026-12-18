using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;

namespace GestaoDemandas.Domain.Tickets;

/// <summary>
/// Modelo que gera tickets automaticamente (diário, semanal ou mensal) para um responsável.
/// Só a gestora cria e altera modelos.
/// </summary>
public sealed class ModeloRecorrente
{
    /// <summary>Usado pelo EF Core para materializar a entidade.</summary>
    private ModeloRecorrente()
    {
        Titulo = null!;
        Regra = null!;
        RegraPrazo = null!;
        Checklist = [];
    }

    private ModeloRecorrente(Guid id, DadosModelo dados, Guid filialId, Guid responsavelId, Guid criadoPorId, DateTimeOffset criadoEm)
    {
        Id = id;
        Titulo = dados.Titulo;
        Descricao = dados.Descricao;
        Prioridade = dados.Prioridade;
        Regra = dados.Regra;
        RegraPrazo = dados.RegraPrazo;
        DataInicio = dados.DataInicio;
        DataFim = dados.DataFim;
        Checklist = dados.Checklist;
        TempoEstimadoMinutos = dados.TempoEstimadoMinutos;
        FilialId = filialId;
        ResponsavelId = responsavelId;
        CriadoPorId = criadoPorId;
        CriadoEm = criadoEm;
        Ativo = true;
    }

    public Guid Id { get; private set; }

    public string Titulo { get; private set; }

    public string? Descricao { get; private set; }

    public Prioridade Prioridade { get; private set; }

    public RegraRecorrencia Regra { get; private set; }

    public RegraPrazo RegraPrazo { get; private set; }

    public DateOnly DataInicio { get; private set; }

    public DateOnly? DataFim { get; private set; }

    public IReadOnlyList<string> Checklist { get; private set; }

    public int? TempoEstimadoMinutos { get; private set; }

    public Guid FilialId { get; private set; }

    public Guid ResponsavelId { get; private set; }

    public bool Ativo { get; private set; }

    public Guid CriadoPorId { get; private set; }

    public DateTimeOffset CriadoEm { get; private set; }

    public static ModeloRecorrente Criar(DadosModelo dados, Guid filialId, Guid responsavelId, Ator autor, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(dados);
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("criar modelos recorrentes");
        Ids.GarantirFilialEResponsavel(filialId, responsavelId);

        return new ModeloRecorrente(Guid.CreateVersion7(agora), dados, filialId, responsavelId, autor.Id, agora);
    }

    public void Atualizar(Ator autor, DadosModelo dados)
    {
        ArgumentNullException.ThrowIfNull(autor);
        ArgumentNullException.ThrowIfNull(dados);
        autor.GarantirGestora("alterar modelos recorrentes");

        Titulo = dados.Titulo;
        Descricao = dados.Descricao;
        Prioridade = dados.Prioridade;
        Regra = dados.Regra;
        RegraPrazo = dados.RegraPrazo;
        DataInicio = dados.DataInicio;
        DataFim = dados.DataFim;
        Checklist = dados.Checklist;
        TempoEstimadoMinutos = dados.TempoEstimadoMinutos;
    }

    public void Reatribuir(Ator autor, Guid responsavelId, Guid filialId)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("reatribuir modelos recorrentes");
        Ids.GarantirFilialEResponsavel(filialId, responsavelId);

        ResponsavelId = responsavelId;
        FilialId = filialId;
    }

    public void Pausar(Ator autor)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("pausar modelos recorrentes");
        Ativo = false;
    }

    public void Ativar(Ator autor)
    {
        ArgumentNullException.ThrowIfNull(autor);
        autor.GarantirGestora("ativar modelos recorrentes");
        Ativo = true;
    }

    /// <summary>Ocorrências devidas no intervalo, limitadas à vigência do modelo. Modelo pausado não tem ocorrências.</summary>
    public IReadOnlyList<Ocorrencia> OcorrenciasDevidas(CalendarioFilial calendario, DateOnly de, DateOnly ate)
    {
        if (!Ativo)
        {
            return [];
        }

        var inicio = de < DataInicio ? DataInicio : de;
        var fim = DataFim is { } dataFim && dataFim < ate ? dataFim : ate;

        return fim < inicio ? [] : AgendaRecorrencia.Ocorrencias(Regra, calendario, inicio, fim);
    }
}
