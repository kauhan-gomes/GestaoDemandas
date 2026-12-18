using GestaoDemandas.Application.Comum;
using GestaoDemandas.Application.Tickets;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Notificacoes;

namespace GestaoDemandas.Application.Notificacoes;

/// <summary>Central de notificações internas (sininho) e emissão transacional nos fluxos de tickets.</summary>
public sealed class ServicoNotificacoes(
    IRepositorioNotificacoes repositorio,
    IConsultaPessoas pessoas,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    TimeProvider tempo)
{
    public const int LimitePadrao = 30;

    public Task<ResumoNotificacoesDto> ListarMinhasAsync(Ator ator, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ator);
        return repositorio.ListarDoUsuarioAsync(ator.Id, LimitePadrao, ct);
    }

    public async Task MarcarComoLidaAsync(Ator ator, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ator);
        var notificacao = await repositorio.ObterAsync(id, ct).ConfigureAwait(false);
        if (notificacao is null || notificacao.DestinatarioId != ator.Id)
        {
            throw new NaoEncontradoException("Notificação não encontrada.");
        }

        notificacao.MarcarComoLida(ator.Id, tempo.GetUtcNow());
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
    }

    public Task MarcarTodasComoLidasAsync(Ator ator, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ator);
        return repositorio.MarcarTodasComoLidasAsync(ator.Id, tempo.GetUtcNow(), ct);
    }

    public IReadOnlyList<Guid> EnfileirarParaUsuario(
        Guid destinatarioId,
        Guid? autorAcaoId,
        TipoNotificacao tipo,
        string titulo,
        string mensagem,
        Guid ticketId,
        DateTimeOffset agora)
    {
        if (destinatarioId == Guid.Empty || destinatarioId == autorAcaoId)
        {
            return [];
        }

        repositorio.Adicionar(Notificacao.Criar(
            destinatarioId,
            tipo,
            Truncar(titulo, Notificacao.TamanhoMaximoTitulo),
            Truncar(mensagem, Notificacao.TamanhoMaximoMensagem),
            ticketId,
            agora));
        return [destinatarioId];
    }

    public async Task<IReadOnlyList<Guid>> EnfileirarParaGestorasAsync(
        Guid? autorAcaoId,
        TipoNotificacao tipo,
        string titulo,
        string mensagem,
        Guid ticketId,
        DateTimeOffset agora,
        CancellationToken ct)
    {
        var gestoras = await pessoas.IdsGestorasAtivasAsync(ct).ConfigureAwait(false);
        var notificados = new List<Guid>(gestoras.Count);
        foreach (var gestoraId in gestoras)
        {
            notificados.AddRange(EnfileirarParaUsuario(gestoraId, autorAcaoId, tipo, titulo, mensagem, ticketId, agora));
        }

        return notificados;
    }

    private static string Truncar(string texto, int maximo)
    {
        var limpo = texto.Trim();
        return limpo.Length <= maximo ? limpo : string.Concat(limpo.AsSpan(0, maximo - 1), "…");
    }
}
