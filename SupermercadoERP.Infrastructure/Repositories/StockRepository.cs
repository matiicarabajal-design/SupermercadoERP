using Npgsql;
using SupermercadoERP.Application.Stock;
using SupermercadoERP.Domain.Entities;

namespace SupermercadoERP.Infrastructure.Repositories;

public class StockRepository:IStockRepository
{
private readonly string _connectionString;

    public StockRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<Stock?> ObtenerStockAsync(long sucursalId, long productoId)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT s.sucursal_id, s.producto_id, s.cantidad, p.stock_minimo, s.actualizado_en
            FROM stock s
            INNER JOIN productos p ON p.id = s.producto_id
            WHERE s.sucursal_id = @sucursal_id AND s.producto_id = @producto_id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("sucursal_id", sucursalId);
        cmd.Parameters.AddWithValue("producto_id", productoId);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;

        return new Stock
        {
            SucursalId = reader.GetInt64(0),
            ProductoId = reader.GetInt64(1),
            Cantidad = reader.GetDecimal(2),
            StockMinimo = reader.GetDecimal(3),
            ActualizadoEn = reader.GetFieldValue<DateTimeOffset>(4)
        };
    }

    public async Task<List<MovimientoStock>> ObtenerMovimientosPorProductoAsync(long productoId)
    {
        var lista = new List<MovimientoStock>();

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT id, sucursal_id, producto_id, usuario_id, tipo, cantidad, referencia_id, motivo, creado_en
            FROM movimientos_stock
            WHERE producto_id = @producto_id
            ORDER BY creado_en DESC;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("producto_id", productoId);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lista.Add(new MovimientoStock
            {
                Id = reader.GetInt64(0),
                SucursalId = reader.GetInt64(1),
                ProductoId = reader.GetInt64(2),
                UsuarioId = reader.GetInt64(3),
                Tipo = reader.GetString(4),
                Cantidad = reader.GetDecimal(5),
                ReferenciaId = reader.IsDBNull(6) ? null : reader.GetInt64(6),
                Motivo = reader.IsDBNull(7) ? null : reader.GetString(7),
                CreadoEn = reader.GetFieldValue<DateTimeOffset>(8)
            });
        }

        return lista;
    }

    public async Task<long> RegistrarMovimientoAsync(RegistrarMovimientoStockDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        const string sqlMovimiento = """
            INSERT INTO movimientos_stock (sucursal_id, producto_id, usuario_id, tipo, cantidad, referencia_id, motivo)
            VALUES (@sucursal_id, @producto_id, @usuario_id, @tipo, @cantidad, @referencia_id, @motivo)
            RETURNING id;
            """;

        await using var cmdMov = new NpgsqlCommand(sqlMovimiento, conn, tx);
        cmdMov.Parameters.AddWithValue("sucursal_id", dto.SucursalId);
        cmdMov.Parameters.AddWithValue("producto_id", dto.ProductoId);
        cmdMov.Parameters.AddWithValue("usuario_id", dto.UsuarioId);
        cmdMov.Parameters.AddWithValue("tipo", dto.Tipo);
        cmdMov.Parameters.AddWithValue("cantidad", dto.Cantidad);
        cmdMov.Parameters.AddWithValue("referencia_id", (object?)dto.ReferenciaId ?? DBNull.Value);
        cmdMov.Parameters.AddWithValue("motivo", (object?)dto.Motivo ?? DBNull.Value);

        var movimientoId = Convert.ToInt64(await cmdMov.ExecuteScalarAsync());

        // Calculamos la variación según el tipo de movimiento
        var delta = dto.Tipo is "VENTA" or "MERMA"
            ? -Math.Abs(dto.Cantidad)
            : dto.Tipo is "COMPRA" or "DEVOLUCION"
                ? Math.Abs(dto.Cantidad)
                : dto.Cantidad; // AJUSTE puede ser positivo o negativo

        const string sqlStock = """
            INSERT INTO stock (sucursal_id, producto_id, cantidad, actualizado_en)
            VALUES (@sucursal_id, @producto_id, @delta, now())
            ON CONFLICT (sucursal_id, producto_id)
            DO UPDATE SET cantidad = stock.cantidad + @delta,
                          actualizado_en = now();
            """;

        await using var cmdStock = new NpgsqlCommand(sqlStock, conn, tx);
        cmdStock.Parameters.AddWithValue("sucursal_id", dto.SucursalId);
        cmdStock.Parameters.AddWithValue("producto_id", dto.ProductoId);
        cmdStock.Parameters.AddWithValue("delta", delta);

        await cmdStock.ExecuteNonQueryAsync();
        await tx.CommitAsync();

        return movimientoId;
    }
    
}