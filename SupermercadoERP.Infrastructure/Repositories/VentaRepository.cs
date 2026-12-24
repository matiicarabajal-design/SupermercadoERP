using Npgsql;
using NpgsqlTypes;
using SupermercadoERP.Application.Ventas;

namespace SupermercadoERP.Infrastructure.Repositories;

public class VentaRepository : IVentaRepository
{
    private const short MedioPagoCuentaCorriente = 6;
    private readonly string _connectionString;

    public VentaRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<List<VentaResumenDto>> ObtenerRecientesAsync(int limite = 50)
    {
        var lista = new List<VentaResumenDto>();
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT id, sucursal_id, caja_id, usuario_id, subtotal, descuento, total, estado, creado_en
            FROM ventas
            ORDER BY id DESC
            LIMIT @limite;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("limite", Math.Clamp(limite, 1, 200));

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lista.Add(new VentaResumenDto(
                reader.GetInt64(0),
                reader.GetInt64(1),
                reader.GetInt64(2),
                reader.GetInt64(3),
                reader.GetDecimal(4),
                reader.GetDecimal(5),
                reader.GetDecimal(6),
                reader.GetString(7),
                reader.GetFieldValue<DateTimeOffset>(8)
            ));
        }

        return lista;
    }

    public async Task<VentaDetalleDto?> ObtenerPorIdAsync(long id)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sqlVenta = """
            SELECT v.id, v.sucursal_id, v.caja_id, v.usuario_id, v.subtotal, v.descuento, v.total,
                   v.estado, v.estado_fiscal, v.creado_en,
                   v.motivo_anulacion, v.anulada_en, ua.username,
                   COALESCE((SELECT SUM(d.total_reintegrado) FROM devoluciones d WHERE d.venta_id = v.id), 0) AS total_devuelto,
                   v.cliente_id,
                   c.nombre
            FROM ventas v
            LEFT JOIN usuarios ua ON ua.id = v.anulada_por
            LEFT JOIN clientes c ON c.id = v.cliente_id
            WHERE v.id = @id;
            """;

        await using var cmdVenta = new NpgsqlCommand(sqlVenta, conn);
        cmdVenta.Parameters.AddWithValue("id", id);

        await using var reader = await cmdVenta.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;

        var ventaId = reader.GetInt64(0);
        var sucursalId = reader.GetInt64(1);
        var cajaId = reader.GetInt64(2);
        var usuarioId = reader.GetInt64(3);
        var subtotal = reader.GetDecimal(4);
        var descuento = reader.GetDecimal(5);
        var total = reader.GetDecimal(6);
        var estado = reader.GetString(7);
        var estadoFiscal = reader.GetString(8);
        var creadoEn = reader.GetFieldValue<DateTimeOffset>(9);
        var motivoAnulacion = reader.IsDBNull(10) ? null : reader.GetString(10);
        DateTimeOffset? anuladaEn = reader.IsDBNull(11) ? null : reader.GetFieldValue<DateTimeOffset>(11);
        var anuladaPorUsuario = reader.IsDBNull(12) ? null : reader.GetString(12);
        var totalDevuelto = reader.GetDecimal(13);
        long? clienteId = reader.IsDBNull(14) ? null : reader.GetInt64(14);
        var clienteNombre = reader.IsDBNull(15) ? null : reader.GetString(15);
        await reader.CloseAsync();

        var items = new List<VentaItemDetalleDto>();
        const string sqlItems = """
            SELECT vd.producto_id,
                   p.descripcion,
                   vd.cantidad,
                   vd.precio_unitario,
                   vd.subtotal,
                   vd.descuento,
                   COALESCE(dev.cantidad_devuelta, 0)
            FROM venta_detalles vd
            INNER JOIN productos p ON p.id = vd.producto_id
            LEFT JOIN (
                SELECT dd.producto_id, SUM(dd.cantidad) AS cantidad_devuelta
                FROM devolucion_detalles dd
                INNER JOIN devoluciones d ON d.id = dd.devolucion_id
                WHERE d.venta_id = @venta_id
                GROUP BY dd.producto_id
            ) dev ON dev.producto_id = vd.producto_id
            WHERE vd.venta_id = @venta_id
            ORDER BY vd.id;
            """;

        await using (var cmdItems = new NpgsqlCommand(sqlItems, conn))
        {
            cmdItems.Parameters.AddWithValue("venta_id", id);
            await using var rItems = await cmdItems.ExecuteReaderAsync();
            while (await rItems.ReadAsync())
            {
                items.Add(new VentaItemDetalleDto(
                    rItems.GetInt64(0),
                    rItems.GetString(1),
                    rItems.GetDecimal(2),
                    rItems.GetDecimal(3),
                    rItems.GetDecimal(4),
                    rItems.GetDecimal(5),
                    rItems.GetDecimal(6)
                ));
            }
        }

        var pagos = new List<VentaPagoDetalleDto>();
        const string sqlPagos = """
            SELECT pg.medio_pago_id, mp.nombre, pg.monto, pg.referencia
            FROM pagos pg
            INNER JOIN medios_pago mp ON mp.id = pg.medio_pago_id
            WHERE pg.venta_id = @venta_id;
            """;

        await using (var cmdPagos = new NpgsqlCommand(sqlPagos, conn))
        {
            cmdPagos.Parameters.AddWithValue("venta_id", id);
            await using var rPagos = await cmdPagos.ExecuteReaderAsync();
            while (await rPagos.ReadAsync())
            {
                pagos.Add(new VentaPagoDetalleDto(
                    rPagos.GetInt16(0),
                    rPagos.GetString(1),
                    rPagos.GetDecimal(2),
                    rPagos.IsDBNull(3) ? null : rPagos.GetString(3)
                ));
            }
        }

        return new VentaDetalleDto(
            ventaId, sucursalId, cajaId, usuarioId,
            subtotal, descuento, total, estado, estadoFiscal, creadoEn,
            items, pagos, motivoAnulacion, anuladaEn, anuladaPorUsuario, totalDevuelto,
            clienteId, clienteNombre
        );
    }

    public async Task<bool> AnularVentaAsync(long id, long usuarioId, string? motivo = null)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        long sucursalId;
        long? clienteId;
        const string sqlVenta = """
            SELECT sucursal_id, cliente_id
            FROM ventas
            WHERE id = @id AND estado = 'COMPLETADA'
            FOR UPDATE;
            """;

        await using (var cmdVenta = new NpgsqlCommand(sqlVenta, conn, tx))
        {
            cmdVenta.Parameters.AddWithValue("id", id);
            await using var r = await cmdVenta.ExecuteReaderAsync();
            if (!await r.ReadAsync())
                return false;

            sucursalId = r.GetInt64(0);
            clienteId = r.IsDBNull(1) ? null : r.GetInt64(1);
        }

        const string sqlCheckDev = "SELECT COUNT(*) FROM devoluciones WHERE venta_id = @venta_id;";
        await using (var cmdCheckDev = new NpgsqlCommand(sqlCheckDev, conn, tx))
        {
            cmdCheckDev.Parameters.AddWithValue("venta_id", id);
            var cantDev = Convert.ToInt64(await cmdCheckDev.ExecuteScalarAsync());
            if (cantDev > 0)
            {
                throw new InvalidOperationException(
                    "Esta venta ya tiene devoluciones parciales registradas. Devolvé los ítems restantes desde la pestaña Devoluciones.");
            }
        }

        var items = new List<(long ProductoId, decimal Cantidad)>();
        const string sqlItems = """
            SELECT producto_id, cantidad
            FROM venta_detalles
            WHERE venta_id = @venta_id;
            """;

        await using (var cmdItems = new NpgsqlCommand(sqlItems, conn, tx))
        {
            cmdItems.Parameters.AddWithValue("venta_id", id);
            await using var reader = await cmdItems.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                items.Add((reader.GetInt64(0), reader.GetDecimal(1)));
        }

        const string sqlMovimiento = """
            INSERT INTO movimientos_stock (sucursal_id, producto_id, usuario_id, tipo, cantidad, referencia_id, motivo)
            VALUES (@sucursal_id, @producto_id, @usuario_id, 'DEVOLUCION', @cantidad, @referencia_id, @motivo);
            """;

        const string sqlStock = """
            INSERT INTO stock (sucursal_id, producto_id, cantidad, actualizado_en)
            VALUES (@sucursal_id, @producto_id, @cantidad, now())
            ON CONFLICT (sucursal_id, producto_id)
            DO UPDATE SET cantidad = stock.cantidad + @cantidad,
                          actualizado_en = now();
            """;

        var motivoLimpio = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (motivoLimpio is not null && motivoLimpio.Length > 250)
            motivoLimpio = motivoLimpio[..250];

        var motivoMov = motivoLimpio is null ? $"Anulación venta #{id}" : $"Anulación venta #{id}: {motivoLimpio}";
        if (motivoMov.Length > 200)
            motivoMov = motivoMov[..200];

        foreach (var (productoId, cantidad) in items)
        {
            await using var cmdMov = new NpgsqlCommand(sqlMovimiento, conn, tx);
            cmdMov.Parameters.AddWithValue("sucursal_id", sucursalId);
            cmdMov.Parameters.AddWithValue("producto_id", productoId);
            cmdMov.Parameters.AddWithValue("usuario_id", usuarioId);
            cmdMov.Parameters.AddWithValue("cantidad", cantidad);
            cmdMov.Parameters.AddWithValue("referencia_id", id);
            cmdMov.Parameters.AddWithValue("motivo", motivoMov);
            await cmdMov.ExecuteNonQueryAsync();

            await using var cmdStock = new NpgsqlCommand(sqlStock, conn, tx);
            cmdStock.Parameters.AddWithValue("sucursal_id", sucursalId);
            cmdStock.Parameters.AddWithValue("producto_id", productoId);
            cmdStock.Parameters.AddWithValue("cantidad", cantidad);
            await cmdStock.ExecuteNonQueryAsync();
        }

        // Si tuvo pago en Cuenta Corriente, revertir deuda en el cliente
        if (clienteId.HasValue)
        {
            const string sqlFiado = """
                SELECT COALESCE(SUM(monto), 0)
                FROM pagos
                WHERE venta_id = @venta_id AND medio_pago_id = @mp;
                """;
            decimal montoFiado;
            await using (var cmdFiado = new NpgsqlCommand(sqlFiado, conn, tx))
            {
                cmdFiado.Parameters.AddWithValue("venta_id", id);
                cmdFiado.Parameters.AddWithValue("mp", MedioPagoCuentaCorriente);
                montoFiado = Convert.ToDecimal(await cmdFiado.ExecuteScalarAsync());
            }

            if (montoFiado > 0m)
            {
                const string sqlCli = "SELECT saldo_actual FROM clientes WHERE id = @id FOR UPDATE;";
                decimal saldoAnterior;
                await using (var cmdCli = new NpgsqlCommand(sqlCli, conn, tx))
                {
                    cmdCli.Parameters.AddWithValue("id", clienteId.Value);
                    saldoAnterior = Convert.ToDecimal(await cmdCli.ExecuteScalarAsync());
                }

                var montoRev = Math.Min(montoFiado, saldoAnterior);
                if (montoRev > 0m)
                {
                    var saldoPosterior = saldoAnterior - montoRev;
                    const string sqlUpdCli = "UPDATE clientes SET saldo_actual = @s, actualizado_en = now() WHERE id = @id;";
                    await using (var cmdUpd = new NpgsqlCommand(sqlUpdCli, conn, tx))
                    {
                        cmdUpd.Parameters.AddWithValue("s", saldoPosterior);
                        cmdUpd.Parameters.AddWithValue("id", clienteId.Value);
                        await cmdUpd.ExecuteNonQueryAsync();
                    }

                    const string sqlMovCc = """
                        INSERT INTO movimientos_cuenta_corriente
                            (cliente_id, venta_id, caja_id, usuario_id, medio_pago_id, tipo, monto, saldo_anterior, saldo_posterior, descripcion)
                        VALUES
                            (@cliente_id, @venta_id, NULL, @usuario_id, @mp, 'REVERSION', @monto, @sa, @sp, @desc);
                        """;
                    await using var cmdCc = new NpgsqlCommand(sqlMovCc, conn, tx);
                    cmdCc.Parameters.AddWithValue("cliente_id", clienteId.Value);
                    cmdCc.Parameters.AddWithValue("venta_id", id);
                    cmdCc.Parameters.AddWithValue("usuario_id", usuarioId);
                    cmdCc.Parameters.AddWithValue("mp", MedioPagoCuentaCorriente);
                    cmdCc.Parameters.AddWithValue("monto", montoRev);
                    cmdCc.Parameters.AddWithValue("sa", saldoAnterior);
                    cmdCc.Parameters.AddWithValue("sp", saldoPosterior);
                    cmdCc.Parameters.AddWithValue("desc", motivoMov);
                    await cmdCc.ExecuteNonQueryAsync();
                }
            }
        }

        const string sqlAnular = """
            UPDATE ventas
            SET estado = 'ANULADA',
                anulada_por = @usuario_id,
                anulada_en = now(),
                motivo_anulacion = @motivo
            WHERE id = @id;
            """;

        await using var cmdAnular = new NpgsqlCommand(sqlAnular, conn, tx);
        cmdAnular.Parameters.AddWithValue("id", id);
        cmdAnular.Parameters.AddWithValue("usuario_id", usuarioId);
        cmdAnular.Parameters.Add(new NpgsqlParameter("motivo", NpgsqlDbType.Varchar)
        {
            Value = (object?)motivoLimpio ?? DBNull.Value
        });
        await cmdAnular.ExecuteNonQueryAsync();

        await tx.CommitAsync();
        return true;
    }

    public async Task<RegistrarDevolucionResultadoDto> RegistrarDevolucionAsync(RegistrarDevolucionDto dto)
    {
        var motivo = (dto.Motivo ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(motivo))
            throw new InvalidOperationException("El motivo de la devolución es obligatorio.");
        if (motivo.Length > 250)
            motivo = motivo[..250];

        if (dto.Items.Count == 0 || dto.Items.Any(i => i.Cantidad <= 0))
            throw new InvalidOperationException("Indicá al menos un producto con cantidad mayor a cero.");

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        const string sqlVenta = """
            SELECT sucursal_id, subtotal, total, estado, cliente_id
            FROM ventas
            WHERE id = @id
            FOR UPDATE;
            """;

        long sucursalId;
        decimal ventaSubtotal, ventaTotal;
        string estado;
        long? clienteId;

        await using (var cmdVenta = new NpgsqlCommand(sqlVenta, conn, tx))
        {
            cmdVenta.Parameters.AddWithValue("id", dto.VentaId);
            await using var r = await cmdVenta.ExecuteReaderAsync();
            if (!await r.ReadAsync())
                throw new InvalidOperationException($"No existe la venta #{dto.VentaId}.");

            sucursalId = r.GetInt64(0);
            ventaSubtotal = r.GetDecimal(1);
            ventaTotal = r.GetDecimal(2);
            estado = r.GetString(3);
            clienteId = r.IsDBNull(4) ? null : r.GetInt64(4);
        }

        if (estado != "COMPLETADA")
            throw new InvalidOperationException("Solo se pueden registrar devoluciones sobre ventas en estado COMPLETADA.");

        if (dto.CajaId.HasValue)
        {
            const string sqlCaja = "SELECT estado FROM cajas WHERE id = @caja_id FOR UPDATE;";
            await using var cmdCaja = new NpgsqlCommand(sqlCaja, conn, tx);
            cmdCaja.Parameters.AddWithValue("caja_id", dto.CajaId.Value);
            var estadoCaja = await cmdCaja.ExecuteScalarAsync() as string;
            if (estadoCaja != "ABIERTA")
                throw new InvalidOperationException("La caja indicada no está abierta.");
        }

        var vendidos = new Dictionary<long, (decimal Cantidad, decimal SubtotalNeto)>();
        const string sqlVendidos = """
            SELECT producto_id, SUM(cantidad), SUM(subtotal)
            FROM venta_detalles
            WHERE venta_id = @venta_id
            GROUP BY producto_id;
            """;

        await using (var cmdVendidos = new NpgsqlCommand(sqlVendidos, conn, tx))
        {
            cmdVendidos.Parameters.AddWithValue("venta_id", dto.VentaId);
            await using var r = await cmdVendidos.ExecuteReaderAsync();
            while (await r.ReadAsync())
                vendidos[r.GetInt64(0)] = (r.GetDecimal(1), r.GetDecimal(2));
        }

        var yaDevueltos = new Dictionary<long, decimal>();
        const string sqlDevueltos = """
            SELECT dd.producto_id, SUM(dd.cantidad)
            FROM devolucion_detalles dd
            INNER JOIN devoluciones d ON d.id = dd.devolucion_id
            WHERE d.venta_id = @venta_id
            GROUP BY dd.producto_id;
            """;

        await using (var cmdDevueltos = new NpgsqlCommand(sqlDevueltos, conn, tx))
        {
            cmdDevueltos.Parameters.AddWithValue("venta_id", dto.VentaId);
            await using var r = await cmdDevueltos.ExecuteReaderAsync();
            while (await r.ReadAsync())
                yaDevueltos[r.GetInt64(0)] = r.GetDecimal(1);
        }

        decimal yaReintegradoTotal;
        const string sqlReintegrado = "SELECT COALESCE(SUM(total_reintegrado), 0) FROM devoluciones WHERE venta_id = @venta_id;";
        await using (var cmdReint = new NpgsqlCommand(sqlReintegrado, conn, tx))
        {
            cmdReint.Parameters.AddWithValue("venta_id", dto.VentaId);
            yaReintegradoTotal = Convert.ToDecimal(await cmdReint.ExecuteScalarAsync());
        }

        var factorNeto = ventaSubtotal > 0m ? (ventaTotal / ventaSubtotal) : 1m;
        var restanteReintegrable = Math.Max(0m, ventaTotal - yaReintegradoTotal);

        var lineas = new List<(long ProductoId, decimal Cantidad, decimal PrecioUnitario, decimal Monto)>();
        decimal totalDevolucion = 0m;

        foreach (var grupo in dto.Items.GroupBy(i => i.ProductoId))
        {
            var productoId = grupo.Key;
            var cantSolicitada = grupo.Sum(x => x.Cantidad);

            if (!vendidos.TryGetValue(productoId, out var vend))
                throw new InvalidOperationException($"El producto #{productoId} no pertenece a la venta #{dto.VentaId}.");

            var prevDev = yaDevueltos.GetValueOrDefault(productoId, 0m);
            var disponible = vend.Cantidad - prevDev;

            if (cantSolicitada > disponible)
            {
                throw new InvalidOperationException(
                    $"Cantidad a devolver ({cantSolicitada:0.###}) supera lo disponible ({disponible:0.###}) para el producto #{productoId}.");
            }

            var precioUnitEfectivo = vend.Cantidad > 0m ? (vend.SubtotalNeto / vend.Cantidad) * factorNeto : 0m;
            var montoLinea = Math.Round(precioUnitEfectivo * cantSolicitada, 2, MidpointRounding.AwayFromZero);
            if (totalDevolucion + montoLinea > restanteReintegrable)
                montoLinea = Math.Max(0m, restanteReintegrable - totalDevolucion);

            totalDevolucion += montoLinea;
            lineas.Add((productoId, cantSolicitada, Math.Round(precioUnitEfectivo, 2, MidpointRounding.AwayFromZero), montoLinea));
        }

        // Si el reintegro es en Cuenta Corriente, descontar de la deuda del cliente
        if (dto.MedioPagoId == MedioPagoCuentaCorriente)
        {
            if (!clienteId.HasValue)
                throw new InvalidOperationException("Solo podés reintegrar a Cuenta Corriente una venta asociada a un cliente.");

            if (totalDevolucion > 0m)
            {
                decimal saldoAnterior;
                const string sqlCli = "SELECT saldo_actual FROM clientes WHERE id = @id FOR UPDATE;";
                await using (var cmdCli = new NpgsqlCommand(sqlCli, conn, tx))
                {
                    cmdCli.Parameters.AddWithValue("id", clienteId.Value);
                    saldoAnterior = Convert.ToDecimal(await cmdCli.ExecuteScalarAsync());
                }

                if (saldoAnterior < totalDevolucion)
                {
                    throw new InvalidOperationException(
                        $"El saldo pendiente del cliente (${saldoAnterior:N2}) es menor al reintegro (${totalDevolucion:N2}). Elegí EFECTIVO u otro medio para devolver la diferencia.");
                }

                var saldoPosterior = saldoAnterior - totalDevolucion;
                const string sqlUpdCli = "UPDATE clientes SET saldo_actual = @s, actualizado_en = now() WHERE id = @id;";
                await using (var cmdUpd = new NpgsqlCommand(sqlUpdCli, conn, tx))
                {
                    cmdUpd.Parameters.AddWithValue("s", saldoPosterior);
                    cmdUpd.Parameters.AddWithValue("id", clienteId.Value);
                    await cmdUpd.ExecuteNonQueryAsync();
                }

                var descCc = $"Devolución parcial Venta #{dto.VentaId}: {motivo}";
                if (descCc.Length > 250) descCc = descCc[..250];

                const string sqlMovCc = """
                    INSERT INTO movimientos_cuenta_corriente
                        (cliente_id, venta_id, caja_id, usuario_id, medio_pago_id, tipo, monto, saldo_anterior, saldo_posterior, descripcion)
                    VALUES
                        (@cliente_id, @venta_id, @caja_id, @usuario_id, @mp, 'REVERSION', @monto, @sa, @sp, @desc);
                    """;
                await using var cmdCc = new NpgsqlCommand(sqlMovCc, conn, tx);
                cmdCc.Parameters.AddWithValue("cliente_id", clienteId.Value);
                cmdCc.Parameters.AddWithValue("venta_id", dto.VentaId);
                cmdCc.Parameters.Add(new NpgsqlParameter("caja_id", NpgsqlDbType.Bigint) { Value = dto.CajaId.HasValue ? dto.CajaId.Value : DBNull.Value });
                cmdCc.Parameters.AddWithValue("usuario_id", dto.UsuarioId);
                cmdCc.Parameters.AddWithValue("mp", MedioPagoCuentaCorriente);
                cmdCc.Parameters.AddWithValue("monto", totalDevolucion);
                cmdCc.Parameters.AddWithValue("sa", saldoAnterior);
                cmdCc.Parameters.AddWithValue("sp", saldoPosterior);
                cmdCc.Parameters.AddWithValue("desc", descCc);
                await cmdCc.ExecuteNonQueryAsync();
            }
        }

        const string sqlInsertDev = """
            INSERT INTO devoluciones (venta_id, sucursal_id, caja_id, usuario_id, medio_pago_id, total_reintegrado, motivo)
            VALUES (@venta_id, @sucursal_id, @caja_id, @usuario_id, @medio_pago_id, @total_reintegrado, @motivo)
            RETURNING id;
            """;

        long devolucionId;
        await using (var cmdDev = new NpgsqlCommand(sqlInsertDev, conn, tx))
        {
            cmdDev.Parameters.AddWithValue("venta_id", dto.VentaId);
            cmdDev.Parameters.AddWithValue("sucursal_id", sucursalId);
            cmdDev.Parameters.Add(new NpgsqlParameter("caja_id", NpgsqlDbType.Bigint)
            {
                Value = dto.CajaId.HasValue ? dto.CajaId.Value : DBNull.Value
            });
            cmdDev.Parameters.AddWithValue("usuario_id", dto.UsuarioId);
            cmdDev.Parameters.AddWithValue("medio_pago_id", dto.MedioPagoId);
            cmdDev.Parameters.AddWithValue("total_reintegrado", totalDevolucion);
            cmdDev.Parameters.AddWithValue("motivo", motivo);
            devolucionId = Convert.ToInt64(await cmdDev.ExecuteScalarAsync());
        }

        const string sqlInsertDet = """
            INSERT INTO devolucion_detalles (devolucion_id, producto_id, cantidad, precio_unitario, monto_reintegrado)
            VALUES (@devolucion_id, @producto_id, @cantidad, @precio_unitario, @monto_reintegrado);
            """;

        const string sqlMov = """
            INSERT INTO movimientos_stock (sucursal_id, producto_id, usuario_id, tipo, cantidad, referencia_id, motivo)
            VALUES (@sucursal_id, @producto_id, @usuario_id, 'DEVOLUCION', @cantidad, @referencia_id, @motivo);
            """;

        const string sqlStock = """
            INSERT INTO stock (sucursal_id, producto_id, cantidad, actualizado_en)
            VALUES (@sucursal_id, @producto_id, @cantidad, now())
            ON CONFLICT (sucursal_id, producto_id)
            DO UPDATE SET cantidad = stock.cantidad + @cantidad,
                          actualizado_en = now();
            """;

        var motivoMov = $"Devolución #{devolucionId} (Venta #{dto.VentaId}): {motivo}";
        if (motivoMov.Length > 200)
            motivoMov = motivoMov[..200];

        foreach (var (productoId, cantidad, precioUnit, monto) in lineas)
        {
            await using var cmdDet = new NpgsqlCommand(sqlInsertDet, conn, tx);
            cmdDet.Parameters.AddWithValue("devolucion_id", devolucionId);
            cmdDet.Parameters.AddWithValue("producto_id", productoId);
            cmdDet.Parameters.AddWithValue("cantidad", cantidad);
            cmdDet.Parameters.AddWithValue("precio_unitario", precioUnit);
            cmdDet.Parameters.AddWithValue("monto_reintegrado", monto);
            await cmdDet.ExecuteNonQueryAsync();

            await using var cmdMov = new NpgsqlCommand(sqlMov, conn, tx);
            cmdMov.Parameters.AddWithValue("sucursal_id", sucursalId);
            cmdMov.Parameters.AddWithValue("producto_id", productoId);
            cmdMov.Parameters.AddWithValue("usuario_id", dto.UsuarioId);
            cmdMov.Parameters.AddWithValue("cantidad", cantidad);
            cmdMov.Parameters.AddWithValue("referencia_id", devolucionId);
            cmdMov.Parameters.AddWithValue("motivo", motivoMov);
            await cmdMov.ExecuteNonQueryAsync();

            await using var cmdStock = new NpgsqlCommand(sqlStock, conn, tx);
            cmdStock.Parameters.AddWithValue("sucursal_id", sucursalId);
            cmdStock.Parameters.AddWithValue("producto_id", productoId);
            cmdStock.Parameters.AddWithValue("cantidad", cantidad);
            await cmdStock.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
        return new RegistrarDevolucionResultadoDto(devolucionId, dto.VentaId, totalDevolucion);
    }

    public async Task<List<DevolucionResumenDto>> ObtenerDevolucionesPorVentaAsync(long ventaId)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        var cabeceras = new List<(long Id, long VentaId, long? CajaId, string Usuario, string MedioPago, decimal Total, string Motivo, DateTimeOffset CreadoEn)>();
        const string sqlCab = """
            SELECT d.id, d.venta_id, d.caja_id, u.username, mp.nombre, d.total_reintegrado, d.motivo, d.creado_en
            FROM devoluciones d
            INNER JOIN usuarios u ON u.id = d.usuario_id
            INNER JOIN medios_pago mp ON mp.id = d.medio_pago_id
            WHERE d.venta_id = @venta_id
            ORDER BY d.creado_en DESC;
            """;

        await using (var cmd = new NpgsqlCommand(sqlCab, conn))
        {
            cmd.Parameters.AddWithValue("venta_id", ventaId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                cabeceras.Add((
                    r.GetInt64(0),
                    r.GetInt64(1),
                    r.IsDBNull(2) ? null : r.GetInt64(2),
                    r.GetString(3),
                    r.GetString(4),
                    r.GetDecimal(5),
                    r.GetString(6),
                    r.GetFieldValue<DateTimeOffset>(7)
                ));
            }
        }

        var resultado = new List<DevolucionResumenDto>();
        const string sqlDet = """
            SELECT dd.producto_id, p.descripcion, dd.cantidad, dd.precio_unitario, dd.monto_reintegrado
            FROM devolucion_detalles dd
            INNER JOIN productos p ON p.id = dd.producto_id
            WHERE dd.devolucion_id = @dev_id
            ORDER BY dd.id;
            """;

        foreach (var cab in cabeceras)
        {
            var items = new List<DevolucionItemDetalleDto>();
            await using (var cmdDet = new NpgsqlCommand(sqlDet, conn))
            {
                cmdDet.Parameters.AddWithValue("dev_id", cab.Id);
                await using var rd = await cmdDet.ExecuteReaderAsync();
                while (await rd.ReadAsync())
                {
                    items.Add(new DevolucionItemDetalleDto(
                        rd.GetInt64(0),
                        rd.GetString(1),
                        rd.GetDecimal(2),
                        rd.GetDecimal(3),
                        rd.GetDecimal(4)
                    ));
                }
            }

            resultado.Add(new DevolucionResumenDto(
                cab.Id, cab.VentaId, cab.CajaId, cab.Usuario, cab.MedioPago,
                cab.Total, cab.Motivo, cab.CreadoEn, items
            ));
        }

        return resultado;
    }

    public async Task<long> RegistrarVentaAsync(RegistrarVentaDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        // 0. Idempotencia: si este UUID ya fue procesado, devolver la venta existente sin duplicar stock ni pagos
        const string sqlIdem = "SELECT id FROM ventas WHERE idempotency_key = @idempotency_key;";
        await using (var cmdIdem = new NpgsqlCommand(sqlIdem, conn, tx))
        {
            cmdIdem.Parameters.AddWithValue("idempotency_key", dto.IdempotencyKey);
            var existingId = await cmdIdem.ExecuteScalarAsync();
            if (existingId is not null)
            {
                await tx.RollbackAsync();
                return Convert.ToInt64(existingId);
            }
        }

        // 0. Validar stock disponible con bloqueo de fila
        const string sqlCheckStock = """
            SELECT cantidad
            FROM stock
            WHERE sucursal_id = @sucursal_id AND producto_id = @producto_id
            FOR UPDATE;
            """;

        foreach (var grupo in dto.Items.GroupBy(i => i.ProductoId))
        {
            var solicitado = grupo.Sum(i => i.Cantidad);
            await using var cmdCheck = new NpgsqlCommand(sqlCheckStock, conn, tx);
            cmdCheck.Parameters.AddWithValue("sucursal_id", dto.SucursalId);
            cmdCheck.Parameters.AddWithValue("producto_id", grupo.Key);

            var stockObj = await cmdCheck.ExecuteScalarAsync();
            var disponible = stockObj is null ? 0m : Convert.ToDecimal(stockObj);

            if (disponible < solicitado)
            {
                throw new InvalidOperationException(
                    $"Stock insuficiente para producto #{grupo.Key}. Disponible: {disponible:0.###}, solicitado: {solicitado:0.###}.");
            }
        }

        // 0.5 Validar cliente / límite de crédito si hay pago en Cuenta Corriente
        var montoFiado = dto.Pagos.Where(p => p.MedioPagoId == MedioPagoCuentaCorriente).Sum(p => p.Monto);
        decimal clienteSaldoAnterior = 0m;

        if (montoFiado > 0m)
        {
            if (!dto.ClienteId.HasValue || dto.ClienteId <= 0)
                throw new InvalidOperationException("Seleccioná un cliente para registrar una venta en Cuenta Corriente.");

            const string sqlCli = """
                SELECT saldo_actual, limite_credito, activo
                FROM clientes
                WHERE id = @id
                FOR UPDATE;
                """;
            await using var cmdCli = new NpgsqlCommand(sqlCli, conn, tx);
            cmdCli.Parameters.AddWithValue("id", dto.ClienteId.Value);
            await using var rCli = await cmdCli.ExecuteReaderAsync();
            if (!await rCli.ReadAsync())
                throw new InvalidOperationException($"No existe el cliente #{dto.ClienteId.Value}.");

            clienteSaldoAnterior = rCli.GetDecimal(0);
            var limiteCredito = rCli.GetDecimal(1);
            var activo = rCli.GetBoolean(2);

            if (!activo)
                throw new InvalidOperationException("El cliente seleccionado está inactivo.");

            if (limiteCredito > 0m && (clienteSaldoAnterior + montoFiado) > limiteCredito)
            {
                throw new InvalidOperationException(
                    $"Límite de crédito excedido. Saldo actual: ${clienteSaldoAnterior:N2}, cargo: ${montoFiado:N2}, límite: ${limiteCredito:N2}.");
            }
        }
        else if (dto.ClienteId.HasValue && dto.ClienteId > 0)
        {
            const string sqlCheckCli = "SELECT id FROM clientes WHERE id = @id;";
            await using var cmdCheckCli = new NpgsqlCommand(sqlCheckCli, conn, tx);
            cmdCheckCli.Parameters.AddWithValue("id", dto.ClienteId.Value);
            if (await cmdCheckCli.ExecuteScalarAsync() is null)
                throw new InvalidOperationException($"No existe el cliente #{dto.ClienteId.Value}.");
        }

        var subtotal = dto.Items.Sum(i => (i.Cantidad * i.PrecioUnitario) - i.Descuento);
        var total = subtotal - dto.Descuento;

        // 1. Insertar cabecera de venta
        const string sqlVenta = """
            INSERT INTO ventas (sucursal_id, caja_id, usuario_id, idempotency_key, subtotal, descuento, total, cliente_id)
            VALUES (@sucursal_id, @caja_id, @usuario_id, @idempotency_key, @subtotal, @descuento, @total, @cliente_id)
            ON CONFLICT (idempotency_key) DO NOTHING
            RETURNING id;
            """;

        await using var cmdVenta = new NpgsqlCommand(sqlVenta, conn, tx);
        cmdVenta.Parameters.AddWithValue("sucursal_id", dto.SucursalId);
        cmdVenta.Parameters.AddWithValue("caja_id", dto.CajaId);
        cmdVenta.Parameters.AddWithValue("usuario_id", dto.UsuarioId);
        cmdVenta.Parameters.AddWithValue("idempotency_key", dto.IdempotencyKey);
        cmdVenta.Parameters.AddWithValue("subtotal", subtotal);
        cmdVenta.Parameters.AddWithValue("descuento", dto.Descuento);
        cmdVenta.Parameters.AddWithValue("total", total);
        cmdVenta.Parameters.Add(new NpgsqlParameter("cliente_id", NpgsqlDbType.Bigint)
        {
            Value = dto.ClienteId.HasValue && dto.ClienteId > 0 ? dto.ClienteId.Value : DBNull.Value
        });

        var ventaIdObj = await cmdVenta.ExecuteScalarAsync();
        if (ventaIdObj is null)
        {
            await tx.RollbackAsync();
            await using var cmdExisting = new NpgsqlCommand("SELECT id FROM ventas WHERE idempotency_key = @idempotency_key;", conn);
            cmdExisting.Parameters.AddWithValue("idempotency_key", dto.IdempotencyKey);
            return Convert.ToInt64(await cmdExisting.ExecuteScalarAsync());
        }
        var ventaId = Convert.ToInt64(ventaIdObj);

        // 2. Insertar detalles, movimiento de stock y descontar stock
        const string sqlDetalle = """
            INSERT INTO venta_detalles (venta_id, producto_id, cantidad, precio_unitario, costo_unitario, iva_porcentaje, descuento, subtotal)
            VALUES (@venta_id, @producto_id, @cantidad, @precio_unitario, @costo_unitario, @iva_porcentaje, @descuento, @subtotal);
            """;

        const string sqlMovimiento = """
            INSERT INTO movimientos_stock (sucursal_id, producto_id, usuario_id, tipo, cantidad, referencia_id, motivo)
            VALUES (@sucursal_id, @producto_id, @usuario_id, 'VENTA', @cantidad, @referencia_id, @motivo);
            """;

        const string sqlStock = """
            UPDATE stock
            SET cantidad = cantidad - @cantidad,
                actualizado_en = now()
            WHERE sucursal_id = @sucursal_id AND producto_id = @producto_id;
            """;

        foreach (var item in dto.Items)
        {
            var itemSubtotal = (item.Cantidad * item.PrecioUnitario) - item.Descuento;

            await using var cmdDet = new NpgsqlCommand(sqlDetalle, conn, tx);
            cmdDet.Parameters.AddWithValue("venta_id", ventaId);
            cmdDet.Parameters.AddWithValue("producto_id", item.ProductoId);
            cmdDet.Parameters.AddWithValue("cantidad", item.Cantidad);
            cmdDet.Parameters.AddWithValue("precio_unitario", item.PrecioUnitario);
            cmdDet.Parameters.AddWithValue("costo_unitario", item.CostoUnitario);
            cmdDet.Parameters.AddWithValue("iva_porcentaje", item.IvaPorcentaje);
            cmdDet.Parameters.AddWithValue("descuento", item.Descuento);
            cmdDet.Parameters.AddWithValue("subtotal", itemSubtotal);
            await cmdDet.ExecuteNonQueryAsync();

            await using var cmdMov = new NpgsqlCommand(sqlMovimiento, conn, tx);
            cmdMov.Parameters.AddWithValue("sucursal_id", dto.SucursalId);
            cmdMov.Parameters.AddWithValue("producto_id", item.ProductoId);
            cmdMov.Parameters.AddWithValue("usuario_id", dto.UsuarioId);
            cmdMov.Parameters.AddWithValue("cantidad", item.Cantidad);
            cmdMov.Parameters.AddWithValue("referencia_id", ventaId);
            cmdMov.Parameters.AddWithValue("motivo", $"Venta #{ventaId}");
            await cmdMov.ExecuteNonQueryAsync();

            await using var cmdStock = new NpgsqlCommand(sqlStock, conn, tx);
            cmdStock.Parameters.AddWithValue("sucursal_id", dto.SucursalId);
            cmdStock.Parameters.AddWithValue("producto_id", item.ProductoId);
            cmdStock.Parameters.AddWithValue("cantidad", item.Cantidad);
            await cmdStock.ExecuteNonQueryAsync();
        }

        // 3. Insertar pagos
        const string sqlPago = """
            INSERT INTO pagos (venta_id, medio_pago_id, monto, referencia)
            VALUES (@venta_id, @medio_pago_id, @monto, @referencia);
            """;

        foreach (var pago in dto.Pagos)
        {
            await using var cmdPago = new NpgsqlCommand(sqlPago, conn, tx);
            cmdPago.Parameters.AddWithValue("venta_id", ventaId);
            cmdPago.Parameters.AddWithValue("medio_pago_id", pago.MedioPagoId);
            cmdPago.Parameters.AddWithValue("monto", pago.Monto);
            cmdPago.Parameters.AddWithValue("referencia", (object?)pago.Referencia ?? DBNull.Value);
            await cmdPago.ExecuteNonQueryAsync();
        }

        // 4. Registrar cargo en Cuenta Corriente si corresponde
        if (montoFiado > 0m && dto.ClienteId.HasValue)
        {
            var saldoPosterior = clienteSaldoAnterior + montoFiado;
            const string sqlUpdCli = """
                UPDATE clientes
                SET saldo_actual = @saldo,
                    actualizado_en = now()
                WHERE id = @id;
                """;
            await using (var cmdUpd = new NpgsqlCommand(sqlUpdCli, conn, tx))
            {
                cmdUpd.Parameters.AddWithValue("saldo", saldoPosterior);
                cmdUpd.Parameters.AddWithValue("id", dto.ClienteId.Value);
                await cmdUpd.ExecuteNonQueryAsync();
            }

            const string sqlMovCc = """
                INSERT INTO movimientos_cuenta_corriente
                    (cliente_id, venta_id, caja_id, usuario_id, medio_pago_id, tipo, monto, saldo_anterior, saldo_posterior, descripcion)
                VALUES
                    (@cliente_id, @venta_id, @caja_id, @usuario_id, @mp, 'CARGO', @monto, @sa, @sp, @desc);
                """;
            await using var cmdCc = new NpgsqlCommand(sqlMovCc, conn, tx);
            cmdCc.Parameters.AddWithValue("cliente_id", dto.ClienteId.Value);
            cmdCc.Parameters.AddWithValue("venta_id", ventaId);
            cmdCc.Parameters.AddWithValue("caja_id", dto.CajaId);
            cmdCc.Parameters.AddWithValue("usuario_id", dto.UsuarioId);
            cmdCc.Parameters.AddWithValue("mp", MedioPagoCuentaCorriente);
            cmdCc.Parameters.AddWithValue("monto", montoFiado);
            cmdCc.Parameters.AddWithValue("sa", clienteSaldoAnterior);
            cmdCc.Parameters.AddWithValue("sp", saldoPosterior);
            cmdCc.Parameters.AddWithValue("desc", $"Venta fiada #{ventaId}");
            await cmdCc.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
        return ventaId;
    }
}
