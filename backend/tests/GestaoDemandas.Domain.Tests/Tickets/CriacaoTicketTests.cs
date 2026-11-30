using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Tickets;
using Shouldly;
using static GestaoDemandas.Domain.Tests.Tickets.Cenario;

namespace GestaoDemandas.Domain.Tests.Tickets;

public sealed class CriacaoTicketTests
{
    [Fact]
    public void GestoraCriaTicketAvulsoAbertoComEventoDeCriacao()
    {
        var prazo = Mais(TimeSpan.FromDays(1));

        var t = NovoAvulso(prazo);

        t.Id.ShouldNotBe(Guid.Empty);
        t.Status.ShouldBe(StatusTicket.Aberto);
        t.Titulo.ShouldBe("Conferir caixa");
        t.Prioridade.ShouldBe(Prioridade.Alta);
        t.FilialId.ShouldBe(FilialA);
        t.ResponsavelId.ShouldBe(Executor.Id);
        t.Prazo.ShouldBe(prazo);
        t.CriadoEm.ShouldBe(Agora);
        t.CriadoPorId.ShouldBe(Gestora.Id);
        t.ModeloRecorrenteId.ShouldBeNull();
        var evento = t.Eventos.ShouldHaveSingleItem();
        evento.Tipo.ShouldBe(TipoEventoTicket.Criado);
        evento.AutorId.ShouldBe(Gestora.Id);
    }

    [Fact]
    public void FuncionarioNaoPodeCriarTicket()
    {
        Should.Throw<DomainException>(() => Ticket.CriarAvulso(
            new DadosTicket("Título", null, Prioridade.Media, Periodicidade.Avulso, null), FilialA, Executor.Id, Executor, Agora));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void TituloObrigatorio(string titulo)
    {
        Should.Throw<DomainException>(() => new DadosTicket(titulo, null, Prioridade.Media, Periodicidade.Avulso, null));
    }

    [Fact]
    public void TituloEDescricaoTemLimiteDeTamanho()
    {
        Should.Throw<DomainException>(() => new DadosTicket(new string('a', DadosTicket.TamanhoMaximoTitulo + 1), null, Prioridade.Media, Periodicidade.Avulso, null));
        Should.Throw<DomainException>(() => new DadosTicket("Ok", new string('a', DadosTicket.TamanhoMaximoDescricao + 1), Prioridade.Media, Periodicidade.Avulso, null));
    }

    [Fact]
    public void TituloEDescricaoSaoNormalizados()
    {
        var dados = new DadosTicket("  Conferir  ", "   ", Prioridade.Media, Periodicidade.Avulso, null);

        dados.Titulo.ShouldBe("Conferir");
        dados.Descricao.ShouldBeNull();
    }

    [Fact]
    public void PrioridadeEPeriodicidadeDevemSerValidas()
    {
        Should.Throw<DomainException>(() => new DadosTicket("Ok", null, (Prioridade)99, Periodicidade.Avulso, null));
        Should.Throw<DomainException>(() => new DadosTicket("Ok", null, Prioridade.Media, (Periodicidade)99, null));
    }

    [Fact]
    public void PrazoNoPassadoNaoEhPermitidoNaCriacao()
    {
        Should.Throw<DomainException>(() => NovoAvulso(prazo: Mais(TimeSpan.FromMinutes(-1))));
    }

    [Fact]
    public void FilialEResponsavelSaoObrigatorios()
    {
        var dados = new DadosTicket("Ok", null, Prioridade.Media, Periodicidade.Avulso, null);

        Should.Throw<DomainException>(() => Ticket.CriarAvulso(dados, Guid.Empty, Executor.Id, Gestora, Agora));
        Should.Throw<DomainException>(() => Ticket.CriarAvulso(dados, FilialA, Guid.Empty, Gestora, Agora));
    }
}

public sealed class AtrasoTicketTests
{
    [Fact]
    public void SemPrazoNuncaFicaAtrasado()
    {
        NovoAvulso(prazo: null).EstaAtrasado(Mais(TimeSpan.FromDays(3650))).ShouldBeFalse();
    }

    [Fact]
    public void PrazoVencidoEmTicketAbertoEstaAtrasado()
    {
        var t = NovoAvulso(prazo: Mais(TimeSpan.FromHours(1)));

        t.EstaAtrasado(Mais(TimeSpan.FromMinutes(59))).ShouldBeFalse();
        t.EstaAtrasado(Mais(TimeSpan.FromMinutes(61))).ShouldBeTrue();
    }

    [Fact]
    public void ConcluidoOuCanceladoNaoFicaAtrasado()
    {
        var concluido = NovoAvulso(prazo: Mais(TimeSpan.FromHours(1)));
        concluido.Iniciar(Executor, Mais(TimeSpan.FromMinutes(1)));
        concluido.Finalizar(Executor, ResolucaoPadrao, Mais(TimeSpan.FromMinutes(2)));

        var cancelado = NovoAvulso(prazo: Mais(TimeSpan.FromHours(1)));
        cancelado.Cancelar(Gestora, "Demanda duplicada", Mais(TimeSpan.FromMinutes(1)));

        concluido.EstaAtrasado(Mais(TimeSpan.FromDays(2))).ShouldBeFalse();
        cancelado.EstaAtrasado(Mais(TimeSpan.FromDays(2))).ShouldBeFalse();
    }

    [Fact]
    public void EmImpedimentoContinuaContandoComoAtrasado()
    {
        var t = NovoAvulso(prazo: Mais(TimeSpan.FromHours(1)));
        t.SinalizarImpedimento(Executor, "Aguardando fornecedor", Mais(TimeSpan.FromMinutes(5)));

        t.EstaAtrasado(Mais(TimeSpan.FromHours(2))).ShouldBeTrue();
    }
}
