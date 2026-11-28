using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Recorrencia;
using Shouldly;
using static GestaoDemandas.Domain.Tests.Calendarios;

namespace GestaoDemandas.Domain.Tests.Recorrencia;

public sealed class AgendaRecorrenciaTests
{
    [Fact]
    public void DiariaGeraUmaOcorrenciaPorDia()
    {
        var ocorrencias = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Diaria(somenteDiasUteis: false), SegundaASexta(), D(2026, 11, 23), D(2026, 11, 29));

        ocorrencias.Count.ShouldBe(7);
        ocorrencias[0].ChavePeriodo.ShouldBe("2026-11-23");
        ocorrencias[6].ChavePeriodo.ShouldBe("2026-11-29");
    }

    [Fact]
    public void DiariaSomenteDiasUteisPulaFimDeSemanaEFeriado()
    {
        var cal = SegundaASexta(D(2026, 11, 25)); // quarta é feriado

        var datas = AgendaRecorrencia.Ocorrencias(
                RegraRecorrencia.Diaria(somenteDiasUteis: true), cal, D(2026, 11, 23), D(2026, 11, 29))
            .Select(o => o.DataGeracao);

        datas.ShouldBe([D(2026, 11, 23), D(2026, 11, 24), D(2026, 11, 26), D(2026, 11, 27)]);
    }

    [Fact]
    public void InstanteDeGeracaoEhInicioDoExpedienteOuMeiaNoite()
    {
        var cal = SegundaASexta();

        var ocorrencias = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Diaria(somenteDiasUteis: false), cal, D(2026, 11, 27), D(2026, 11, 28));

        ocorrencias[0].InstanteGeracao.ShouldBe(cal.ParaInstante(D(2026, 11, 27), Oito));
        ocorrencias[1].InstanteGeracao.ShouldBe(cal.ParaInstante(D(2026, 11, 28), TimeOnly.MinValue));
    }

    [Fact]
    public void SemanalUsaChaveIsoInclusiveSemana53()
    {
        var ocorrencias = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Semanal(DayOfWeek.Monday, somenteDiasUteis: false), SegundaASexta(),
            D(2026, 12, 21), D(2027, 1, 10));

        ocorrencias.Select(o => o.ChavePeriodo).ShouldBe(["2026-W52", "2026-W53", "2027-W01"]);
        ocorrencias[1].DataGeracao.ShouldBe(D(2026, 12, 28));
        ocorrencias[1].InicioPeriodo.ShouldBe(D(2026, 12, 28));
        ocorrencias[1].FimPeriodo.ShouldBe(D(2027, 1, 3));
    }

    [Fact]
    public void SemanalEmDiaNaoUtilVaiParaProximoDiaUtilDaSemana()
    {
        var cal = SegundaASexta(D(2026, 11, 25)); // quarta é feriado

        var ocorrencia = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Semanal(DayOfWeek.Wednesday, somenteDiasUteis: true), cal,
            D(2026, 11, 23), D(2026, 11, 29)).ShouldHaveSingleItem();

        ocorrencia.DataGeracao.ShouldBe(D(2026, 11, 26));
        ocorrencia.ChavePeriodo.ShouldBe("2026-W48");
    }

    [Fact]
    public void SemanalNoSabadoSemDiasUteisVoltaParaUltimoDiaUtilDaSemana()
    {
        var ocorrencia = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Semanal(DayOfWeek.Saturday, somenteDiasUteis: true), SegundaASexta(),
            D(2026, 11, 23), D(2026, 11, 29)).ShouldHaveSingleItem();

        ocorrencia.DataGeracao.ShouldBe(D(2026, 11, 27)); // sexta
    }

    [Fact]
    public void SemanaInteiraSemExpedienteNaoGeraQuandoSomenteDiasUteis()
    {
        var cal = SegundaASexta(D(2026, 12, 21), D(2026, 12, 22), D(2026, 12, 23), D(2026, 12, 24), D(2026, 12, 25));

        AgendaRecorrencia.Ocorrencias(
                RegraRecorrencia.Semanal(DayOfWeek.Monday, somenteDiasUteis: true), cal, D(2026, 12, 21), D(2026, 12, 27))
            .ShouldBeEmpty();
    }

    [Theory]
    [InlineData(2027, 2, 28)] // fevereiro comum
    [InlineData(2028, 2, 29)] // ano bissexto
    [InlineData(2026, 4, 30)] // mês de 30 dias
    public void MensalDia31EmMesMaisCurtoUsaUltimoDia(int ano, int mes, int ultimoDia)
    {
        var inicio = D(ano, mes, 1);

        var ocorrencia = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Mensal(31, somenteDiasUteis: false), SegundaASexta(),
            inicio, inicio.AddMonths(1).AddDays(-1)).ShouldHaveSingleItem();

        ocorrencia.DataGeracao.ShouldBe(D(ano, mes, ultimoDia));
        ocorrencia.ChavePeriodo.ShouldBe($"{ano:D4}-{mes:D2}");
    }

    [Fact]
    public void MensalSomenteDiasUteisAvancaQuandoCaiNoFimDeSemana()
    {
        var ocorrencia = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Mensal(1, somenteDiasUteis: true), SegundaASexta(),
            D(2026, 8, 1), D(2026, 8, 31)).ShouldHaveSingleItem(); // 01/08/2026 é sábado

        ocorrencia.DataGeracao.ShouldBe(D(2026, 8, 3));
    }

    [Fact]
    public void MensalSomenteDiasUteisNoFimDoMesVoltaParaUltimoDiaUtil()
    {
        var ocorrencia = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Mensal(31, somenteDiasUteis: true), SegundaASexta(),
            D(2027, 1, 1), D(2027, 1, 31)).ShouldHaveSingleItem(); // 31/01/2027 é domingo

        ocorrencia.DataGeracao.ShouldBe(D(2027, 1, 29));
    }

    [Fact]
    public void IntervaloParcialSoIncluiOcorrenciasDentroDele()
    {
        AgendaRecorrencia.Ocorrencias(
                RegraRecorrencia.Mensal(10, somenteDiasUteis: false), SegundaASexta(), D(2026, 11, 11), D(2026, 11, 30))
            .ShouldBeEmpty();
    }

    [Fact]
    public void ChavesSaoUnicasEmUmAnoInteiro()
    {
        var ocorrencias = AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Diaria(somenteDiasUteis: false), SegundaASexta(), D(2028, 1, 1), D(2028, 12, 31));

        ocorrencias.Count.ShouldBe(366);
        ocorrencias.Select(o => o.ChavePeriodo).Distinct().Count().ShouldBe(366);
    }

    [Fact]
    public void IntervaloInvertidoLancaExcecao()
    {
        Should.Throw<ArgumentException>(() => AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Diaria(false), SegundaASexta(), D(2026, 11, 30), D(2026, 11, 1)));
    }

    [Fact]
    public void IntervaloMaiorQueLimiteLancaExcecao()
    {
        Should.Throw<ArgumentException>(() => AgendaRecorrencia.Ocorrencias(
            RegraRecorrencia.Diaria(false), SegundaASexta(), D(2020, 1, 1), D(2031, 1, 1)));
    }
}

public sealed class RegraRecorrenciaTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    public void MensalRejeitaDiaForaDe1A31(int dia)
    {
        Should.Throw<DomainException>(() => RegraRecorrencia.Mensal(dia, false));
    }

    [Fact]
    public void SemanalRejeitaDiaDaSemanaInvalido()
    {
        Should.Throw<DomainException>(() => RegraRecorrencia.Semanal((DayOfWeek)7, false));
    }

    [Fact]
    public void CriarExigeDiaDaSemanaParaSemanal()
    {
        Should.Throw<DomainException>(() => RegraRecorrencia.Criar(Frequencia.Semanal, null, null, false));
    }

    [Fact]
    public void CriarExigeDiaDoMesParaMensal()
    {
        Should.Throw<DomainException>(() => RegraRecorrencia.Criar(Frequencia.Mensal, null, null, false));
    }

    [Fact]
    public void CriarRejeitaCamposQueNaoPertencemAFrequencia()
    {
        Should.Throw<DomainException>(() => RegraRecorrencia.Criar(Frequencia.Diaria, DayOfWeek.Monday, null, false));
        Should.Throw<DomainException>(() => RegraRecorrencia.Criar(Frequencia.Semanal, DayOfWeek.Monday, 5, false));
    }

    [Fact]
    public void CriarMontaRegraValida()
    {
        var regra = RegraRecorrencia.Criar(Frequencia.Mensal, null, 15, true);

        regra.ShouldBe(RegraRecorrencia.Mensal(15, true));
    }
}
