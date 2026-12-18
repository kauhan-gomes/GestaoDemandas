using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;
using GestaoDemandas.Domain.Tickets;
using Shouldly;

namespace GestaoDemandas.Domain.Tests.Tickets;

public sealed class ChecklistTests
{
    private static readonly DateTimeOffset Base = new(2026, 12, 15, 9, 0, 0, TimeSpan.FromHours(-3));
    private static readonly Guid FilialId = Guid.CreateVersion7();
    private static readonly Ator Gestora = new(Guid.CreateVersion7(), Papel.Gestora);
    private static readonly Ator Funcionario = new(Guid.CreateVersion7(), Papel.Funcionario);
    private static readonly Ator OutroFuncionario = new(Guid.CreateVersion7(), Papel.Funcionario);

    [Fact]
    public void TicketAvulsoCriaItensDeChecklistNormalizadosEmOrdem()
    {
        var dados = new DadosTicket(
            "Fechamento de caixa",
            null,
            Prioridade.Alta,
            Periodicidade.Avulso,
            null,
            ["  Conferir dinheiro  ", "Validar Pix", "Salvar relatório"]);

        var ticket = Ticket.CriarAvulso(dados, FilialId, Funcionario.Id, Gestora, Base);

        ticket.Checklist.Count.ShouldBe(3);
        ticket.Checklist.Select(i => (i.Ordem, i.Titulo, i.Concluido)).ShouldBe([
            (0, "Conferir dinheiro", false),
            (1, "Validar Pix", false),
            (2, "Salvar relatório", false),
        ]);
    }

    [Fact]
    public void TicketGeradoDeModeloHerdaChecklistDoModeloRecorrente()
    {
        var calendario = Calendarios.SegundaASexta();
        var dadosModelo = new DadosModelo(
            "Abertura de loja",
            null,
            Prioridade.Media,
            RegraRecorrencia.Diaria(somenteDiasUteis: true),
            RegraPrazo.FimDoExpediente,
            new DateOnly(2026, 12, 15),
            null,
            ["Ligar PDV", "Abrir caixa"]);

        var modelo = ModeloRecorrente.Criar(dadosModelo, FilialId, Funcionario.Id, Gestora, Base);
        var ocorrencia = modelo.OcorrenciasDevidas(calendario, new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 15)).Single();

        var ticket = Ticket.GerarDeModelo(modelo, ocorrencia, calendario, Base);

        ticket.Checklist.Select(i => i.Titulo).ShouldBe(["Ligar PDV", "Abrir caixa"]);
        ticket.Checklist.ShouldAllBe(i => !i.Concluido);
    }

    [Fact]
    public void ResponsavelMarcaEDesmarcaItemDeChecklist()
    {
        var dados = new DadosTicket("Rotina", null, Prioridade.Media, Periodicidade.Avulso, null, ["Passo 1"]);
        var ticket = Ticket.CriarAvulso(dados, FilialId, Funcionario.Id, Gestora, Base);
        var item = ticket.Checklist[0];

        ticket.AlternarItemChecklist(Funcionario, item.Id, true, Base.AddMinutes(5));
        item.Concluido.ShouldBeTrue();
        item.ConcluidoEm.ShouldBe(Base.AddMinutes(5));
        item.ConcluidoPorId.ShouldBe(Funcionario.Id);

        ticket.AlternarItemChecklist(Funcionario, item.Id, false, Base.AddMinutes(10));
        item.Concluido.ShouldBeFalse();
        item.ConcluidoEm.ShouldBeNull();
        item.ConcluidoPorId.ShouldBeNull();
    }

    [Fact]
    public void OutroFuncionarioNaoPodeMarcarNemAdicionarItem()
    {
        var dados = new DadosTicket("Rotina", null, Prioridade.Media, Periodicidade.Avulso, null, ["Passo 1"]);
        var ticket = Ticket.CriarAvulso(dados, FilialId, Funcionario.Id, Gestora, Base);
        var item = ticket.Checklist[0];

        Should.Throw<DomainException>(() => ticket.AlternarItemChecklist(OutroFuncionario, item.Id, true, Base.AddMinutes(1)));
        Should.Throw<DomainException>(() => ticket.AdicionarItemChecklist(Funcionario, "Extra", Base.AddMinutes(1)));
        Should.Throw<DomainException>(() => ticket.RemoverItemChecklist(Funcionario, item.Id));
    }

    [Fact]
    public void GestoraAdicionaERemoveItensENaoAlteraTicketFinalizado()
    {
        var dados = new DadosTicket("Rotina", null, Prioridade.Media, Periodicidade.Avulso, null, ["A", "B"]);
        var ticket = Ticket.CriarAvulso(dados, FilialId, Funcionario.Id, Gestora, Base);

        var novo = ticket.AdicionarItemChecklist(Gestora, "C", Base.AddMinutes(1));
        novo.Ordem.ShouldBe(2);

        ticket.RemoverItemChecklist(Gestora, ticket.Checklist[0].Id);
        ticket.Checklist.Select(i => (i.Ordem, i.Titulo)).ShouldBe([(0, "B"), (1, "C")]);

        ticket.Iniciar(Funcionario, Base.AddMinutes(2));
        ticket.Finalizar(Funcionario, "Tudo concluído.", Base.AddMinutes(5));

        Should.Throw<DomainException>(() => ticket.AdicionarItemChecklist(Gestora, "D", Base.AddMinutes(6)));
        Should.Throw<DomainException>(() => ticket.AlternarItemChecklist(Funcionario, novo.Id, true, Base.AddMinutes(6)));
        Should.Throw<DomainException>(() => ticket.RemoverItemChecklist(Gestora, novo.Id));
    }

    [Fact]
    public void ValidaLimiteDeQuantidadeEItemVazio()
    {
        var excesso = Enumerable.Range(1, ItemChecklist.QuantidadeMaximaItens + 1).Select(i => $"Item {i}");

        Should.Throw<DomainException>(() => new DadosTicket("X", null, Prioridade.Baixa, Periodicidade.Avulso, null, excesso));
        Should.Throw<DomainException>(() => new DadosTicket("X", null, Prioridade.Baixa, Periodicidade.Avulso, null, ["   "]));
    }
}
