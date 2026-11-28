using GestaoDemandas.Application.Comum;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Tickets;

namespace GestaoDemandas.Application.Tickets;

/// <summary>Casos de uso de leitura de listas: lista com filtros e "Minha fila".</summary>
public sealed class ServicoListagemTickets(IConsultaTickets consulta, TimeProvider tempo)
{
    private static readonly StatusTicket[] Pendentes = [StatusTicket.Aberto, StatusTicket.EmAndamento, StatusTicket.EmImpedimento];

    /// <summary>Gestora vê todos; funcionário vê somente os seus (o filtro de responsável é forçado).</summary>
    public Task<Pagina<TicketResumoDto>> ListarAsync(Ator ator, FiltroTickets filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ator);
        ArgumentNullException.ThrowIfNull(filtro);
        Validar(filtro);

        var escopo = ator.EhGestora ? filtro : filtro with { ResponsavelId = ator.Id };
        return consulta.ListarAsync(escopo, tempo.GetUtcNow(), ct);
    }

    /// <summary>Tickets pendentes do próprio usuário (aberto, em andamento, em impedimento), salvo filtro de status explícito.</summary>
    public Task<Pagina<TicketResumoDto>> MinhaFilaAsync(Ator ator, FiltroTickets filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ator);
        ArgumentNullException.ThrowIfNull(filtro);
        Validar(filtro);

        var escopo = filtro with
        {
            ResponsavelId = ator.Id,
            FilialId = null,
            Status = filtro.Status is { Count: > 0 } ? filtro.Status : Pendentes,
        };
        return consulta.ListarAsync(escopo, tempo.GetUtcNow(), ct);
    }

    private static void Validar(FiltroTickets filtro)
    {
        var erros = new Dictionary<string, string[]>();
        if (filtro.Pagina < 1)
        {
            erros["pagina"] = ["A página deve ser maior ou igual a 1."];
        }

        if (filtro.TamanhoPagina is < 1 or > FiltroTickets.TamanhoMaximo)
        {
            erros["tamanhoPagina"] = [$"O tamanho da página deve estar entre 1 e {FiltroTickets.TamanhoMaximo}."];
        }

        if (filtro.De is { } de && filtro.Ate is { } ate && ate < de)
        {
            erros["ate"] = ["A data final deve ser igual ou posterior à inicial."];
        }

        if (filtro.Busca is { Length: > FiltroTickets.TamanhoMaximoBusca })
        {
            erros["busca"] = [$"A busca deve ter no máximo {FiltroTickets.TamanhoMaximoBusca} caracteres."];
        }

        if (erros.Count > 0)
        {
            throw new ValidacaoException(erros);
        }
    }
}
