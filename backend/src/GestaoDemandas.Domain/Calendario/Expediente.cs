using GestaoDemandas.Domain.Comum;

namespace GestaoDemandas.Domain.Calendario;

/// <summary>Horário de expediente de uma filial em um dia da semana.</summary>
public sealed record Expediente
{
    public Expediente(DayOfWeek dia, TimeOnly inicio, TimeOnly fim)
    {
        if (!Enum.IsDefined(dia))
        {
            throw new DomainException("Dia da semana inválido.");
        }

        if (inicio >= fim)
        {
            throw new DomainException("O início do expediente deve ser anterior ao fim.");
        }

        Dia = dia;
        Inicio = inicio;
        Fim = fim;
    }

    public DayOfWeek Dia { get; }

    public TimeOnly Inicio { get; }

    public TimeOnly Fim { get; }
}
