using GestaoDemandas.Api.Seguranca;
using GestaoDemandas.Application.Notificacoes;
using Microsoft.AspNetCore.Mvc;

namespace GestaoDemandas.Api.Controllers;

[ApiController]
[Route("api/notificacoes")]
public sealed class NotificacoesController(ServicoNotificacoes notificacoes) : ControllerBase
{
    [HttpGet]
    public Task<ResumoNotificacoesDto> ListarMinhas(CancellationToken ct) =>
        notificacoes.ListarMinhasAsync(User.ParaAtor(), ct);

    [HttpPost("{id:guid}/ler")]
    public async Task<NoContentResult> MarcarComoLida(Guid id, CancellationToken ct)
    {
        await notificacoes.MarcarComoLidaAsync(User.ParaAtor(), id, ct);
        return NoContent();
    }

    [HttpPost("ler-todas")]
    public async Task<NoContentResult> MarcarTodasComoLidas(CancellationToken ct)
    {
        await notificacoes.MarcarTodasComoLidasAsync(User.ParaAtor(), ct);
        return NoContent();
    }
}
