namespace GestaoDemandas.Domain.Prazos;

public enum TipoPrazo
{
    /// <summary>Sem prazo.</summary>
    Indefinido = 0,

    /// <summary>Fim do expediente do dia de geração.</summary>
    FimDoExpediente = 1,

    /// <summary>Fim do expediente do último dia útil do período (dia/semana/mês).</summary>
    FimDoPeriodo = 2,

    /// <summary>N dias (úteis ou corridos) após a geração, em um horário fixo.</summary>
    Relativo = 3,
}
