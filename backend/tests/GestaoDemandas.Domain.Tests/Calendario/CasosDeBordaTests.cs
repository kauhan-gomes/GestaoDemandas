using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Comum;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;
using Shouldly;
using static GestaoDemandas.Domain.Tests.Calendarios;

namespace GestaoDemandas.Domain.Tests.Calendario;

/// <summary>
/// Casos de borda: horário de verão (o Brasil pode voltar a adotá-lo) e entradas inválidas.
/// Usa o fuso real de Nova York, que tem horário de verão.
/// </summary>
public sealed class CasosDeBordaTests
{
    private static readonly TimeZoneInfo NovaYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    private static CalendarioFilial CalendarioNovaYork() =>
        new(NovaYork, [new Expediente(DayOfWeek.Sunday, Oito, Dezoito)]);

    [Fact]
    public void HorarioInexistenteNoInicioDoHorarioDeVeraoAvancaParaPrimeiroHorarioValido()
    {
        // 08/03/2026: relógios de NY pulam de 02:00 para 03:00.
        var instante = CalendarioNovaYork().ParaInstante(D(2026, 3, 8), new TimeOnly(2, 30));

        instante.UtcDateTime.ShouldBe(new DateTime(2026, 3, 8, 7, 0, 0, DateTimeKind.Utc)); // 03:00 EDT
    }

    [Fact]
    public void HorarioAmbiguoNoFimDoHorarioDeVeraoUsaPrimeiraOcorrencia()
    {
        // 01/11/2026: 01:00–02:00 acontece duas vezes em NY.
        var instante = CalendarioNovaYork().ParaInstante(D(2026, 11, 1), new TimeOnly(1, 30));

        instante.Offset.ShouldBe(TimeSpan.FromHours(-4)); // EDT (primeira ocorrência)
    }

    [Fact]
    public void ExpedienteRejeitaDiaDaSemanaInvalido()
    {
        Should.Throw<DomainException>(() => new Expediente((DayOfWeek)9, Oito, Dezoito));
    }

    [Fact]
    public void CalendarioExpoeExpedientesEDatasSemExpediente()
    {
        var feriado = D(2026, 12, 25);
        var cal = SegundaASexta(feriado);

        cal.Expedientes.Count.ShouldBe(5);
        cal.DatasSemExpediente.ShouldBe([feriado]);
    }

    [Fact]
    public void RegraRecorrenciaRejeitaFrequenciaInvalida()
    {
        Should.Throw<DomainException>(() => RegraRecorrencia.Criar((Frequencia)99, null, null, false));
    }

    [Fact]
    public void RegraPrazoRejeitaTipoInvalido()
    {
        Should.Throw<DomainException>(() => RegraPrazo.Criar((TipoPrazo)99, null, null, false));
    }
}
