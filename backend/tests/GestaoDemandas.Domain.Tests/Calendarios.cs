using GestaoDemandas.Domain.Calendario;

namespace GestaoDemandas.Domain.Tests;

/// <summary>
/// Calendários reais de filial usados nos testes (objetos de domínio de verdade, não mocks).
/// </summary>
internal static class Calendarios
{
    public static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public static readonly TimeOnly Oito = new(8, 0);
    public static readonly TimeOnly Doze = new(12, 0);
    public static readonly TimeOnly Dezoito = new(18, 0);

    /// <summary>Segunda a sexta, 08:00–18:00, sem sábado e domingo.</summary>
    public static CalendarioFilial SegundaASexta(params DateOnly[] datasSemExpediente) =>
        new(SaoPaulo,
            [
                new Expediente(DayOfWeek.Monday, Oito, Dezoito),
                new Expediente(DayOfWeek.Tuesday, Oito, Dezoito),
                new Expediente(DayOfWeek.Wednesday, Oito, Dezoito),
                new Expediente(DayOfWeek.Thursday, Oito, Dezoito),
                new Expediente(DayOfWeek.Friday, Oito, Dezoito),
            ],
            datasSemExpediente);

    /// <summary>Segunda a sexta 08:00–18:00 e sábado 08:00–12:00.</summary>
    public static CalendarioFilial ComSabado() =>
        new(SaoPaulo,
            [
                new Expediente(DayOfWeek.Monday, Oito, Dezoito),
                new Expediente(DayOfWeek.Tuesday, Oito, Dezoito),
                new Expediente(DayOfWeek.Wednesday, Oito, Dezoito),
                new Expediente(DayOfWeek.Thursday, Oito, Dezoito),
                new Expediente(DayOfWeek.Friday, Oito, Dezoito),
                new Expediente(DayOfWeek.Saturday, Oito, Doze),
            ]);

    public static DateOnly D(int ano, int mes, int dia) => new(ano, mes, dia);
}
