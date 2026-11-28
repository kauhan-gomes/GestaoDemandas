using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GestaoDemandas.Infrastructure.Persistencia.Conversores;

/// <summary>Grava os valores antes/depois da auditoria como JSON (coluna jsonb).</summary>
internal sealed class DicionarioJsonConverter()
    : ValueConverter<IReadOnlyDictionary<string, string?>, string>(v => Serializar(v), v => Desserializar(v))
{
    private static string Serializar(IReadOnlyDictionary<string, string?> valor) => JsonSerializer.Serialize(valor);

    private static Dictionary<string, string?> Desserializar(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, string?>>(json) ?? [];
}

/// <summary>Os dicionários de auditoria são imutáveis: basta comparar por referência.</summary>
internal sealed class DicionarioImutavelComparer()
    : ValueComparer<IReadOnlyDictionary<string, string?>>((a, b) => ReferenceEquals(a, b), d => d.GetHashCode(), d => d);
