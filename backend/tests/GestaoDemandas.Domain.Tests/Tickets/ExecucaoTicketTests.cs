using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Tickets;
using Shouldly;
using static GestaoDemandas.Domain.Tests.Tickets.Cenario;

namespace GestaoDemandas.Domain.Tests.Tickets;

public sealed class ExecucaoTicketTests
{
    [Fact]
    public void ResponsavelIniciaTicketAberto()
    {
        var t = NovoAvulso();
        var inicio = Mais(TimeSpan.FromMinutes(10));

        t.Iniciar(Executor, inicio);

        t.Status.ShouldBe(StatusTicket.EmAndamento);
        t.IniciadoEm.ShouldBe(inicio);
        t.Eventos[^1].Tipo.ShouldBe(TipoEventoTicket.Iniciado);
        t.Eventos[^1].AutorId.ShouldBe(Executor.Id);
    }

    [Fact]
    public void ApenasOResponsavelExecutaOTicket()
    {
        var t = NovoAvulso();

        Should.Throw<DomainException>(() => t.Iniciar(OutroExecutor, Agora));
        Should.Throw<DomainException>(() => t.Iniciar(Gestora, Agora));
        Should.Throw<DomainException>(() => t.SinalizarImpedimento(OutroExecutor, "Motivo qualquer", Agora));
    }

    [Fact]
    public void NaoIniciaTicketQueNaoEstaAberto()
    {
        Should.Throw<DomainException>(() => EmAndamento().Iniciar(Executor, Mais(TimeSpan.FromHours(1))));
        Should.Throw<DomainException>(() => Concluido().Iniciar(Executor, Mais(TimeSpan.FromHours(1))));
    }

    [Fact]
    public void ResponsavelFinalizaTicketEmAndamento()
    {
        var t = EmAndamento();
        var fim = Mais(TimeSpan.FromMinutes(50));

        t.Finalizar(Executor, "  Caixa conferido e fechado sem divergências.  ", fim);

        t.Status.ShouldBe(StatusTicket.Concluido);
        t.FinalizadoEm.ShouldBe(fim);
        t.Resolucao.ShouldBe("Caixa conferido e fechado sem divergências.");
        t.Eventos[^1].Tipo.ShouldBe(TipoEventoTicket.Finalizado);
        t.Eventos[^1].Antes["Resolucao"].ShouldBeNull();
        t.Eventos[^1].Depois["Resolucao"].ShouldBe("Caixa conferido e fechado sem divergências.");
    }

    [Fact]
    public void FinalizarExigeRelatoValidoSemAlterarTicketQuandoInvalido()
    {
        var t = EmAndamento();
        var fim = Mais(TimeSpan.FromMinutes(50));

        Should.Throw<DomainException>(() => t.Finalizar(Executor, "", fim));
        Should.Throw<DomainException>(() => t.Finalizar(Executor, "   ", fim));
        Should.Throw<DomainException>(() => t.Finalizar(Executor, "ok", fim));
        Should.Throw<DomainException>(() => t.Finalizar(Executor, new string('a', Textos.TamanhoMaximoResolucao + 1), fim));

        t.Status.ShouldBe(StatusTicket.EmAndamento);
        t.FinalizadoEm.ShouldBeNull();
        t.Resolucao.ShouldBeNull();
    }

    [Fact]
    public void RefinalizarAposReaberturaAtualizaResolucaoComAuditoria()
    {
        var t = Concluido();
        t.Reabrir(Gestora, "Faltou conferir o cofre", Mais(TimeSpan.FromHours(1)));

        t.Finalizar(Executor, "Cofre conferido e comprovante arquivado.", Mais(TimeSpan.FromHours(2)));

        t.Resolucao.ShouldBe("Cofre conferido e comprovante arquivado.");
        t.Eventos[^1].Antes["Resolucao"].ShouldBe(ResolucaoPadrao);
        t.Eventos[^1].Depois["Resolucao"].ShouldBe("Cofre conferido e comprovante arquivado.");
    }

    [Fact]
    public void NaoFinalizaTicketQueNaoFoiIniciado()
    {
        Should.Throw<DomainException>(() => NovoAvulso().Finalizar(Executor, ResolucaoPadrao, Agora));
    }

    [Fact]
    public void ImpedimentoExigeMotivo()
    {
        Should.Throw<DomainException>(() => NovoAvulso().SinalizarImpedimento(Executor, "  ", Agora));
        Should.Throw<DomainException>(() => NovoAvulso().SinalizarImpedimento(Executor, new string('x', 501), Agora));
    }

    [Fact]
    public void ImpedimentoAntesDeIniciarRetomaParaAberto()
    {
        var t = NovoAvulso();

        t.SinalizarImpedimento(Executor, "Aguardando nota fiscal", Mais(TimeSpan.FromMinutes(5)));
        t.Status.ShouldBe(StatusTicket.EmImpedimento);
        t.Retomar(Executor, Mais(TimeSpan.FromMinutes(30)));

        t.Status.ShouldBe(StatusTicket.Aberto);
        var impedimento = t.Impedimentos.ShouldHaveSingleItem();
        impedimento.Motivo.ShouldBe("Aguardando nota fiscal");
        impedimento.InicioEm.ShouldBe(Mais(TimeSpan.FromMinutes(5)));
        impedimento.FimEm.ShouldBe(Mais(TimeSpan.FromMinutes(30)));
    }

    [Fact]
    public void ImpedimentoDuranteExecucaoRetomaParaEmAndamento()
    {
        var t = EmAndamento();

        t.SinalizarImpedimento(Executor, "Sistema fora do ar", Mais(TimeSpan.FromMinutes(20)));
        t.Retomar(Executor, Mais(TimeSpan.FromMinutes(25)));

        t.Status.ShouldBe(StatusTicket.EmAndamento);
        t.Eventos.Select(e => e.Tipo).ShouldBe(
            [TipoEventoTicket.Criado, TipoEventoTicket.Iniciado, TipoEventoTicket.ImpedimentoSinalizado, TipoEventoTicket.Retomado]);
    }

    [Fact]
    public void NaoFinalizaNemSinalizaNovamenteEmImpedimento()
    {
        var t = EmAndamento();
        t.SinalizarImpedimento(Executor, "Aguardando cliente", Mais(TimeSpan.FromMinutes(20)));

        Should.Throw<DomainException>(() => t.Finalizar(Executor, ResolucaoPadrao, Mais(TimeSpan.FromMinutes(30))));
        Should.Throw<DomainException>(() => t.SinalizarImpedimento(Executor, "Outro motivo", Mais(TimeSpan.FromMinutes(30))));
    }

    [Fact]
    public void RetomarExigeEstarEmImpedimento()
    {
        Should.Throw<DomainException>(() => EmAndamento().Retomar(Executor, Mais(TimeSpan.FromHours(1))));
    }

    [Fact]
    public void AcaoComInstanteAnteriorAoUltimoEventoEhRejeitada()
    {
        var t = EmAndamento(); // iniciado em Agora + 10 min

        Should.Throw<DomainException>(() => t.Finalizar(Executor, ResolucaoPadrao, Mais(TimeSpan.FromMinutes(5))));
    }

    [Fact]
    public void ResponsavelEGestoraPodemComentarEnquantoNaoCancelado()
    {
        var t = NovoAvulso();

        t.Comentar(Executor, "  Iniciando conferência das notas  ", Mais(TimeSpan.FromMinutes(5)));
        t.Comentar(Gestora, "Priorizar as notas fiscais da manhã.", Mais(TimeSpan.FromMinutes(10)));

        t.Comentarios.Count.ShouldBe(2);
        t.Comentarios[0].AutorId.ShouldBe(Executor.Id);
        t.Comentarios[0].Texto.ShouldBe("Iniciando conferência das notas");
        t.Comentarios[1].AutorId.ShouldBe(Gestora.Id);
        t.Comentarios[1].Texto.ShouldBe("Priorizar as notas fiscais da manhã.");

        // Concluído também permite comentário (ex.: observação pós-entrega)
        var concluido = Concluido();
        concluido.Comentar(Gestora, "Conferido pela gestão.", Mais(TimeSpan.FromHours(1)));
        concluido.Comentarios.ShouldHaveSingleItem();
    }

    [Fact]
    public void ComentarRejeitaOutroFuncionarioTicketCanceladoOuTextoInvalido()
    {
        var t = EmAndamento();

        Should.Throw<DomainException>(() => t.Comentar(OutroExecutor, "Posso ver?", Mais(TimeSpan.FromMinutes(15))));
        Should.Throw<DomainException>(() => t.Comentar(Executor, "   ", Mais(TimeSpan.FromMinutes(15))));
        Should.Throw<DomainException>(() => t.Comentar(Executor, new string('x', Textos.TamanhoMaximoComentario + 1), Mais(TimeSpan.FromMinutes(15))));
        t.Comentarios.ShouldBeEmpty();

        t.Cancelar(Gestora, "Demanda duplicada", Mais(TimeSpan.FromMinutes(20)));
        Should.Throw<DomainException>(() => t.Comentar(Gestora, "Comentário após cancelamento", Mais(TimeSpan.FromMinutes(25))));
    }
}

public sealed class GestaoTicketTests
{
    [Fact]
    public void ApenasGestoraCancelaComMotivo()
    {
        var t = EmAndamento();

        Should.Throw<DomainException>(() => t.Cancelar(Executor, "Não precisa mais", Mais(TimeSpan.FromHours(1))));
        Should.Throw<DomainException>(() => t.Cancelar(Gestora, "", Mais(TimeSpan.FromHours(1))));

        t.Cancelar(Gestora, "Não precisa mais", Mais(TimeSpan.FromHours(1)));
        t.Status.ShouldBe(StatusTicket.Cancelado);
        t.Eventos[^1].Tipo.ShouldBe(TipoEventoTicket.Cancelado);
        t.Eventos[^1].Motivo.ShouldBe("Não precisa mais");
    }

    [Fact]
    public void CancelarEmImpedimentoEncerraOImpedimento()
    {
        var t = NovoAvulso();
        t.SinalizarImpedimento(Executor, "Aguardando aprovação", Mais(TimeSpan.FromMinutes(5)));

        t.Cancelar(Gestora, "Fornecedor desistiu", Mais(TimeSpan.FromHours(1)));

        t.Impedimentos.ShouldHaveSingleItem().FimEm.ShouldBe(Mais(TimeSpan.FromHours(1)));
    }

    [Fact]
    public void NaoCancelaTicketConcluidoOuJaCancelado()
    {
        Should.Throw<DomainException>(() => Concluido().Cancelar(Gestora, "Motivo válido", Mais(TimeSpan.FromHours(2))));

        var cancelado = NovoAvulso();
        cancelado.Cancelar(Gestora, "Motivo válido", Mais(TimeSpan.FromHours(1)));
        Should.Throw<DomainException>(() => cancelado.Cancelar(Gestora, "Motivo válido", Mais(TimeSpan.FromHours(2))));
    }

    [Fact]
    public void GestoraReabreTicketConcluidoComMotivo()
    {
        var t = Concluido();

        Should.Throw<DomainException>(() => t.Reabrir(Executor, "Refazer conferência", Mais(TimeSpan.FromHours(2))));
        t.Reabrir(Gestora, "Refazer conferência", Mais(TimeSpan.FromHours(2)));

        t.Status.ShouldBe(StatusTicket.EmAndamento);
        t.FinalizadoEm.ShouldBeNull();
        t.Eventos[^1].Tipo.ShouldBe(TipoEventoTicket.Reaberto);
    }

    [Fact]
    public void ReabrirExigeTicketConcluido()
    {
        Should.Throw<DomainException>(() => EmAndamento().Reabrir(Gestora, "Motivo válido", Mais(TimeSpan.FromHours(1))));
    }

    [Fact]
    public void GestoraReatribuiParaOutroExecutorEFilialComAuditoria()
    {
        var t = NovoAvulso();

        t.Reatribuir(Gestora, OutroExecutor.Id, FilialB, Mais(TimeSpan.FromMinutes(5)));

        t.ResponsavelId.ShouldBe(OutroExecutor.Id);
        t.FilialId.ShouldBe(FilialB);
        var evento = t.Eventos[^1];
        evento.Tipo.ShouldBe(TipoEventoTicket.Reatribuido);
        evento.Antes["ResponsavelId"].ShouldBe(Executor.Id.ToString());
        evento.Depois["ResponsavelId"].ShouldBe(OutroExecutor.Id.ToString());
    }

    [Fact]
    public void ReatribuirExigeGestoraTicketNaoFinalizadoENovoResponsavel()
    {
        Should.Throw<DomainException>(() => NovoAvulso().Reatribuir(Executor, OutroExecutor.Id, FilialA, Agora));
        Should.Throw<DomainException>(() => Concluido().Reatribuir(Gestora, OutroExecutor.Id, FilialA, Mais(TimeSpan.FromHours(1))));
        Should.Throw<DomainException>(() => NovoAvulso().Reatribuir(Gestora, Executor.Id, FilialA, Agora));
        Should.Throw<DomainException>(() => NovoAvulso().Reatribuir(Gestora, Guid.Empty, FilialA, Agora));
    }

    [Fact]
    public void GestoraEditaDadosComAntesEDepoisNaAuditoria()
    {
        var t = NovoAvulso();
        var novoPrazo = Mais(TimeSpan.FromDays(2));

        t.Editar(Gestora, new DadosTicket("Conferir caixa e cofre", null, Prioridade.Urgente, Periodicidade.Avulso, novoPrazo), Mais(TimeSpan.FromMinutes(5)));

        t.Titulo.ShouldBe("Conferir caixa e cofre");
        t.Descricao.ShouldBeNull();
        t.Prioridade.ShouldBe(Prioridade.Urgente);
        t.Prazo.ShouldBe(novoPrazo);
        var evento = t.Eventos[^1];
        evento.Tipo.ShouldBe(TipoEventoTicket.Editado);
        evento.Antes.Keys.ShouldBe(["Titulo", "Descricao", "Prioridade", "Prazo"], ignoreOrder: true);
        evento.Antes["Prioridade"].ShouldBe("Alta");
        evento.Depois["Prioridade"].ShouldBe("Urgente");
    }

    [Fact]
    public void EditarSemMudancaNaoGeraEvento()
    {
        var t = NovoAvulso();
        var quantidade = t.Eventos.Count;

        t.Editar(Gestora, new DadosTicket(t.Titulo, t.Descricao, t.Prioridade, t.Periodicidade, t.Prazo), Mais(TimeSpan.FromMinutes(5)));

        t.Eventos.Count.ShouldBe(quantidade);
    }

    [Fact]
    public void EditarExigeGestoraETicketNaoFinalizado()
    {
        var dados = new DadosTicket("Novo título", null, Prioridade.Baixa, Periodicidade.Avulso, null);

        Should.Throw<DomainException>(() => NovoAvulso().Editar(Executor, dados, Agora));
        Should.Throw<DomainException>(() => Concluido().Editar(Gestora, dados, Mais(TimeSpan.FromHours(1))));
    }
}
