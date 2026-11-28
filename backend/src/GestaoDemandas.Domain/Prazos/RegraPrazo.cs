using GestaoDemandas.Domain.Comum;

namespace GestaoDemandas.Domain.Prazos;

/// <summary>Como o prazo de um ticket gerado por modelo recorrente é calculado.</summary>
public sealed record RegraPrazo
{
    public const int MaximoDias = 365;

    private RegraPrazo(TipoPrazo tipo, int? dias, TimeOnly? hora, bool emDiasUteis)
    {
        Tipo = tipo;
        Dias = dias;
        Hora = hora;
        EmDiasUteis = emDiasUteis;
    }

    public static RegraPrazo Indefinido { get; } = new(TipoPrazo.Indefinido, null, null, false);

    public static RegraPrazo FimDoExpediente { get; } = new(TipoPrazo.FimDoExpediente, null, null, false);

    public static RegraPrazo FimDoPeriodo { get; } = new(TipoPrazo.FimDoPeriodo, null, null, false);

    public TipoPrazo Tipo { get; }

    /// <summary>Quantidade de dias após a geração (somente relativo).</summary>
    public int? Dias { get; }

    /// <summary>Horário local do prazo (somente relativo).</summary>
    public TimeOnly? Hora { get; }

    /// <summary>Se os dias do prazo relativo contam apenas dias úteis.</summary>
    public bool EmDiasUteis { get; }

    public static RegraPrazo Relativo(int dias, TimeOnly hora, bool emDiasUteis)
    {
        if (dias is < 0 or > MaximoDias)
        {
            throw new DomainException($"O prazo relativo deve ter entre 0 e {MaximoDias} dias.");
        }

        return new(TipoPrazo.Relativo, dias, hora, emDiasUteis);
    }

    /// <summary>Monta a regra a partir de dados de entrada, validando a combinação de campos.</summary>
    public static RegraPrazo Criar(TipoPrazo tipo, int? dias, TimeOnly? hora, bool emDiasUteis)
    {
        if (tipo == TipoPrazo.Relativo)
        {
            if (dias is null || hora is null)
            {
                throw new DomainException("Prazo relativo exige a quantidade de dias e o horário.");
            }

            return Relativo(dias.Value, hora.Value, emDiasUteis);
        }

        if (dias is not null || hora is not null || emDiasUteis)
        {
            throw new DomainException("Dias, horário e dias úteis só se aplicam ao prazo relativo.");
        }

        return tipo switch
        {
            TipoPrazo.Indefinido => Indefinido,
            TipoPrazo.FimDoExpediente => FimDoExpediente,
            TipoPrazo.FimDoPeriodo => FimDoPeriodo,
            _ => throw new DomainException("Tipo de prazo inválido."),
        };
    }
}
