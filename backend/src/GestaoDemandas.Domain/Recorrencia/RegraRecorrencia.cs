using GestaoDemandas.Domain.Comum;

namespace GestaoDemandas.Domain.Recorrencia;

/// <summary>
/// Regra de recorrência de um modelo. Só pode ser construída em estado válido:
/// diária (sem dia), semanal (com dia da semana) ou mensal (com dia do mês 1–31).
/// </summary>
public sealed record RegraRecorrencia
{
    private RegraRecorrencia(Frequencia frequencia, DayOfWeek? diaSemana, int? diaMes, bool somenteDiasUteis)
    {
        Frequencia = frequencia;
        DiaSemana = diaSemana;
        DiaMes = diaMes;
        SomenteDiasUteis = somenteDiasUteis;
    }

    public Frequencia Frequencia { get; }

    /// <summary>Dia da semana de geração (somente semanal).</summary>
    public DayOfWeek? DiaSemana { get; }

    /// <summary>Dia do mês de geração, 1–31 (somente mensal). Em meses mais curtos, usa o último dia.</summary>
    public int? DiaMes { get; }

    /// <summary>Se verdadeiro, só gera em dias úteis da filial.</summary>
    public bool SomenteDiasUteis { get; }

    public static RegraRecorrencia Diaria(bool somenteDiasUteis) =>
        new(Frequencia.Diaria, null, null, somenteDiasUteis);

    public static RegraRecorrencia Semanal(DayOfWeek diaSemana, bool somenteDiasUteis)
    {
        if (!Enum.IsDefined(diaSemana))
        {
            throw new DomainException("Dia da semana inválido.");
        }

        return new(Frequencia.Semanal, diaSemana, null, somenteDiasUteis);
    }

    public static RegraRecorrencia Mensal(int diaMes, bool somenteDiasUteis)
    {
        if (diaMes is < 1 or > 31)
        {
            throw new DomainException("O dia do mês deve estar entre 1 e 31.");
        }

        return new(Frequencia.Mensal, null, diaMes, somenteDiasUteis);
    }

    /// <summary>Monta a regra a partir de dados de entrada, validando a combinação de campos.</summary>
    public static RegraRecorrencia Criar(Frequencia frequencia, DayOfWeek? diaSemana, int? diaMes, bool somenteDiasUteis) =>
        frequencia switch
        {
            Frequencia.Diaria when diaSemana is null && diaMes is null => Diaria(somenteDiasUteis),
            Frequencia.Semanal when diaSemana is not null && diaMes is null => Semanal(diaSemana.Value, somenteDiasUteis),
            Frequencia.Mensal when diaMes is not null && diaSemana is null => Mensal(diaMes.Value, somenteDiasUteis),
            Frequencia.Diaria => throw new DomainException("Recorrência diária não aceita dia da semana nem dia do mês."),
            Frequencia.Semanal => throw new DomainException("Recorrência semanal exige somente o dia da semana."),
            Frequencia.Mensal => throw new DomainException("Recorrência mensal exige somente o dia do mês."),
            _ => throw new DomainException("Frequência inválida."),
        };
}
