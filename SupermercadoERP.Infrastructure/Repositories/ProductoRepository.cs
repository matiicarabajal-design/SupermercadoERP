using Npgsql;
using NpgsqlTypes;
using SupermercadoERP.Application.Productos;
using SupermercadoERP.Domain.Entities;

namespace SupermercadoERP.Infrastructure.Repositories;

public partial class ProductoRepository : IProductoRepository
{
    private readonly string _connectionString;

    public ProductoRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<bool> ActualizarAsync(long id, ActualizarProductoDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
                           UPDATE productos
                           SET categoria_id = @categoria_id,
                               codigo_barras = @codigo_barras,
                               descripcion = @descripcion,
                               unidad_medida = @unidad_medida,
                               precio_venta = @precio_venta,
                               stock_minimo = @stock_minimo,
                               activo = @activo,
                               actualizado_en = now()
                           WHERE id = @id;
                           """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("categoria_id", dto.CategoriaId);
        cmd.Parameters.AddWithValue("codigo_barras", dto.CodigoBarras);
        cmd.Parameters.AddWithValue("descripcion", dto.Descripcion);
        cmd.Parameters.AddWithValue("unidad_medida", dto.UnidadMedida);
        cmd.Parameters.AddWithValue("precio_venta", dto.PrecioVenta);
        cmd.Parameters.AddWithValue("stock_minimo", dto.StockMinimo);
        cmd.Parameters.AddWithValue("activo", dto.Activo);

        var filasAfectadas = await cmd.ExecuteNonQueryAsync();
        return filasAfectadas > 0;
    }

    public async Task<bool> ActualizarStockMinimoAsync(long id, decimal stockMinimo)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            UPDATE productos
            SET stock_minimo = @stock_minimo,
                actualizado_en = now()
            WHERE id = @id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("stock_minimo", stockMinimo);

        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> EliminarAsync(long id)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
                           UPDATE productos
                           SET activo = false,
                               actualizado_en = now()
                           WHERE id = @id;
                           """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);

        var filasAfectadas = await cmd.ExecuteNonQueryAsync();
        return filasAfectadas > 0;
    }

    public async Task<Producto?> ObtenerPorIdAsync(long id)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT id, categoria_id, codigo_barras, descripcion, unidad_medida, precio_venta, activo, GREATEST(costo_actual, precio_costo), iva_porcentaje, stock_minimo
            FROM productos
            WHERE id = @id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;

        return new Producto
        {
            Id = reader.GetInt64(0),
            CategoriaId = reader.GetInt64(1),
            CodigoBarras = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
            Descripcion = reader.GetString(3),
            UnidadMedida = reader.GetString(4),
            PrecioVenta = reader.GetDecimal(5),
            Activo = reader.GetBoolean(6),
            PrecioCosto = reader.GetDecimal(7),
            IvaPorcentaje = reader.GetDecimal(8),
            StockMinimo = reader.GetDecimal(9)
        };
    }

    public async Task<Producto?> ObtenerPorCodigoBarrasAsync(string codigoBarras)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT id, categoria_id, codigo_barras, descripcion, unidad_medida, precio_venta, activo, GREATEST(costo_actual, precio_costo), iva_porcentaje, stock_minimo
            FROM productos
            WHERE codigo_barras = @codigo_barras;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("codigo_barras", codigoBarras);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;

        return new Producto
        {
            Id = reader.GetInt64(0),
            CategoriaId = reader.GetInt64(1),
            CodigoBarras = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
            Descripcion = reader.GetString(3),
            UnidadMedida = reader.GetString(4),
            PrecioVenta = reader.GetDecimal(5),
            Activo = reader.GetBoolean(6),
            PrecioCosto = reader.GetDecimal(7),
            IvaPorcentaje = reader.GetDecimal(8),
            StockMinimo = reader.GetDecimal(9)
        };
    }

    public async Task<List<Producto>> ObtenerTodosAsync()
    {
        var lista = new List<Producto>();

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT id, categoria_id, codigo_barras, descripcion, unidad_medida, precio_venta, activo, GREATEST(costo_actual, precio_costo), iva_porcentaje, stock_minimo
            FROM productos
            ORDER BY id DESC;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            lista.Add(new Producto
            {
                Id = reader.GetInt64(0),
                CategoriaId = reader.GetInt64(1),
                CodigoBarras = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                Descripcion = reader.GetString(3),
                UnidadMedida = reader.GetString(4),
                PrecioVenta = reader.GetDecimal(5),
                Activo = reader.GetBoolean(6),
                PrecioCosto = reader.GetDecimal(7),
                IvaPorcentaje = reader.GetDecimal(8),
                StockMinimo = reader.GetDecimal(9)
            });
        }

        return lista;
    }

    public async Task<long> CrearAsync(CrearProductoDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            INSERT INTO productos (categoria_id, codigo_barras, descripcion, unidad_medida, precio_venta, stock_minimo)
            VALUES (@categoria_id, @codigo_barras, @descripcion, @unidad_medida, @precio_venta, @stock_minimo)
            RETURNING id;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("categoria_id", dto.CategoriaId);
        cmd.Parameters.AddWithValue("codigo_barras", dto.CodigoBarras);
        cmd.Parameters.AddWithValue("descripcion", dto.Descripcion);
        cmd.Parameters.AddWithValue("unidad_medida", dto.UnidadMedida);
        cmd.Parameters.AddWithValue("precio_venta", dto.PrecioVenta);
        cmd.Parameters.AddWithValue("stock_minimo", dto.StockMinimo);

        var result = await cmd.ExecuteScalarAsync();
        return Convert.ToInt64(result);
    }

    public async Task<List<PreviewAjusteProductoDto>> PreviewAjustePreciosAsync(AjustePreciosRequestDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        return await ConsultarProductosParaAjusteAsync(conn, null, dto, forUpdate: false);
    }

    public async Task<AjustePreciosResultadoDto> AjustarPreciosAsync(long usuarioId, AjustePreciosRequestDto dto)
    {
        var alcance = dto.Alcance.Trim().ToUpperInvariant();

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        var detalle = await ConsultarProductosParaAjusteAsync(conn, tx, dto, forUpdate: true);
        if (detalle.Count == 0)
            throw new InvalidOperationException("No se encontraron productos activos para el filtro seleccionado.");

        const string sqlUpdate = """
            UPDATE productos
            SET precio_venta = @precio_venta,
                actualizado_en = now()
            WHERE id = @id;
            """;

        foreach (var item in detalle)
        {
            await using var cmdUpd = new NpgsqlCommand(sqlUpdate, conn, tx);
            cmdUpd.Parameters.AddWithValue("precio_venta", item.PrecioNuevo);
            cmdUpd.Parameters.AddWithValue("id", item.ProductoId);
            await cmdUpd.ExecuteNonQueryAsync();
        }

        const string sqlHist = """
            INSERT INTO historial_ajustes_precios
                (usuario_id, alcance, categoria_id, proveedor_id, porcentaje, redondeo, productos_afectados, motivo)
            VALUES
                (@usuario_id, @alcance, @categoria_id, @proveedor_id, @porcentaje, @redondeo, @productos_afectados, @motivo)
            RETURNING id;
            """;

        await using var cmdHist = new NpgsqlCommand(sqlHist, conn, tx);
        cmdHist.Parameters.AddWithValue("usuario_id", usuarioId);
        cmdHist.Parameters.AddWithValue("alcance", alcance);
        cmdHist.Parameters.Add(new NpgsqlParameter("categoria_id", NpgsqlDbType.Bigint)
        {
            Value = alcance == "CATEGORIA" ? dto.CategoriaId!.Value : DBNull.Value
        });
        cmdHist.Parameters.Add(new NpgsqlParameter("proveedor_id", NpgsqlDbType.Bigint)
        {
            Value = alcance == "PROVEEDOR" ? dto.ProveedorId!.Value : DBNull.Value
        });
        cmdHist.Parameters.AddWithValue("porcentaje", dto.Porcentaje);
        cmdHist.Parameters.AddWithValue("redondeo", dto.Redondeo);
        cmdHist.Parameters.AddWithValue("productos_afectados", detalle.Count);
        cmdHist.Parameters.Add(new NpgsqlParameter("motivo", NpgsqlDbType.Varchar)
        {
            Value = string.IsNullOrWhiteSpace(dto.Motivo) ? DBNull.Value : dto.Motivo.Trim()
        });

        var historialId = Convert.ToInt64(await cmdHist.ExecuteScalarAsync());
        await tx.CommitAsync();

        return new AjustePreciosResultadoDto(detalle.Count, historialId, detalle);
    }

    public async Task<List<HistorialAjustePreciosDto>> ObtenerHistorialAjustesAsync(int limite = 30)
    {
        var lista = new List<HistorialAjustePreciosDto>();
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT h.id,
                   u.username,
                   h.alcance,
                   CASE h.alcance
                       WHEN 'CATEGORIA' THEN c.nombre
                       WHEN 'PROVEEDOR' THEN p.razon_social
                       ELSE 'Todo el catálogo'
                   END AS filtro_nombre,
                   h.porcentaje,
                   h.redondeo,
                   h.productos_afectados,
                   h.motivo,
                   h.creado_en
            FROM historial_ajustes_precios h
            INNER JOIN usuarios u ON u.id = h.usuario_id
            LEFT JOIN categorias c ON c.id = h.categoria_id
            LEFT JOIN proveedores p ON p.id = h.proveedor_id
            ORDER BY h.creado_en DESC
            LIMIT @limite;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("limite", Math.Clamp(limite, 1, 200));

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lista.Add(new HistorialAjustePreciosDto(
                Id: reader.GetInt64(0),
                Usuario: reader.GetString(1),
                Alcance: reader.GetString(2),
                FiltroNombre: reader.IsDBNull(3) ? null : reader.GetString(3),
                Porcentaje: reader.GetDecimal(4),
                Redondeo: reader.GetDecimal(5),
                ProductosAfectados: reader.GetInt32(6),
                Motivo: reader.IsDBNull(7) ? null : reader.GetString(7),
                CreadoEn: reader.GetFieldValue<DateTimeOffset>(8)
            ));
        }

        return lista;
    }

    private static async Task<List<PreviewAjusteProductoDto>> ConsultarProductosParaAjusteAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction? tx,
        AjustePreciosRequestDto dto,
        bool forUpdate)
    {
        var alcance = dto.Alcance.Trim().ToUpperInvariant();
        var filtroSql = alcance switch
        {
            "CATEGORIA" => "AND categoria_id = @categoria_id",
            "PROVEEDOR" => """
                AND id IN (
                    SELECT DISTINCT cd.producto_id
                    FROM compra_detalles cd
                    INNER JOIN compras c ON c.id = cd.compra_id
                    WHERE c.proveedor_id = @proveedor_id
                )
                """,
            _ => ""
        };

        var lockSql = forUpdate ? "FOR UPDATE" : "";
        var sql = $"""
            SELECT id, codigo_barras, descripcion, precio_venta
            FROM productos
            WHERE activo = true
              {filtroSql}
            ORDER BY descripcion, id
            {lockSql};
            """;

        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        if (alcance == "CATEGORIA")
            cmd.Parameters.AddWithValue("categoria_id", dto.CategoriaId!.Value);
        else if (alcance == "PROVEEDOR")
            cmd.Parameters.AddWithValue("proveedor_id", dto.ProveedorId!.Value);

        var resultado = new List<PreviewAjusteProductoDto>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var precioActual = reader.GetDecimal(3);
            var precioNuevo = CalcularPrecioNuevo(precioActual, dto.Porcentaje, dto.Redondeo);
            resultado.Add(new PreviewAjusteProductoDto(
                ProductoId: reader.GetInt64(0),
                CodigoBarras: reader.IsDBNull(1) ? "" : reader.GetString(1),
                Descripcion: reader.GetString(2),
                PrecioActual: precioActual,
                PrecioNuevo: precioNuevo
            ));
        }

        return resultado;
    }

    private static decimal CalcularPrecioNuevo(decimal precioActual, decimal porcentaje, decimal redondeo)
    {
        var calculado = precioActual * (1m + (porcentaje / 100m));
        if (calculado <= 0m)
            return 0.01m;

        if (redondeo > 0m)
        {
            var redondeado = Math.Round(calculado / redondeo, 0, MidpointRounding.AwayFromZero) * redondeo;
            return redondeado > 0m
                ? redondeado
                : Math.Max(0.01m, Math.Round(calculado, 2, MidpointRounding.AwayFromZero));
        }

        return Math.Max(0.01m, Math.Round(calculado, 2, MidpointRounding.AwayFromZero));
    }
}
