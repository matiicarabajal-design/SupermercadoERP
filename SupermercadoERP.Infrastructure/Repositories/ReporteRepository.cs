using Npgsql;
using SupermercadoERP.Application.Reportes;

namespace SupermercadoERP.Infrastructure.Repositories;

public class ReporteRepository : IReporteRepository
{
    private readonly string _connectionString;

    public ReporteRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<ResumenVentasDiarioDto> ObtenerResumenDiarioAsync(DateOnly fecha)
    {
        var inicioLocal = fecha.ToDateTime(TimeOnly.MinValue);
        var desde = new DateTimeOffset(inicioLocal, TimeZoneInfo.Local.GetUtcOffset(inicioLocal)).ToUniversalTime();
        var hasta = desde.AddDays(1);

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sqlResumen = """
            SELECT
                COUNT(*) FILTER (WHERE estado = 'COMPLETADA') AS cantidad_ventas,
                COUNT(*) FILTER (WHERE estado = 'ANULADA') AS cantidad_anuladas,
                COALESCE(SUM(total) FILTER (WHERE estado = 'COMPLETADA'), 0) AS total_vendido
            FROM ventas
            WHERE creado_en >= @desde AND creado_en < @hasta;
            """;

        int cantidadVentas = 0;
        int cantidadAnuladas = 0;
        decimal totalVendido = 0;

        await using (var cmd = new NpgsqlCommand(sqlResumen, conn))
        {
            cmd.Parameters.AddWithValue("desde", desde);
            cmd.Parameters.AddWithValue("hasta", hasta);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                cantidadVentas = reader.GetInt32(0);
                cantidadAnuladas = reader.GetInt32(1);
                totalVendido = reader.GetDecimal(2);
            }
        }

        const string sqlMedios = """
            SELECT mp.nombre, COUNT(*) AS cantidad_pagos, COALESCE(SUM(pg.monto), 0) AS total
            FROM pagos pg
            INNER JOIN ventas v ON v.id = pg.venta_id
            INNER JOIN medios_pago mp ON mp.id = pg.medio_pago_id
            WHERE v.estado = 'COMPLETADA'
              AND v.creado_en >= @desde AND v.creado_en < @hasta
            GROUP BY mp.nombre
            ORDER BY total DESC;
            """;

        var porMedio = new List<VentaPorMedioPagoDto>();
        await using (var cmdMedios = new NpgsqlCommand(sqlMedios, conn))
        {
            cmdMedios.Parameters.AddWithValue("desde", desde);
            cmdMedios.Parameters.AddWithValue("hasta", hasta);

            await using var reader = await cmdMedios.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                porMedio.Add(new VentaPorMedioPagoDto(
                    reader.GetString(0),
                    reader.GetInt32(1),
                    reader.GetDecimal(2)
                ));
            }
        }

        return new ResumenVentasDiarioDto(fecha, cantidadVentas, cantidadAnuladas, totalVendido, porMedio);
    }

    public async Task<List<StockBajoDto>> ObtenerStockBajoAsync(long sucursalId = 1, bool incluirSinMinimo = false)
    {
        var lista = new List<StockBajoDto>();
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT p.id,
                   p.codigo_barras,
                   p.descripcion,
                   COALESCE(s.cantidad, 0) AS cantidad_actual,
                   p.stock_minimo,
                   GREATEST(p.stock_minimo - COALESCE(s.cantidad, 0), 0) AS faltante,
                   COALESCE(ult.costo_unitario, GREATEST(p.costo_actual, p.precio_costo), 0) AS ultimo_costo,
                   ult.proveedor_id,
                   ult.razon_social
            FROM productos p
            LEFT JOIN stock s ON s.producto_id = p.id AND s.sucursal_id = @sucursal_id
            LEFT JOIN LATERAL (
                SELECT c.proveedor_id, pr.razon_social, cd.costo_unitario
                FROM compra_detalles cd
                INNER JOIN compras c ON c.id = cd.compra_id
                INNER JOIN proveedores pr ON pr.id = c.proveedor_id
                WHERE cd.producto_id = p.id
                ORDER BY c.creado_en DESC, cd.id DESC
                LIMIT 1
            ) ult ON true
            WHERE p.activo = true
              AND (
                  (p.stock_minimo > 0 AND COALESCE(s.cantidad, 0) <= p.stock_minimo)
                  OR (@incluir_sin_minimo = true AND COALESCE(s.cantidad, 0) <= 0)
              )
            ORDER BY (p.stock_minimo - COALESCE(s.cantidad, 0)) DESC,
                     COALESCE(s.cantidad, 0) ASC,
                     p.descripcion ASC;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("sucursal_id", sucursalId);
        cmd.Parameters.AddWithValue("incluir_sin_minimo", incluirSinMinimo);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lista.Add(new StockBajoDto(
                ProductoId: reader.GetInt64(0),
                CodigoBarras: reader.IsDBNull(1) ? null : reader.GetString(1),
                Descripcion: reader.GetString(2),
                CantidadActual: reader.GetDecimal(3),
                StockMinimo: reader.GetDecimal(4),
                Faltante: reader.GetDecimal(5),
                UltimoCosto: reader.GetDecimal(6),
                UltimoProveedorId: reader.IsDBNull(7) ? null : reader.GetInt64(7),
                UltimoProveedorNombre: reader.IsDBNull(8) ? null : reader.GetString(8)
            ));
        }

        return lista;
    }
}
