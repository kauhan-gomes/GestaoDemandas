using GestaoDemandas.Domain.Calendario;
using Shouldly;

namespace GestaoDemandas.Domain.Tests.Calendario;

public sealed class CalculadoraTempoExecucaoTests
{
    private static readonly TimeSpan Brt = TimeSpan.FromHours(-3);

    private static DateTimeOffset Br(int ano, int mes, int dia, int hora, int min = 0) =>
        new(ano, mes, dia, hora, min, 0, Brt);

    [Fact]
    public void MesmoDiaDentroDoExpedienteSemImpedimentosRetornaDiferencaExata()
    {
        var cal = Calendarios.SegundaASexta();
        var inicio = Br(2026, 11, 30, 9, 0);  // segunda 09:00
        var fim = Br(2026, 11, 30, 11, 30);   // segunda 11:30

        CalculadoraTempoExecucao.CalcularTempoUtilLiquido(inicio, fim, cal)
            .ShouldBe(TimeSpan.FromHours(2.5));
    }

    [Fact]
    public void ViradaDeNoiteDescontaForaDoExpediente()
    {
        var cal = Calendarios.SegundaASexta(); // 08:00 - 18:00
        var inicio = Br(2026, 11, 30, 16, 0); // seg 16:00 -> 2h úteis na segunda
        var fim = Br(2026, 12, 1, 10, 0);     // ter 10:00 -> 2h úteis na terça

        // Tempo corrido = 18h; tempo útil = 4h.
        CalculadoraTempoExecucao.CalcularTempoUtilLiquido(inicio, fim, cal)
            .ShouldBe(TimeSpan.FromHours(4));
    }

    [Fact]
    public void ComImpedimentosDescontaApenasTrechoDentroDoExpediente()
    {
        var cal = Calendarios.SegundaASexta();
        var inicio = Br(2026, 11, 30, 9, 0);
        var fim = Br(2026, 11, 30, 15, 0); // 6h úteis brutas

        var impedimentos = new[]
        {
            (Br(2026, 11, 30, 10, 0), Br(2026, 11, 30, 11, 30)), // -1h30
            (Br(2026, 11, 30, 13, 0), Br(2026, 11, 30, 14, 0)),  // -1h00
        };

        CalculadoraTempoExecucao.CalcularTempoUtilLiquido(inicio, fim, cal, impedimentos)
            .ShouldBe(TimeSpan.FromHours(3.5));
    }

    [Fact]
    public void FilialComSabadoContaExpedienteDeSabadoEPulaDomingo()
    {
        var cal = Calendarios.ComSabado(); // seg-sex 08-18, sáb 08-12, dom sem expediente
        var inicio = Br(2026, 12, 4, 17, 0); // sex 17:00 -> 1h na sexta
        var fim = Br(2026, 12, 7, 9, 0);     // seg 09:00 -> 4h no sábado + 0h domingo + 1h na segunda

        CalculadoraTempoExecucao.CalcularTempoUtilLiquido(inicio, fim, cal)
            .ShouldBe(TimeSpan.FromHours(6));
    }

    [Fact]
    public void PulaFeriadoCadastradoNaFilial()
    {
        var cal = Calendarios.SegundaASexta(new DateOnly(2026, 12, 1)); // terça feriado
        var inicio = Br(2026, 11, 30, 17, 0); // seg 17:00 -> 1h
        var fim = Br(2026, 12, 2, 10, 0);     // qua 10:00 -> 2h (terça pulada)

        CalculadoraTempoExecucao.CalcularTempoUtilLiquido(inicio, fim, cal)
            .ShouldBe(TimeSpan.FromHours(3));
    }

    [Fact]
    public void FimIgualOuAnteriorAoInicioOuImpedimentoCobrindoTudoRetornaZero()
    {
        var cal = Calendarios.SegundaASexta();
        var t = Br(2026, 11, 30, 10, 0);

        CalculadoraTempoExecucao.CalcularTempoUtilLiquido(t, t, cal).ShouldBe(TimeSpan.Zero);
        CalculadoraTempoExecucao.CalcularTempoUtilLiquido(t.AddHours(1), t, cal).ShouldBe(TimeSpan.Zero);
        CalculadoraTempoExecucao.CalcularTempoUtilLiquido(
            t, t.AddHours(2), cal, [(t.AddMinutes(-10), t.AddHours(3))]).ShouldBe(TimeSpan.Zero);
    }
}
