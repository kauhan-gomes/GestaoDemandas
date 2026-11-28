using GestaoDemandas.Domain.Comum;

namespace GestaoDemandas.Domain.Tickets;

internal static class Ids
{
    public static void GarantirFilialEResponsavel(Guid filialId, Guid responsavelId)
    {
        if (filialId == Guid.Empty)
        {
            throw new DomainException("A filial é obrigatória.");
        }

        if (responsavelId == Guid.Empty)
        {
            throw new DomainException("O responsável é obrigatório.");
        }
    }
}
