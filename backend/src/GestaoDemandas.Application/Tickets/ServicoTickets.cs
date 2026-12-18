using GestaoDemandas.Application.Comum;
using GestaoDemandas.Application.Notificacoes;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Notificacoes;
using GestaoDemandas.Domain.Tickets;

namespace GestaoDemandas.Application.Tickets;

/// <summary>
/// Casos de uso de tickets. As regras de estado e permissão ficam no agregado <see cref="Ticket"/>;
/// aqui ficam o carregamento, o controle de acesso (funcionário só vê o que é seu),
/// a validação do responsável, a versão esperada e a persistência.
/// </summary>
public sealed class ServicoTickets(
    IRepositorioTickets repositorio,
    IConsultaPessoas pessoas,
    ServicoNotificacoes notificacoes,
    IPublicadorTempoReal publicador,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    TimeProvider tempo)
{
    public const string AutorSistema = "Sistema";

    public async Task<TicketDto> CriarAsync(Ator autor, NovoTicket dados, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dados);
        var responsavel = await ValidarResponsavelAsync(dados.ResponsavelId, ct).ConfigureAwait(false);

        var agora = tempo.GetUtcNow();
        var ticket = Ticket.CriarAvulso(
            new DadosTicket(dados.Titulo, dados.Descricao, dados.Prioridade, dados.Periodicidade, dados.Prazo, dados.Checklist, dados.TempoEstimadoMinutos),
            responsavel.FilialId!.Value,
            responsavel.Id,
            autor,
            agora);

        repositorio.Adicionar(ticket);
        var notificados = notificacoes.EnfileirarParaUsuario(
            responsavel.Id,
            autor.Id,
            TipoNotificacao.TicketAtribuido,
            "Nova demanda atribuída",
            ticket.Titulo,
            ticket.Id,
            agora);
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        await PublicarEventosAsync(ticket.Id, [responsavel.Id], notificados, ct).ConfigureAwait(false);
        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
    }

    public async Task<TicketDto> ObterAsync(Ator ator, Guid id, CancellationToken ct) =>
        await DetalharAsync(await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false), ct).ConfigureAwait(false);

    public async Task<IReadOnlyList<EventoTicketDto>> HistoricoAsync(Ator ator, Guid id, CancellationToken ct)
    {
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        var autores = ticket.Eventos.Where(e => e.AutorId is not null).Select(e => e.AutorId!.Value).Distinct().ToList();
        var nomes = await pessoas.NomesUsuariosAsync(autores, ct).ConfigureAwait(false);

        return ticket.Eventos
            .OrderBy(e => e.Em).ThenBy(e => e.Id)
            .Select(e => new EventoTicketDto(
                e.Tipo,
                e.Em,
                e.AutorId,
                e.AutorId is { } autorId ? nomes.GetValueOrDefault(autorId, "Usuário desconhecido") : AutorSistema,
                e.Motivo,
                e.Antes,
                e.Depois))
            .ToList();
    }

    public Task<TicketDto> EditarAsync(Ator ator, Guid id, EdicaoTicket dados, uint? versao, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dados);
        return ExecutarAsync(ator, id, versao, (t, agora) =>
            t.Editar(ator, new DadosTicket(dados.Titulo, dados.Descricao, dados.Prioridade, dados.Periodicidade, dados.Prazo, tempoEstimadoMinutos: dados.TempoEstimadoMinutos), agora), ct);
    }

    public async Task<TicketDto> ReatribuirAsync(Ator ator, Guid id, Guid novoResponsavelId, uint? versao, CancellationToken ct)
    {
        var responsavel = await ValidarResponsavelAsync(novoResponsavelId, ct).ConfigureAwait(false);
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        if (versao is { } esperada)
        {
            repositorio.ExigirVersao(ticket, esperada);
        }

        var anteriorId = ticket.ResponsavelId;
        var agora = tempo.GetUtcNow();
        ticket.Reatribuir(ator, responsavel.Id, responsavel.FilialId!.Value, agora);
        var notificados = notificacoes.EnfileirarParaUsuario(
            responsavel.Id,
            ator.Id,
            TipoNotificacao.TicketAtribuido,
            $"Ticket {CodigoTicket.De(ticket.Numero)} atribuído a você",
            ticket.Titulo,
            ticket.Id,
            agora);

        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        await PublicarEventosAsync(ticket.Id, [anteriorId, responsavel.Id], notificados, ct).ConfigureAwait(false);
        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
    }

    public Task<TicketDto> CancelarAsync(Ator ator, Guid id, string motivo, uint? versao, CancellationToken ct) =>
        ExecutarAsync(ator, id, versao, (t, agora) =>
        {
            t.Cancelar(ator, motivo, agora);
            return notificacoes.EnfileirarParaUsuario(
                t.ResponsavelId,
                ator.Id,
                TipoNotificacao.TicketCancelado,
                $"Ticket {CodigoTicket.De(t.Numero)} cancelado",
                $"{t.Titulo} — {t.Eventos[^1].Motivo}",
                t.Id,
                agora);
        }, ct);

    public Task<TicketDto> ReabrirAsync(Ator ator, Guid id, string motivo, uint? versao, CancellationToken ct) =>
        ExecutarAsync(ator, id, versao, (t, agora) =>
        {
            t.Reabrir(ator, motivo, agora);
            return notificacoes.EnfileirarParaUsuario(
                t.ResponsavelId,
                ator.Id,
                TipoNotificacao.TicketReaberto,
                $"Ticket {CodigoTicket.De(t.Numero)} reaberto",
                $"{t.Titulo} — {t.Eventos[^1].Motivo}",
                t.Id,
                agora);
        }, ct);

    public Task<TicketDto> IniciarAsync(Ator ator, Guid id, uint? versao, CancellationToken ct) =>
        ExecutarComFocoUnicoAsync(ator, id, versao, (t, agora) => t.Iniciar(ator, agora), ct);

    public Task<TicketDto> FinalizarAsync(Ator ator, Guid id, string resolucao, uint? versao, CancellationToken ct) =>
        ExecutarComNotificacaoGestorasAsync(
            ator,
            id,
            versao,
            (t, agora) => t.Finalizar(ator, resolucao, agora),
            TipoNotificacao.TicketFinalizado,
            t => $"Ticket {CodigoTicket.De(t.Numero)} concluído",
            t => $"{t.Titulo} — {t.Resolucao}",
            ct);

    public async Task<TicketDto> ComentarAsync(Ator ator, Guid id, string texto, CancellationToken ct)
    {
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        var agora = tempo.GetUtcNow();
        ticket.Comentar(ator, texto, agora);
        var comentarioLimpo = ticket.Comentarios[^1].Texto;
        var tituloNotificacao = $"Novo comentário em {CodigoTicket.De(ticket.Numero)}";

        IReadOnlyList<Guid> notificados = ator.EhGestora
            ? notificacoes.EnfileirarParaUsuario(
                ticket.ResponsavelId,
                ator.Id,
                TipoNotificacao.NovoComentario,
                tituloNotificacao,
                comentarioLimpo,
                ticket.Id,
                agora)
            : await notificacoes.EnfileirarParaGestorasAsync(
                ator.Id,
                TipoNotificacao.NovoComentario,
                tituloNotificacao,
                comentarioLimpo,
                ticket.Id,
                agora,
                ct).ConfigureAwait(false);

        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        await PublicarEventosAsync(ticket.Id, [ticket.ResponsavelId], notificados, ct).ConfigureAwait(false);
        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
    }

    public async Task<TicketDto> AdicionarItemChecklistAsync(Ator ator, Guid id, string titulo, CancellationToken ct)
    {
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        ticket.AdicionarItemChecklist(ator, titulo, tempo.GetUtcNow());
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        await PublicarEventosAsync(ticket.Id, [ticket.ResponsavelId], [], ct).ConfigureAwait(false);
        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
    }

    public async Task<TicketDto> AlternarItemChecklistAsync(Ator ator, Guid id, Guid itemId, bool concluido, CancellationToken ct)
    {
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        ticket.AlternarItemChecklist(ator, itemId, concluido, tempo.GetUtcNow());
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        await PublicarEventosAsync(ticket.Id, [ticket.ResponsavelId], [], ct).ConfigureAwait(false);
        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
    }

    public async Task<TicketDto> RemoverItemChecklistAsync(Ator ator, Guid id, Guid itemId, CancellationToken ct)
    {
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        ticket.RemoverItemChecklist(ator, itemId);
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        await PublicarEventosAsync(ticket.Id, [ticket.ResponsavelId], [], ct).ConfigureAwait(false);
        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
    }

    public Task<TicketDto> SinalizarImpedimentoAsync(Ator ator, Guid id, string motivo, uint? versao, CancellationToken ct) =>
        ExecutarComNotificacaoGestorasAsync(
            ator,
            id,
            versao,
            (t, agora) => t.SinalizarImpedimento(ator, motivo, agora),
            TipoNotificacao.ImpedimentoSinalizado,
            t => $"Impedimento em {CodigoTicket.De(t.Numero)}",
            t => $"{t.Titulo} — {t.Impedimentos[^1].Motivo}",
            ct);

    public Task<TicketDto> RetomarAsync(Ator ator, Guid id, uint? versao, CancellationToken ct) =>
        ExecutarComFocoUnicoAsync(ator, id, versao, (t, agora) => t.Retomar(ator, agora), ct);

    public Task<TicketDto> PausarAsync(Ator ator, Guid id, uint? versao, CancellationToken ct) =>
        ExecutarAsync(ator, id, versao, (t, agora) => t.Pausar(ator, agora), ct);

    public Task<TicketDto> RetomarPausaAsync(Ator ator, Guid id, uint? versao, CancellationToken ct) =>
        ExecutarComFocoUnicoAsync(ator, id, versao, (t, agora) => t.RetomarPausa(ator, agora), ct);

    public Task<TicketDto> AjustarHorariosAsync(
        Ator ator, Guid id, DateTimeOffset inicio, DateTimeOffset? fim, string motivo, uint? versao, CancellationToken ct) =>
        ExecutarAsync(ator, id, versao, (t, agora) => t.AjustarHorarios(ator, inicio, fim, motivo, agora), ct);

    private async Task<TicketDto> ExecutarComFocoUnicoAsync(
        Ator ator,
        Guid id,
        uint? versao,
        Action<Ticket, DateTimeOffset> acao,
        CancellationToken ct)
    {
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        if (versao is { } esperada)
        {
            repositorio.ExigirVersao(ticket, esperada);
        }

        var agora = tempo.GetUtcNow();
        acao(ticket, agora);

        var autoPausados = new List<Ticket>();
        if (ticket.Status == StatusTicket.EmAndamento && !ticket.EmPausa)
        {
            var emExecucao = await repositorio.EmExecucaoAtivaDoResponsavelAsync(ticket.ResponsavelId, ticket.Id, ct).ConfigureAwait(false);
            foreach (var outro in emExecucao)
            {
                if (!outro.EmPausa)
                {
                    outro.Pausar(ator, agora, $"Pausado automaticamente ao focar em {CodigoTicket.De(ticket.Numero)}");
                    autoPausados.Add(outro);
                }
            }
        }

        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        await PublicarEventosAsync(ticket.Id, [ticket.ResponsavelId], [], ct).ConfigureAwait(false);
        foreach (var pausado in autoPausados)
        {
            await publicador.PublicarTicketAlteradoAsync(pausado.Id, [pausado.ResponsavelId], ct).ConfigureAwait(false);
        }

        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
    }

    private Task<TicketDto> ExecutarAsync(Ator ator, Guid id, uint? versao, Action<Ticket, DateTimeOffset> acao, CancellationToken ct) =>
        ExecutarAsync(ator, id, versao, (t, agora) =>
        {
            acao(t, agora);
            return [];
        }, ct);

    private async Task<TicketDto> ExecutarAsync(
        Ator ator,
        Guid id,
        uint? versao,
        Func<Ticket, DateTimeOffset, IReadOnlyList<Guid>> acao,
        CancellationToken ct)
    {
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        if (versao is { } esperada)
        {
            repositorio.ExigirVersao(ticket, esperada);
        }

        var notificados = acao(ticket, tempo.GetUtcNow());
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        await PublicarEventosAsync(ticket.Id, [ticket.ResponsavelId], notificados, ct).ConfigureAwait(false);
        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
    }

    private async Task<TicketDto> ExecutarComNotificacaoGestorasAsync(
        Ator ator,
        Guid id,
        uint? versao,
        Action<Ticket, DateTimeOffset> acao,
        TipoNotificacao tipo,
        Func<Ticket, string> titulo,
        Func<Ticket, string> mensagem,
        CancellationToken ct)
    {
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        if (versao is { } esperada)
        {
            repositorio.ExigirVersao(ticket, esperada);
        }

        var agora = tempo.GetUtcNow();
        acao(ticket, agora);
        var notificados = await notificacoes.EnfileirarParaGestorasAsync(ator.Id, tipo, titulo(ticket), mensagem(ticket), ticket.Id, agora, ct).ConfigureAwait(false);
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        await PublicarEventosAsync(ticket.Id, [ticket.ResponsavelId], notificados, ct).ConfigureAwait(false);
        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
    }

    private async Task PublicarEventosAsync(
        Guid ticketId,
        IReadOnlyCollection<Guid> usuariosAfetados,
        IReadOnlyCollection<Guid> destinatariosNotificados,
        CancellationToken ct)
    {
        await publicador.PublicarTicketAlteradoAsync(ticketId, usuariosAfetados, ct).ConfigureAwait(false);
        if (destinatariosNotificados.Count > 0)
        {
            await publicador.PublicarNotificacoesAsync(destinatariosNotificados, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Funcionário só acessa tickets em que é o responsável; os demais "não existem" para ele (404).</summary>
    private async Task<Ticket> ObterAcessivelAsync(Ator ator, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ator);
        var ticket = await repositorio.ObterAsync(id, ct).ConfigureAwait(false);
        return ticket is not null && (ator.EhGestora || ticket.ResponsavelId == ator.Id)
            ? ticket
            : throw new NaoEncontradoException("Ticket não encontrado.");
    }

    private Task<ResponsavelInfo> ValidarResponsavelAsync(Guid usuarioId, CancellationToken ct) =>
        ValidacaoResponsavel.ValidarAsync(pessoas, usuarioId, ct);

    private async Task<TicketDto> DetalharAsync(Ticket t, CancellationToken ct)
    {
        var idsUsuarios = t.Comentarios.Select(c => c.AutorId).Append(t.ResponsavelId).Distinct().ToList();
        var nomes = await pessoas.NomesUsuariosAsync(idsUsuarios, ct).ConfigureAwait(false);
        var filial = await pessoas.NomeFilialAsync(t.FilialId, ct).ConfigureAwait(false);

        var minutosPausados = CalcularMinutosPausadosAcumulados(t);
        var pausaAtualInicio = ObterPausaAtualInicio(t);

        return new TicketDto(
            t.Id,
            t.Numero,
            CodigoTicket.De(t.Numero),
            t.Titulo,
            t.Descricao,
            t.Status,
            t.Prioridade,
            t.Periodicidade,
            t.Prazo,
            t.EstaAtrasado(tempo.GetUtcNow()),
            t.FilialId,
            filial ?? string.Empty,
            t.ResponsavelId,
            nomes.GetValueOrDefault(t.ResponsavelId, string.Empty),
            t.IniciadoEm,
            t.FinalizadoEm,
            t.Resolucao,
            t.ModeloRecorrenteId,
            t.CriadoEm,
            repositorio.Versao(t),
            t.Impedimentos.OrderBy(i => i.InicioEm).Select(i => new ImpedimentoDto(i.Motivo, i.InicioEm, i.FimEm)).ToList(),
            t.Comentarios
                .OrderBy(c => c.Em).ThenBy(c => c.Id)
                .Select(c => new ComentarioTicketDto(
                    c.Id,
                    c.AutorId,
                    nomes.GetValueOrDefault(c.AutorId, "Usuário desconhecido"),
                    c.Texto,
                    c.Em))
                .ToList(),
            t.Checklist
                .OrderBy(i => i.Ordem).ThenBy(i => i.Id)
                .Select(i => new ItemChecklistDto(i.Id, i.Ordem, i.Titulo, i.Concluido, i.ConcluidoEm))
                .ToList(),
            t.EmPausa,
            t.TempoEstimadoMinutos,
            minutosPausados,
            pausaAtualInicio,
            t.Pausas
                .OrderBy(p => p.InicioEm)
                .Select(p => new PausaDto(p.InicioEm, p.FimEm, p.Observacao))
                .ToList());
    }

    public static int CalcularMinutosPausadosAcumulados(Ticket t)
    {
        ArgumentNullException.ThrowIfNull(t);
        if (t.IniciadoEm is not { } inicio)
        {
            return 0;
        }

        var totalSegundos = 0.0;
        foreach (var imp in t.Impedimentos)
        {
            if (imp.FimEm is { } fim && fim > inicio)
            {
                var de = imp.InicioEm > inicio ? imp.InicioEm : inicio;
                if (fim > de)
                {
                    totalSegundos += (fim - de).TotalSeconds;
                }
            }
        }

        foreach (var pausa in t.Pausas)
        {
            if (pausa.FimEm is { } fim && fim > inicio)
            {
                var de = pausa.InicioEm > inicio ? pausa.InicioEm : inicio;
                if (fim > de)
                {
                    totalSegundos += (fim - de).TotalSeconds;
                }
            }
        }

        return (int)Math.Round(totalSegundos / 60.0, MidpointRounding.AwayFromZero);
    }

    public static DateTimeOffset? ObterPausaAtualInicio(Ticket t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return t.Status switch
        {
            StatusTicket.EmAndamento => t.Pausas.SingleOrDefault(p => p.EmAberto)?.InicioEm,
            StatusTicket.EmImpedimento when t.IniciadoEm is not null => t.Impedimentos.SingleOrDefault(i => i.EmAberto)?.InicioEm,
            _ => null,
        };
    }
}
