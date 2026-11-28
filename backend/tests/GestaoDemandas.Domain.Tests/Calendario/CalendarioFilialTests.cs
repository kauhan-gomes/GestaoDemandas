using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;
using Shouldly;
using static GestaoDemandas.Domain.Tests.Calendarios;

namespace GestaoDemandas.Domain.Tests.Calendario;

public sealed class CalendarioFilialTests
{
    [Fact]
    public void ExigeAoMenosUmDiaDeExpediente()
    {
        Should.Throw<DomainException>(() => new CalendarioFilial(SaoPaulo, []));
    }

    [Fact]
    public void RejeitaDiaDaSemanaDuplicado()
    {
        Should.Throw<DomainException>(() => new CalendarioFilial(SaoPaulo,
        [
            new Expediente(DayOfWeek.Monday, Oito, Doze),
            new Expediente(DayOfWeek.Monday, Doze, Dezoito),
        ]));
    }

    [Theory]
    [InlineData(18, 0, 8, 0)]
    [InlineData(8, 0, 8, 0)]
    public void ExpedienteRejeitaInicioMaiorOuIgualAoFim(int hi, int mi, int hf, int mf)
    {
        Should.Throw<DomainException>(() => new Expediente(DayOfWeek.Monday, new TimeOnly(hi, mi), new TimeOnly(hf, mf)));
    }

    [Fact]
    public void DiaSemExpedienteNaoEhUtil()
    {
        var cal = SegundaASexta();

        cal.EhDiaUtil(D(2026, 11, 27)).ShouldBeTrue();  // sexta
        cal.EhDiaUtil(D(2026, 11, 28)).ShouldBeFalse(); // sábado
        cal.EhDiaUtil(D(2026, 11, 29)).ShouldBeFalse(); // domingo
        cal.ExpedienteDo(D(2026, 11, 28)).ShouldBeNull();
    }

    [Fact]
    public void DataSemExpedienteNaoEhUtilMesmoEmDiaDeSemana()
    {
        var natal = D(2026, 12, 25); // sexta
        var cal = SegundaASexta(natal);

        cal.EhDiaUtil(natal).ShouldBeFalse();
        cal.ExpedienteDo(natal).ShouldBeNull();
    }

    [Fact]
    public void ExpedienteDoRetornaHorarioDoDia()
    {
        var expediente = ComSabado().ExpedienteDo(D(2026, 11, 28)); // sábado

        expediente.ShouldNotBeNull();
        expediente.Inicio.ShouldBe(Oito);
        expediente.Fim.ShouldBe(Doze);
    }

    [Fact]
    public void AvancarDiasUteisPulaFimDeSemanaEFeriado()
    {
        var cal = SegundaASexta(D(2026, 11, 30)); // segunda é feriado

        cal.AvancarDiasUteis(D(2026, 11, 27), 1).ShouldBe(D(2026, 12, 1));  // sexta + 1 útil = terça
        cal.AvancarDiasUteis(D(2026, 11, 27), 0).ShouldBe(D(2026, 11, 27));
    }

    [Fact]
    public void AvancarDiasUteisRejeitaQuantidadeNegativa()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => SegundaASexta().AvancarDiasUteis(D(2026, 11, 27), -1));
    }

    [Fact]
    public void PrimeiroEUltimoDiaUtilEntreDatas()
    {
        var cal = SegundaASexta();

        cal.PrimeiroDiaUtilEntre(D(2026, 11, 28), D(2026, 12, 4)).ShouldBe(D(2026, 11, 30));
        cal.UltimoDiaUtilEntre(D(2026, 11, 23), D(2026, 11, 29)).ShouldBe(D(2026, 11, 27));
        cal.PrimeiroDiaUtilEntre(D(2026, 11, 28), D(2026, 11, 29)).ShouldBeNull();
    }

    [Fact]
    public void ParaInstanteConverteHorarioLocalParaUtc()
    {
        var instante = SegundaASexta().ParaInstante(D(2026, 11, 30), Oito);

        instante.UtcDateTime.ShouldBe(new DateTime(2026, 11, 30, 11, 0, 0, DateTimeKind.Utc)); // UTC-3
    }

    [Fact]
    public void DataLocalUsaFusoDaFilial()
    {
        var instante = new DateTimeOffset(2026, 11, 29, 2, 0, 0, TimeSpan.Zero); // 23:00 do dia 28 em SP

        SegundaASexta().DataLocal(instante).ShouldBe(D(2026, 11, 28));
    }

    [Fact]
    public void InicioEFimDoDiaUsamExpedienteOuDiaInteiro()
    {
        var cal = SegundaASexta();

        cal.InicioDoDia(D(2026, 11, 27)).ShouldBe(cal.ParaInstante(D(2026, 11, 27), Oito));
        cal.FimDoDia(D(2026, 11, 27)).ShouldBe(cal.ParaInstante(D(2026, 11, 27), Dezoito));
        cal.InicioDoDia(D(2026, 11, 28)).ShouldBe(cal.ParaInstante(D(2026, 11, 28), TimeOnly.MinValue));
        cal.FimDoDia(D(2026, 11, 28)).ShouldBe(cal.ParaInstante(D(2026, 11, 28), new TimeOnly(23, 59, 59)));
    }
}
