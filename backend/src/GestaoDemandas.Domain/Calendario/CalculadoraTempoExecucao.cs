namespace GestaoDemandas.Domain.Calendario;

/// <summary>
/// Calcula o tempo útil líquido de execução de um ticket: apenas os trechos dentro do expediente
/// da filial (respeitando dias da semana, sábados e datas sem expediente), descontando períodos
/// de impedimento. Função pura e determinística.
/// </summary>
public static class CalculadoraTempoExecucao
{
    public static TimeSpan CalcularTempoUtilLiquido(
        DateTimeOffset inicio,
        DateTimeOffset fim,
        CalendarioFilial calendario,
        IEnumerable<(DateTimeOffset Inicio, DateTimeOffset Fim)>? impedimentos = null)
    {
        ArgumentNullException.ThrowIfNull(calendario);

        if (fim <= inicio)
        {
            return TimeSpan.Zero;
        }

        var dataInicio = calendario.DataLocal(inicio);
        var dataFim = calendario.DataLocal(fim);

        var trechos = new List<(DateTimeOffset Inicio, DateTimeOffset Fim)>();
        for (var data = dataInicio; data <= dataFim; data = data.AddDays(1))
        {
            var expediente = calendario.ExpedienteDo(data);
            if (expediente is null)
            {
                continue;
            }

            var expInicio = calendario.ParaInstante(data, expediente.Inicio);
            var expFim = calendario.ParaInstante(data, expediente.Fim);

            var segInicio = inicio > expInicio ? inicio : expInicio;
            var segFim = fim < expFim ? fim : expFim;

            if (segFim > segInicio)
            {
                trechos.Add((segInicio, segFim));
            }
        }

        if (impedimentos is not null && trechos.Count > 0)
        {
            foreach (var (impInicio, impFim) in impedimentos)
            {
                if (impFim <= impInicio)
                {
                    continue;
                }

                trechos = SubtrairIntervalo(trechos, impInicio, impFim);
                if (trechos.Count == 0)
                {
                    break;
                }
            }
        }

        var totalTicks = 0L;
        foreach (var (segInicio, segFim) in trechos)
        {
            totalTicks += (segFim - segInicio).Ticks;
        }

        return TimeSpan.FromTicks(totalTicks);
    }

    private static List<(DateTimeOffset Inicio, DateTimeOffset Fim)> SubtrairIntervalo(
        List<(DateTimeOffset Inicio, DateTimeOffset Fim)> trechos,
        DateTimeOffset corteInicio,
        DateTimeOffset corteFim)
    {
        var resultado = new List<(DateTimeOffset Inicio, DateTimeOffset Fim)>(trechos.Count);

        foreach (var (segInicio, segFim) in trechos)
        {
            // Sem sobreposição: mantém intacto.
            if (corteFim <= segInicio || corteInicio >= segFim)
            {
                resultado.Add((segInicio, segFim));
                continue;
            }

            // Sobra trecho antes do impedimento.
            if (corteInicio > segInicio)
            {
                resultado.Add((segInicio, corteInicio));
            }

            // Sobra trecho depois do impedimento.
            if (corteFim < segFim)
            {
                resultado.Add((corteFim, segFim));
            }
        }

        return resultado;
    }
}
