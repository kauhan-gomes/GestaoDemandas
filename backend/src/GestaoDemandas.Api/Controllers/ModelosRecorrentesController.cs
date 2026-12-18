using System.ComponentModel.DataAnnotations;
using GestaoDemandas.Api.Seguranca;
using GestaoDemandas.Application.Modelos;
using GestaoDemandas.Application.Recorrencia;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;
using GestaoDemandas.Domain.Tickets;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestaoDemandas.Api.Controllers;

public sealed record ConfiguracaoModeloRequest(
    [Required, MaxLength(150)] string Titulo,
    [MaxLength(4000)] string? Descricao,
    [Required, EnumDataType(typeof(Prioridade))] Prioridade Prioridade,
    [Required, EnumDataType(typeof(Frequencia))] Frequencia Frequencia,
    [EnumDataType(typeof(DayOfWeek))] DayOfWeek? DiaSemana,
    int? DiaMes,
    bool SomenteDiasUteis,
    [Required, EnumDataType(typeof(TipoPrazo))] TipoPrazo TipoPrazo,
    int? PrazoDias,
    TimeOnly? PrazoHora,
    bool PrazoEmDiasUteis,
    [Required] DateOnly DataInicio,
    DateOnly? DataFim,
    IReadOnlyList<string>? Checklist = null,
    [Range(5, 2400)] int? TempoEstimadoMinutos = null)
{
    public ConfiguracaoModelo ParaConfiguracao() => new(
        Titulo, Descricao, Prioridade, Frequencia, DiaSemana, DiaMes, SomenteDiasUteis,
        TipoPrazo, PrazoDias, PrazoHora, PrazoEmDiasUteis, DataInicio, DataFim, Checklist, TempoEstimadoMinutos);
}

public sealed record CriarModeloRequest(
    [Required, MaxLength(150)] string Titulo,
    [MaxLength(4000)] string? Descricao,
    [Required, EnumDataType(typeof(Prioridade))] Prioridade Prioridade,
    [Required, EnumDataType(typeof(Frequencia))] Frequencia Frequencia,
    [EnumDataType(typeof(DayOfWeek))] DayOfWeek? DiaSemana,
    int? DiaMes,
    bool SomenteDiasUteis,
    [Required, EnumDataType(typeof(TipoPrazo))] TipoPrazo TipoPrazo,
    int? PrazoDias,
    TimeOnly? PrazoHora,
    bool PrazoEmDiasUteis,
    [Required] DateOnly DataInicio,
    DateOnly? DataFim,
    [Required] Guid ResponsavelId,
    IReadOnlyList<string>? Checklist = null,
    [Range(5, 2400)] int? TempoEstimadoMinutos = null)
{
    public ConfiguracaoModelo ParaConfiguracao() => new(
        Titulo, Descricao, Prioridade, Frequencia, DiaSemana, DiaMes, SomenteDiasUteis,
        TipoPrazo, PrazoDias, PrazoHora, PrazoEmDiasUteis, DataInicio, DataFim, Checklist, TempoEstimadoMinutos);
}

public sealed record ReatribuirModeloRequest([Required] Guid ResponsavelId);

[ApiController]
[Route("api/modelos-recorrentes")]
[Authorize(Policy = Politicas.Gestora)]
public sealed class ModelosRecorrentesController(ServicoModelos modelos, ServicoGeracaoRecorrente gerador) : ControllerBase
{
    /// <summary>Executa a geração agora (além da execução automática periódica). Idempotente.</summary>
    [HttpPost("gerar-agora")]
    public Task<ResultadoGeracao> GerarAgora(CancellationToken ct) => gerador.GerarPendentesAsync(ct);

    [HttpGet]
    public Task<IReadOnlyList<ModeloDto>> Listar([FromQuery] Guid? filialId, [FromQuery] Guid? responsavelId, [FromQuery] bool? ativo, CancellationToken ct) =>
        modelos.ListarAsync(filialId, responsavelId, ativo, ct);

    [HttpGet("{id:guid}")]
    public Task<ModeloDto> Obter(Guid id, CancellationToken ct) => modelos.ObterAsync(id, ct);

    [HttpPost]
    public async Task<CreatedAtActionResult> Criar(CriarModeloRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var criado = await modelos.CriarAsync(User.ParaAtor(), request.ParaConfiguracao(), request.ResponsavelId, ct);
        return CreatedAtAction(nameof(Obter), new { id = criado.Id }, criado);
    }

    /// <summary>Próximas gerações para a configuração informada (antes ou depois de salvar).</summary>
    [HttpPost("previa")]
    public Task<IReadOnlyList<PreviaGeracaoDto>> Previa(CriarModeloRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return modelos.PreviaAsync(request.ParaConfiguracao(), request.ResponsavelId, ct);
    }

    [HttpPut("{id:guid}")]
    public Task<ModeloDto> Atualizar(Guid id, ConfiguracaoModeloRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return modelos.AtualizarAsync(User.ParaAtor(), id, request.ParaConfiguracao(), ct);
    }

    [HttpPost("{id:guid}/reatribuir")]
    public Task<ModeloDto> Reatribuir(Guid id, ReatribuirModeloRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return modelos.ReatribuirAsync(User.ParaAtor(), id, request.ResponsavelId, ct);
    }

    [HttpPost("{id:guid}/pausar")]
    public async Task<NoContentResult> Pausar(Guid id, CancellationToken ct)
    {
        await modelos.PausarAsync(User.ParaAtor(), id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/ativar")]
    public async Task<NoContentResult> Ativar(Guid id, CancellationToken ct)
    {
        await modelos.AtivarAsync(User.ParaAtor(), id, ct);
        return NoContent();
    }
}
