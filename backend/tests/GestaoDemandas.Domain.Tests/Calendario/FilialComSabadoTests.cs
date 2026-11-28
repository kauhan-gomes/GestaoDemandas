using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;
using Shouldly;
using static GestaoDemandas.Domain.Tests.Calendarios;

namespace GestaoDemandas.Domain.Tests.Calendario;

/// <summary>Filial com expediente aos sábados (08:00–12:00): sábado é dia útil para ela.</summary>
public sealed class FilialComSabadoTests
{
    [Fact]
    public void SabadoComExpedienteEhDiaUtilEDomingoNao()
    {
        var cal = ComSabado();

        cal.EhDiaUtil(D(2026, 11, 28)).ShouldBeTrue();  // sábado
        cal.EhDiaUtil(D(2026, 11, 29)).ShouldBeFalse(); // domingo
    }

    [Fact]
    public void DiariaSomenteDiasUteisGeraNoSabado()
    {
        var datas = AgendaRecorrencia.Ocorrencias(
                RegraRecorrencia.Diaria(somenteDiasUteis: true), ComSabado(), D(2026, 11, 23), D(2026, 11, 29))
            .Select(o => o.DataGeracao);

        datas.ShouldBe([D(2026, 11, 23), D(2026, 11, 24), D(2026, 11, 25), D(2026, 11, 26), D(2026, 11, 27), D(2026, 11, 28)]);
    }

    [Fact]
    public void GeracaoNoSabadoAconteceNoInicioDoExpedienteDeSabado()
    {
        var cal = ComSabado();

        var ocorrencia = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Diaria(true), cal, D(2026, 11, 28), D(2026, 11, 28)).ShouldHaveSingleItem();

        ocorrencia.InstanteGeracao.ShouldBe(cal.ParaInstante(D(2026, 11, 28), Oito));
    }

    [Fact]
    public void SemanalNoSabadoSomenteDiasUteisMantemOSabado()
    {
        var ocorrencia = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Semanal(DayOfWeek.Saturday, somenteDiasUteis: true), ComSabado(),
            D(2026, 11, 23), D(2026, 11, 29)).ShouldHaveSingleItem();

        ocorrencia.DataGeracao.ShouldBe(D(2026, 11, 28));
    }

    [Fact]
    public void PrazoFimDoExpedienteNoSabadoEhMeioDia()
    {
        var cal = ComSabado();
        var ocorrencia = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Diaria(true), cal, D(2026, 11, 28), D(2026, 11, 28)).ShouldHaveSingleItem();

        CalculadoraPrazo.Calcular(RegraPrazo.FimDoExpediente, ocorrencia, cal)
            .ShouldBe(cal.ParaInstante(D(2026, 11, 28), Doze));
    }

    [Fact]
    public void PrazoFimDoPeriodoSemanalTerminaNoSabadoAoMeioDia()
    {
        var cal = ComSabado();
        var ocorrencia = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Semanal(DayOfWeek.Monday, false), cal, D(2026, 11, 23), D(2026, 11, 29)).ShouldHaveSingleItem();

        CalculadoraPrazo.Calcular(RegraPrazo.FimDoPeriodo, ocorrencia, cal)
            .ShouldBe(cal.ParaInstante(D(2026, 11, 28), Doze));
    }

    [Fact]
    public void PrazoRelativoEmDiasUteisContaOSabado()
    {
        var cal = ComSabado();
        var ocorrencia = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Diaria(false), cal, D(2026, 11, 27), D(2026, 11, 27)).ShouldHaveSingleItem(); // sexta

        CalculadoraPrazo.Calcular(RegraPrazo.Relativo(1, new TimeOnly(11, 0), emDiasUteis: true), ocorrencia, cal)
            .ShouldBe(cal.ParaInstante(D(2026, 11, 28), new TimeOnly(11, 0))); // sábado 11:00
    }
}
