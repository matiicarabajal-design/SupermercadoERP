using Npgsql;
using SupermercadoERP.Application.Compras;

namespace SupermercadoERP.Infrastructure.Repositories;

public class CompraRepository : ICompraRepository
{
    private readonly string _connectionString;

    public CompraRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<List<CompraResumenDto>> ObtenerRecientesAsync(int limite = 50)
    {
        var lista = new List<CompraResumenDto>();
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT c.id, c.proveedor_id, p.razon_social, c.numero_comprobante, c.total, c.creado_en
            FROM compras c
            INNER JOIN proveedores p ON p.id = c.proveedor_id
            ORDER BY c.id DESC
            LIMIT @limite;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("limite", Math.Clamp(limite, 1, 200));

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lista.Add(new CompraResumenDto(
                reader.GetInt64(0),
                reader.GetInt64(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetDecimal(4),
                reader.GetFieldValue<DateTimeOffset>(5)
            ));
        }

        return lista;
    }

    public async Task<long> RegistrarCompraAsync(RegistrarCompraDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        var total = dto.Items.Sum(i => i.Cantidad * i.CostoUnitario);

        const string sqlCompra = """
            INSERT INTO compras (sucursal_id, proveedor_id, usuario_id, numero_comprobante, total, observaciones)
            VALUES (@sucursal_id, @proveedor_id, @usuario_id, @numero_comprobante, @total, @observaciones)
            RETURNING id;
            """;

        await using var cmdCompra = new NpgsqlCommand(sqlCompra, conn, tx);
        cmdCompra.Parameters.AddWithValue("sucursal_id", dto.SucursalId);
        cmdCompra.Parameters.AddWithValue("proveedor_id", dto.ProveedorId);
        cmdCompra.Parameters.AddWithValue("usuario_id", dto.UsuarioId);
        cmdCompra.Parameters.AddWithValue("numero_comprobante", (object?)dto.NumeroComprobante?.Trim() ?? DBNull.Value);
        cmdCompra.Parameters.AddWithValue("total", total);
        cmdCompra.Parameters.AddWithValue("observaciones", (object?)dto.Observaciones?.Trim() ?? DBNull.Value);

        var compraId = Convert.ToInt64(await cmdCompra.ExecuteScalarAsync());

        const string sqlDetalle = """
            INSERT INTO compra_detalles (compra_id, producto_id, cantidad, costo_unitario, subtotal)
            VALUES (@compra_id, @producto_id, @cantidad, @costo_unitario, @subtotal);
            """;

        const string sqlMovimiento = """
            INSERT INTO movimientos_stock (sucursal_id, producto_id, usuario_id, tipo, cantidad, referencia_id, motivo)
            VALUES (@sucursal_id, @producto_id, @usuario_id, 'COMPRA', @cantidad, @referencia_id, @motivo);
            """;

        const string sqlStock = """
            INSERT INTO stock (sucursal_id, producto_id, cantidad, actualizado_en)
            VALUES (@sucursal_id, @producto_id, @cantidad, now())
            ON CONFLICT (sucursal_id, producto_id)
            DO UPDATE SET cantidad = stock.cantidad + @cantidad,
                          actualizado_en = now();
            """;

        const string sqlCosto = """
            UPDATE productos
            SET precio_costo = @costo_unitario
            WHERE id = @producto_id;
            """;

        foreach (var item in dto.Items)
        {
            var subtotal = item.Cantidad * item.CostoUnitario;

            await using var cmdDet = new NpgsqlCommand(sqlDetalle, conn, tx);
            cmdDet.Parameters.AddWithValue("compra_id", compraId);
            cmdDet.Parameters.AddWithValue("producto_id", item.ProductoId);
            cmdDet.Parameters.AddWithValue("cantidad", item.Cantidad);
            cmdDet.Parameters.AddWithValue("costo_unitario", item.CostoUnitario);
            cmdDet.Parameters.AddWithValue("subtotal", subtotal);
            await cmdDet.ExecuteNonQueryAsync();

            await using var cmdMov = new NpgsqlCommand(sqlMovimiento, conn, tx);
            cmdMov.Parameters.AddWithValue("sucursal_id", dto.SucursalId);
            cmdMov.Parameters.AddWithValue("producto_id", item.ProductoId);
            cmdMov.Parameters.AddWithValue("usuario_id", dto.UsuarioId);
            cmdMov.Parameters.AddWithValue("cantidad", item.Cantidad);
            cmdMov.Parameters.AddWithValue("referencia_id", compraId);
            cmdMov.Parameters.AddWithValue("motivo", $"Compra #{compraId}");
            await cmdMov.ExecuteNonQueryAsync();

            await using var cmdStock = new NpgsqlCommand(sqlStock, conn, tx);
            cmdStock.Parameters.AddWithValue("sucursal_id", dto.SucursalId);
            cmdStock.Parameters.AddWithValue("producto_id", item.ProductoId);
            cmdStock.Parameters.AddWithValue("cantidad", item.Cantidad);
            await cmdStock.ExecuteNonQueryAsync();

            await using var cmdCosto = new NpgsqlCommand(sqlCosto, conn, tx);
            cmdCosto.Parameters.AddWithValue("producto_id", item.ProductoId);
            cmdCosto.Parameters.AddWithValue("costo_unitario", item.CostoUnitario);
            await cmdCosto.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
        return compraId;
    }
}
