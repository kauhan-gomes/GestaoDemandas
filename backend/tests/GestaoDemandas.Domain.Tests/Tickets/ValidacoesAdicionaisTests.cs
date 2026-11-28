using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;
using GestaoDemandas.Domain.Tickets;
using Shouldly;
using static GestaoDemandas.Domain.Tests.Tickets.Cenario;

namespace GestaoDemandas.Domain.Tests.Tickets;

public sealed class ValidacoesAdicionaisTests
{
    [Fact]
    public void AtorExigeIdEPapelValidos()
    {
        Should.Throw<DomainException>(() => new Ator(Guid.Empty, Papel.Gestora));
        Should.Throw<DomainException>(() => new Ator(Guid.NewGuid(), (Papel)99));
    }

    [Fact]
    public void ModeloRejeitaPrioridadeInvalida()
    {
        Should.Throw<DomainException>(() => new DadosModelo(
            "Título", null, (Prioridade)99, RegraRecorrencia.Diaria(false), RegraPrazo.Indefinido, new DateOnly(2026, 12, 1), null));
    }

    [Fact]
    public void AjusteEmImpedimentoDeTicketNuncaIniciadoEhRejeitado()
    {
        var t = NovoAvulso();
        t.SinalizarImpedimento(Executor, "Aguardando material", Mais(TimeSpan.FromMinutes(5)));

        Should.Throw<DomainException>(() => t.AjustarHorarios(Executor, Agora, null, "Motivo válido", Mais(TimeSpan.FromMinutes(10))));
    }

    [Fact]
    public void EdicaoComPrazoNoPassadoEhRejeitada()
    {
        var t = NovoAvulso(prazo: Mais(TimeSpan.FromDays(1)));

        Should.Throw<DomainException>(() => t.Editar(Gestora,
            new DadosTicket(t.Titulo, t.Descricao, t.Prioridade, t.Periodicidade, Mais(TimeSpan.FromMinutes(-1))),
            Mais(TimeSpan.FromMinutes(5))));
    }

    [Fact]
    public void MotivoMuitoCurtoEhRejeitado()
    {
        Should.Throw<DomainException>(() => NovoAvulso().SinalizarImpedimento(Executor, "ok", Agora));
    }

    [Fact]
    public void TicketNovoAindaNaoTemNumeroAtribuido()
    {
        NovoAvulso().Numero.ShouldBe(0); // o número sequencial é atribuído pelo banco
    }
}
