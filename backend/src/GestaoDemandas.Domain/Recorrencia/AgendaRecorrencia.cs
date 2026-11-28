using System.Globalization;
using GestaoDemandas.Domain.Calendario;

namespace GestaoDemandas.Domain.Recorrencia;

/// <summary>
/// Calcula, de forma pura e determinística, as ocorrências de uma regra de recorrência
/// cuja data de geração cai em um intervalo de datas.
/// </summary>
public static class AgendaRecorrencia
{
    /// <summary>Limite do intervalo consultado, para evitar consumo excessivo de recursos.</summary>
    public const int MaximoDiasIntervalo = 3660;

    public static IReadOnlyList<Ocorrencia> Ocorrencias(
        RegraRecorrencia regra,
        CalendarioFilial calendario,
        DateOnly de,
        DateOnly ate)
    {
        ArgumentNullException.ThrowIfNull(regra);
        ArgumentNullException.ThrowIfNull(calendario);

        if (ate < de)
        {
            throw new ArgumentException("A data final deve ser igual ou posterior à inicial.", nameof(ate));
        }

        if (ate.DayNumber - de.DayNumber > MaximoDiasIntervalo)
        {
            throw new ArgumentException($"O intervalo não pode passar de {MaximoDiasIntervalo} dias.", nameof(ate));
        }

        var resultado = new List<Ocorrencia>();
        foreach (var (inicio, fim, chave) in Periodos(regra.Frequencia, de, ate))
        {
            if (DataDeGeracao(regra, calendario, inicio, fim) is { } geracao && geracao >= de && geracao <= ate)
            {
                resultado.Add(new Ocorrencia(chave, inicio, fim, geracao, calendario.InicioDoDia(geracao)));
            }
        }

        return resultado;
    }

    private static IEnumerable<(DateOnly Inicio, DateOnly Fim, string Chave)> Periodos(
        Frequencia frequencia, DateOnly de, DateOnly ate)
    {
        switch (frequencia)
        {
            case Frequencia.Diaria:
                for (var d = de; d <= ate; d = d.AddDays(1))
                {
                    yield return (d, d, d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                }

                break;

            case Frequencia.Semanal:
                for (var segunda = de.AddDays(-DiasDesdeSegunda(de.DayOfWeek)); segunda <= ate; segunda = segunda.AddDays(7))
                {
                    var data = segunda.ToDateTime(TimeOnly.MinValue);
                    var chave = string.Create(
                        CultureInfo.InvariantCulture,
                        $"{ISOWeek.GetYear(data):D4}-W{ISOWeek.GetWeekOfYear(data):D2}");
                    yield return (segunda, segunda.AddDays(6), chave);
                }

                break;

            case Frequencia.Mensal:
                for (var primeiro = new DateOnly(de.Year, de.Month, 1); primeiro <= ate; primeiro = primeiro.AddMonths(1))
                {
                    yield return (primeiro, primeiro.AddMonths(1).AddDays(-1),
                        primeiro.ToString("yyyy-MM", CultureInfo.InvariantCulture));
                }

                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(frequencia), frequencia, "Frequência inválida.");
        }
    }

    /// <summary>
    /// Data de geração dentro do período. Com "somente dias úteis", se a data nominal não for útil,
    /// usa o próximo dia útil do período; se não houver, o último dia útil anterior do período;
    /// se o período inteiro não tiver dia útil, não gera (null).
    /// </summary>
    private static DateOnly? DataDeGeracao(RegraRecorrencia regra, CalendarioFilial calendario, DateOnly inicio, DateOnly fim)
    {
        var nominal = regra.Frequencia switch
        {
            Frequencia.Diaria => inicio,
            Frequencia.Semanal => inicio.AddDays(DiasDesdeSegunda(regra.DiaSemana!.Value)),
            Frequencia.Mensal => new DateOnly(inicio.Year, inicio.Month,
                Math.Min(regra.DiaMes!.Value, DateTime.DaysInMonth(inicio.Year, inicio.Month))),
            _ => throw new ArgumentOutOfRangeException(nameof(regra), regra.Frequencia, "Frequência inválida."),
        };

        if (!regra.SomenteDiasUteis || calendario.EhDiaUtil(nominal))
        {
            return nominal;
        }

        if (regra.Frequencia == Frequencia.Diaria)
        {
            return null;
        }

        return calendario.PrimeiroDiaUtilEntre(nominal, fim) ?? calendario.UltimoDiaUtilEntre(inicio, nominal);
    }

    private static int DiasDesdeSegunda(DayOfWeek dia) => ((int)dia + 6) % 7;
}
