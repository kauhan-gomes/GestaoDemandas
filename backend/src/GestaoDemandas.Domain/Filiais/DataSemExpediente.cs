using GestaoDemandas.Domain.Comum;

namespace GestaoDemandas.Domain.Filiais;

/// <summary>Data sem expediente em uma filial (feriado, recesso).</summary>
public sealed record DataSemExpediente
{
    public const int TamanhoMaximoDescricao = 100;

    public DataSemExpediente(DateOnly data, string descricao)
    {
        Data = data;
        Descricao = Textos.Obrigatorio(descricao, TamanhoMaximoDescricao, "A descrição");
    }

    public DateOnly Data { get; }

    public string Descricao { get; }
}
