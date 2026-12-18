using GestaoDemandas.Application.Comum;
using GestaoDemandas.Domain.Comum;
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
    IUnidadeDeTrabalho unidadeDeTrabalho,
    TimeProvider tempo)
{
    public const string AutorSistema = "Sistema";

    public async Task<TicketDto> CriarAsync(Ator autor, NovoTicket dados, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dados);
        var responsavel = await ValidarResponsavelAsync(dados.ResponsavelId, ct).ConfigureAwait(false);

        var ticket = Ticket.CriarAvulso(
            new DadosTicket(dados.Titulo, dados.Descricao, dados.Prioridade, dados.Periodicidade, dados.Prazo, dados.Checklist),
            responsavel.FilialId!.Value,
            responsavel.Id,
            autor,
            tempo.GetUtcNow());

        repositorio.Adicionar(ticket);
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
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
            t.Editar(ator, new DadosTicket(dados.Titulo, dados.Descricao, dados.Prioridade, dados.Periodicidade, dados.Prazo), agora), ct);
    }

    public async Task<TicketDto> ReatribuirAsync(Ator ator, Guid id, Guid novoResponsavelId, uint? versao, CancellationToken ct)
    {
        var responsavel = await ValidarResponsavelAsync(novoResponsavelId, ct).ConfigureAwait(false);
        return await ExecutarAsync(ator, id, versao, (t, agora) =>
            t.Reatribuir(ator, responsavel.Id, responsavel.FilialId!.Value, agora), ct).ConfigureAwait(false);
    }

    public Task<TicketDto> CancelarAsync(Ator ator, Guid id, string motivo, uint? versao, CancellationToken ct) =>
        ExecutarAsync(ator, id, versao, (t, agora) => t.Cancelar(ator, motivo, agora), ct);

    public Task<TicketDto> ReabrirAsync(Ator ator, Guid id, string motivo, uint? versao, CancellationToken ct) =>
        ExecutarAsync(ator, id, versao, (t, agora) => t.Reabrir(ator, motivo, agora), ct);

    public Task<TicketDto> IniciarAsync(Ator ator, Guid id, uint? versao, CancellationToken ct) =>
        ExecutarAsync(ator, id, versao, (t, agora) => t.Iniciar(ator, agora), ct);

    public Task<TicketDto> FinalizarAsync(Ator ator, Guid id, string resolucao, uint? versao, CancellationToken ct) =>
        ExecutarAsync(ator, id, versao, (t, agora) => t.Finalizar(ator, resolucao, agora), ct);

    public async Task<TicketDto> ComentarAsync(Ator ator, Guid id, string texto, CancellationToken ct)
    {
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        ticket.Comentar(ator, texto, tempo.GetUtcNow());
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
    }

    public async Task<TicketDto> AdicionarItemChecklistAsync(Ator ator, Guid id, string titulo, CancellationToken ct)
    {
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        ticket.AdicionarItemChecklist(ator, titulo, tempo.GetUtcNow());
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
    }

    public async Task<TicketDto> AlternarItemChecklistAsync(Ator ator, Guid id, Guid itemId, bool concluido, CancellationToken ct)
    {
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        ticket.AlternarItemChecklist(ator, itemId, concluido, tempo.GetUtcNow());
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
    }

    public async Task<TicketDto> RemoverItemChecklistAsync(Ator ator, Guid id, Guid itemId, CancellationToken ct)
    {
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        ticket.RemoverItemChecklist(ator, itemId);
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
    }

    public Task<TicketDto> SinalizarImpedimentoAsync(Ator ator, Guid id, string motivo, uint? versao, CancellationToken ct) =>
        ExecutarAsync(ator, id, versao, (t, agora) => t.SinalizarImpedimento(ator, motivo, agora), ct);

    public Task<TicketDto> RetomarAsync(Ator ator, Guid id, uint? versao, CancellationToken ct) =>
        ExecutarAsync(ator, id, versao, (t, agora) => t.Retomar(ator, agora), ct);

    public Task<TicketDto> AjustarHorariosAsync(
        Ator ator, Guid id, DateTimeOffset inicio, DateTimeOffset? fim, string motivo, uint? versao, CancellationToken ct) =>
        ExecutarAsync(ator, id, versao, (t, agora) => t.AjustarHorarios(ator, inicio, fim, motivo, agora), ct);

    private async Task<TicketDto> ExecutarAsync(Ator ator, Guid id, uint? versao, Action<Ticket, DateTimeOffset> acao, CancellationToken ct)
    {
        var ticket = await ObterAcessivelAsync(ator, id, ct).ConfigureAwait(false);
        if (versao is { } esperada)
        {
            repositorio.ExigirVersao(ticket, esperada);
        }

        acao(ticket, tempo.GetUtcNow());
        await unidadeDeTrabalho.SalvarAsync(ct).ConfigureAwait(false);
        return await DetalharAsync(ticket, ct).ConfigureAwait(false);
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
                .ToList());
    }
}
