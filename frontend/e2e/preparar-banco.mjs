// Limpa o banco PostgreSQL de testes antes dos testes E2E (mantém o histórico de migrations).
// A connection string vem de E2E_CONNECTION_STRING (formato Npgsql), preenchida pelo playwright.config.ts.
import pg from 'pg';

function paraConfigPg(connectionString) {
  const partes = Object.fromEntries(
    connectionString
      .split(';')
      .filter(Boolean)
      .map((p) => {
        const i = p.indexOf('=');
        return [p.slice(0, i).trim().toLowerCase(), p.slice(i + 1).trim()];
      }),
  );
  return {
    host: partes.host,
    port: Number(partes.port ?? 5432),
    user: partes.username ?? partes['user id'],
    password: partes.password,
    database: partes.database,
  };
}

const cs = process.env.E2E_CONNECTION_STRING;
if (!cs) {
  console.error('E2E_CONNECTION_STRING não definida.');
  process.exit(1);
}

const cliente = new pg.Client(paraConfigPg(cs));
await cliente.connect();
try {
  const { rows } = await cliente.query(
    `SELECT format('%I', tablename) AS tabela FROM pg_tables WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory'`,
  );
  if (rows.length > 0) {
    await cliente.query(`TRUNCATE ${rows.map((r) => r.tabela).join(', ')} RESTART IDENTITY CASCADE`);
  }
  console.log(`Banco de testes limpo (${rows.length} tabelas).`);
} finally {
  await cliente.end();
}
