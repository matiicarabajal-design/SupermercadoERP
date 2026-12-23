using Npgsql;
using SupermercadoERP.Application.Cajas;
using SupermercadoERP.Domain.Entities;

namespace SupermercadoERP.Infrastructure.Repositories;

public partial class CajaRepository : ICajaRepository
{
    private readonly string _connectionString;

    public CajaRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    private static Caja MapearCaja(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetInt64(0),
        SucursalId = reader.GetInt64(1),
        UsuarioId = reader.GetInt64(2),
        NumeroCaja = reader.GetInt16(3),
        Estado = reader.GetString(4),
        MontoInicial = reader.GetDecimal(5),
        MontoCierre = reader.IsDBNull(6) ? null : reader.GetDecimal(6),
        Diferencia = reader.IsDBNull(7) ? null : reader.GetDecimal(7),
        AbiertaEn = reader.GetFieldValue<DateTimeOffset>(8),
        CerradaEn = reader.IsDBNull(9) ? null : reader.GetFieldValue<DateTimeOffset>(9)
    };

    public async Task<Caja?> ObtenerPorIdAsync(long id)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT id, sucursal_id, usuario_id, numero_caja, estado,
                   monto_inicial, monto_cierre, diferencia, abierta_en, cerrada_en
            FROM cajas
            WHERE id = @id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);

        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapearCaja(reader) : null;
    }

    public async Task<Caja?> ObtenerAbiertaAsync(long sucursalId, short numeroCaja)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT id, sucursal_id, usuario_id, numero_caja, estado,
                   monto_inicial, monto_cierre, diferencia, abierta_en, cerrada_en
            FROM cajas
            WHERE sucursal_id = @sucursal_id
              AND numero_caja = @numero_caja
              AND estado = 'ABIERTA'
            ORDER BY id DESC
            LIMIT 1;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("sucursal_id", sucursalId);
        cmd.Parameters.AddWithValue("numero_caja", numeroCaja);

        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapearCaja(reader) : null;
    }

    public async Task<Caja?> ObtenerAbiertaPorUsuarioAsync(long usuarioId)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT id, sucursal_id, usuario_id, numero_caja, estado,
                   monto_inicial, monto_cierre, diferencia, abierta_en, cerrada_en
            FROM cajas
            WHERE usuario_id = @usuario_id
              AND estado = 'ABIERTA'
            ORDER BY id DESC
            LIMIT 1;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("usuario_id", usuarioId);

        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapearCaja(reader) : null;
    }

    public async Task<long> AbrirAsync(AbrirCajaDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            INSERT INTO cajas (sucursal_id, usuario_id, numero_caja, estado, monto_inicial)
            VALUES (@sucursal_id, @usuario_id, @numero_caja, 'ABIERTA', @monto_inicial)
            RETURNING id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("sucursal_id", dto.SucursalId);
        cmd.Parameters.AddWithValue("usuario_id", dto.UsuarioId);
        cmd.Parameters.AddWithValue("numero_caja", dto.NumeroCaja);
        cmd.Parameters.AddWithValue("monto_inicial", dto.MontoInicial);

        var result = await cmd.ExecuteScalarAsync();
        return Convert.ToInt64(result);
    }

    public async Task<CierreCajaResultadoDto?> CerrarAsync(long id, decimal montoCierre)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        const string sqlCaja = """
            SELECT monto_inicial
            FROM cajas
            WHERE id = @id AND estado = 'ABIERTA'
            FOR UPDATE;
            """;

        await using var cmdCaja = new NpgsqlCommand(sqlCaja, conn, tx);
        cmdCaja.Parameters.AddWithValue("id", id);

        var montoInicialObj = await cmdCaja.ExecuteScalarAsync();
        if (montoInicialObj is null)
            return null;

        var montoInicial = Convert.ToDecimal(montoInicialObj);
        var mediosPago = await ObtenerDesgloseMediosPagoInternalAsync(conn, tx, id);
        var (ingresosManuales, egresosManuales) = await ObtenerTotalesMovimientosInternalAsync(conn, tx, id);

        var efectivo = mediosPago.FirstOrDefault(m =>
            string.Equals(m.MedioPago, "EFECTIVO", StringComparison.OrdinalIgnoreCase));
        var ventasEfectivo = efectivo?.Ventas ?? 0m;
        var devolucionesEfectivo = efectivo?.Devoluciones ?? 0m;

        var cobrosCcEfectivo = await ObtenerCobrosCcEfectivoInternalAsync(conn, tx, id);
        var montoEsperado = montoInicial + ventasEfectivo - devolucionesEfectivo + cobrosCcEfectivo + ingresosManuales - egresosManuales;
        var diferencia = montoCierre - montoEsperado;

        const string sqlCerrar = """
            UPDATE cajas
            SET estado = 'CERRADA',
                monto_cierre = @monto_cierre,
                diferencia = @diferencia,
                cerrada_en = now()
            WHERE id = @id;
            """;

        await using var cmdCerrar = new NpgsqlCommand(sqlCerrar, conn, tx);
        cmdCerrar.Parameters.AddWithValue("id", id);
        cmdCerrar.Parameters.AddWithValue("monto_cierre", montoCierre);
        cmdCerrar.Parameters.AddWithValue("diferencia", diferencia);

        await cmdCerrar.ExecuteNonQueryAsync();
        await tx.CommitAsync();

        return new CierreCajaResultadoDto(
            id,
            montoInicial,
            ventasEfectivo,
            montoEsperado,
            montoCierre,
            diferencia,
            devolucionesEfectivo,
            ingresosManuales,
            egresosManuales,
            mediosPago,
            cobrosCcEfectivo
        );
    }

    public async Task<long> RegistrarMovimientoAsync(RegistrarMovimientoCajaDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        const string sqlCheck = "SELECT estado FROM cajas WHERE id = @caja_id FOR UPDATE;";
        await using (var cmdCheck = new NpgsqlCommand(sqlCheck, conn, tx))
        {
            cmdCheck.Parameters.AddWithValue("caja_id", dto.CajaId);
            var estado = await cmdCheck.ExecuteScalarAsync() as string;
            if (estado is null)
                throw new InvalidOperationException($"No existe la caja #{dto.CajaId}.");
            if (!string.Equals(estado, "ABIERTA", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Solo se pueden registrar movimientos en una caja abierta.");
        }

        const string sqlInsert = """
            INSERT INTO movimientos_caja (caja_id, usuario_id, tipo, categoria, monto, descripcion)
            VALUES (@caja_id, @usuario_id, @tipo, @categoria, @monto, @descripcion)
            RETURNING id;
            """;

        await using var cmd = new NpgsqlCommand(sqlInsert, conn, tx);
        cmd.Parameters.AddWithValue("caja_id", dto.CajaId);
        cmd.Parameters.AddWithValue("usuario_id", dto.UsuarioId);
        cmd.Parameters.AddWithValue("tipo", dto.Tipo);
        cmd.Parameters.AddWithValue("categoria", dto.Categoria);
        cmd.Parameters.AddWithValue("monto", dto.Monto);
        cmd.Parameters.AddWithValue("descripcion", dto.Descripcion);

        var id = Convert.ToInt64(await cmd.ExecuteScalarAsync());
        await tx.CommitAsync();
        return id;
    }

    public async Task<List<MovimientoCajaDto>> ObtenerMovimientosAsync(long cajaId)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        return await ObtenerMovimientosInternalAsync(conn, null, cajaId);
    }

    public async Task<ArqueoCajaDto?> ObtenerArqueoAsync(long cajaId)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sqlCaja = """
            SELECT c.id, c.sucursal_id, c.numero_caja, u.username, c.estado,
                   c.monto_inicial, c.monto_cierre, c.diferencia, c.abierta_en, c.cerrada_en
            FROM cajas c
            INNER JOIN usuarios u ON u.id = c.usuario_id
            WHERE c.id = @id;
            """;

        long sucursalId;
        short numeroCaja;
        string usuario, estado;
        decimal montoInicial;
        decimal? montoCierre, diferencia;
        DateTimeOffset abiertaEn;
        DateTimeOffset? cerradaEn;

        await using (var cmd = new NpgsqlCommand(sqlCaja, conn))
        {
            cmd.Parameters.AddWithValue("id", cajaId);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync())
                return null;

            sucursalId = r.GetInt64(1);
            numeroCaja = r.GetInt16(2);
            usuario = r.GetString(3);
            estado = r.GetString(4);
            montoInicial = r.GetDecimal(5);
            montoCierre = r.IsDBNull(6) ? null : r.GetDecimal(6);
            diferencia = r.IsDBNull(7) ? null : r.GetDecimal(7);
            abiertaEn = r.GetFieldValue<DateTimeOffset>(8);
            cerradaEn = r.IsDBNull(9) ? null : r.GetFieldValue<DateTimeOffset>(9);
        }

        var mediosPago = await ObtenerDesgloseMediosPagoInternalAsync(conn, null, cajaId);
        var movimientos = await ObtenerMovimientosInternalAsync(conn, null, cajaId);
        var ingresosManuales = movimientos.Where(m => m.Tipo == "INGRESO").Sum(m => m.Monto);
        var egresosManuales = movimientos.Where(m => m.Tipo == "EGRESO").Sum(m => m.Monto);

        var efectivo = mediosPago.FirstOrDefault(m =>
            string.Equals(m.MedioPago, "EFECTIVO", StringComparison.OrdinalIgnoreCase));
        var ventasEfectivo = efectivo?.Ventas ?? 0m;
        var devolucionesEfectivo = efectivo?.Devoluciones ?? 0m;
        var cobrosCcEfectivo = await ObtenerCobrosCcEfectivoInternalAsync(conn, null, cajaId);
        var montoEsperadoEfectivo = montoInicial + ventasEfectivo - devolucionesEfectivo + cobrosCcEfectivo + ingresosManuales - egresosManuales;
        var totalVentasNeto = mediosPago.Sum(m => m.Neto);

        return new ArqueoCajaDto(
            cajaId,
            sucursalId,
            numeroCaja,
            usuario,
            estado,
            montoInicial,
            ventasEfectivo,
            devolucionesEfectivo,
            ingresosManuales,
            egresosManuales,
            montoEsperadoEfectivo,
            montoCierre,
            diferencia,
            totalVentasNeto,
            abiertaEn,
            cerradaEn,
            mediosPago,
            movimientos,
            cobrosCcEfectivo
        );
    }

    public async Task<List<CajaResumenDto>> ObtenerHistorialAsync(int limite = 30)
    {
        var lista = new List<CajaResumenDto>();
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT c.id, c.sucursal_id, c.numero_caja, u.username, c.estado,
                   c.monto_inicial, c.monto_cierre, c.diferencia, c.abierta_en, c.cerrada_en
            FROM cajas c
            INNER JOIN usuarios u ON u.id = c.usuario_id
            ORDER BY c.id DESC
            LIMIT @limite;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("limite", Math.Clamp(limite, 1, 200));

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            lista.Add(new CajaResumenDto(
                r.GetInt64(0),
                r.GetInt64(1),
                r.GetInt16(2),
                r.GetString(3),
                r.GetString(4),
                r.GetDecimal(5),
                r.IsDBNull(6) ? null : r.GetDecimal(6),
                r.IsDBNull(7) ? null : r.GetDecimal(7),
                r.GetFieldValue<DateTimeOffset>(8),
                r.IsDBNull(9) ? null : r.GetFieldValue<DateTimeOffset>(9)
            ));
        }

        return lista;
    }

    private static async Task<List<ArqueoMedioPagoDto>> ObtenerDesgloseMediosPagoInternalAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction? tx,
        long cajaId)
    {
        const string sql = """
            WITH v_mp AS (
                SELECT p.medio_pago_id, COALESCE(SUM(p.monto), 0) AS total_ventas
                FROM pagos p
                INNER JOIN ventas v ON v.id = p.venta_id
                WHERE v.caja_id = @caja_id
                  AND v.estado = 'COMPLETADA'
                GROUP BY p.medio_pago_id
            ),
            d_mp AS (
                SELECT d.medio_pago_id, COALESCE(SUM(d.total_reintegrado), 0) AS total_devoluciones
                FROM devoluciones d
                WHERE d.caja_id = @caja_id
                GROUP BY d.medio_pago_id
            )
            SELECT mp.id,
                   mp.nombre,
                   COALESCE(v_mp.total_ventas, 0) AS ventas,
                   COALESCE(d_mp.total_devoluciones, 0) AS devoluciones
            FROM medios_pago mp
            LEFT JOIN v_mp ON v_mp.medio_pago_id = mp.id
            LEFT JOIN d_mp ON d_mp.medio_pago_id = mp.id
            ORDER BY mp.id;
            """;

        var lista = new List<ArqueoMedioPagoDto>();
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        cmd.Parameters.AddWithValue("caja_id", cajaId);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var ventas = r.GetDecimal(2);
            var devoluciones = r.GetDecimal(3);
            lista.Add(new ArqueoMedioPagoDto(
                r.GetInt16(0),
                r.GetString(1),
                ventas,
                devoluciones,
                ventas - devoluciones
            ));
        }

        return lista;
    }

    private static async Task<(decimal Ingresos, decimal Egresos)> ObtenerTotalesMovimientosInternalAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction? tx,
        long cajaId)
    {
        const string sql = """
            SELECT
                COALESCE(SUM(CASE WHEN tipo = 'INGRESO' THEN monto ELSE 0 END), 0),
                COALESCE(SUM(CASE WHEN tipo = 'EGRESO' THEN monto ELSE 0 END), 0)
            FROM movimientos_caja
            WHERE caja_id = @caja_id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        cmd.Parameters.AddWithValue("caja_id", cajaId);

        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync())
            return (0m, 0m);

        return (r.GetDecimal(0), r.GetDecimal(1));
    }

    private static async Task<List<MovimientoCajaDto>> ObtenerMovimientosInternalAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction? tx,
        long cajaId)
    {
        const string sql = """
            SELECT mc.id, mc.caja_id, u.username, mc.tipo, mc.categoria, mc.monto, mc.descripcion, mc.creado_en
            FROM movimientos_caja mc
            INNER JOIN usuarios u ON u.id = mc.usuario_id
            WHERE mc.caja_id = @caja_id
            ORDER BY mc.creado_en DESC, mc.id DESC;
            """;

        var lista = new List<MovimientoCajaDto>();
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        cmd.Parameters.AddWithValue("caja_id", cajaId);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            lista.Add(new MovimientoCajaDto(
                r.GetInt64(0),
                r.GetInt64(1),
                r.GetString(2),
                r.GetString(3),
                r.GetString(4),
                r.GetDecimal(5),
                r.GetString(6),
                r.GetFieldValue<DateTimeOffset>(7)
            ));
        }

        return lista;
    }

    private static async Task<decimal> ObtenerCobrosCcEfectivoInternalAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction? tx,
        long cajaId)
    {
        const string sql = """
            SELECT COALESCE(SUM(m.monto), 0)
            FROM movimientos_cuenta_corriente m
            INNER JOIN medios_pago mp ON mp.id = m.medio_pago_id
            WHERE m.caja_id = @caja_id
              AND m.tipo = 'PAGO'
              AND mp.nombre = 'EFECTIVO';
            """;

        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        cmd.Parameters.AddWithValue("caja_id", cajaId);
        return Convert.ToDecimal(await cmd.ExecuteScalarAsync());
    }
}
