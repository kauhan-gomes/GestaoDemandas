using GestaoDemandas.Domain.Filiais;

namespace GestaoDemandas.Application.Filiais;

public interface IRepositorioFiliais
{
    Task<IReadOnlyList<Filial>> ListarAsync(bool? ativa, CancellationToken ct);

    Task<Filial?> ObterAsync(Guid id, CancellationToken ct);

    /// <summary>Verifica se o nome já é usado por outra filial (sem diferenciar maiúsculas).</summary>
    Task<bool> NomeEmUsoAsync(string nome, Guid? ignorarId, CancellationToken ct);

    void Adicionar(Filial filial);
}

public sealed record ExpedienteDto(DayOfWeek Dia, TimeOnly Inicio, TimeOnly Fim);

public sealed record DataSemExpedienteDto(DateOnly Data, string Descricao);

public sealed record FilialResumoDto(Guid Id, string Nome, string FusoHorario, bool Ativa);

public sealed record FilialDto(
    Guid Id,
    string Nome,
    string FusoHorario,
    bool Ativa,
    IReadOnlyList<ExpedienteDto> Expedientes,
    IReadOnlyList<DataSemExpedienteDto> DatasSemExpediente);

public sealed record NovaFilial(string Nome, string? FusoHorario, IReadOnlyList<ExpedienteDto> Expedientes);
