using GestaoDemandas.Api.Seguranca;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace GestaoDemandas.Api.TempoReal;

/// <summary>
/// Hub SignalR unidirecional (servidor -> cliente) para atualização em tempo real de tickets e notificações.
/// Exige JWT válido com senha definitiva (herda a DefaultPolicy).
/// </summary>
[Authorize]
public sealed class DemandasHub : Hub
{
    public const string Rota = "/hubs/demandas";
    public const string GrupoGestoras = "papel:Gestora";
    public const string EventoTicketAlterado = "ticketAlterado";
    public const string EventoNotificacoesAtualizadas = "notificacoesAtualizadas";

    public static string GrupoUsuario(Guid usuarioId) => $"usuario:{usuarioId:D}";

    public override async Task OnConnectedAsync()
    {
        var ator = Context.User!.ParaAtor();
        await Groups.AddToGroupAsync(Context.ConnectionId, GrupoUsuario(ator.Id), Context.ConnectionAborted).ConfigureAwait(false);
        if (ator.EhGestora)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, GrupoGestoras, Context.ConnectionAborted).ConfigureAwait(false);
        }

        await base.OnConnectedAsync().ConfigureAwait(false);
    }
}
