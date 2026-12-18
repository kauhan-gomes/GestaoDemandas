using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;
using GestaoDemandas.Domain.Tickets;
using Shouldly;

namespace GestaoDemandas.Domain.Tests.Tickets;

public sealed class GestaoTempoTests
{
    private static readonly DateTimeOffset Base = new(2026, 12, 15, 9, 0, 0, TimeSpan.FromHours(-3));
    private static readonly Guid FilialId = Guid.CreateVersion7();
    private static readonly Ator Gestora = new(Guid.CreateVersion7(), Papel.Gestora);
    private static readonly Ator Funcionario = new(Guid.CreateVersion7(), Papel.Funcionario);
    private static readonly Ator OutroFuncionario = new(Guid.CreateVersion7(), Papel.Funcionario);

    [Theory]
    [InlineData(4)]
    [InlineData(0)]
    [InlineData(-15)]
    [InlineData(2401)]
    public void ValidaLimitesDoTempoEstimadoEmTicketEModelo(int minutosInvalidos)
    {
        Should.Throw<DomainException>(() =>
            new DadosTicket("Demanda", null, Prioridade.Media, Periodicidade.Avulso, null, tempoEstimadoMinutos: minutosInvalidos));

        Should.Throw<DomainException>(() =>
            new DadosModelo(
                "Modelo",
                null,
                Prioridade.Media,
                RegraRecorrencia.Diaria(somenteDiasUteis: true),
                RegraPrazo.FimDoExpediente,
                new DateOnly(2026, 12, 15),
                null,
                tempoEstimadoMinutos: minutosInvalidos));
    }

    [Fact]
    public void TicketGeradoDeModeloHerdaTempoEstimadoEPermiteEdicaoAuditada()
    {
        var calendario = Calendarios.SegundaASexta();
        var dadosModelo = new DadosModelo(
            "Conferência diária",
            null,
            Prioridade.Alta,
            RegraRecorrencia.Diaria(somenteDiasUteis: true),
            RegraPrazo.FimDoExpediente,
            new DateOnly(2026, 12, 15),
            null,
            tempoEstimadoMinutos: 45);

        var modelo = ModeloRecorrente.Criar(dadosModelo, FilialId, Funcionario.Id, Gestora, Base);
        var ocorrencia = modelo.OcorrenciasDevidas(calendario, new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 15)).Single();

        var ticket = Ticket.GerarDeModelo(modelo, ocorrencia, calendario, Base);
        ticket.TempoEstimadoMinutos.ShouldBe(45);

        var edicao = new DadosTicket(
            ticket.Titulo,
            ticket.Descricao,
            ticket.Prioridade,
            ticket.Periodicidade,
            ticket.Prazo,
            tempoEstimadoMinutos: 90);
        ticket.Editar(Gestora, edicao, Base.AddMinutes(5));

        ticket.TempoEstimadoMinutos.ShouldBe(90);
        var evento = ticket.Eventos[^1];
        evento.Tipo.ShouldBe(TipoEventoTicket.Editado);
        evento.Antes["TempoEstimadoMinutos"].ShouldBe("45");
        evento.Depois["TempoEstimadoMinutos"].ShouldBe("90");
    }

    [Fact]
    public void ResponsavelPausaERetomaExecucaoDescontandoTempoUtilLiquido()
    {
        var calendario = Calendarios.SegundaASexta();
        var dados = new DadosTicket("Relatório", null, Prioridade.Media, Periodicidade.Avulso, null, tempoEstimadoMinutos: 60);
        var ticket = Ticket.CriarAvulso(dados, FilialId, Funcionario.Id, Gestora, Base);

        ticket.Iniciar(Funcionario, Base.AddMinutes(10)); // 09:10
        ticket.EmPausa.ShouldBeFalse();

        ticket.Pausar(Funcionario, Base.AddMinutes(30), "Troca automática de foco"); // 09:30 (20 min ativos)
        ticket.Status.ShouldBe(StatusTicket.EmAndamento);
        ticket.EmPausa.ShouldBeTrue();
        ticket.Pausas.Count.ShouldBe(1);
        ticket.Pausas[0].Observacao.ShouldBe("Troca automática de foco");

        Should.Throw<DomainException>(() => ticket.Pausar(Funcionario, Base.AddMinutes(35)));
        Should.Throw<DomainException>(() => ticket.RetomarPausa(OutroFuncionario, Base.AddMinutes(35)));

        ticket.RetomarPausa(Funcionario, Base.AddMinutes(50)); // 09:50 (20 min pausados)
        ticket.EmPausa.ShouldBeFalse();
        ticket.Pausas[0].FimEm.ShouldBe(Base.AddMinutes(50));

        ticket.Finalizar(Funcionario, "Concluído após retomada.", Base.AddMinutes(80)); // 10:20 (+30 min ativos = 50 min líquidos)

        var intervalos = ticket.Impedimentos
            .Select(i => (i.InicioEm, i.FimEm ?? ticket.FinalizadoEm!.Value))
            .Concat(ticket.Pausas.Select(p => (p.InicioEm, p.FimEm ?? ticket.FinalizadoEm!.Value)));

        var liquido = CalculadoraTempoExecucao.CalcularTempoUtilLiquido(
            ticket.IniciadoEm!.Value,
            ticket.FinalizadoEm!.Value,
            calendario,
            intervalos);

        liquido.TotalMinutes.ShouldBe(50);
    }

    [Fact]
    public void FinalizarOuSinalizarImpedimentoOuCancelarEncerraPausaAberta()
    {
        var dados = new DadosTicket("Atendimento", null, Prioridade.Media, Periodicidade.Avulso, null);

        var t1 = Ticket.CriarAvulso(dados, FilialId, Funcionario.Id, Gestora, Base);
        t1.Iniciar(Funcionario, Base.AddMinutes(5));
        t1.Pausar(Funcionario, Base.AddMinutes(15));
        t1.Finalizar(Funcionario, "Resolvido rápido.", Base.AddMinutes(25));
        t1.EmPausa.ShouldBeFalse();
        t1.Pausas[0].FimEm.ShouldBe(Base.AddMinutes(25));

        var t2 = Ticket.CriarAvulso(dados, FilialId, Funcionario.Id, Gestora, Base);
        t2.Iniciar(Funcionario, Base.AddMinutes(5));
        t2.Pausar(Funcionario, Base.AddMinutes(15));
        t2.SinalizarImpedimento(Funcionario, "Aguardando retorno externo", Base.AddMinutes(20));
        t2.EmPausa.ShouldBeFalse();
        t2.Pausas[0].FimEm.ShouldBe(Base.AddMinutes(20));
    }
}
