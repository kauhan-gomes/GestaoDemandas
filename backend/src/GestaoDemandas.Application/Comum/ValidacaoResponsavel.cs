using GestaoDemandas.Application.Tickets;
using GestaoDemandas.Domain.Comum;

namespace GestaoDemandas.Application.Comum;

/// <summary>Regra única para quem pode receber tickets e modelos: funcionário ativo de filial ativa.</summary>
public static class ValidacaoResponsavel
{
    public static async Task<ResponsavelInfo> ValidarAsync(IConsultaPessoas pessoas, Guid usuarioId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pessoas);
        var responsavel = await pessoas.ResponsavelAsync(usuarioId, ct).ConfigureAwait(false)
            ?? throw new DomainException("Responsável não encontrado.");

        if (responsavel.Papel != Papel.Funcionario)
        {
            throw new DomainException("O responsável deve ser um funcionário.");
        }

        if (!responsavel.Ativo)
        {
            throw new DomainException("O responsável está inativo.");
        }

        return responsavel.FilialId is not null && responsavel.FilialAtiva
            ? responsavel
            : throw new DomainException("A filial do responsável está inativa.");
    }
}
