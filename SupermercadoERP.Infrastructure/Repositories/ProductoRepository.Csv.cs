using System.Globalization;
using System.Text;
using Npgsql;
using SupermercadoERP.Application.Productos;

namespace SupermercadoERP.Infrastructure.Repositories;

public partial class ProductoRepository
{
    private sealed record ProductoExistenteCsv(
        long Id,
        long? CategoriaId,
        string CodigoBarras,
        string Descripcion,
        string UnidadMedida,
        decimal PrecioCosto,
        decimal PrecioVenta,
        decimal IvaPorcentaje,
        decimal StockMinimo,
        bool Activo
    );

    public async Task<List<ProductoExportCsvDto>> ObtenerParaExportarCsvAsync(long sucursalId = 1)
    {
        var lista = new List<ProductoExportCsvDto>();
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = """
            SELECT p.id,
                   COALESCE(p.codigo_barras, ''),
                   p.descripcion,
                   COALESCE(c.nombre, 'General'),
                   p.unidad_medida,
                   GREATEST(p.costo_actual, p.precio_costo),
                   p.precio_venta,
                   p.iva_porcentaje,
                   p.stock_minimo,
                   COALESCE(s.cantidad, 0),
                   p.activo
            FROM productos p
            LEFT JOIN categorias c ON c.id = p.categoria_id
            LEFT JOIN stock s ON s.producto_id = p.id AND s.sucursal_id = @sucursal_id
            ORDER BY p.descripcion ASC, p.id ASC;
            """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("sucursal_id", sucursalId);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            lista.Add(new ProductoExportCsvDto(
                Id: r.GetInt64(0),
                CodigoBarras: r.GetString(1),
                Descripcion: r.GetString(2),
                Categoria: r.GetString(3),
                UnidadMedida: r.GetString(4),
                PrecioCosto: r.GetDecimal(5),
                PrecioVenta: r.GetDecimal(6),
                IvaPorcentaje: r.GetDecimal(7),
                StockMinimo: r.GetDecimal(8),
                StockActual: r.GetDecimal(9),
                Activo: r.GetBoolean(10)
            ));
        }

        return lista;
    }

    public async Task<ImportarProductosResultadoDto> PreviewImportarCsvAsync(ImportarProductosCsvRequestDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        return await ProcesarCsvInternoAsync(conn, null, usuarioId: null, dto, aplicar: false);
    }

    public async Task<ImportarProductosResultadoDto> ImportarCsvAsync(long usuarioId, ImportarProductosCsvRequestDto dto)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        var resultado = await ProcesarCsvInternoAsync(conn, tx, usuarioId, dto, aplicar: true);
        await tx.CommitAsync();
        return resultado;
    }

    private static async Task<ImportarProductosResultadoDto> ProcesarCsvInternoAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction? tx,
        long? usuarioId,
        ImportarProductosCsvRequestDto dto,
        bool aplicar)
    {
        var contenido = (dto.CsvContenido ?? string.Empty).TrimStart('\uFEFF');
        if (string.IsNullOrWhiteSpace(contenido))
            throw new InvalidOperationException("El archivo CSV está vacío.");

        var separador = DetectarSeparador(contenido);
        var filasRaw = ParsearCsv(contenido, separador);
        if (filasRaw.Count < 2)
            throw new InvalidOperationException("El CSV debe incluir una fila de encabezados y al menos una fila de datos.");

        var encabezados = filasRaw[0].Columnas;
        var mapa = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < encabezados.Count; i++)
        {
            var k = NormalizarClave(encabezados[i]);
            if (!string.IsNullOrEmpty(k) && !mapa.ContainsKey(k))
                mapa[k] = i;
        }

        bool TieneColumna(params string[] alias) => alias.Any(mapa.ContainsKey);
        if (!TieneColumna("codigobarras", "codigo", "ean", "barcode"))
            throw new InvalidOperationException("Falta la columna obligatoria 'codigo_barras' (o 'codigo').");

        // Cargar categorías existentes
        var categorias = new Dictionary<string, (long Id, string Nombre)>(StringComparer.OrdinalIgnoreCase);
        const string sqlCats = "SELECT id, nombre FROM categorias ORDER BY id;";
        await using (var cmdCats = new NpgsqlCommand(sqlCats, conn, tx))
        await using (var r = await cmdCats.ExecuteReaderAsync())
        {
            while (await r.ReadAsync())
            {
                var cid = r.GetInt64(0);
                var cnom = r.GetString(1);
                categorias[cnom.Trim()] = (cid, cnom);
            }
        }

        // Cargar productos existentes indexados por codigo_barras
        var existentes = new Dictionary<string, ProductoExistenteCsv>(StringComparer.OrdinalIgnoreCase);
        const string sqlProds = """
            SELECT id, categoria_id, codigo_barras, descripcion, unidad_medida,
                   GREATEST(costo_actual, precio_costo), precio_venta, iva_porcentaje, stock_minimo, activo
            FROM productos
            WHERE codigo_barras IS NOT NULL AND codigo_barras <> '';
            """;
        await using (var cmdProds = new NpgsqlCommand(sqlProds, conn, tx))
        await using (var r = await cmdProds.ExecuteReaderAsync())
        {
            while (await r.ReadAsync())
            {
                var cod = r.GetString(2).Trim();
                existentes[cod] = new ProductoExistenteCsv(
                    Id: r.GetInt64(0),
                    CategoriaId: r.IsDBNull(1) ? null : r.GetInt64(1),
                    CodigoBarras: cod,
                    Descripcion: r.GetString(3),
                    UnidadMedida: r.GetString(4),
                    PrecioCosto: r.GetDecimal(5),
                    PrecioVenta: r.GetDecimal(6),
                    IvaPorcentaje: r.GetDecimal(7),
                    StockMinimo: r.GetDecimal(8),
                    Activo: r.GetBoolean(9)
                );
            }
        }

        var codigosVistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var detalle = new List<ImportarProductoFilaDto>();
        int creados = 0, actualizados = 0, omitidos = 0, conError = 0, categoriasCreadas = 0;

        for (int idx = 1; idx < filasRaw.Count; idx++)
        {
            var (numLinea, cols) = filasRaw[idx];
            string Get(params string[] alias) => ObtenerCelda(cols, mapa, alias);

            var codigo = Get("codigobarras", "codigo", "ean", "barcode").Trim();
            var descRaw = Get("descripcion", "nombre", "producto", "detalle").Trim();
            var catRaw = Get("categoria", "rubro").Trim();
            var uniRaw = Get("unidadmedida", "unidad", "um").Trim();
            var costoRaw = Get("preciocosto", "costo", "costounitario").Trim();
            var ventaRaw = Get("precioventa", "venta", "precio", "pvp").Trim();
            var ivaRaw = Get("ivaporcentaje", "iva").Trim();
            var minRaw = Get("stockminimo", "minimo").Trim();
            var stockRaw = Get("stockactual", "stock", "cantidad").Trim();
            var activoRaw = Get("activo", "habilitado").Trim();

            if (string.IsNullOrWhiteSpace(codigo))
            {
                conError++;
                detalle.Add(new ImportarProductoFilaDto(numLinea, "ERROR", "", descRaw, catRaw, false, "UN", 0m, 0m, 21m, 0m, null, true, "Código de barras vacío."));
                continue;
            }
            if (codigo.Length > 50)
            {
                conError++;
                detalle.Add(new ImportarProductoFilaDto(numLinea, "ERROR", codigo[..50], descRaw, catRaw, false, "UN", 0m, 0m, 21m, 0m, null, true, "El código de barras supera 50 caracteres."));
                continue;
            }
            if (!codigosVistos.Add(codigo))
            {
                conError++;
                detalle.Add(new ImportarProductoFilaDto(numLinea, "ERROR", codigo, descRaw, catRaw, false, "UN", 0m, 0m, 21m, 0m, null, true, "Código de barras duplicado dentro del mismo CSV."));
                continue;
            }

            var existe = existentes.TryGetValue(codigo, out var prodExistente);
            if (existe && !dto.ActualizarExistentes)
            {
                omitidos++;
                detalle.Add(new ImportarProductoFilaDto(
                    numLinea, "OMITIR", codigo, prodExistente!.Descripcion, catRaw, false,
                    prodExistente.UnidadMedida, prodExistente.PrecioCosto, prodExistente.PrecioVenta,
                    prodExistente.IvaPorcentaje, prodExistente.StockMinimo, null, prodExistente.Activo,
                    "Ya existe (actualización desactivada)."));
                continue;
            }

            string? err = null;

            var descripcion = !string.IsNullOrWhiteSpace(descRaw)
                ? descRaw
                : existe ? prodExistente!.Descripcion : string.Empty;
            if (string.IsNullOrWhiteSpace(descripcion))
                err = "La descripción es obligatoria para productos nuevos.";
            else if (descripcion.Length > 150)
                err = "La descripción supera 150 caracteres.";

            string unidad;
            if (!string.IsNullOrWhiteSpace(uniRaw))
            {
                unidad = NormalizarUnidad(uniRaw);
                if (unidad.Length == 0)
                    err ??= $"Unidad '{uniRaw}' inválida (usá UN, KG o LT).";
            }
            else
            {
                unidad = existe ? prodExistente!.UnidadMedida : "UN";
            }

            decimal precioVenta = existe ? prodExistente!.PrecioVenta : 0m;
            if (!string.IsNullOrWhiteSpace(ventaRaw))
            {
                if (!TryParseDecimalFlexible(ventaRaw, out precioVenta) || precioVenta <= 0m)
                    err ??= $"Precio de venta inválido ('{ventaRaw}').";
            }
            else if (!existe)
            {
                err ??= "El precio de venta es obligatorio para productos nuevos.";
            }

            decimal precioCosto = existe ? prodExistente!.PrecioCosto : 0m;
            if (!string.IsNullOrWhiteSpace(costoRaw))
            {
                if (!TryParseDecimalFlexible(costoRaw, out precioCosto) || precioCosto < 0m)
                    err ??= $"Precio de costo inválido ('{costoRaw}').";
            }

            decimal iva = existe ? prodExistente!.IvaPorcentaje : 21m;
            if (!string.IsNullOrWhiteSpace(ivaRaw))
            {
                if (!TryParseDecimalFlexible(ivaRaw, out iva) || iva < 0m || iva > 100m)
                    err ??= $"IVA inválido ('{ivaRaw}').";
            }

            decimal stockMin = existe ? prodExistente!.StockMinimo : 0m;
            if (!string.IsNullOrWhiteSpace(minRaw))
            {
                if (!TryParseDecimalFlexible(minRaw, out stockMin) || stockMin < 0m)
                    err ??= $"Stock mínimo inválido ('{minRaw}').";
            }

            decimal? stockNuevo = null;
            if (dto.ActualizarStock && !string.IsNullOrWhiteSpace(stockRaw))
            {
                if (!TryParseDecimalFlexible(stockRaw, out var stkVal) || stkVal < 0m)
                    err ??= $"Stock inválido ('{stockRaw}').";
                else
                    stockNuevo = stkVal;
            }

            bool activo = existe ? prodExistente!.Activo : true;
            if (!string.IsNullOrWhiteSpace(activoRaw))
            {
                if (!TryParseBoolFlexible(activoRaw, out activo))
                    err ??= $"Valor de 'activo' inválido ('{activoRaw}'). Usá SI/NO o true/false.";
            }

            var categoriaNombre = catRaw;
            bool categoriaNueva = false;
            long? categoriaId = existe ? prodExistente!.CategoriaId : null;

            if (!string.IsNullOrWhiteSpace(categoriaNombre))
            {
                if (categoriaNombre.Length > 80)
                    err ??= "El nombre de categoría supera 80 caracteres.";
                else if (categorias.TryGetValue(categoriaNombre, out var catEncontrada))
                {
                    categoriaId = catEncontrada.Id;
                    categoriaNombre = catEncontrada.Nombre;
                }
                else
                {
                    categoriaNueva = true;
                }
            }
            else if (!existe)
            {
                if (categorias.TryGetValue("General", out var catGen))
                {
                    categoriaId = catGen.Id;
                    categoriaNombre = catGen.Nombre;
                }
                else if (categorias.Count > 0)
                {
                    var primera = categorias.Values.First();
                    categoriaId = primera.Id;
                    categoriaNombre = primera.Nombre;
                }
                else
                {
                    categoriaNombre = "General";
                    categoriaNueva = true;
                }
            }
            else
            {
                var catActual = categorias.Values.FirstOrDefault(c => c.Id == categoriaId);
                categoriaNombre = catActual.Id > 0 ? catActual.Nombre : "General";
            }

            if (err is not null)
            {
                conError++;
                detalle.Add(new ImportarProductoFilaDto(
                    numLinea, "ERROR", codigo, descripcion, categoriaNombre, categoriaNueva,
                    unidad.Length > 0 ? unidad : "UN", precioCosto, precioVenta, iva, stockMin, stockNuevo, activo, err));
                continue;
            }

            if (aplicar)
            {
                if (categoriaNueva)
                {
                    const string sqlInsCat = """
                        INSERT INTO categorias (nombre, activo)
                        VALUES (@nombre, true)
                        ON CONFLICT (nombre) DO UPDATE SET activo = true
                        RETURNING id;
                        """;
                    await using var cmdCat = new NpgsqlCommand(sqlInsCat, conn, tx);
                    cmdCat.Parameters.AddWithValue("nombre", categoriaNombre);
                    var newCatId = Convert.ToInt64(await cmdCat.ExecuteScalarAsync());
                    categorias[categoriaNombre] = (newCatId, categoriaNombre);
                    categoriaId = newCatId;
                    categoriasCreadas++;
                }

                long productoId;
                if (existe)
                {
                    productoId = prodExistente!.Id;
                    const string sqlUpd = """
                        UPDATE productos
                        SET categoria_id = @categoria_id,
                            descripcion = @descripcion,
                            unidad_medida = @unidad_medida,
                            costo_actual = @costo,
                            precio_costo = @costo,
                            precio_venta = @precio_venta,
                            iva_porcentaje = @iva,
                            stock_minimo = @stock_minimo,
                            activo = @activo,
                            actualizado_en = now()
                        WHERE id = @id;
                        """;
                    await using var cmdUpd = new NpgsqlCommand(sqlUpd, conn, tx);
                    cmdUpd.Parameters.AddWithValue("id", productoId);
                    cmdUpd.Parameters.AddWithValue("categoria_id", (object?)categoriaId ?? DBNull.Value);
                    cmdUpd.Parameters.AddWithValue("descripcion", descripcion);
                    cmdUpd.Parameters.AddWithValue("unidad_medida", unidad);
                    cmdUpd.Parameters.AddWithValue("costo", precioCosto);
                    cmdUpd.Parameters.AddWithValue("precio_venta", precioVenta);
                    cmdUpd.Parameters.AddWithValue("iva", iva);
                    cmdUpd.Parameters.AddWithValue("stock_minimo", stockMin);
                    cmdUpd.Parameters.AddWithValue("activo", activo);
                    await cmdUpd.ExecuteNonQueryAsync();
                    actualizados++;
                }
                else
                {
                    const string sqlIns = """
                        INSERT INTO productos
                            (categoria_id, codigo_barras, descripcion, unidad_medida, costo_actual, precio_costo, precio_venta, iva_porcentaje, stock_minimo, activo)
                        VALUES
                            (@categoria_id, @codigo_barras, @descripcion, @unidad_medida, @costo, @costo, @precio_venta, @iva, @stock_minimo, @activo)
                        RETURNING id;
                        """;
                    await using var cmdIns = new NpgsqlCommand(sqlIns, conn, tx);
                    cmdIns.Parameters.AddWithValue("categoria_id", (object?)categoriaId ?? DBNull.Value);
                    cmdIns.Parameters.AddWithValue("codigo_barras", codigo);
                    cmdIns.Parameters.AddWithValue("descripcion", descripcion);
                    cmdIns.Parameters.AddWithValue("unidad_medida", unidad);
                    cmdIns.Parameters.AddWithValue("costo", precioCosto);
                    cmdIns.Parameters.AddWithValue("precio_venta", precioVenta);
                    cmdIns.Parameters.AddWithValue("iva", iva);
                    cmdIns.Parameters.AddWithValue("stock_minimo", stockMin);
                    cmdIns.Parameters.AddWithValue("activo", activo);
                    productoId = Convert.ToInt64(await cmdIns.ExecuteScalarAsync());
                    creados++;
                }

                if (dto.ActualizarStock && stockNuevo.HasValue && usuarioId.HasValue)
                {
                    const string sqlGetStock = """
                        SELECT cantidad
                        FROM stock
                        WHERE sucursal_id = @sucursal_id AND producto_id = @producto_id
                        FOR UPDATE;
                        """;
                    decimal stockActual = 0m;
                    bool habiaFila;
                    await using (var cmdGet = new NpgsqlCommand(sqlGetStock, conn, tx))
                    {
                        cmdGet.Parameters.AddWithValue("sucursal_id", dto.SucursalId);
                        cmdGet.Parameters.AddWithValue("producto_id", productoId);
                        var obj = await cmdGet.ExecuteScalarAsync();
                        habiaFila = obj is not null;
                        stockActual = obj is null ? 0m : Convert.ToDecimal(obj);
                    }

                    var delta = stockNuevo.Value - stockActual;
                    if (!habiaFila || delta != 0m)
                    {
                        const string sqlUpsertStock = """
                            INSERT INTO stock (sucursal_id, producto_id, cantidad, actualizado_en)
                            VALUES (@sucursal_id, @producto_id, @cantidad, now())
                            ON CONFLICT (sucursal_id, producto_id)
                            DO UPDATE SET cantidad = @cantidad,
                                          actualizado_en = now();
                            """;
                        await using (var cmdStk = new NpgsqlCommand(sqlUpsertStock, conn, tx))
                        {
                            cmdStk.Parameters.AddWithValue("sucursal_id", dto.SucursalId);
                            cmdStk.Parameters.AddWithValue("producto_id", productoId);
                            cmdStk.Parameters.AddWithValue("cantidad", stockNuevo.Value);
                            await cmdStk.ExecuteNonQueryAsync();
                        }

                        if (delta != 0m)
                        {
                            const string sqlMov = """
                                INSERT INTO movimientos_stock (sucursal_id, producto_id, usuario_id, tipo, cantidad, referencia_id, motivo)
                                VALUES (@sucursal_id, @producto_id, @usuario_id, 'AJUSTE', @cantidad, NULL, 'Importación CSV');
                                """;
                            await using var cmdMov = new NpgsqlCommand(sqlMov, conn, tx);
                            cmdMov.Parameters.AddWithValue("sucursal_id", dto.SucursalId);
                            cmdMov.Parameters.AddWithValue("producto_id", productoId);
                            cmdMov.Parameters.AddWithValue("usuario_id", usuarioId.Value);
                            cmdMov.Parameters.AddWithValue("cantidad", delta);
                            await cmdMov.ExecuteNonQueryAsync();
                        }
                    }
                }
            }
            else
            {
                if (categoriaNueva && !categorias.ContainsKey(categoriaNombre))
                {
                    categorias[categoriaNombre] = (-1, categoriaNombre);
                    categoriasCreadas++;
                }

                if (existe) actualizados++;
                else creados++;
            }

            detalle.Add(new ImportarProductoFilaDto(
                numLinea,
                existe ? "ACTUALIZAR" : "CREAR",
                codigo,
                descripcion,
                categoriaNombre,
                categoriaNueva,
                unidad,
                precioCosto,
                precioVenta,
                iva,
                stockMin,
                stockNuevo,
                activo,
                null
            ));
        }

        return new ImportarProductosResultadoDto(creados, actualizados, omitidos, conError, categoriasCreadas, detalle);
    }

    private static char DetectarSeparador(string contenido)
    {
        var primeraLinea = contenido.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        var puntoYComa = primeraLinea.Count(c => c == ';');
        var coma = primeraLinea.Count(c => c == ',');
        return puntoYComa >= coma ? ';' : ',';
    }

    private static List<(int Linea, List<string> Columnas)> ParsearCsv(string contenido, char sep)
    {
        var filas = new List<(int Linea, List<string> Columnas)>();
        var actual = new List<string>();
        var campo = new StringBuilder();
        bool enComillas = false;
        int linea = 1;
        int lineaInicioFila = 1;

        for (int i = 0; i < contenido.Length; i++)
        {
            char c = contenido[i];
            if (enComillas)
            {
                if (c == '"')
                {
                    if (i + 1 < contenido.Length && contenido[i + 1] == '"')
                    {
                        campo.Append('"');
                        i++;
                    }
                    else
                    {
                        enComillas = false;
                    }
                }
                else
                {
                    if (c == '\n') linea++;
                    campo.Append(c);
                }
            }
            else
            {
                if (c == '"' && campo.Length == 0)
                {
                    enComillas = true;
                }
                else if (c == sep)
                {
                    actual.Add(campo.ToString());
                    campo.Clear();
                }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < contenido.Length && contenido[i + 1] == '\n')
                        i++;
                    actual.Add(campo.ToString());
                    campo.Clear();
                    if (actual.Any(s => !string.IsNullOrWhiteSpace(s)))
                        filas.Add((lineaInicioFila, actual));
                    actual = new List<string>();
                    linea++;
                    lineaInicioFila = linea;
                }
                else
                {
                    campo.Append(c);
                }
            }
        }

        actual.Add(campo.ToString());
        if (actual.Any(s => !string.IsNullOrWhiteSpace(s)))
            filas.Add((lineaInicioFila, actual));

        return filas;
    }

    private static string NormalizarClave(string raw)
    {
        var norm = raw.Trim().TrimStart('\uFEFF').ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(norm.Length);
        foreach (var ch in norm)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
        }
        return sb.ToString();
    }

    private static string ObtenerCelda(List<string> cols, Dictionary<string, int> mapa, params string[] alias)
    {
        foreach (var a in alias)
        {
            if (mapa.TryGetValue(a, out var idx) && idx < cols.Count)
                return cols[idx];
        }
        return string.Empty;
    }

    private static string NormalizarUnidad(string raw)
    {
        return raw.Trim().ToUpperInvariant() switch
        {
            "UN" or "U" or "UND" or "UNID" or "UNIDAD" or "UNIDADES" => "UN",
            "KG" or "K" or "KILO" or "KILOS" or "KILOGRAMO" or "KILOGRAMOS" => "KG",
            "LT" or "L" or "LITRO" or "LITROS" => "LT",
            _ => string.Empty
        };
    }

    private static bool TryParseDecimalFlexible(string raw, out decimal valor)
    {
        var s = raw.Trim().Replace("$", "").Replace(" ", "");
        if (string.IsNullOrEmpty(s))
        {
            valor = 0m;
            return false;
        }

        var lastDot = s.LastIndexOf('.');
        var lastComma = s.LastIndexOf(',');

        if (lastDot >= 0 && lastComma >= 0)
        {
            if (lastComma > lastDot)
                s = s.Replace(".", "").Replace(',', '.');
            else
                s = s.Replace(",", "");
        }
        else if (lastComma >= 0)
        {
            s = s.Replace(',', '.');
        }

        return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out valor);
    }

    private static bool TryParseBoolFlexible(string raw, out bool valor)
    {
        switch (raw.Trim().ToLowerInvariant())
        {
            case "1" or "true" or "si" or "sí" or "s" or "activo" or "yes" or "y":
                valor = true;
                return true;
            case "0" or "false" or "no" or "n" or "inactivo":
                valor = false;
                return true;
            default:
                valor = true;
                return false;
        }
    }
}
