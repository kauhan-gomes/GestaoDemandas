using System.Net;
using System.Net.Http.Json;
using GestaoDemandas.Api.IntegrationTests.Infra;
using Shouldly;
using static GestaoDemandas.Api.IntegrationTests.Infra.ClienteApiExtensions;
using static GestaoDemandas.Api.IntegrationTests.Tickets.CenarioTickets;

namespace GestaoDemandas.Api.IntegrationTests.Tickets;

[Collection(ColecaoBanco.Nome)]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "O cenário é descartado em IAsyncLifetime.DisposeAsync (xUnit).")]
public sealed class TicketsComandosTests(BancoDeTestes banco) : IAsyncLifetime
{
    private CenarioTickets _c = null!;

    public async Task InitializeAsync() => _c = await CenarioTickets.CriarAsync(banco);

    public async Task DisposeAsync() => await _c.DisposeAsync();

    [Fact]
    public async Task GestoraCriaTicketAvulsoNaFilaDoFuncionario()
    {
        var prazo = DateTimeOffset.UtcNow.AddDays(1);

        var ticket = await _c.CriarTicketAsync(_c.AnaId, prazo);

        ticket.Numero.ShouldBeGreaterThan(0);
        ticket.Codigo.ShouldBe($"TK-{ticket.Numero:D6}");
        ticket.Status.ShouldBe("Aberto");
        ticket.Prioridade.ShouldBe("Alta");
        ticket.ResponsavelId.ShouldBe(_c.AnaId);
        ticket.ResponsavelNome.ShouldBe("Ana");
        ticket.FilialId.ShouldBe(_c.FilialId); // a filial vem do responsável
        ticket.FilialNome.ShouldBe("Filial Centro");
        ticket.Prazo!.Value.ShouldBe(prazo, TimeSpan.FromMilliseconds(1));
        ticket.Atrasado.ShouldBeFalse();
        ticket.Versao.ShouldBeGreaterThan(0u);
    }

    [Fact]
    public async Task TicketSemPrazoEhAceito()
    {
        (await _c.CriarTicketAsync(_c.AnaId, prazo: null)).Prazo.ShouldBeNull();
    }

    [Fact]
    public async Task ResponsavelDeveSerFuncionarioAtivo()
    {
        using var gestoraResponsavel = await CriarAsync(_c.GestoraId);
        using var inexistente = await CriarAsync(Guid.NewGuid());
        (await _c.Gestora.PostAsync($"/api/usuarios/{_c.BrunoId}/desativar", null)).EnsureSuccessStatusCode();
        using var inativo = await CriarAsync(_c.BrunoId);

        gestoraResponsavel.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        inexistente.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        inativo.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task DadosInvalidosSaoRejeitados()
    {
        using var prazoPassado = await CriarAsync(_c.AnaId, prazo: DateTimeOffset.UtcNow.AddHours(-1));
        using var semTitulo = await CriarAsync(_c.AnaId, titulo: "");
        using var prioridadeInvalida = await _c.Gestora.PostAsJsonAsync("/api/tickets", new
        {
            titulo = "X", prioridade = "Altissima", periodicidade = "Avulso", responsavelId = _c.AnaId,
        }, Json);

        prazoPassado.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        semTitulo.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        prioridadeInvalida.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task FuncionarioNaoCriaNemGerenciaTickets()
    {
        var ticket = await _c.CriarTicketAsync(_c.AnaId);

        using var criar = await _c.Ana.PostAsJsonAsync("/api/tickets", new
        {
            titulo = "X", prioridade = "Baixa", periodicidade = "Avulso", responsavelId = _c.AnaId,
        }, Json);
        using var cancelar = await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/cancelar", new { motivo = "Não quero" }, Json);
        using var reatribuir = await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/reatribuir", new { responsavelId = _c.BrunoId }, Json);

        criar.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        cancelar.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        reatribuir.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ResponsavelExecutaOFluxoCompletoComHistorico()
    {
        var ticket = await _c.CriarTicketAsync(_c.AnaId);

        await LerAsync(await _c.Ana.PostAsync($"/api/tickets/{ticket.Id}/iniciar", null));
        var impedido = await LerAsync(await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/impedimento", new { motivo = "Aguardando fornecedor" }, Json));
        impedido.Status.ShouldBe("EmImpedimento");
        await LerAsync(await _c.Ana.PostAsync($"/api/tickets/{ticket.Id}/retomar", null));
        var concluido = await LerAsync(await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/finalizar", new { resolucao = "Caixa conferido e relatório enviado." }, Json));
        concluido.Status.ShouldBe("Concluido");
        concluido.Resolucao.ShouldBe("Caixa conferido e relatório enviado.");

        var ajustado = await LerAsync(await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/ajustar-horarios", new
        {
            inicio = concluido.IniciadoEm!.Value.AddMinutes(-30),
            fim = concluido.FinalizadoEm,
            motivo = "Esqueci de iniciar no sistema",
        }, Json));
        ajustado.IniciadoEm!.Value.ShouldBe(concluido.IniciadoEm.Value.AddMinutes(-30), TimeSpan.FromMilliseconds(1));
        ajustado.Impedimentos.ShouldHaveSingleItem().Motivo.ShouldBe("Aguardando fornecedor");

        var historico = (await _c.Ana.GetFromJsonAsync<List<EventoResposta>>($"/api/tickets/{ticket.Id}/historico", Json))!;
        historico.Select(e => e.Tipo).ShouldBe(
            ["Criado", "Iniciado", "ImpedimentoSinalizado", "Retomado", "Finalizado", "HorariosAjustados"]);
        historico[0].AutorNome.ShouldBe("Gestora de Teste");
        historico[1].AutorNome.ShouldBe("Ana");
        historico[^1].Motivo.ShouldBe("Esqueci de iniciar no sistema");
        historico[^1].Antes.ShouldContainKey("IniciadoEm");
    }

    [Fact]
    public async Task FuncionarioNaoVeNemExecutaTicketDeOutro()
    {
        var ticketDaAna = await _c.CriarTicketAsync(_c.AnaId);

        using var obter = await _c.Bruno.GetAsync($"/api/tickets/{ticketDaAna.Id}");
        using var historico = await _c.Bruno.GetAsync($"/api/tickets/{ticketDaAna.Id}/historico");
        using var iniciar = await _c.Bruno.PostAsync($"/api/tickets/{ticketDaAna.Id}/iniciar", null);

        obter.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        historico.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        iniciar.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GestoraVeMasNaoExecutaTicketDoFuncionario()
    {
        var ticket = await _c.CriarTicketAsync(_c.AnaId);

        using var obter = await _c.Gestora.GetAsync($"/api/tickets/{ticket.Id}");
        using var iniciar = await _c.Gestora.PostAsync($"/api/tickets/{ticket.Id}/iniciar", null);

        obter.StatusCode.ShouldBe(HttpStatusCode.OK);
        iniciar.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task TransicoesInvalidasEMotivoAusenteSaoRejeitados()
    {
        var ticket = await _c.CriarTicketAsync(_c.AnaId);

        using var finalizarSemIniciar = await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/finalizar", new { resolucao = "Concluído sem iniciar" }, Json);
        using var impedimentoSemMotivo = await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/impedimento", new { motivo = "" }, Json);
        using var retomarSemImpedimento = await _c.Ana.PostAsync($"/api/tickets/{ticket.Id}/retomar", null);

        finalizarSemIniciar.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        impedimentoSemMotivo.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        retomarSemImpedimento.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        // Finalizar exige relato do que foi feito (>= 3 caracteres).
        await LerAsync(await _c.Ana.PostAsync($"/api/tickets/{ticket.Id}/iniciar", null));
        using var semResolucao = await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/finalizar", new { resolucao = "" }, Json);
        using var resolucaoCurta = await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/finalizar", new { resolucao = "ok" }, Json);
        semResolucao.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        resolucaoCurta.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task ResponsavelEGestoraRegistramComentariosComIsolamentoEValidacao()
    {
        var ticket = await _c.CriarTicketAsync(_c.AnaId);

        var comAna = await LerAsync(await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/comentarios", new { texto = "Separei os comprovantes do período." }, Json));
        comAna.Comentarios.ShouldHaveSingleItem();
        comAna.Comentarios[0].AutorNome.ShouldBe("Ana");
        comAna.Comentarios[0].Texto.ShouldBe("Separei os comprovantes do período.");

        var comGestora = await LerAsync(await _c.Gestora.PostAsJsonAsync($"/api/tickets/{ticket.Id}/comentarios", new { texto = "Perfeito, pode seguir para fechamento." }, Json));
        comGestora.Comentarios.Count.ShouldBe(2);
        comGestora.Comentarios[1].AutorNome.ShouldBe("Gestora de Teste");

        // Outro funcionário não pode comentar nem ver o ticket (404).
        using var outro = await _c.Bruno.PostAsJsonAsync($"/api/tickets/{ticket.Id}/comentarios", new { texto = "Tentativa indevida" }, Json);
        outro.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Texto vazio retorna 400.
        using var vazio = await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/comentarios", new { texto = "" }, Json);
        vazio.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Ticket cancelado não aceita novos comentários (422).
        await LerAsync(await _c.Gestora.PostAsJsonAsync($"/api/tickets/{ticket.Id}/cancelar", new { motivo = "Demanda cancelada" }, Json));
        using var aposCancelar = await _c.Gestora.PostAsJsonAsync($"/api/tickets/{ticket.Id}/comentarios", new { texto = "Comentário tardio" }, Json);
        aposCancelar.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task ChecklistCompletoComCriacaoAlternanciaAdicaoRemocaoEResumoNaFila()
    {
        using var criar = await _c.Gestora.PostAsJsonAsync("/api/tickets", new
        {
            titulo = "Fechamento com checklist",
            descricao = "Rotina da loja",
            prioridade = "Alta",
            periodicidade = "Avulso",
            responsavelId = _c.AnaId,
            checklist = new List<string> { "Conferir caixa", "Validar Pix" },
        }, Json);
        criar.StatusCode.ShouldBe(HttpStatusCode.Created);
        var ticket = (await criar.Content.ReadFromJsonAsync<TicketResposta>(Json))!;
        ticket.Checklist.Count.ShouldBe(2);

        // Gestora adiciona um terceiro item.
        var comTres = await LerAsync(await _c.Gestora.PostAsJsonAsync($"/api/tickets/{ticket.Id}/checklist", new { titulo = "Salvar relatório" }, Json));
        comTres.Checklist.Count.ShouldBe(3);

        // Ana marca o primeiro item como concluído.
        var item1 = comTres.Checklist[0].Id;
        var aposMarcar = await LerAsync(await _c.Ana.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/checklist/{item1}", new { concluido = true }, Json));
        aposMarcar.Checklist[0].Concluido.ShouldBeTrue();
        aposMarcar.Checklist[0].ConcluidoEm.ShouldNotBeNull();

        // Bruno (outro funcionário) recebe 404.
        using var outro = await _c.Bruno.PatchAsJsonAsync($"/api/tickets/{ticket.Id}/checklist/{item1}", new { concluido = false }, Json);
        outro.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Funcionário não pode adicionar nem remover itens (403).
        using var addProibido = await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/checklist", new { titulo = "Extra" }, Json);
        using var delProibido = await _c.Ana.DeleteAsync($"/api/tickets/{ticket.Id}/checklist/{item1}");
        addProibido.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        delProibido.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Gestora remove o segundo item -> ficam 2 itens (1 concluído de 2).
        var item2 = comTres.Checklist[1].Id;
        var aposRemover = await LerAsync(await _c.Gestora.DeleteAsync($"/api/tickets/{ticket.Id}/checklist/{item2}"));
        aposRemover.Checklist.Select(i => (i.Ordem, i.Titulo, i.Concluido)).ShouldBe([
            (0, "Conferir caixa", true),
            (1, "Salvar relatório", false),
        ]);

        // Listagem / Minha fila reflete ChecklistTotal=2 e ChecklistConcluidos=1.
        using var filaResp = await _c.Ana.GetAsync("/api/tickets/minha-fila");
        filaResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var filaJson = await filaResp.Content.ReadAsStringAsync();
        filaJson.ShouldContain("\"checklistTotal\":2");
        filaJson.ShouldContain("\"checklistConcluidos\":1");
    }

    [Fact]
    public async Task FluxoDeTicketEmiteNotificacoesIsoladasPorDestinatarioEPermiteLeitura()
    {
        var ticket = await _c.CriarTicketAsync(_c.AnaId, titulo: "Conferência de estoque");

        // Ana recebeu notificação de atribuição; Bruno não recebeu nada.
        var notifAna = await LerNotificacoesAsync(_c.Ana);
        notifAna.NaoLidas.ShouldBe(1);
        notifAna.Itens[0].Tipo.ShouldBe("TicketAtribuido");
        notifAna.Itens[0].TicketId.ShouldBe(ticket.Id);
        (await LerNotificacoesAsync(_c.Bruno)).NaoLidas.ShouldBe(0);

        // Bruno não pode marcar notificação da Ana como lida (404).
        using var tentativaBruno = await _c.Bruno.PostAsync($"/api/notificacoes/{notifAna.Itens[0].Id}/ler", null);
        tentativaBruno.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Ana marca como lida -> NaoLidas zera.
        using var lerUma = await _c.Ana.PostAsync($"/api/notificacoes/{notifAna.Itens[0].Id}/ler", null);
        lerUma.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await LerNotificacoesAsync(_c.Ana)).NaoLidas.ShouldBe(0);

        // Ana sinaliza impedimento e comenta -> Gestora recebe 2 notificações não lidas.
        await LerAsync(await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/impedimento", new { motivo = "Sistema fora do ar" }, Json));
        await LerAsync(await _c.Ana.PostAsJsonAsync($"/api/tickets/{ticket.Id}/comentarios", new { texto = "TI já acionada." }, Json));

        var notifGestora = await LerNotificacoesAsync(_c.Gestora);
        notifGestora.NaoLidas.ShouldBe(2);
        notifGestora.Itens.Select(i => i.Tipo).ShouldContain("ImpedimentoSinalizado");
        notifGestora.Itens.Select(i => i.Tipo).ShouldContain("NovoComentario");

        // Gestora marca todas como lidas.
        using var lerTodas = await _c.Gestora.PostAsync("/api/notificacoes/ler-todas", null);
        lerTodas.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await LerNotificacoesAsync(_c.Gestora)).NaoLidas.ShouldBe(0);
    }

    [Fact]
    public async Task ControleDeFocoAutoPausaTicketAnteriorEExibeLotacaoDaEquipe()
    {
        using var criar1 = await _c.Gestora.PostAsJsonAsync("/api/tickets", new
        {
            titulo = "Demanda A",
            prioridade = "Alta",
            periodicidade = "Avulso",
            responsavelId = _c.AnaId,
            tempoEstimadoMinutos = 60,
        }, Json);
        criar1.StatusCode.ShouldBe(HttpStatusCode.Created);
        var t1 = (await criar1.Content.ReadFromJsonAsync<TicketResposta>(Json))!;
        t1.TempoEstimadoMinutos.ShouldBe(60);

        using var criar2 = await _c.Gestora.PostAsJsonAsync("/api/tickets", new
        {
            titulo = "Demanda B",
            prioridade = "Media",
            periodicidade = "Avulso",
            responsavelId = _c.AnaId,
            tempoEstimadoMinutos = 30,
        }, Json);
        criar2.StatusCode.ShouldBe(HttpStatusCode.Created);
        var t2 = (await criar2.Content.ReadFromJsonAsync<TicketResposta>(Json))!;

        // Ana inicia Demanda A.
        var t1Iniciado = await LerAsync(await _c.Ana.PostAsync($"/api/tickets/{t1.Id}/iniciar", null));
        t1Iniciado.Status.ShouldBe("EmAndamento");
        t1Iniciado.EmPausa.ShouldBeFalse();

        // Ao iniciar Demanda B, Demanda A é pausada automaticamente (foco único).
        var t2Iniciado = await LerAsync(await _c.Ana.PostAsync($"/api/tickets/{t2.Id}/iniciar", null));
        t2Iniciado.Status.ShouldBe("EmAndamento");
        t2Iniciado.EmPausa.ShouldBeFalse();

        var t1AposTroca = await LerAsync(await _c.Ana.GetAsync($"/api/tickets/{t1.Id}"));
        t1AposTroca.Status.ShouldBe("EmAndamento");
        t1AposTroca.EmPausa.ShouldBeTrue();
        t1AposTroca.PausaAtualInicioEm.ShouldNotBeNull();

        // Carga da equipe reflete 1 em execução, 1 pausado e 90 min estimados para Ana; 0 para Bruno.
        var cargas = (await _c.Gestora.GetFromJsonAsync<List<CargaResposta>>("/api/usuarios/carga", Json))!;
        var cargaAna = cargas.Single(c => c.UsuarioId == _c.AnaId);
        cargaAna.EmExecucao.ShouldBe(1);
        cargaAna.Pausados.ShouldBe(1);
        cargaAna.NaFila.ShouldBe(0);
        cargaAna.MinutosEstimadosPendentes.ShouldBe(90);

        var cargaBruno = cargas.Single(c => c.UsuarioId == _c.BrunoId);
        cargaBruno.EmExecucao.ShouldBe(0);
        cargaBruno.Pausados.ShouldBe(0);
        cargaBruno.NaFila.ShouldBe(0);
        cargaBruno.MinutosEstimadosPendentes.ShouldBe(0);

        // Quando Ana retoma a pausa da Demanda A, Demanda B é pausada automaticamente.
        var t1Retomado = await LerAsync(await _c.Ana.PostAsync($"/api/tickets/{t1.Id}/retomar-pausa", null));
        t1Retomado.EmPausa.ShouldBeFalse();
        var t2AposTroca = await LerAsync(await _c.Ana.GetAsync($"/api/tickets/{t2.Id}"));
        t2AposTroca.EmPausa.ShouldBeTrue();
    }

    private sealed record CargaResposta(Guid UsuarioId, int EmExecucao, int Pausados, int NaFila, int Atrasados, int MinutosEstimadosPendentes);

    private sealed record NotificacaoItemResposta(Guid Id, string Tipo, string Titulo, string Mensagem, Guid? TicketId, DateTimeOffset CriadaEm, DateTimeOffset? LidaEm);

    private sealed record ResumoNotificacoesResposta(int NaoLidas, List<NotificacaoItemResposta> Itens);

    private static async Task<ResumoNotificacoesResposta> LerNotificacoesAsync(HttpClient cliente)
    {
        using var resp = await cliente.GetAsync("/api/notificacoes");
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await resp.Content.ReadFromJsonAsync<ResumoNotificacoesResposta>(Json))!;
    }

    [Fact]
    public async Task GestoraEditaReatribuiCancelaEReabre()
    {
        var ticket = await _c.CriarTicketAsync(_c.AnaId);

        var editado = await LerAsync(await _c.Gestora.PutAsJsonAsync($"/api/tickets/{ticket.Id}", new
        {
            titulo = "Conferir caixa e cofre", descricao = (string?)null, prioridade = "Urgente", periodicidade = "Avulso", prazo = (DateTimeOffset?)null,
        }, Json));
        editado.Titulo.ShouldBe("Conferir caixa e cofre");
        editado.Prioridade.ShouldBe("Urgente");

        var reatribuido = await LerAsync(await _c.Gestora.PostAsJsonAsync($"/api/tickets/{ticket.Id}/reatribuir", new { responsavelId = _c.BrunoId }, Json));
        reatribuido.ResponsavelNome.ShouldBe("Bruno");
        (await _c.Ana.GetAsync($"/api/tickets/{ticket.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _c.Bruno.GetAsync($"/api/tickets/{ticket.Id}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var cancelado = await LerAsync(await _c.Gestora.PostAsJsonAsync($"/api/tickets/{ticket.Id}/cancelar", new { motivo = "Demanda duplicada" }, Json));
        cancelado.Status.ShouldBe("Cancelado");
        using var reabrirCancelado = await _c.Gestora.PostAsJsonAsync($"/api/tickets/{ticket.Id}/reabrir", new { motivo = "Engano" }, Json);
        reabrirCancelado.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        var outro = await _c.CriarTicketAsync(_c.AnaId, titulo: "Outro");
        await LerAsync(await _c.Ana.PostAsync($"/api/tickets/{outro.Id}/iniciar", null));
        await LerAsync(await _c.Ana.PostAsJsonAsync($"/api/tickets/{outro.Id}/finalizar", new { resolucao = "Primeira entrega concluída." }, Json));
        var reaberto = await LerAsync(await _c.Gestora.PostAsJsonAsync($"/api/tickets/{outro.Id}/reabrir", new { motivo = "Refazer conferência" }, Json));
        reaberto.Status.ShouldBe("EmAndamento");
        reaberto.FinalizadoEm.ShouldBeNull();
    }

    [Fact]
    public async Task VersaoDesatualizadaNoIfMatchRetorna409()
    {
        var ticket = await _c.CriarTicketAsync(_c.AnaId);
        using var detalhe = await _c.Ana.GetAsync($"/api/tickets/{ticket.Id}");
        var etagLido = detalhe.Headers.ETag!.Tag;
        etagLido.ShouldBe($"\"{ticket.Versao}\"");

        // Enquanto a Ana olha a tela, a gestora altera o ticket.
        await LerAsync(await _c.Gestora.PutAsJsonAsync($"/api/tickets/{ticket.Id}", new
        {
            titulo = "Título novo", prioridade = "Baixa", periodicidade = "Avulso",
        }, Json));

        using var desatualizado = new HttpRequestMessage(HttpMethod.Post, $"/api/tickets/{ticket.Id}/iniciar");
        desatualizado.Headers.TryAddWithoutValidation("If-Match", etagLido);
        using var conflito = await _c.Ana.SendAsync(desatualizado);
        conflito.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        using var atual = await _c.Ana.GetAsync($"/api/tickets/{ticket.Id}");
        using var comVersaoAtual = new HttpRequestMessage(HttpMethod.Post, $"/api/tickets/{ticket.Id}/iniciar");
        comVersaoAtual.Headers.TryAddWithoutValidation("If-Match", atual.Headers.ETag!.Tag);
        (await LerAsync(await _c.Ana.SendAsync(comVersaoAtual))).Status.ShouldBe("EmAndamento");
    }

    [Fact]
    public async Task IfMatchInvalidoRetorna400ETicketInexistente404()
    {
        var ticket = await _c.CriarTicketAsync(_c.AnaId);
        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/tickets/{ticket.Id}/iniciar");
        req.Headers.TryAddWithoutValidation("If-Match", "\"abc\"");

        using var invalido = await _c.Ana.SendAsync(req);
        using var inexistente = await _c.Gestora.GetAsync($"/api/tickets/{Guid.NewGuid()}");

        invalido.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        inexistente.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private Task<HttpResponseMessage> CriarAsync(Guid responsavelId, DateTimeOffset? prazo = null, string titulo = "Conferir caixa") =>
        _c.Gestora.PostAsJsonAsync("/api/tickets", new
        {
            titulo, prioridade = "Media", periodicidade = "Avulso", prazo, responsavelId,
        }, Json);
}
