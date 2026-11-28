using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;
using GestaoDemandas.Domain.Tickets;
using Shouldly;
using static GestaoDemandas.Domain.Tests.Calendarios;
using static GestaoDemandas.Domain.Tests.Tickets.Cenario;

namespace GestaoDemandas.Domain.Tests.Tickets;

public sealed class ModeloRecorrenteTests
{
    private static DadosModelo Dados(
        RegraRecorrencia? regra = null,
        RegraPrazo? prazo = null,
        DateOnly? inicio = null,
        DateOnly? fim = null) =>
        new("Abrir loja", "Checklist de abertura", Prioridade.Media,
            regra ?? RegraRecorrencia.Diaria(somenteDiasUteis: true),
            prazo ?? RegraPrazo.FimDoExpediente,
            inicio ?? D(2026, 12, 1),
            fim);

    private static ModeloRecorrente NovoModelo(DadosModelo? dados = null) =>
        ModeloRecorrente.Criar(dados ?? Dados(), FilialA, Executor.Id, Gestora, Agora);

    [Fact]
    public void GestoraCriaModeloAtivo()
    {
        var modelo = NovoModelo();

        modelo.Id.ShouldNotBe(Guid.Empty);
        modelo.Ativo.ShouldBeTrue();
        modelo.Titulo.ShouldBe("Abrir loja");
        modelo.FilialId.ShouldBe(FilialA);
        modelo.ResponsavelId.ShouldBe(Executor.Id);
        modelo.CriadoPorId.ShouldBe(Gestora.Id);
    }

    [Fact]
    public void FuncionarioNaoCriaNemAlteraModelo()
    {
        Should.Throw<DomainException>(() => ModeloRecorrente.Criar(Dados(), FilialA, Executor.Id, Executor, Agora));

        var modelo = NovoModelo();
        Should.Throw<DomainException>(() => modelo.Pausar(Executor));
        Should.Throw<DomainException>(() => modelo.Atualizar(Executor, Dados()));
        Should.Throw<DomainException>(() => modelo.Reatribuir(Executor, OutroExecutor.Id, FilialB));
    }

    [Fact]
    public void DataFimAnteriorAoInicioEhRejeitada()
    {
        Should.Throw<DomainException>(() => Dados(inicio: D(2026, 12, 10), fim: D(2026, 12, 9)));
    }

    [Fact]
    public void ResponsavelEFilialSaoObrigatorios()
    {
        Should.Throw<DomainException>(() => ModeloRecorrente.Criar(Dados(), Guid.Empty, Executor.Id, Gestora, Agora));
        Should.Throw<DomainException>(() => ModeloRecorrente.Criar(Dados(), FilialA, Guid.Empty, Gestora, Agora));
    }

    [Fact]
    public void OcorrenciasDevidasRespeitamAJanelaDeVigencia()
    {
        var modelo = NovoModelo(Dados(inicio: D(2026, 12, 2), fim: D(2026, 12, 3)));

        var datas = modelo.OcorrenciasDevidas(SegundaASexta(), D(2026, 11, 30), D(2026, 12, 6)).Select(o => o.DataGeracao);

        datas.ShouldBe([D(2026, 12, 2), D(2026, 12, 3)]);
    }

    [Fact]
    public void ModeloPausadoNaoTemOcorrenciasEPodeSerReativado()
    {
        var modelo = NovoModelo();

        modelo.Pausar(Gestora);
        modelo.OcorrenciasDevidas(SegundaASexta(), D(2026, 12, 1), D(2026, 12, 4)).ShouldBeEmpty();

        modelo.Ativar(Gestora);
        modelo.OcorrenciasDevidas(SegundaASexta(), D(2026, 12, 1), D(2026, 12, 4)).Count.ShouldBe(4);
    }

    [Fact]
    public void JanelaForaDaVigenciaNaoTemOcorrencias()
    {
        var modelo = NovoModelo(Dados(inicio: D(2027, 1, 1)));

        modelo.OcorrenciasDevidas(SegundaASexta(), D(2026, 12, 1), D(2026, 12, 31)).ShouldBeEmpty();
    }

    [Fact]
    public void AtualizarEReatribuirAlteramOModelo()
    {
        var modelo = NovoModelo();

        modelo.Atualizar(Gestora, Dados(regra: RegraRecorrencia.Semanal(DayOfWeek.Friday, false), prazo: RegraPrazo.Indefinido));
        modelo.Reatribuir(Gestora, OutroExecutor.Id, FilialB);

        modelo.Regra.ShouldBe(RegraRecorrencia.Semanal(DayOfWeek.Friday, false));
        modelo.RegraPrazo.ShouldBe(RegraPrazo.Indefinido);
        modelo.ResponsavelId.ShouldBe(OutroExecutor.Id);
        modelo.FilialId.ShouldBe(FilialB);
    }
}

public sealed class GeracaoTicketDeModeloTests
{
    private static ModeloRecorrente Modelo(RegraPrazo prazo) =>
        ModeloRecorrente.Criar(
            new DadosModelo("Fechar caixa", null, Prioridade.Alta, RegraRecorrencia.Semanal(DayOfWeek.Monday, true), prazo, D(2026, 11, 1), null),
            FilialA, Executor.Id, Gestora, Agora);

    [Fact]
    public void GeraTicketComChavePrazoCalculadoEResponsavelDoModelo()
    {
        var cal = SegundaASexta();
        var modelo = Modelo(RegraPrazo.FimDoPeriodo);
        var ocorrencia = modelo.OcorrenciasDevidas(cal, D(2026, 11, 30), D(2026, 12, 6)).ShouldHaveSingleItem();

        var t = Ticket.GerarDeModelo(modelo, ocorrencia, cal, Agora);

        t.ModeloRecorrenteId.ShouldBe(modelo.Id);
        t.ChavePeriodo.ShouldBe("2026-W49");
        t.Periodicidade.ShouldBe(Periodicidade.Semanal);
        t.ResponsavelId.ShouldBe(Executor.Id);
        t.FilialId.ShouldBe(FilialA);
        t.Prioridade.ShouldBe(Prioridade.Alta);
        t.Prazo.ShouldBe(cal.ParaInstante(D(2026, 12, 4), Dezoito)); // sexta 18:00
        t.CriadoPorId.ShouldBeNull();
        var evento = t.Eventos.ShouldHaveSingleItem();
        evento.Tipo.ShouldBe(TipoEventoTicket.Criado);
        evento.AutorId.ShouldBeNull(); // gerado pelo sistema
    }

    [Fact]
    public void GeraTicketSemPrazoQuandoModeloTemPrazoIndefinido()
    {
        var cal = SegundaASexta();
        var modelo = Modelo(RegraPrazo.Indefinido);
        var ocorrencia = modelo.OcorrenciasDevidas(cal, D(2026, 11, 30), D(2026, 12, 6)).ShouldHaveSingleItem();

        Ticket.GerarDeModelo(modelo, ocorrencia, cal, Agora).Prazo.ShouldBeNull();
    }

    [Fact]
    public void NaoGeraTicketDeModeloPausado()
    {
        var cal = SegundaASexta();
        var modelo = Modelo(RegraPrazo.Indefinido);
        var ocorrencia = modelo.OcorrenciasDevidas(cal, D(2026, 11, 30), D(2026, 12, 6)).ShouldHaveSingleItem();
        modelo.Pausar(Gestora);

        Should.Throw<DomainException>(() => Ticket.GerarDeModelo(modelo, ocorrencia, cal, Agora));
    }

    [Fact]
    public void TicketGeradoNaoPodeTerPeriodicidadeAlterada()
    {
        var cal = SegundaASexta();
        var modelo = Modelo(RegraPrazo.Indefinido);
        var t = Ticket.GerarDeModelo(modelo, modelo.OcorrenciasDevidas(cal, D(2026, 11, 30), D(2026, 12, 6))[0], cal, Agora);

        Should.Throw<DomainException>(() => t.Editar(Gestora,
            new DadosTicket(t.Titulo, t.Descricao, t.Prioridade, Periodicidade.Avulso, t.Prazo), Mais(TimeSpan.FromMinutes(1))));
    }
}
