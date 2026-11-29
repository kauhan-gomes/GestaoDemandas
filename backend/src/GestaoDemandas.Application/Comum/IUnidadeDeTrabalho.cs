namespace GestaoDemandas.Application.Comum;

/// <summary>Confirma, numa única transação, as alterações feitas nos agregados carregados.</summary>
public interface IUnidadeDeTrabalho
{
    /// <summary>Salva. Violação de unicidade no banco vira <see cref="ConflitoException"/>.</summary>
    Task SalvarAsync(CancellationToken ct);

    /// <summary>Descarta as alterações pendentes (ex.: após um conflito, para seguir com o próximo item).</summary>
    void DescartarAlteracoes();
}
