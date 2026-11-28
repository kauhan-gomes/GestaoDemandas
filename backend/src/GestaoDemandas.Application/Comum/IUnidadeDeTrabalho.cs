namespace GestaoDemandas.Application.Comum;

/// <summary>Confirma, numa única transação, as alterações feitas nos agregados carregados.</summary>
public interface IUnidadeDeTrabalho
{
    Task SalvarAsync(CancellationToken ct);
}
