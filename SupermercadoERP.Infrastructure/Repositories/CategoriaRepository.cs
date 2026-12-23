using Npgsql;
using SupermercadoERP.Application.Categorias;
using SupermercadoERP.Domain.Entities;

namespace SupermercadoERP.Infrastructure.Repositories;

public class CategoriaRepository:ICategoriaRepository
{
    private readonly string _connectionString;

    public CategoriaRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<List<Categoria>> ObtenerTodasAsync()
    {
        var lista = new List<Categoria>();

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT id, nombre, activo
            FROM categorias
            ORDER BY id ASC;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            lista.Add(new Categoria
            {
                Id = reader.GetInt64(0),
                Nombre = reader.GetString(1),
                Activo = reader.GetBoolean(2)
            });
        }

        return lista;
    }

    public async Task<Categoria?> ObtenerPorIdAsync(long id)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT id, nombre, activo
            FROM categorias
            WHERE id = @id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;

        return new Categoria
        {
            Id = reader.GetInt64(0),
            Nombre = reader.GetString(1),
            Activo = reader.GetBoolean(2)
        };
    }

    public async Task<long> CrearAsync(CrearCategoriaDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            INSERT INTO categorias (nombre)
            VALUES (@nombre)
            RETURNING id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("nombre", dto.Nombre);

        var result = await cmd.ExecuteScalarAsync();
        return Convert.ToInt64(result);
    }

    public async Task<bool> ActualizarAsync(long id, ActualizarCategoriaDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            UPDATE categorias
            SET nombre = @nombre,
                activo = @activo
            WHERE id = @id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("nombre", dto.Nombre);
        cmd.Parameters.AddWithValue("activo", dto.Activo);

        var filasAfectadas = await cmd.ExecuteNonQueryAsync();
        return filasAfectadas > 0;
    }

    public async Task<bool> EliminarAsync(long id)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            UPDATE categorias
            SET activo = false
            WHERE id = @id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);

        var filasAfectadas = await cmd.ExecuteNonQueryAsync();
        return filasAfectadas > 0;
    }
}