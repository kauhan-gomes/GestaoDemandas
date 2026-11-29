using GestaoDemandas.Application.Comum;
using GestaoDemandas.Application.Filiais;
using GestaoDemandas.Domain.Filiais;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GestaoDemandas.Infrastructure.Persistencia.Repositorios;

internal sealed class RepositorioFiliais(AppDbContext db) : IRepositorioFiliais
{
    public async Task<IReadOnlyList<Filial>> ListarAsync(bool? ativa, CancellationToken ct)
    {
        var consulta = db.Filiais.AsNoTracking();
        if (ativa is not null)
        {
            consulta = consulta.Where(f => f.Ativa == ativa);
        }

        return await consulta.OrderBy(f => f.Nome).ToListAsync(ct).ConfigureAwait(false);
    }

    public Task<Filial?> ObterAsync(Guid id, CancellationToken ct) =>
        db.Filiais.SingleOrDefaultAsync(f => f.Id == id, ct);

    public Task<bool> NomeEmUsoAsync(string nome, Guid? ignorarId, CancellationToken ct)
    {
        // ILIKE (sem diferenciar maiúsculas) com os curingas escapados: compara o nome de forma literal.
        var literal = nome.Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
        return db.Filiais.AnyAsync(f => EF.Functions.ILike(f.Nome, literal, @"\") && (ignorarId == null || f.Id != ignorarId), ct);
    }

    public void Adicionar(Filial filial) => db.Filiais.Add(filial);
}

internal sealed class UnidadeDeTrabalho(AppDbContext db) : IUnidadeDeTrabalho
{
    public async Task SalvarAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflitoException("Já existe um registro com estes dados.", ex);
        }
    }

    public void DescartarAlteracoes() => db.ChangeTracker.Clear();
}
