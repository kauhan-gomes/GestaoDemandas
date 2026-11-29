using GestaoDemandas.Api.Seguranca;
using GestaoDemandas.Application.Dashboard;
using Microsoft.AspNetCore.Mvc;

namespace GestaoDemandas.Api.Controllers;

public sealed class DashboardQuery
{
    public DateTimeOffset? De { get; init; }

    public DateTimeOffset? Ate { get; init; }

    public Guid? FilialId { get; init; }

    public Guid? ResponsavelId { get; init; }

    public FiltroDashboard ParaFiltro() => new(De, Ate, FilialId, ResponsavelId);
}

/// <summary>Indicadores do dashboard. Gestora vê todas as filiais/responsáveis; funcionário só vê os próprios números.</summary>
[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController(ServicoDashboard dashboard) : ControllerBase
{
    [HttpGet]
    public Task<DashboardDto> Obter([FromQuery] DashboardQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        return dashboard.ObterAsync(User.ParaAtor(), query.ParaFiltro(), ct);
    }
}
