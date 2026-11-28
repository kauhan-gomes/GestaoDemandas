using System.ComponentModel.DataAnnotations;
using GestaoDemandas.Api.Seguranca;
using GestaoDemandas.Application.Filiais;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestaoDemandas.Api.Controllers;

public sealed record ExpedienteRequest(
    [Required, EnumDataType(typeof(DayOfWeek))] DayOfWeek Dia,
    [Required] TimeOnly Inicio,
    [Required] TimeOnly Fim);

public sealed record CriarFilialRequest(
    [Required, MaxLength(80)] string Nome,
    [MaxLength(64)] string? FusoHorario,
    [Required, MinLength(1), MaxLength(7)] IReadOnlyList<ExpedienteRequest> Expedientes);

public sealed record RenomearFilialRequest([Required, MaxLength(80)] string Nome);

public sealed record ExpedienteFilialRequest([Required, MinLength(1), MaxLength(7)] IReadOnlyList<ExpedienteRequest> Expedientes);

public sealed record DataSemExpedienteRequest(
    [Required] DateOnly Data,
    [Required, MaxLength(100)] string Descricao);

[ApiController]
[Route("api/filiais")]
[Authorize(Policy = Politicas.Gestora)]
public sealed class FiliaisController(ServicoFiliais filiais) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<FilialResumoDto>> Listar([FromQuery] bool? ativa, CancellationToken ct) =>
        filiais.ListarAsync(ativa, ct);

    [HttpGet("{id:guid}")]
    public Task<FilialDto> Obter(Guid id, CancellationToken ct) => filiais.ObterAsync(id, ct);

    [HttpPost]
    public async Task<CreatedAtActionResult> Criar(CriarFilialRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var criada = await filiais.CriarAsync(
            User.ParaAtor(), new NovaFilial(request.Nome, request.FusoHorario, ParaDto(request.Expedientes)), ct);
        return CreatedAtAction(nameof(Obter), new { id = criada.Id }, criada);
    }

    [HttpPut("{id:guid}")]
    public Task<FilialDto> Renomear(Guid id, RenomearFilialRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return filiais.RenomearAsync(User.ParaAtor(), id, request.Nome, ct);
    }

    [HttpPut("{id:guid}/expediente")]
    public Task<FilialDto> DefinirExpediente(Guid id, ExpedienteFilialRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return filiais.DefinirExpedienteAsync(User.ParaAtor(), id, ParaDto(request.Expedientes), ct);
    }

    [HttpPost("{id:guid}/datas-sem-expediente")]
    public Task<FilialDto> AdicionarDataSemExpediente(Guid id, DataSemExpedienteRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return filiais.AdicionarDataSemExpedienteAsync(User.ParaAtor(), id, request.Data, request.Descricao, ct);
    }

    [HttpDelete("{id:guid}/datas-sem-expediente/{data}")]
    public Task<FilialDto> RemoverDataSemExpediente(Guid id, DateOnly data, CancellationToken ct) =>
        filiais.RemoverDataSemExpedienteAsync(User.ParaAtor(), id, data, ct);

    [HttpPost("{id:guid}/desativar")]
    public async Task<NoContentResult> Desativar(Guid id, CancellationToken ct)
    {
        await filiais.DesativarAsync(User.ParaAtor(), id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/ativar")]
    public async Task<NoContentResult> Ativar(Guid id, CancellationToken ct)
    {
        await filiais.AtivarAsync(User.ParaAtor(), id, ct);
        return NoContent();
    }

    private static List<ExpedienteDto> ParaDto(IReadOnlyList<ExpedienteRequest> expedientes) =>
        expedientes.Select(e => new ExpedienteDto(e.Dia, e.Inicio, e.Fim)).ToList();
}
