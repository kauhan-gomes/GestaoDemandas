using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;
using GestaoDemandas.Domain.Tickets;

namespace GestaoDemandas.Application.Modelos;

public interface IRepositorioModelos
{
    Task<ModeloRecorrente?> ObterAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<ModeloRecorrente>> ListarAsync(Guid? filialId, Guid? responsavelId, bool? ativo, CancellationToken ct);

    void Adicionar(ModeloRecorrente modelo);
}

/// <summary>Configuração de um modelo vinda da tela (validada pelo domínio ao virar regras).</summary>
public sealed record ConfiguracaoModelo(
    string Titulo,
    string? Descricao,
    Prioridade Prioridade,
    Frequencia Frequencia,
    DayOfWeek? DiaSemana,
    int? DiaMes,
    bool SomenteDiasUteis,
    TipoPrazo TipoPrazo,
    int? PrazoDias,
    TimeOnly? PrazoHora,
    bool PrazoEmDiasUteis,
    DateOnly DataInicio,
    DateOnly? DataFim,
    IReadOnlyList<string>? Checklist = null,
    int? TempoEstimadoMinutos = null)
{
    public DadosModelo ParaDominio() => new(
        Titulo,
        Descricao,
        Prioridade,
        RegraRecorrencia.Criar(Frequencia, DiaSemana, DiaMes, SomenteDiasUteis),
        RegraPrazo.Criar(TipoPrazo, PrazoDias, PrazoHora, PrazoEmDiasUteis),
        DataInicio,
        DataFim,
        Checklist,
        TempoEstimadoMinutos);
}

public sealed record ModeloDto(
    Guid Id,
    string Titulo,
    string? Descricao,
    Prioridade Prioridade,
    Frequencia Frequencia,
    DayOfWeek? DiaSemana,
    int? DiaMes,
    bool SomenteDiasUteis,
    TipoPrazo TipoPrazo,
    int? PrazoDias,
    TimeOnly? PrazoHora,
    bool PrazoEmDiasUteis,
    DateOnly DataInicio,
    DateOnly? DataFim,
    bool Ativo,
    Guid FilialId,
    string FilialNome,
    Guid ResponsavelId,
    string ResponsavelNome,
    DateTimeOffset CriadoEm,
    IReadOnlyList<string> Checklist,
    int? TempoEstimadoMinutos = null);

public sealed record PreviaGeracaoDto(string ChavePeriodo, DateOnly DataGeracao, DateTimeOffset InstanteGeracao, DateTimeOffset? Prazo);
