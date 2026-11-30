using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Tickets;
using Shouldly;
using static GestaoDemandas.Domain.Tests.Tickets.Cenario;

namespace GestaoDemandas.Domain.Tests.Tickets;

public sealed class AjusteHorariosTests
{
    [Fact]
    public void ExecutorAjustaInicioDeTicketEmAndamentoComMotivoEAuditoria()
    {
        var t = EmAndamento(); // iniciado em +10 min
        var novoInicio = Mais(TimeSpan.FromMinutes(2));

        t.AjustarHorarios(Executor, novoInicio, null, "Esqueci de clicar em iniciar", Mais(TimeSpan.FromMinutes(15)));

        t.IniciadoEm.ShouldBe(novoInicio);
        var evento = t.Eventos[^1];
        evento.Tipo.ShouldBe(TipoEventoTicket.HorariosAjustados);
        evento.Motivo.ShouldBe("Esqueci de clicar em iniciar");
        evento.Antes["IniciadoEm"].ShouldBe(Mais(TimeSpan.FromMinutes(10)).ToString("O"));
        evento.Depois["IniciadoEm"].ShouldBe(novoInicio.ToString("O"));
    }

    [Fact]
    public void ExecutorAjustaInicioEFimDeTicketConcluido()
    {
        var t = Concluido(); // +10 min a +40 min

        t.AjustarHorarios(Executor, Mais(TimeSpan.FromMinutes(5)), Mais(TimeSpan.FromMinutes(35)), "Horário real da execução", Mais(TimeSpan.FromHours(1)));

        t.IniciadoEm.ShouldBe(Mais(TimeSpan.FromMinutes(5)));
        t.FinalizadoEm.ShouldBe(Mais(TimeSpan.FromMinutes(35)));
    }

    [Fact]
    public void AjusteExigeMotivoEResponsavel()
    {
        Should.Throw<DomainException>(() => EmAndamento().AjustarHorarios(Executor, Agora, null, " ", Mais(TimeSpan.FromHours(1))));
        Should.Throw<DomainException>(() => EmAndamento().AjustarHorarios(OutroExecutor, Agora, null, "Motivo válido", Mais(TimeSpan.FromHours(1))));
    }

    [Fact]
    public void AjusteRejeitaHorariosNoFuturoOuFimAntesDoInicio()
    {
        var momento = Mais(TimeSpan.FromHours(1));

        Should.Throw<DomainException>(() => EmAndamento().AjustarHorarios(Executor, momento.AddMinutes(1), null, "Motivo válido", momento));
        Should.Throw<DomainException>(() => Concluido().AjustarHorarios(Executor, Mais(TimeSpan.FromMinutes(30)), Mais(TimeSpan.FromMinutes(20)), "Motivo válido", momento));
        Should.Throw<DomainException>(() => Concluido().AjustarHorarios(Executor, Agora, momento.AddMinutes(1), "Motivo válido", momento));
    }

    [Fact]
    public void FimSoPodeSerInformadoEmTicketConcluidoEEhObrigatorioNele()
    {
        var momento = Mais(TimeSpan.FromHours(1));

        Should.Throw<DomainException>(() => EmAndamento().AjustarHorarios(Executor, Agora, Mais(TimeSpan.FromMinutes(30)), "Motivo válido", momento));
        Should.Throw<DomainException>(() => Concluido().AjustarHorarios(Executor, Agora, null, "Motivo válido", momento));
    }

    [Fact]
    public void AjusteNaoPermitidoEmTicketNaoIniciadoOuCancelado()
    {
        var momento = Mais(TimeSpan.FromHours(1));
        var cancelado = EmAndamento();
        cancelado.Cancelar(Gestora, "Motivo válido", Mais(TimeSpan.FromMinutes(20)));

        Should.Throw<DomainException>(() => NovoAvulso().AjustarHorarios(Executor, Agora, null, "Motivo válido", momento));
        Should.Throw<DomainException>(() => cancelado.AjustarHorarios(Executor, Agora, null, "Motivo válido", momento));
    }

    [Fact]
    public void AjusteNaoPodeCortarUmPeriodoDeImpedimento()
    {
        var t = EmAndamento(); // iniciado +10
        t.SinalizarImpedimento(Executor, "Aguardando peça", Mais(TimeSpan.FromMinutes(20)));
        t.Retomar(Executor, Mais(TimeSpan.FromMinutes(30)));
        t.Finalizar(Executor, ResolucaoPadrao, Mais(TimeSpan.FromMinutes(40)));
        var momento = Mais(TimeSpan.FromHours(1));

        // Início dentro do impedimento (20–30)
        Should.Throw<DomainException>(() => t.AjustarHorarios(Executor, Mais(TimeSpan.FromMinutes(25)), Mais(TimeSpan.FromMinutes(40)), "Motivo válido", momento));
        // Fim antes do término do impedimento
        Should.Throw<DomainException>(() => t.AjustarHorarios(Executor, Mais(TimeSpan.FromMinutes(10)), Mais(TimeSpan.FromMinutes(28)), "Motivo válido", momento));
        // Válido: impedimento inteiro dentro de [início, fim]
        t.AjustarHorarios(Executor, Mais(TimeSpan.FromMinutes(15)), Mais(TimeSpan.FromMinutes(45)), "Motivo válido", momento);
        t.FinalizadoEm.ShouldBe(Mais(TimeSpan.FromMinutes(45)));
    }
}
