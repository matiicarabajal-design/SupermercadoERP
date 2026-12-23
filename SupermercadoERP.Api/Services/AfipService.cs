using System.Globalization;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Npgsql;

namespace SupermercadoERP.Api.Services;

public record ConfiguracionFiscalDto(
    string RazonSocial,
    string Cuit,
    string CondicionIva,
    int PuntoVenta,
    string? IngresosBrutos,
    DateOnly? InicioActividades,
    string? DomicilioComercial,
    string ModoAfip,
    string? CertificadoPfxPath,
    bool TienePasswordCertificado
);

public record ResultadoComprobanteFiscal(
    long ComprobanteId,
    short TipoComprobanteAfip,
    string Letra,
    int PuntoVenta,
    long NumeroComprobante,
    string Cae,
    DateOnly CaeVencimiento,
    decimal ImporteNeto,
    decimal ImporteIva,
    decimal ImporteExento,
    decimal ImporteTributos,
    decimal ImporteTotal,
    string QrUrl,
    string Modo,
    string Resultado,
    string? Observaciones
);

public class AfipService
{
    private readonly IConfiguration _config;
    private readonly IHttpClientFactory _httpFactory;

    private const string WsaaHomoUrl = "https://wsaahomo.afip.gov.ar/ws/services/LoginCms";
    private const string WsaaProdUrl = "https://wsaa.afip.gov.ar/ws/services/LoginCms";
    private const string WsfeHomoUrl = "https://wswhomo.afip.gov.ar/wsfev1/service.asmx";
    private const string WsfeProdUrl = "https://servicios1.afip.gov.ar/wsfev1/service.asmx";

    public AfipService(IConfiguration config, IHttpClientFactory httpFactory)
    {
        _config = config;
        _httpFactory = httpFactory;
    }

    private string ConnStr => _config.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Falta DefaultConnection.");

    public static (short TipoAfip, string Letra) ResolverTipoComprobante(
        string condicionEmisor, string condicionReceptor, bool esNotaCredito)
    {
        if (condicionEmisor != "RESPONSABLE_INSCRIPTO")
            return esNotaCredito ? ((short)13, "C") : ((short)11, "C");

        if (condicionReceptor == "RESPONSABLE_INSCRIPTO")
            return esNotaCredito ? ((short)3, "A") : ((short)1, "A");

        return esNotaCredito ? ((short)8, "B") : ((short)6, "B");
    }

    public static string GenerarQrUrlAfip(
        long cuitEmisor, int puntoVenta, short tipoCmp, long nroCmp,
        decimal importeTotal, short tipoDocRec, long nroDocRec, string cae, DateOnly fecha)
    {
        var payload = new
        {
            ver = 1,
            fecha = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            cuit = cuitEmisor,
            ptoVta = puntoVenta,
            tipoCmp,
            nroCmp,
            importe = Math.Round(importeTotal, 2, MidpointRounding.AwayFromZero),
            moneda = "PES",
            ctz = 1,
            tipoDocRec,
            nroDocRec,
            tipoCodAut = "E",
            codAut = long.TryParse(cae, out var c) ? c : 0L
        };
        var json = JsonSerializer.Serialize(payload);
        var b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        return $"https://www.afip.gob.ar/fe/qr/?p={b64}";
    }

    public async Task<ResultadoComprobanteFiscal> EmitirFacturaVentaAsync(long ventaId, CancellationToken ct = default)
    {
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync(ct);

        // 1. Verificar si ya fue facturada
        await using (var chk = new NpgsqlCommand(@"
            SELECT id, tipo_comprobante_afip, letra, punto_venta, numero_comprobante, cae, cae_vencimiento,
                   importe_neto, importe_iva, importe_exento, importe_tributos, importe_total, qr_url, modo, resultado, observaciones
            FROM public.comprobantes_fiscales
            WHERE venta_id = @vid AND devolucion_id IS NULL AND resultado = 'APROBADO'
            ORDER BY id DESC LIMIT 1;", conn))
        {
            chk.Parameters.AddWithValue("vid", ventaId);
            await using var r = await chk.ExecuteReaderAsync(ct);
            if (await r.ReadAsync(ct))
            {
                return new ResultadoComprobanteFiscal(
                    r.GetInt64(0), r.GetInt16(1), r.GetString(2), r.GetInt32(3), r.GetInt64(4),
                    r.GetString(5), DateOnly.FromDateTime(r.GetDateTime(6)),
                    r.GetDecimal(7), r.GetDecimal(8), r.GetDecimal(9), r.GetDecimal(10), r.GetDecimal(11),
                    r.IsDBNull(12) ? "" : r.GetString(12), r.GetString(13), r.GetString(14),
                    r.IsDBNull(15) ? null : r.GetString(15));
            }
        }

        // 2. Leer configuración fiscal
        string cuitStr, condEmisor, modoAfip;
        int puntoVenta;
        string? pfxPath, pfxPass, wsaaToken, wsaaSign;
        DateTime? wsaaExp;

        await using (var cmd = new NpgsqlCommand(@"
            SELECT cuit, condicion_iva, punto_venta, modo_afip, certificado_pfx_path, certificado_password,
                   wsaa_token, wsaa_sign, wsaa_expira_en
            FROM public.configuracion_fiscal WHERE id = 1;", conn))
        await using (var r = await cmd.ExecuteReaderAsync(ct))
        {
            if (!await r.ReadAsync(ct)) throw new InvalidOperationException("No existe configuración fiscal.");
            cuitStr = new string(r.GetString(0).Where(char.IsDigit).ToArray());
            condEmisor = r.GetString(1);
            puntoVenta = r.GetInt32(2);
            modoAfip = r.GetString(3);
            pfxPath = r.IsDBNull(4) ? null : r.GetString(4);
            pfxPass = r.IsDBNull(5) ? null : r.GetString(5);
            wsaaToken = r.IsDBNull(6) ? null : r.GetString(6);
            wsaaSign = r.IsDBNull(7) ? null : r.GetString(7);
            wsaaExp = r.IsDBNull(8) ? null : r.GetDateTime(8);
        }

        if (!long.TryParse(cuitStr, out var cuitEmisor))
            throw new InvalidOperationException("CUIT del emisor inválido en configuración fiscal.");

        // 3. Leer venta y cliente receptor
        decimal totalVenta;
        string condReceptor = "CONSUMIDOR_FINAL";
        short docTipo = 99;
        long docNro = 0;

        await using (var cmd = new NpgsqlCommand(@"
            SELECT v.total, COALESCE(c.condicion_iva, 'CONSUMIDOR_FINAL'),
                   COALESCE(c.tipo_documento_afip, 99), COALESCE(c.dni_cuit, '')
            FROM public.ventas v
            LEFT JOIN public.clientes c ON c.id = v.cliente_id
            WHERE v.id = @vid;", conn))
        {
            cmd.Parameters.AddWithValue("vid", ventaId);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            if (!await r.ReadAsync(ct)) throw new KeyNotFoundException($"Venta #{ventaId} no encontrada.");
            totalVenta = r.GetDecimal(0);
            condReceptor = r.GetString(1);
            docTipo = r.GetInt16(2);
            var docDigits = new string(r.GetString(3).Where(char.IsDigit).ToArray());
            if (long.TryParse(docDigits, out var parsedDoc) && parsedDoc > 0)
            {
                docNro = parsedDoc;
                if (docTipo == 99) docTipo = docDigits.Length == 11 ? (short)80 : (short)96;
            }
            else
            {
                docTipo = 99;
                docNro = 0;
            }
        }

        // 4. Desglose de IVA por alícuota desde venta_items + productos
        decimal impNeto = 0m, impIva = 0m, impExento = 0m, impTributos = 0m;
        var alicuotas = new Dictionary<int, (decimal BaseImp, decimal Importe)>();

        await using (var cmd = new NpgsqlCommand(@"
            SELECT vi.subtotal, COALESCE(p.iva_porcentaje, 21.00), COALESCE(p.impuesto_interno_porcentaje, 0.00)
            FROM public.venta_items vi
            JOIN public.productos p ON p.id = vi.producto_id
            WHERE vi.venta_id = @vid;", conn))
        {
            cmd.Parameters.AddWithValue("vid", ventaId);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                var sub = r.GetDecimal(0);
                var ivaPct = r.GetDecimal(1);
                var impIntPct = r.GetDecimal(2);

                if (condEmisor != "RESPONSABLE_INSCRIPTO" || ivaPct <= 0m)
                {
                    impExento += sub;
                    continue;
                }

                var factor = 1m + (ivaPct / 100m) + (impIntPct / 100m);
                var baseItem = Math.Round(sub / factor, 2, MidpointRounding.AwayFromZero);
                var ivaItem = Math.Round(baseItem * (ivaPct / 100m), 2, MidpointRounding.AwayFromZero);
                var tribItem = Math.Round(sub - baseItem - ivaItem, 2, MidpointRounding.AwayFromZero);

                impNeto += baseItem;
                impIva += ivaItem;
                impTributos += tribItem;

                int idAfip = ivaPct switch
                {
                    21m => 5,
                    10.5m => 4,
                    27m => 6,
                    5m => 8,
                    2.5m => 9,
                    _ => 5
                };
                if (!alicuotas.TryGetValue(idAfip, out var cur)) cur = (0m, 0m);
                alicuotas[idAfip] = (cur.BaseImp + baseItem, cur.Importe + ivaItem);
            }
        }

        // Ajuste de redondeo para que Neto + IVA + Exento + Tributos == Total exacto
        var suma = impNeto + impIva + impExento + impTributos;
        var diff = Math.Round(totalVenta - suma, 2, MidpointRounding.AwayFromZero);
        if (diff != 0m)
        {
            if (condEmisor == "RESPONSABLE_INSCRIPTO" && impNeto > 0) impNeto += diff;
            else impExento += diff;
        }

        var (tipoCmp, letra) = ResolverTipoComprobante(condEmisor, condReceptor, esNotaCredito: false);
        var fechaHoy = DateOnly.FromDateTime(DateTime.Today);

        long nroComprobante;
        string cae;
        DateOnly caeVto;
        string? obs = null;

        if (modoAfip == "SIMULADO")
        {
            await using var cmdNro = new NpgsqlCommand(@"
                SELECT COALESCE(MAX(numero_comprobante), 0) + 1
                FROM public.comprobantes_fiscales
                WHERE modo = 'SIMULADO' AND punto_venta = @pv AND tipo_comprobante_afip = @tc;", conn);
            cmdNro.Parameters.AddWithValue("pv", puntoVenta);
            cmdNro.Parameters.AddWithValue("tc", tipoCmp);
            nroComprobante = Convert.ToInt64(await cmdNro.ExecuteScalarAsync(ct));
            cae = $"74{DateTime.UtcNow:yyMMddHHmmss}";
            caeVto = fechaHoy.AddDays(10);
            obs = "Comprobante emitido en modo SIMULADO (sin validez fiscal ante ARCA).";
        }
        else
        {
            var esProd = modoAfip == "PRODUCCION";
            if (string.IsNullOrWhiteSpace(wsaaToken) || string.IsNullOrWhiteSpace(wsaaSign) ||
                !wsaaExp.HasValue || wsaaExp.Value <= DateTime.UtcNow.AddMinutes(5))
            {
                if (string.IsNullOrWhiteSpace(pfxPath) || !File.Exists(pfxPath))
                    throw new InvalidOperationException("No se encontró el certificado .pfx configurado para ARCA/AFIP.");

                var (tk, sg, exp) = await ObtenerTicketAccesoWsaaAsync(pfxPath, pfxPass ?? "", esProd, ct);
                wsaaToken = tk;
                wsaaSign = sg;
                await using var upd = new NpgsqlCommand(@"
                    UPDATE public.configuracion_fiscal
                    SET wsaa_token = @tk, wsaa_sign = @sg, wsaa_expira_en = @exp, actualizado_en = NOW()
                    WHERE id = 1;", conn);
                upd.Parameters.AddWithValue("tk", tk);
                upd.Parameters.AddWithValue("sg", sg);
                upd.Parameters.AddWithValue("exp", exp);
                await upd.ExecuteNonQueryAsync(ct);
            }

            var ultimo = await ConsultarUltimoAutorizadoAsync(wsaaToken!, wsaaSign!, cuitEmisor, puntoVenta, tipoCmp, esProd, ct);
            nroComprobante = ultimo + 1;
            (cae, caeVto, obs) = await SolicitarCaeWsfeAsync(
                wsaaToken!, wsaaSign!, cuitEmisor, puntoVenta, tipoCmp, nroComprobante,
                docTipo, docNro, fechaHoy, totalVenta, impNeto, impIva, impExento, impTributos,
                alicuotas, esProd, ct);
        }

        var qrUrl = GenerarQrUrlAfip(cuitEmisor, puntoVenta, tipoCmp, nroComprobante, totalVenta, docTipo, docNro, cae, fechaHoy);

        await using var ins = new NpgsqlCommand(@"
            INSERT INTO public.comprobantes_fiscales (
                venta_id, tipo_comprobante_afip, letra, punto_venta, numero_comprobante,
                cae, cae_vencimiento, fecha_emision, doc_tipo_receptor, doc_nro_receptor,
                condicion_iva_receptor, importe_neto, importe_iva, importe_exento,
                importe_tributos, importe_total, qr_url, modo, resultado, observaciones
            ) VALUES (
                @vid, @tc, @letra, @pv, @nro,
                @cae, @vto, @fecha, @dtipo, @dnro,
                @condRec, @neto, @iva, @exento,
                @trib, @total, @qr, @modo, 'APROBADO', @obs
            ) RETURNING id;", conn);

        ins.Parameters.AddWithValue("vid", ventaId);
        ins.Parameters.AddWithValue("tc", tipoCmp);
        ins.Parameters.AddWithValue("letra", letra);
        ins.Parameters.AddWithValue("pv", puntoVenta);
        ins.Parameters.AddWithValue("nro", nroComprobante);
        ins.Parameters.AddWithValue("cae", cae);
        ins.Parameters.AddWithValue("vto", caeVto.ToDateTime(TimeOnly.MinValue));
        ins.Parameters.AddWithValue("fecha", fechaHoy.ToDateTime(TimeOnly.MinValue));
        ins.Parameters.AddWithValue("dtipo", docTipo);
        ins.Parameters.AddWithValue("dnro", docNro);
        ins.Parameters.AddWithValue("condRec", condReceptor);
        ins.Parameters.AddWithValue("neto", impNeto);
        ins.Parameters.AddWithValue("iva", impIva);
        ins.Parameters.AddWithValue("exento", impExento);
        ins.Parameters.AddWithValue("trib", impTributos);
        ins.Parameters.AddWithValue("total", totalVenta);
        ins.Parameters.AddWithValue("qr", qrUrl);
        ins.Parameters.AddWithValue("modo", modoAfip);
        ins.Parameters.AddWithValue("obs", (object?)obs ?? DBNull.Value);

        var compId = Convert.ToInt64(await ins.ExecuteScalarAsync(ct));

        await using var updVenta = new NpgsqlCommand(
            "UPDATE public.ventas SET estado_fiscal = 'FACTURADA' WHERE id = @vid;", conn);
        updVenta.Parameters.AddWithValue("vid", ventaId);
        await updVenta.ExecuteNonQueryAsync(ct);

        return new ResultadoComprobanteFiscal(
            compId, tipoCmp, letra, puntoVenta, nroComprobante, cae, caeVto,
            impNeto, impIva, impExento, impTributos, totalVenta, qrUrl, modoAfip, "APROBADO", obs);
    }

    private async Task<(string Token, string Sign, DateTime Expiration)> ObtenerTicketAccesoWsaaAsync(
        string pfxPath, string pfxPassword, bool produccion, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var tra = $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<loginTicketRequest version=""1.0"">
  <header>
    <uniqueId>{now.ToUnixTimeSeconds()}</uniqueId>
    <generationTime>{now.AddMinutes(-5):yyyy-MM-ddTHH:mm:ssZ}</generationTime>
    <expirationTime>{now.AddHours(10):yyyy-MM-ddTHH:mm:ssZ}</expirationTime>
  </header>
  <service>wsfe</service>
</loginTicketRequest>";

        var cert = X509CertificateLoader.LoadPkcs12FromFile(pfxPath, pfxPassword);
        var contentInfo = new ContentInfo(Encoding.UTF8.GetBytes(tra));
        var signedCms = new SignedCms(contentInfo, detached: false);
        signedCms.ComputeSignature(new CmsSigner(cert));
        var cmsBase64 = Convert.ToBase64String(signedCms.Encode());

        var soap = $@"<?xml version=""1.0"" encoding=""utf-8""?>
<soapenv:Envelope xmlns:soapenv=""http://schemas.xmlsoap.org/soap/envelope/"" xmlns:wsaa=""http://wsaa.view.sua.dvadac.desein.afip.gov"">
  <soapenv:Header/>
  <soapenv:Body>
    <wsaa:loginCms><wsaa:in0>{cmsBase64}</wsaa:in0></wsaa:loginCms>
  </soapenv:Body>
</soapenv:Envelope>";

        var client = _httpFactory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Post, produccion ? WsaaProdUrl : WsaaHomoUrl)
        {
            Content = new StringContent(soap, Encoding.UTF8, "text/xml")
        };
        req.Headers.Add("SOAPAction", "");
        using var resp = await client.SendAsync(req, ct);
        var xml = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"Error WSAA ({(int)resp.StatusCode}): {xml}");

        var doc = XDocument.Parse(xml);
        var innerXml = doc.Descendants().First(e => e.Name.LocalName == "loginCmsReturn").Value;
        var ta = XDocument.Parse(innerXml);
        var token = ta.Descendants("token").First().Value;
        var sign = ta.Descendants("sign").First().Value;
        var exp = DateTime.Parse(ta.Descendants("expirationTime").First().Value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
        return (token, sign, exp);
    }

    private async Task<long> ConsultarUltimoAutorizadoAsync(
        string token, string sign, long cuit, int ptoVta, short cbteTipo, bool produccion, CancellationToken ct)
    {
        var soap = $@"<?xml version=""1.0"" encoding=""utf-8""?>
<soap:Envelope xmlns:soap=""http://schemas.xmlsoap.org/soap/envelope/"">
  <soap:Body>
    <FECompUltimoAutorizado xmlns=""http://ar.gov.afip.dif.FEV1/"">
      <Auth><Token>{token}</Token><Sign>{sign}</Sign><Cuit>{cuit}</Cuit></Auth>
      <PtoVta>{ptoVta}</PtoVta>
      <CbteTipo>{cbteTipo}</CbteTipo>
    </FECompUltimoAutorizado>
  </soap:Body>
</soap:Envelope>";

        var client = _httpFactory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Post, produccion ? WsfeProdUrl : WsfeHomoUrl)
        {
            Content = new StringContent(soap, Encoding.UTF8, "text/xml")
        };
        req.Headers.Add("SOAPAction", "http://ar.gov.afip.dif.FEV1/FECompUltimoAutorizado");
        using var resp = await client.SendAsync(req, ct);
        var xml = await resp.Content.ReadAsStringAsync(ct);
        var doc = XDocument.Parse(xml);
        var nro = doc.Descendants().First(e => e.Name.LocalName == "CbteNro").Value;
        return long.Parse(nro, CultureInfo.InvariantCulture);
    }

    private async Task<(string Cae, DateOnly Vto, string? Obs)> SolicitarCaeWsfeAsync(
        string token, string sign, long cuit, int ptoVta, short cbteTipo, long cbteNro,
        short docTipo, long docNro, DateOnly fecha, decimal impTotal, decimal impNeto,
        decimal impIva, decimal impExento, decimal impTrib,
        Dictionary<int, (decimal BaseImp, decimal Importe)> alicuotas, bool produccion, CancellationToken ct)
    {
        var inv = CultureInfo.InvariantCulture;
        var ivaXml = new StringBuilder();
        if (alicuotas.Count > 0 && cbteTipo != 11 && cbteTipo != 13)
        {
            ivaXml.Append("<Iva>");
            foreach (var kv in alicuotas)
            {
                ivaXml.Append($@"<AlicIva><Id>{kv.Key}</Id><BaseImp>{kv.Value.BaseImp.ToString("0.00", inv)}</BaseImp><Importe>{kv.Value.Importe.ToString("0.00", inv)}</Importe></AlicIva>");
            }
            ivaXml.Append("</Iva>");
        }

        var soap = $@"<?xml version=""1.0"" encoding=""utf-8""?>
<soap:Envelope xmlns:soap=""http://schemas.xmlsoap.org/soap/envelope/"">
  <soap:Body>
    <FECAESolicitar xmlns=""http://ar.gov.afip.dif.FEV1/"">
      <Auth><Token>{token}</Token><Sign>{sign}</Sign><Cuit>{cuit}</Cuit></Auth>
      <FeCAEReq>
        <FeCabReq><CantReg>1</CantReg><PtoVta>{ptoVta}</PtoVta><CbteTipo>{cbteTipo}</CbteTipo></FeCabReq>
        <FeDetReq>
          <FECAEDetRequest>
            <Concepto>1</Concepto>
            <DocTipo>{docTipo}</DocTipo>
            <DocNro>{docNro}</DocNro>
            <CbteDesde>{cbteNro}</CbteDesde>
            <CbteHasta>{cbteNro}</CbteHasta>
            <CbteFch>{fecha:yyyyMMdd}</CbteFch>
            <ImpTotal>{impTotal.ToString("0.00", inv)}</ImpTotal>
            <ImpTotConc>0.00</ImpTotConc>
            <ImpNeto>{impNeto.ToString("0.00", inv)}</ImpNeto>
            <ImpOpEx>{impExento.ToString("0.00", inv)}</ImpOpEx>
            <ImpTrib>{impTrib.ToString("0.00", inv)}</ImpTrib>
            <ImpIVA>{impIva.ToString("0.00", inv)}</ImpIVA>
            <MonId>PES</MonId>
            <MonCotiz>1</MonCotiz>
            {ivaXml}
          </FECAEDetRequest>
        </FeDetReq>
      </FeCAEReq>
    </FECAESolicitar>
  </soap:Body>
</soap:Envelope>";

        var client = _httpFactory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Post, produccion ? WsfeProdUrl : WsfeHomoUrl)
        {
            Content = new StringContent(soap, Encoding.UTF8, "text/xml")
        };
        req.Headers.Add("SOAPAction", "http://ar.gov.afip.dif.FEV1/FECAESolicitar");
        using var resp = await client.SendAsync(req, ct);
        var xml = await resp.Content.ReadAsStringAsync(ct);
        var doc = XDocument.Parse(xml);

        var resultado = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Resultado")?.Value;
        var cae = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "CAE")?.Value ?? "";
        var vtoStr = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "CAEFchVto")?.Value ?? "";
        var msgs = string.Join(" | ", doc.Descendants().Where(e => e.Name.LocalName == "Msg").Select(e => e.Value));

        if (resultado != "A" || string.IsNullOrWhiteSpace(cae))
            throw new InvalidOperationException($"ARCA/AFIP rechazó el comprobante: {msgs}");

        var vto = DateOnly.ParseExact(vtoStr, "yyyyMMdd", inv);
        return (cae, vto, string.IsNullOrWhiteSpace(msgs) ? null : msgs);
    }
}
