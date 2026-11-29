using GestaoDemandas.Infrastructure.Persistencia;
using Npgsql;
using Shouldly;

namespace GestaoDemandas.Api.IntegrationTests.Persistencia;

public sealed class NormalizadorConnectionStringTests
{
    [Fact]
    public void MantemConnectionStringNpgsqlIntacta()
    {
        const string original = "Host=localhost;Port=5432;Database=gestao_demandas_dev;Username=gestao_app";
        NormalizadorConnectionString.ParaNpgsql(original).ShouldBe(original);
    }

    [Fact]
    public void ConverteUriPostgresDoRenderComSenhaEscapadaESslMode()
    {
        const string uri = "postgres://usuario_app:s%40nha%2F123@dpg-abc.oregon-postgres.render.com:5432/gestao_demandas?sslmode=require";

        var convertida = NormalizadorConnectionString.ParaNpgsql(uri);
        var builder = new NpgsqlConnectionStringBuilder(convertida);

        builder.Host.ShouldBe("dpg-abc.oregon-postgres.render.com");
        builder.Port.ShouldBe(5432);
        builder.Database.ShouldBe("gestao_demandas");
        builder.Username.ShouldBe("usuario_app");
        builder.Password.ShouldBe("s@nha/123");
        builder.SslMode.ShouldBe(SslMode.Require);
    }

    [Fact]
    public void ConverteUriPostgresqlSemPortaUsando5432EPrefer()
    {
        const string uri = "postgresql://gestao:segredo@db.exemplo.local/gestao_db";

        var builder = new NpgsqlConnectionStringBuilder(NormalizadorConnectionString.ParaNpgsql(uri));

        builder.Host.ShouldBe("db.exemplo.local");
        builder.Port.ShouldBe(5432);
        builder.Database.ShouldBe("gestao_db");
        builder.SslMode.ShouldBe(SslMode.Prefer);
    }
}
