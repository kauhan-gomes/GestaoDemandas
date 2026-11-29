using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Tickets;

namespace GestaoDemandas.Application.Dashboard;

public sealed record FiltroDashboard(DateTimeOffset? De, DateTimeOffset? Ate, Guid? FilialId, Guid? ResponsavelId);

public sealed record ImpedimentoBruto(string Motivo, DateTimeOffset InicioEm, DateTimeOffset? FimEm);

public sealed record TicketDashboardBruto(
    StatusTicket Status,
    DateTimeOffset? Prazo,
    DateTimeOffset? IniciadoEm,
    DateTimeOffset? FinalizadoEm,
    Guid FilialId,
    Guid ResponsavelId,
    IReadOnlyList<ImpedimentoBruto> Impedimentos);

public sealed record DadosDashboardBrutos(
    IReadOnlyList<TicketDashboardBruto> Tickets,
    IReadOnlyDictionary<Guid, string> NomesFiliais,
    IReadOnlyDictionary<Guid, CalendarioFilial> CalendariosFiliais,
    IReadOnlyDictionary<Guid, string> NomesUsuarios);

public interface IConsultaDashboard
{
    Task<DadosDashboardBrutos> ConsultarAsync(FiltroDashboard filtro, CancellationToken ct);
}

public sealed record MotivoImpedimentoResumoDto(string Motivo, int Quantidade);

public sealed record ResumoPorGrupoDto(Guid Id, string Nome, int Total, int Concluidos, int Atrasados, int EmImpedimento);

public sealed record DashboardDto(
    int Total,
    int Abertos,
    int EmAndamento,
    int EmImpedimento,
    int Concluidos,
    int Cancelados,
    int Atrasados,
    int ConcluidosComPrazo,
    int ConcluidosNoPrazo,
    double? PercentualNoPrazo,
    double? TempoMedioCorridoMinutos,
    double? TempoMedioUtilLiquidoMinutos,
    IReadOnlyList<MotivoImpedimentoResumoDto> TopMotivosImpedimento,
    IReadOnlyList<ResumoPorGrupoDto> PorFilial,
    IReadOnlyList<ResumoPorGrupoDto> PorResponsavel);
