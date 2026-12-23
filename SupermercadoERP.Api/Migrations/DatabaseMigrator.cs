using System.Reflection;
using Npgsql;

namespace SupermercadoERP.Api.Migrations;

public static class DatabaseMigrator
{
    public static async Task RunAsync(string connectionString)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();

        await using (var initCmd = new NpgsqlCommand("""
            CREATE TABLE IF NOT EXISTS schema_migrations (
                version TEXT PRIMARY KEY,
                applied_at TIMESTAMPTZ NOT NULL DEFAULT now()
            );
            """, conn))
        {
            await initCmd.ExecuteNonQueryAsync();
        }

        var aplicadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var listCmd = new NpgsqlCommand("SELECT version FROM schema_migrations;", conn))
        await using (var reader = await listCmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
                aplicadas.Add(reader.GetString(0));
        }

        var assembly = Assembly.GetExecutingAssembly();
        var recursos = assembly.GetManifestResourceNames()
            .Where(n => n.Contains(".Migrations.", StringComparison.Ordinal) &&
                        n.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var recurso in recursos)
        {
            var marker = ".Migrations.";
            var version = recurso[(recurso.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..];

            if (aplicadas.Contains(version))
                continue;

            using var stream = assembly.GetManifestResourceStream(recurso)!;
            using var sr = new StreamReader(stream);
            var sql = await sr.ReadToEndAsync();

            await using var tx = await conn.BeginTransactionAsync();
            try
            {
                await using (var execCmd = new NpgsqlCommand(sql, conn, tx))
                {
                    await execCmd.ExecuteNonQueryAsync();
                }

                await using (var markCmd = new NpgsqlCommand(
                    "INSERT INTO schema_migrations (version) VALUES (@v);", conn, tx))
                {
                    markCmd.Parameters.AddWithValue("v", version);
                    await markCmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
                Console.WriteLine($"[Migrator] Aplicada: {version}");
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }
    }
}
