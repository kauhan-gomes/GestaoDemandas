namespace GestaoDemandas.Domain.Recorrencia;

/// <summary>
/// Uma ocorrência devida de um modelo recorrente.
/// </summary>
/// <param name="ChavePeriodo">Identifica o período de forma única (yyyy-MM-dd, yyyy-Www ISO ou yyyy-MM); base da idempotência.</param>
/// <param name="InicioPeriodo">Primeiro dia do período (dia, segunda-feira da semana ISO ou dia 1 do mês).</param>
/// <param name="FimPeriodo">Último dia do período.</param>
/// <param name="DataGeracao">Data local em que o ticket deve ser gerado.</param>
/// <param name="InstanteGeracao">Início do expediente da data de geração (ou 00:00 se não houver expediente).</param>
public sealed record Ocorrencia(
    string ChavePeriodo,
    DateOnly InicioPeriodo,
    DateOnly FimPeriodo,
    DateOnly DataGeracao,
    DateTimeOffset InstanteGeracao);
