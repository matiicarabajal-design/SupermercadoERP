using Npgsql;
using NpgsqlTypes;
using SupermercadoERP.Application.Cajas;

namespace SupermercadoERP.Infrastructure.Repositories;

public partial class CajaRepository
{
    public async Task<List<CierreCajaExportCsvDto>> ObtenerCierresParaExportarAsync(
        DateOnly? desde = null,
        DateOnly? hasta = null,
        int limite = 200)
    {
        var lista = new List<CierreCajaExportCsvDto>();
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        DateTimeOffset? desdeUtc = null;
        DateTimeOffset? hastaUtc = null;

        if (desde.HasValue)
        {
            var ini = desde.Value.ToDateTime(TimeOnly.MinValue);
            desdeUtc = new DateTimeOffset(ini, TimeZoneInfo.Local.GetUtcOffset(ini)).ToUniversalTime();
        }

        if (hasta.HasValue)
        {
            var fin = hasta.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
            hastaUtc = new DateTimeOffset(fin, TimeZoneInfo.Local.GetUtcOffset(fin)).ToUniversalTime();
        }

        const string sql = """
            WITH v_mp AS (
                SELECT v.caja_id, p.medio_pago_id, SUM(p.monto) AS total
                FROM pagos p
                INNER JOIN ventas v ON v.id = p.venta_id
                WHERE v.estado = 'COMPLETADA'
                GROUP BY v.caja_id, p.medio_pago_id
            ),
            d_mp AS (
                SELECT d.caja_id, d.medio_pago_id, SUM(d.total_reintegrado) AS total
                FROM devoluciones d
                WHERE d.caja_id IS NOT NULL
                GROUP BY d.caja_id, d.medio_pago_id
            ),
            mc AS (
                SELECT caja_id,
                       COALESCE(SUM(CASE WHEN tipo = 'INGRESO' THEN monto ELSE 0 END), 0) AS ingresos,
                       COALESCE(SUM(CASE WHEN tipo = 'EGRESO' THEN monto ELSE 0 END), 0) AS egresos
                FROM movimientos_caja
                GROUP BY caja_id
            ),
            cc AS (
                SELECT m.caja_id, COALESCE(SUM(m.monto), 0) AS cobros_efvo
                FROM movimientos_cuenta_corriente m
                INNER JOIN medios_pago mp ON mp.id = m.medio_pago_id
                WHERE m.caja_id IS NOT NULL
                  AND m.tipo = 'PAGO'
                  AND mp.nombre = 'EFECTIVO'
                GROUP BY m.caja_id
            )
            SELECT c.id,
                   c.sucursal_id,
                   c.numero_caja,
                   u.username,
                   c.estado,
                   c.abierta_en,
                   c.cerrada_en,
                   c.monto_inicial,
                   COALESCE((SELECT total FROM v_mp WHERE v_mp.caja_id = c.id AND v_mp.medio_pago_id = 1), 0) AS v_efvo,
                   COALESCE((SELECT total FROM d_mp WHERE d_mp.caja_id = c.id AND d_mp.medio_pago_id = 1), 0) AS d_efvo,
                   COALESCE(cc.cobros_efvo, 0) AS cc_efvo,
                   COALESCE(mc.ingresos, 0) AS ing_man,
                   COALESCE(mc.egresos, 0) AS egr_man,
                   c.monto_cierre,
                   c.diferencia,
                   COALESCE((SELECT total FROM v_mp WHERE v_mp.caja_id = c.id AND v_mp.medio_pago_id = 2), 0)
                     - COALESCE((SELECT total FROM d_mp WHERE d_mp.caja_id = c.id AND d_mp.medio_pago_id = 2), 0) AS deb_neto,
                   COALESCE((SELECT total FROM v_mp WHERE v_mp.caja_id = c.id AND v_mp.medio_pago_id = 3), 0)
                     - COALESCE((SELECT total FROM d_mp WHERE d_mp.caja_id = c.id AND d_mp.medio_pago_id = 3), 0) AS cred_neto,
                   COALESCE((SELECT total FROM v_mp WHERE v_mp.caja_id = c.id AND v_mp.medio_pago_id = 4), 0)
                     - COALESCE((SELECT total FROM d_mp WHERE d_mp.caja_id = c.id AND d_mp.medio_pago_id = 4), 0) AS qr_neto,
                   COALESCE((SELECT total FROM v_mp WHERE v_mp.caja_id = c.id AND v_mp.medio_pago_id = 5), 0)
                     - COALESCE((SELECT total FROM d_mp WHERE d_mp.caja_id = c.id AND d_mp.medio_pago_id = 5), 0) AS trans_neto,
                   COALESCE((SELECT total FROM v_mp WHERE v_mp.caja_id = c.id AND v_mp.medio_pago_id = 6), 0)
                     - COALESCE((SELECT total FROM d_mp WHERE d_mp.caja_id = c.id AND d_mp.medio_pago_id = 6), 0) AS cc_neto
            FROM cajas c
            INNER JOIN usuarios u ON u.id = c.usuario_id
            LEFT JOIN mc ON mc.caja_id = c.id
            LEFT JOIN cc ON cc.caja_id = c.id
            WHERE (@desde IS NULL OR c.abierta_en >= @desde)
              AND (@hasta IS NULL OR c.abierta_en < @hasta)
            ORDER BY c.id DESC
            LIMIT @limite;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.Add(new NpgsqlParameter("desde", NpgsqlDbType.TimestampTz) { Value = (object?)desdeUtc ?? DBNull.Value });
        cmd.Parameters.Add(new NpgsqlParameter("hasta", NpgsqlDbType.TimestampTz) { Value = (object?)hastaUtc ?? DBNull.Value });
        cmd.Parameters.AddWithValue("limite", Math.Clamp(limite, 1, 2000));

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var inicial = r.GetDecimal(7);
            var vEfvo = r.GetDecimal(8);
            var dEfvo = r.GetDecimal(9);
            var ccEfvo = r.GetDecimal(10);
            var ingMan = r.GetDecimal(11);
            var egrMan = r.GetDecimal(12);
            var esperado = inicial + vEfvo - dEfvo + ccEfvo + ingMan - egrMan;
            var debNeto = r.GetDecimal(15);
            var credNeto = r.GetDecimal(16);
            var qrNeto = r.GetDecimal(17);
            var transNeto = r.GetDecimal(18);
            var ccNeto = r.GetDecimal(19);
            var totalNeto = (vEfvo - dEfvo) + debNeto + credNeto + qrNeto + transNeto + ccNeto;

            lista.Add(new CierreCajaExportCsvDto(
                CajaId: r.GetInt64(0),
                SucursalId: r.GetInt64(1),
                NumeroCaja: r.GetInt16(2),
                Usuario: r.GetString(3),
                Estado: r.GetString(4),
                AbiertaEn: r.GetFieldValue<DateTimeOffset>(5),
                CerradaEn: r.IsDBNull(6) ? null : r.GetFieldValue<DateTimeOffset>(6),
                MontoInicial: inicial,
                VentasEfectivo: vEfvo,
                DevolucionesEfectivo: dEfvo,
                CobrosCuentaCorrienteEfectivo: ccEfvo,
                IngresosManuales: ingMan,
                EgresosManuales: egrMan,
                MontoEsperadoEfectivo: esperado,
                MontoCierre: r.IsDBNull(13) ? null : r.GetDecimal(13),
                Diferencia: r.IsDBNull(14) ? null : r.GetDecimal(14),
                DebitoNeto: debNeto,
                CreditoNeto: credNeto,
                QrNeto: qrNeto,
                TransferenciaNeto: transNeto,
                CuentaCorrienteNeto: ccNeto,
                TotalVentasNeto: totalNeto
            ));
        }

        return lista;
    }
}
