using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Filiais;
using Shouldly;
using static GestaoDemandas.Domain.Tests.Calendarios;
using static GestaoDemandas.Domain.Tests.Tickets.Cenario;

namespace GestaoDemandas.Domain.Tests.Filiais;

public sealed class FilialTests
{
    private static Expediente[] SegundaASextaExpediente() =>
        [.. SegundaASexta().Expedientes];

    private static Filial NovaFilial(string nome = "Filial Centro") =>
        Filial.Criar(Gestora, nome, "America/Sao_Paulo", SegundaASextaExpediente(), Agora);

    [Fact]
    public void GestoraCriaFilialAtivaComExpediente()
    {
        var filial = NovaFilial();

        filial.Id.ShouldNotBe(Guid.Empty);
        filial.Nome.ShouldBe("Filial Centro");
        filial.FusoHorario.ShouldBe("America/Sao_Paulo");
        filial.Ativa.ShouldBeTrue();
        filial.Expedientes.Count.ShouldBe(5);
        filial.CriadaEm.ShouldBe(Agora);
    }

    [Fact]
    public void FuncionarioNaoCriaNemAlteraFilial()
    {
        Should.Throw<DomainException>(() => Filial.Criar(Executor, "Filial", "America/Sao_Paulo", SegundaASextaExpediente(), Agora));

        var filial = NovaFilial();
        Should.Throw<DomainException>(() => filial.Renomear(Executor, "Outro nome"));
        Should.Throw<DomainException>(() => filial.DefinirExpediente(Executor, SegundaASextaExpediente()));
        Should.Throw<DomainException>(() => filial.AdicionarDataSemExpediente(Executor, D(2026, 12, 25), "Natal"));
        Should.Throw<DomainException>(() => filial.Desativar(Executor));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void NomeObrigatorio(string nome)
    {
        Should.Throw<DomainException>(() => NovaFilial(nome));
    }

    [Fact]
    public void NomeTemLimiteENormalizado()
    {
        Should.Throw<DomainException>(() => NovaFilial(new string('a', Filial.TamanhoMaximoNome + 1)));
        NovaFilial("  Filial Norte  ").Nome.ShouldBe("Filial Norte");
    }

    [Fact]
    public void FusoHorarioDeveExistir()
    {
        Should.Throw<DomainException>(() => Filial.Criar(Gestora, "Filial", "Fuso/Inexistente", SegundaASextaExpediente(), Agora));
    }

    [Fact]
    public void ExpedienteSegueRegrasDoCalendario()
    {
        Should.Throw<DomainException>(() => Filial.Criar(Gestora, "Filial", "America/Sao_Paulo", [], Agora));

        var filial = NovaFilial();
        Should.Throw<DomainException>(() => filial.DefinirExpediente(Gestora,
        [
            new Expediente(DayOfWeek.Monday, Oito, Doze),
            new Expediente(DayOfWeek.Monday, Doze, Dezoito),
        ]));
    }

    [Fact]
    public void DefinirExpedienteComSabadoTornaSabadoDiaUtil()
    {
        var filial = NovaFilial();
        filial.Calendario().EhDiaUtil(D(2026, 11, 28)).ShouldBeFalse();

        filial.DefinirExpediente(Gestora, [.. ComSabado().Expedientes]);

        filial.Calendario().EhDiaUtil(D(2026, 11, 28)).ShouldBeTrue();
    }

    [Fact]
    public void DataSemExpedienteEntraNoCalendarioEPodeSerRemovida()
    {
        var filial = NovaFilial();
        var natal = D(2026, 12, 25);

        filial.AdicionarDataSemExpediente(Gestora, natal, "  Natal ");
        filial.DatasSemExpediente.ShouldHaveSingleItem().Descricao.ShouldBe("Natal");
        filial.Calendario().EhDiaUtil(natal).ShouldBeFalse();

        filial.RemoverDataSemExpediente(Gestora, natal);
        filial.DatasSemExpediente.ShouldBeEmpty();
        filial.Calendario().EhDiaUtil(natal).ShouldBeTrue();
    }

    [Fact]
    public void DataSemExpedienteNaoPodeSerDuplicadaEExigeDescricao()
    {
        var filial = NovaFilial();
        filial.AdicionarDataSemExpediente(Gestora, D(2026, 12, 25), "Natal");

        Should.Throw<DomainException>(() => filial.AdicionarDataSemExpediente(Gestora, D(2026, 12, 25), "Natal de novo"));
        Should.Throw<DomainException>(() => filial.AdicionarDataSemExpediente(Gestora, D(2027, 1, 1), " "));
    }

    [Fact]
    public void RemoverDataInexistenteLancaExcecao()
    {
        Should.Throw<DomainException>(() => NovaFilial().RemoverDataSemExpediente(Gestora, D(2026, 12, 25)));
    }

    [Fact]
    public void GestoraRenomeiaDesativaEReativa()
    {
        var filial = NovaFilial();

        filial.Renomear(Gestora, "Filial Sul");
        filial.Desativar(Gestora);
        filial.Ativa.ShouldBeFalse();
        filial.Ativar(Gestora);

        filial.Nome.ShouldBe("Filial Sul");
        filial.Ativa.ShouldBeTrue();
    }
}
