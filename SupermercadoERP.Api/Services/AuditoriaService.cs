using Npgsql;

namespace SupermercadoERP.Api.Services;

public class AuditoriaService
{
    private readonly IConfiguration _config;
    public AuditoriaService(IConfiguration config) => _config = config;
    private string ConnStr => _config.GetConnectionString("DefaultConnection")!;

    public async Task RegistrarAsync(
        long? usuarioId,
        string usuarioNombre,
        string accion,
        string entidad,
        string? entidadId = null,
        string? detalle = null,
        string? terminalNombre = null,
        string? ipOrigen = null)
    {
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            INSERT INTO public.auditoria_eventos
                (usuario_id, usuario_nombre, terminal_nombre, accion, entidad, entidad_id, detalle, ip_origen)
            VALUES
                (@uid, @uname, @term, @acc, @ent, @eid, @det, @ip);", conn);

        cmd.Parameters.AddWithValue("uid", (object?)usuarioId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("uname", string.IsNullOrWhiteSpace(usuarioNombre) ? "SISTEMA" : usuarioNombre);
        cmd.Parameters.AddWithValue("term", (object?)terminalNombre ?? DBNull.Value);
        cmd.Parameters.AddWithValue("acc", accion);
        cmd.Parameters.AddWithValue("ent", entidad);
        cmd.Parameters.AddWithValue("eid", (object?)entidadId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("det", (object?)detalle ?? DBNull.Value);
        cmd.Parameters.AddWithValue("ip", (object?)ipOrigen ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
    }
}
