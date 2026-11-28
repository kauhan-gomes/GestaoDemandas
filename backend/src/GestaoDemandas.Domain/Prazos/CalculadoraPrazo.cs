using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Recorrencia;

namespace GestaoDemandas.Domain.Prazos;

/// <summary>Calcula o prazo (instante absoluto) de uma ocorrência conforme a regra de prazo.</summary>
public static class CalculadoraPrazo
{
    public static DateTimeOffset? Calcular(RegraPrazo regra, Ocorrencia ocorrencia, CalendarioFilial calendario)
    {
        ArgumentNullException.ThrowIfNull(regra);
        ArgumentNullException.ThrowIfNull(ocorrencia);
        ArgumentNullException.ThrowIfNull(calendario);

        return regra.Tipo switch
        {
            TipoPrazo.Indefinido => null,

            TipoPrazo.FimDoExpediente => calendario.FimDoDia(ocorrencia.DataGeracao),

            TipoPrazo.FimDoPeriodo =>
                calendario.UltimoDiaUtilEntre(ocorrencia.DataGeracao, ocorrencia.FimPeriodo) is { } ultimoUtil
                    ? calendario.FimDoDia(ultimoUtil)
                    : calendario.ParaInstante(ocorrencia.FimPeriodo, CalendarioFilial.FimDoDiaSemExpediente),

            TipoPrazo.Relativo => calendario.ParaInstante(
                regra.EmDiasUteis
                    ? calendario.AvancarDiasUteis(ocorrencia.DataGeracao, regra.Dias!.Value)
                    : ocorrencia.DataGeracao.AddDays(regra.Dias!.Value),
                regra.Hora!.Value),

            _ => throw new ArgumentOutOfRangeException(nameof(regra), regra.Tipo, "Tipo de prazo inválido."),
        };
    }
}
