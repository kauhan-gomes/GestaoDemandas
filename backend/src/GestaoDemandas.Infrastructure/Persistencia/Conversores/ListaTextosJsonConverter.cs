using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GestaoDemandas.Infrastructure.Persistencia.Conversores;

/// <summary>Grava uma lista ordenada de textos (ex.: checklist de modelo) como JSON (coluna jsonb).</summary>
internal sealed class ListaTextosJsonConverter()
    : ValueConverter<IReadOnlyList<string>, string>(v => Serializar(v), v => Desserializar(v))
{
    private static string Serializar(IReadOnlyList<string> valor) => JsonSerializer.Serialize(valor);

    private static List<string> Desserializar(string json) =>
        JsonSerializer.Deserialize<List<string>>(json) ?? [];
}

internal sealed class ListaTextosComparer()
    : ValueComparer<IReadOnlyList<string>>(
        (a, b) => a != null && b != null && a.SequenceEqual(b, StringComparer.Ordinal),
        c => c.Aggregate(0, (h, s) => HashCode.Combine(h, s.GetHashCode(StringComparison.Ordinal))),
        c => c.ToList());
