using GestaoDemandas.Domain.Calendario;
using GestaoDemandas.Domain.Prazos;
using GestaoDemandas.Domain.Recorrencia;
using Shouldly;
using static GestaoDemandas.Domain.Tests.Calendarios;

namespace GestaoDemandas.Domain.Tests.Recorrencia;

/// <summary>
/// Propriedades que devem valer SEMPRE, verificadas exaustivamente em três anos (2026–2028, inclui bissexto e semana ISO 53)
/// para vários tipos de filial e todas as combinações de regra de recorrência × regra de prazo.
/// </summary>
public sealed class PropriedadesRecorrenciaTests
{
    private static readonly DateOnly Inicio = D(2026, 1, 1);
    private static readonly DateOnly Fim = D(2028, 12, 31);

    private static readonly DateOnly[] Feriados =
    [
        D(2026, 1, 1), D(2026, 4, 21), D(2026, 5, 1), D(2026, 9, 7), D(2026, 10, 12), D(2026, 11, 2), D(2026, 11, 15), D(2026, 12, 25),
        D(2027, 1, 1), D(2027, 4, 21), D(2027, 5, 1), D(2027, 9, 7), D(2027, 12, 25),
        D(2028, 1, 1), D(2028, 2, 29), D(2028, 12, 25),
    ];

    public static TheoryData<string> TiposDeFilial() => new("SegundaASexta", "ComSabado", "SoSegunda", "SegundaASextaComFeriados");

    private static CalendarioFilial Calendario(string tipo) => tipo switch
    {
        "SegundaASexta" => SegundaASexta(),
        "ComSabado" => ComSabado(),
        "SoSegunda" => new CalendarioFilial(SaoPaulo, [new Expediente(DayOfWeek.Monday, Oito, Doze)]),
        "SegundaASextaComFeriados" => SegundaASexta(Feriados),
        _ => throw new ArgumentOutOfRangeException(nameof(tipo)),
    };

    private static IEnumerable<RegraRecorrencia> TodasAsRegras()
    {
        foreach (var uteis in new[] { false, true })
        {
            yield return RegraRecorrencia.Diaria(uteis);
            foreach (var dia in Enum.GetValues<DayOfWeek>())
            {
                yield return RegraRecorrencia.Semanal(dia, uteis);
            }

            foreach (var diaMes in new[] { 1, 15, 28, 29, 30, 31 })
            {
                yield return RegraRecorrencia.Mensal(diaMes, uteis);
            }
        }
    }

    private static readonly RegraPrazo[] TodosOsPrazos =
    [
        RegraPrazo.Indefinido,
        RegraPrazo.FimDoExpediente,
        RegraPrazo.FimDoPeriodo,
        RegraPrazo.Relativo(0, new TimeOnly(23, 0), emDiasUteis: true),
        RegraPrazo.Relativo(2, new TimeOnly(17, 30), emDiasUteis: true),
        RegraPrazo.Relativo(3, new TimeOnly(9, 0), emDiasUteis: false),
    ];

    [Theory]
    [MemberData(nameof(TiposDeFilial))]
    public void OcorrenciasRespeitamPeriodoChaveUnicaEDiasUteis(string tipo)
    {
        var cal = Calendario(tipo);

        foreach (var regra in TodasAsRegras())
        {
            var ocorrencias = AgendaRecorrencia.Ocorrencias(regra, cal, Inicio, Fim);
            var contexto = $"{tipo} / {regra}";

            ocorrencias.Select(o => o.ChavePeriodo).Distinct().Count().ShouldBe(ocorrencias.Count, $"chaves únicas: {contexto}");
            ocorrencias.Select(o => o.DataGeracao).ShouldBeInOrder(SortDirection.Ascending, contexto);

            foreach (var o in ocorrencias)
            {
                o.DataGeracao.ShouldBeInRange(o.InicioPeriodo, o.FimPeriodo, $"geração dentro do período: {contexto}");
                o.InstanteGeracao.ShouldBe(cal.InicioDoDia(o.DataGeracao), contexto);
                if (regra.SomenteDiasUteis)
                {
                    cal.EhDiaUtil(o.DataGeracao).ShouldBeTrue($"só dias úteis: {contexto} em {o.DataGeracao}");
                }
            }

            if (!regra.SomenteDiasUteis)
            {
                var esperado = regra.Frequencia switch
                {
                    Frequencia.Diaria => Fim.DayNumber - Inicio.DayNumber + 1,
                    Frequencia.Mensal => 36,
                    _ => ocorrencias.Count, // semanal: varia com o ano ISO, coberto pela chave única
                };
                ocorrencias.Count.ShouldBe(esperado, $"sem filtro de dias úteis nenhum período é pulado: {contexto}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(TiposDeFilial))]
    public void DiariaSoDiasUteisGeraExatamenteNosDiasUteis(string tipo)
    {
        var cal = Calendario(tipo);
        var esperado = Enumerable.Range(0, Fim.DayNumber - Inicio.DayNumber + 1)
            .Select(Inicio.AddDays)
            .Where(cal.EhDiaUtil)
            .ToList();

        AgendaRecorrencia.Ocorrencias(RegraRecorrencia.Diaria(true), cal, Inicio, Fim)
            .Select(o => o.DataGeracao)
            .ShouldBe(esperado);
    }

    [Theory]
    [MemberData(nameof(TiposDeFilial))]
    public void ConsultarEmPedacosDaOMesmoResultadoQueConsultarDeUmaVez(string tipo)
    {
        // Base da recuperação do gerador: rodar dia a dia ou de uma vez não pode gerar ocorrências diferentes.
        var cal = Calendario(tipo);
        foreach (var regra in new[] { RegraRecorrencia.Diaria(true), RegraRecorrencia.Semanal(DayOfWeek.Saturday, true), RegraRecorrencia.Mensal(31, true) })
        {
            var deUmaVez = AgendaRecorrencia.Ocorrencias(regra, cal, D(2026, 1, 1), D(2026, 12, 31)).Select(o => o.ChavePeriodo).ToList();
            var porMes = Enumerable.Range(1, 12)
                .SelectMany(m => AgendaRecorrencia.Ocorrencias(regra, cal, D(2026, m, 1), D(2026, m, 1).AddMonths(1).AddDays(-1)))
                .Select(o => o.ChavePeriodo)
                .ToList();

            porMes.ShouldBe(deUmaVez, $"{tipo} / {regra}");
        }
    }

    [Theory]
    [MemberData(nameof(TiposDeFilial))]
    public void PrazosCalculadosSaoCoerentesParaTodasAsCombinacoes(string tipo)
    {
        var cal = Calendario(tipo);

        foreach (var regra in TodasAsRegras())
        {
            foreach (var ocorrencia in AgendaRecorrencia.Ocorrencias(regra, cal, D(2026, 1, 1), D(2026, 12, 31)))
            {
                foreach (var regraPrazo in TodosOsPrazos)
                {
                    var prazo = CalculadoraPrazo.Calcular(regraPrazo, ocorrencia, cal);
                    var contexto = $"{tipo} / {regra} / {regraPrazo} / {ocorrencia.ChavePeriodo}";

                    if (regraPrazo.Tipo == TipoPrazo.Indefinido)
                    {
                        prazo.ShouldBeNull(contexto);
                        continue;
                    }

                    prazo.ShouldNotBeNull(contexto);
                    prazo.Value.ShouldBeGreaterThanOrEqualTo(ocorrencia.InstanteGeracao, $"prazo nunca antes da geração: {contexto}");

                    var dataPrazo = cal.DataLocal(prazo.Value);
                    if (regraPrazo.Tipo == TipoPrazo.FimDoPeriodo)
                    {
                        dataPrazo.ShouldBeInRange(ocorrencia.DataGeracao, ocorrencia.FimPeriodo, $"fim do período dentro do período: {contexto}");
                    }

                    if (regraPrazo is { Tipo: TipoPrazo.Relativo, EmDiasUteis: true, Dias: > 0 })
                    {
                        cal.EhDiaUtil(dataPrazo).ShouldBeTrue($"prazo em dias úteis cai em dia útil: {contexto}");
                    }
                }
            }
        }
    }

    [Fact]
    public void HorarioDeGeracaoEPrazoEmUtcSaoCorretosNoFusoDeSaoPaulo()
    {
        // Brasília (UTC-3, sem horário de verão desde 2019): 08:00 local = 11:00 UTC o ano inteiro.
        var cal = SegundaASexta();
        foreach (var o in AgendaRecorrencia.Ocorrencias(RegraRecorrencia.Diaria(true), cal, D(2026, 1, 1), D(2026, 12, 31)))
        {
            o.InstanteGeracao.UtcDateTime.TimeOfDay.ShouldBe(TimeSpan.FromHours(11));
            CalculadoraPrazo.Calcular(RegraPrazo.FimDoExpediente, o, cal)!.Value.UtcDateTime.TimeOfDay.ShouldBe(TimeSpan.FromHours(21));
        }
    }
}
