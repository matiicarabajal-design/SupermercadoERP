using Npgsql;
using SupermercadoERP.Application.Proveedores;

namespace SupermercadoERP.Infrastructure.Repositories;

public class ProveedorRepository : IProveedorRepository
{
    private readonly string _connectionString;

    public ProveedorRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<List<ProveedorDto>> ObtenerTodosAsync()
    {
        var lista = new List<ProveedorDto>();
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT id, razon_social, cuit, telefono, email, activo
            FROM proveedores
            WHERE activo = true
            ORDER BY razon_social ASC;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lista.Add(new ProveedorDto(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.GetBoolean(5)
            ));
        }

        return lista;
    }

    public async Task<ProveedorDto?> ObtenerPorIdAsync(long id)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT id, razon_social, cuit, telefono, email, activo
            FROM proveedores
            WHERE id = @id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;

        return new ProveedorDto(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4),
            reader.GetBoolean(5)
        );
    }

    public async Task<long> CrearAsync(CrearProveedorDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            INSERT INTO proveedores (razon_social, cuit, telefono, email)
            VALUES (@razon_social, @cuit, @telefono, @email)
            RETURNING id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("razon_social", dto.RazonSocial.Trim());
        cmd.Parameters.AddWithValue("cuit", (object?)dto.Cuit?.Trim() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("telefono", (object?)dto.Telefono?.Trim() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("email", (object?)dto.Email?.Trim() ?? DBNull.Value);

        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    public async Task<bool> ActualizarAsync(long id, ActualizarProveedorDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            UPDATE proveedores
            SET razon_social = @razon_social,
                cuit = @cuit,
                telefono = @telefono,
                email = @email,
                activo = @activo
            WHERE id = @id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("razon_social", dto.RazonSocial.Trim());
        cmd.Parameters.AddWithValue("cuit", (object?)dto.Cuit?.Trim() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("telefono", (object?)dto.Telefono?.Trim() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("email", (object?)dto.Email?.Trim() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("activo", dto.Activo);

        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> EliminarAsync(long id)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = "UPDATE proveedores SET activo = false WHERE id = @id;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);

        return await cmd.ExecuteNonQueryAsync() > 0;
    }
}
