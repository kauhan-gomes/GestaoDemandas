using System.ComponentModel.DataAnnotations;
using System.Globalization;
using GestaoDemandas.Api.Seguranca;
using GestaoDemandas.Application.Comum;
using GestaoDemandas.Application.Tickets;
using GestaoDemandas.Domain.Tickets;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GestaoDemandas.Api.Controllers;

public sealed record CriarTicketRequest(
    [Required, MaxLength(150)] string Titulo,
    [MaxLength(4000)] string? Descricao,
    [Required, EnumDataType(typeof(Prioridade))] Prioridade Prioridade,
    [Required, EnumDataType(typeof(Periodicidade))] Periodicidade Periodicidade,
    DateTimeOffset? Prazo,
    [Required] Guid ResponsavelId);

public sealed record EditarTicketRequest(
    [Required, MaxLength(150)] string Titulo,
    [MaxLength(4000)] string? Descricao,
    [Required, EnumDataType(typeof(Prioridade))] Prioridade Prioridade,
    [Required, EnumDataType(typeof(Periodicidade))] Periodicidade Periodicidade,
    DateTimeOffset? Prazo);

public sealed record ReatribuirTicketRequest([Required] Guid ResponsavelId);

public sealed record MotivoRequest([Required, MaxLength(500)] string Motivo);

public sealed record AjustarHorariosRequest(
    [Required] DateTimeOffset Inicio,
    DateTimeOffset? Fim,
    [Required, MaxLength(500)] string Motivo);

/// <summary>
/// Tickets. Comandos aceitam o cabeçalho opcional If-Match com a versão (ETag) lida:
/// se outra pessoa alterou o ticket nesse meio-tempo, a resposta é 409.
/// </summary>
[ApiController]
[Route("api/tickets")]
public sealed class TicketsController(ServicoTickets tickets) : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = Politicas.Gestora)]
    public async Task<CreatedAtActionResult> Criar(CriarTicketRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var criado = await tickets.CriarAsync(
            User.ParaAtor(),
            new NovoTicket(request.Titulo, request.Descricao, request.Prioridade, request.Periodicidade, request.Prazo, request.ResponsavelId),
            ct);
        DefinirETag(criado);
        return CreatedAtAction(nameof(Obter), new { id = criado.Id }, criado);
    }

    [HttpGet("{id:guid}")]
    public async Task<TicketDto> Obter(Guid id, CancellationToken ct) =>
        DefinirETag(await tickets.ObterAsync(User.ParaAtor(), id, ct));

    [HttpGet("{id:guid}/historico")]
    public Task<IReadOnlyList<EventoTicketDto>> Historico(Guid id, CancellationToken ct) =>
        tickets.HistoricoAsync(User.ParaAtor(), id, ct);

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Politicas.Gestora)]
    public async Task<TicketDto> Editar(Guid id, EditarTicketRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var edicao = new EdicaoTicket(request.Titulo, request.Descricao, request.Prioridade, request.Periodicidade, request.Prazo);
        return DefinirETag(await tickets.EditarAsync(User.ParaAtor(), id, edicao, VersaoEsperada(), ct));
    }

    [HttpPost("{id:guid}/reatribuir")]
    [Authorize(Policy = Politicas.Gestora)]
    public async Task<TicketDto> Reatribuir(Guid id, ReatribuirTicketRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return DefinirETag(await tickets.ReatribuirAsync(User.ParaAtor(), id, request.ResponsavelId, VersaoEsperada(), ct));
    }

    [HttpPost("{id:guid}/cancelar")]
    [Authorize(Policy = Politicas.Gestora)]
    public async Task<TicketDto> Cancelar(Guid id, MotivoRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return DefinirETag(await tickets.CancelarAsync(User.ParaAtor(), id, request.Motivo, VersaoEsperada(), ct));
    }

    [HttpPost("{id:guid}/reabrir")]
    [Authorize(Policy = Politicas.Gestora)]
    public async Task<TicketDto> Reabrir(Guid id, MotivoRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return DefinirETag(await tickets.ReabrirAsync(User.ParaAtor(), id, request.Motivo, VersaoEsperada(), ct));
    }

    [HttpPost("{id:guid}/iniciar")]
    public async Task<TicketDto> Iniciar(Guid id, CancellationToken ct) =>
        DefinirETag(await tickets.IniciarAsync(User.ParaAtor(), id, VersaoEsperada(), ct));

    [HttpPost("{id:guid}/finalizar")]
    public async Task<TicketDto> Finalizar(Guid id, CancellationToken ct) =>
        DefinirETag(await tickets.FinalizarAsync(User.ParaAtor(), id, VersaoEsperada(), ct));

    [HttpPost("{id:guid}/impedimento")]
    public async Task<TicketDto> SinalizarImpedimento(Guid id, MotivoRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return DefinirETag(await tickets.SinalizarImpedimentoAsync(User.ParaAtor(), id, request.Motivo, VersaoEsperada(), ct));
    }

    [HttpPost("{id:guid}/retomar")]
    public async Task<TicketDto> Retomar(Guid id, CancellationToken ct) =>
        DefinirETag(await tickets.RetomarAsync(User.ParaAtor(), id, VersaoEsperada(), ct));

    [HttpPost("{id:guid}/ajustar-horarios")]
    public async Task<TicketDto> AjustarHorarios(Guid id, AjustarHorariosRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return DefinirETag(await tickets.AjustarHorariosAsync(
            User.ParaAtor(), id, request.Inicio, request.Fim, request.Motivo, VersaoEsperada(), ct));
    }

    private TicketDto DefinirETag(TicketDto ticket)
    {
        Response.Headers.ETag = string.Create(CultureInfo.InvariantCulture, $"\"{ticket.Versao}\"");
        return ticket;
    }

    /// <summary>Lê o If-Match ("123" ou W/"123"). Ausente = sem verificação de versão.</summary>
    private uint? VersaoEsperada()
    {
        var valor = Request.Headers.IfMatch.ToString();
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        var limpo = valor.Trim();
        if (limpo.StartsWith("W/", StringComparison.Ordinal))
        {
            limpo = limpo[2..];
        }

        return uint.TryParse(limpo.Trim('"'), NumberStyles.None, CultureInfo.InvariantCulture, out var versao)
            ? versao
            : throw new ValidacaoException(new Dictionary<string, string[]> { ["If-Match"] = ["Versão inválida."] });
    }
}
