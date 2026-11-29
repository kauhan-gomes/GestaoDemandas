using GestaoDemandas.Application.Modelos;
using GestaoDemandas.Domain.Tickets;
using Microsoft.EntityFrameworkCore;

namespace GestaoDemandas.Infrastructure.Persistencia.Repositorios;

internal sealed class RepositorioModelos(AppDbContext db) : IRepositorioModelos
{
    public Task<ModeloRecorrente?> ObterAsync(Guid id, CancellationToken ct) =>
        db.ModelosRecorrentes.SingleOrDefaultAsync(m => m.Id == id, ct);

    public async Task<IReadOnlyList<ModeloRecorrente>> ListarAsync(Guid? filialId, Guid? responsavelId, bool? ativo, CancellationToken ct)
    {
        var consulta = db.ModelosRecorrentes.AsNoTracking();
        if (filialId is not null)
        {
            consulta = consulta.Where(m => m.FilialId == filialId);
        }

        if (responsavelId is not null)
        {
            consulta = consulta.Where(m => m.ResponsavelId == responsavelId);
        }

        if (ativo is not null)
        {
            consulta = consulta.Where(m => m.Ativo == ativo);
        }

        return await consulta.OrderBy(m => m.Titulo).ThenBy(m => m.CriadoEm).ToListAsync(ct).ConfigureAwait(false);
    }

    public void Adicionar(ModeloRecorrente modelo) => db.ModelosRecorrentes.Add(modelo);
}
