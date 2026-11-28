using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GestaoDemandas.Infrastructure.Persistencia.Conversores;

/// <summary>Normaliza instantes para UTC ao gravar (exigência do timestamptz no Npgsql). O instante não muda.</summary>
internal sealed class DateTimeOffsetUtcConverter()
    : ValueConverter<DateTimeOffset, DateTimeOffset>(v => v.ToUniversalTime(), v => v.ToUniversalTime());
