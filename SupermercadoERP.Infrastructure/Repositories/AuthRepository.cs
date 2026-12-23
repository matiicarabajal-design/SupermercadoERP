using Npgsql;
using SupermercadoERP.Application.Auth;

namespace SupermercadoERP.Infrastructure.Repositories;

public class AuthRepository : IAuthRepository
{
    private readonly string _connectionString;

    public AuthRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<UsuarioAuthDto?> ObtenerPorUsernameAsync(string username)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
                           SELECT u.id, u.username, u.password_hash, r.nombre, u.activo
                           FROM usuarios u
                           INNER JOIN roles r ON r.id = u.rol_id
                           WHERE u.username = @username;
                           """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("username", username);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;

        return new UsuarioAuthDto(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetBoolean(4)
        );
    }

    public async Task<List<UsuarioResumenDto>> ObtenerUsuariosAsync()
    {
        var lista = new List<UsuarioResumenDto>();
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
                           SELECT u.id, u.username, r.nombre, u.activo
                           FROM usuarios u
                           INNER JOIN roles r ON r.id = u.rol_id
                           ORDER BY u.id;
                           """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lista.Add(new UsuarioResumenDto(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetBoolean(3)
            ));
        }

        return lista;
    }

    public async Task<long?> CrearUsuarioAsync(string username, string passwordHash, string rol)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sqlRol = "SELECT id FROM roles WHERE UPPER(nombre) = UPPER(@rol) LIMIT 1;";
        await using var cmdRol = new NpgsqlCommand(sqlRol, conn);
        cmdRol.Parameters.AddWithValue("rol", rol.Trim());
        var rolIdObj = await cmdRol.ExecuteScalarAsync();
        if (rolIdObj is null)
            return null;

        var rolId = Convert.ToInt64(rolIdObj);

        const string sqlInsert = """
                                 INSERT INTO usuarios (username, password_hash, rol_id, activo)
                                 VALUES (@username, @hash, @rol_id, true)
                                 RETURNING id;
                                 """;

        await using var cmd = new NpgsqlCommand(sqlInsert, conn);
        cmd.Parameters.AddWithValue("username", username.Trim());
        cmd.Parameters.AddWithValue("hash", passwordHash);
        cmd.Parameters.AddWithValue("rol_id", rolId);

        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    public async Task<bool> ActualizarUsuarioAsync(long usuarioId, string rol, bool activo)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sqlRol = "SELECT id FROM roles WHERE UPPER(nombre) = UPPER(@rol) LIMIT 1;";
        await using var cmdRol = new NpgsqlCommand(sqlRol, conn);
        cmdRol.Parameters.AddWithValue("rol", rol.Trim());
        var rolIdObj = await cmdRol.ExecuteScalarAsync();
        if (rolIdObj is null)
            return false;

        var rolId = Convert.ToInt64(rolIdObj);

        const string sql = """
                           UPDATE usuarios
                           SET rol_id = @rol_id, activo = @activo
                           WHERE id = @id;
                           """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", usuarioId);
        cmd.Parameters.AddWithValue("rol_id", rolId);
        cmd.Parameters.AddWithValue("activo", activo);

        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> ActualizarPasswordHashAsync(long usuarioId, string nuevoHash)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
                           UPDATE usuarios
                           SET password_hash = @hash
                           WHERE id = @id;
                           """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", usuarioId);
        cmd.Parameters.AddWithValue("hash", nuevoHash);

        return await cmd.ExecuteNonQueryAsync() > 0;
    }
}
