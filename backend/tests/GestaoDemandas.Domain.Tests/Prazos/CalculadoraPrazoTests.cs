using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;
using Shouldly;
using static GestaoDemandas.Domain.Tests.Calendarios;

namespace GestaoDemandas.Domain.Tests.Prazos;

public sealed class CalculadoraPrazoTests
{
    private static Ocorrencia OcorrenciaUnica(RegraRecorrencia regra, DateOnly de, DateOnly ate) =>
        AgendaRecorrencia.Ocorrencias(regra, SegundaASexta(), de, ate).ShouldHaveSingleItem();

    [Fact]
    public void IndefinidoNaoTemPrazo()
    {
        var ocorrencia = OcorrenciaUnica(RegraRecorrencia.Diaria(false), D(2026, 11, 27), D(2026, 11, 27));

        CalculadoraPrazo.Calcular(RegraPrazo.Indefinido, ocorrencia, SegundaASexta()).ShouldBeNull();
    }

    [Fact]
    public void FimDoExpedienteEhFimDoExpedienteDoDiaDeGeracao()
    {
        var cal = SegundaASexta();
        var ocorrencia = OcorrenciaUnica(RegraRecorrencia.Diaria(false), D(2026, 11, 27), D(2026, 11, 27));

        CalculadoraPrazo.Calcular(RegraPrazo.FimDoExpediente, ocorrencia, cal)
            .ShouldBe(cal.ParaInstante(D(2026, 11, 27), Dezoito));
    }

    [Fact]
    public void FimDoExpedienteEmDiaSemExpedienteEhFimDoDia()
    {
        var cal = SegundaASexta();
        var ocorrencia = OcorrenciaUnica(RegraRecorrencia.Diaria(false), D(2026, 11, 28), D(2026, 11, 28)); // sábado

        CalculadoraPrazo.Calcular(RegraPrazo.FimDoExpediente, ocorrencia, cal)
            .ShouldBe(cal.ParaInstante(D(2026, 11, 28), new TimeOnly(23, 59, 59)));
    }

    [Fact]
    public void FimDoPeriodoSemanalEhUltimoDiaUtilDaSemana()
    {
        var cal = SegundaASexta();
        var ocorrencia = OcorrenciaUnica(RegraRecorrencia.Semanal(DayOfWeek.Monday, false), D(2026, 11, 23), D(2026, 11, 29));

        CalculadoraPrazo.Calcular(RegraPrazo.FimDoPeriodo, ocorrencia, cal)
            .ShouldBe(cal.ParaInstante(D(2026, 11, 27), Dezoito)); // sexta 18:00
    }

    [Fact]
    public void FimDoPeriodoMensalTerminandoNoFimDeSemanaVoltaParaSexta()
    {
        var cal = SegundaASexta();
        var ocorrencia = OcorrenciaUnica(RegraRecorrencia.Mensal(1, false), D(2027, 1, 1), D(2027, 1, 31));

        CalculadoraPrazo.Calcular(RegraPrazo.FimDoPeriodo, ocorrencia, cal)
            .ShouldBe(cal.ParaInstante(D(2027, 1, 29), Dezoito)); // 31/01/2027 é domingo
    }

    [Fact]
    public void FimDoPeriodoSemDiaUtilRestanteEhFimDoUltimoDiaDoPeriodo()
    {
        var cal = SegundaASexta();
        var ocorrencia = OcorrenciaUnica(RegraRecorrencia.Semanal(DayOfWeek.Saturday, false), D(2026, 11, 23), D(2026, 11, 29));

        CalculadoraPrazo.Calcular(RegraPrazo.FimDoPeriodo, ocorrencia, cal)
            .ShouldBe(cal.ParaInstante(D(2026, 11, 29), new TimeOnly(23, 59, 59)));
    }

    [Fact]
    public void RelativoEmDiasUteisPulaFimDeSemana()
    {
        var cal = SegundaASexta();
        var ocorrencia = OcorrenciaUnica(RegraRecorrencia.Diaria(false), D(2026, 11, 27), D(2026, 11, 27)); // sexta

        CalculadoraPrazo.Calcular(RegraPrazo.Relativo(2, Doze, emDiasUteis: true), ocorrencia, cal)
            .ShouldBe(cal.ParaInstante(D(2026, 12, 1), Doze)); // terça 12:00
    }

    [Fact]
    public void RelativoEmDiasCorridosNaoPulaFimDeSemana()
    {
        var cal = SegundaASexta();
        var ocorrencia = OcorrenciaUnica(RegraRecorrencia.Diaria(false), D(2026, 11, 27), D(2026, 11, 27));

        CalculadoraPrazo.Calcular(RegraPrazo.Relativo(2, Doze, emDiasUteis: false), ocorrencia, cal)
            .ShouldBe(cal.ParaInstante(D(2026, 11, 29), Doze)); // domingo 12:00
    }
}

public sealed class RegraPrazoTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(366)]
    public void RelativoRejeitaDiasForaDoLimite(int dias)
    {
        Should.Throw<DomainException>(() => RegraPrazo.Relativo(dias, new TimeOnly(12, 0), false));
    }

    [Fact]
    public void CriarRelativoExigeDiasEHora()
    {
        Should.Throw<DomainException>(() => RegraPrazo.Criar(TipoPrazo.Relativo, null, new TimeOnly(12, 0), false));
        Should.Throw<DomainException>(() => RegraPrazo.Criar(TipoPrazo.Relativo, 1, null, false));
    }

    [Fact]
    public void CriarRejeitaDiasOuHoraEmTipoQueNaoUsa()
    {
        Should.Throw<DomainException>(() => RegraPrazo.Criar(TipoPrazo.FimDoPeriodo, 1, null, false));
        Should.Throw<DomainException>(() => RegraPrazo.Criar(TipoPrazo.Indefinido, null, new TimeOnly(12, 0), false));
    }

    [Fact]
    public void CriarMontaRegraValida()
    {
        RegraPrazo.Criar(TipoPrazo.Relativo, 3, new TimeOnly(17, 30), true)
            .ShouldBe(RegraPrazo.Relativo(3, new TimeOnly(17, 30), true));
        RegraPrazo.Criar(TipoPrazo.Indefinido, null, null, false).ShouldBe(RegraPrazo.Indefinido);
    }
}
