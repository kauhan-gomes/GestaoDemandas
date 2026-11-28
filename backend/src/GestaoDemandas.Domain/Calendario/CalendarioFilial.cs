using GestaoDemandas.Domain.Comum;

namespace GestaoDemandas.Domain.Calendario;

/// <summary>
/// Calendário de trabalho de uma filial: fuso horário, expediente por dia da semana
/// e datas sem expediente (feriados, recessos). Um dia é útil quando tem expediente
/// e não está entre as datas sem expediente.
/// </summary>
public sealed class CalendarioFilial
{
    /// <summary>Último segundo do dia, usado quando não há expediente.</summary>
    public static readonly TimeOnly FimDoDiaSemExpediente = new(23, 59, 59);

    private readonly Dictionary<DayOfWeek, Expediente> _expedientes;
    private readonly HashSet<DateOnly> _datasSemExpediente;

    public CalendarioFilial(
        TimeZoneInfo fuso,
        IEnumerable<Expediente> expedientes,
        IEnumerable<DateOnly>? datasSemExpediente = null)
    {
        ArgumentNullException.ThrowIfNull(fuso);
        ArgumentNullException.ThrowIfNull(expedientes);

        var lista = expedientes.ToList();
        if (lista.Count == 0)
        {
            throw new DomainException("A filial precisa ter ao menos um dia de expediente.");
        }

        if (lista.GroupBy(e => e.Dia).Any(g => g.Count() > 1))
        {
            throw new DomainException("Cada dia da semana pode ter apenas um expediente.");
        }

        Fuso = fuso;
        _expedientes = lista.ToDictionary(e => e.Dia);
        _datasSemExpediente = datasSemExpediente?.ToHashSet() ?? [];
    }

    public TimeZoneInfo Fuso { get; }

    public IReadOnlyCollection<Expediente> Expedientes => _expedientes.Values;

    public IReadOnlySet<DateOnly> DatasSemExpediente => _datasSemExpediente;

    public bool EhDiaUtil(DateOnly data) =>
        _expedientes.ContainsKey(data.DayOfWeek) && !_datasSemExpediente.Contains(data);

    public Expediente? ExpedienteDo(DateOnly data) =>
        EhDiaUtil(data) ? _expedientes[data.DayOfWeek] : null;

    /// <summary>Primeiro dia útil no intervalo fechado [inicio, fim], ou null.</summary>
    public DateOnly? PrimeiroDiaUtilEntre(DateOnly inicio, DateOnly fim)
    {
        for (var d = inicio; d <= fim; d = d.AddDays(1))
        {
            if (EhDiaUtil(d))
            {
                return d;
            }
        }

        return null;
    }

    /// <summary>Último dia útil no intervalo fechado [inicio, fim], ou null.</summary>
    public DateOnly? UltimoDiaUtilEntre(DateOnly inicio, DateOnly fim)
    {
        for (var d = fim; d >= inicio; d = d.AddDays(-1))
        {
            if (EhDiaUtil(d))
            {
                return d;
            }
        }

        return null;
    }

    /// <summary>
    /// Avança <paramref name="dias"/> dias úteis a partir de <paramref name="data"/> (exclusiva).
    /// Com zero dias, retorna a própria data. Sempre termina, pois há ao menos um dia de expediente
    /// na semana e o conjunto de datas sem expediente é finito.
    /// </summary>
    public DateOnly AvancarDiasUteis(DateOnly data, int dias)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dias);

        var atual = data;
        var restantes = dias;
        while (restantes > 0)
        {
            atual = atual.AddDays(1);
            if (EhDiaUtil(atual))
            {
                restantes--;
            }
        }

        return atual;
    }

    /// <summary>Início do expediente do dia, ou 00:00 se o dia não tiver expediente.</summary>
    public DateTimeOffset InicioDoDia(DateOnly data) =>
        ParaInstante(data, ExpedienteDo(data)?.Inicio ?? TimeOnly.MinValue);

    /// <summary>Fim do expediente do dia, ou 23:59:59 se o dia não tiver expediente.</summary>
    public DateTimeOffset FimDoDia(DateOnly data) =>
        ParaInstante(data, ExpedienteDo(data)?.Fim ?? FimDoDiaSemExpediente);

    /// <summary>Converte data e hora locais da filial em um instante absoluto.</summary>
    public DateTimeOffset ParaInstante(DateOnly data, TimeOnly hora)
    {
        var local = data.ToDateTime(hora, DateTimeKind.Unspecified);

        // Horário inexistente (início de horário de verão): avança até o primeiro horário válido.
        while (Fuso.IsInvalidTime(local))
        {
            local = local.AddMinutes(30);
        }

        // Horário ambíguo (fim de horário de verão): usa a primeira ocorrência (maior offset).
        var offset = Fuso.IsAmbiguousTime(local)
            ? Fuso.GetAmbiguousTimeOffsets(local).Max()
            : Fuso.GetUtcOffset(local);

        return new DateTimeOffset(local, offset);
    }

    /// <summary>Data local da filial correspondente a um instante.</summary>
    public DateOnly DataLocal(DateTimeOffset instante) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, Fuso).DateTime);
}
