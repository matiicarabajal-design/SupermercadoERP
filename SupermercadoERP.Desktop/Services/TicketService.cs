using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;

namespace SupermercadoERP.Desktop.Services;

public static class TicketService
{
    public static string GenerarYAbrirTicket(VentaDetalleDto venta, string nombreComercio = "SUPERMERCADO ERP")
    {
        var carpeta = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SupermercadoERP",
            "tickets");
        Directory.CreateDirectory(carpeta);

        var archivo = Path.Combine(carpeta, $"ticket_{venta.Id}.html");
        var html = ConstruirHtml(venta, nombreComercio);
        File.WriteAllText(archivo, html, Encoding.UTF8);

        Process.Start(new ProcessStartInfo
        {
            FileName = "xdg-open",
            Arguments = archivo,
            UseShellExecute = false
        });

        return archivo;
    }

    private static string ConstruirHtml(VentaDetalleDto venta, string nombreComercio)
    {
        var cultura = new CultureInfo("es-AR");
        var sb = new StringBuilder();

        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"es\">");
        sb.AppendLine("<head>");
        sb.AppendLine("<meta charset=\"utf-8\" />");
        sb.AppendLine($"<title>Ticket #{venta.Id}</title>");
        sb.AppendLine("<style>");
        sb.AppendLine("@page { size: 80mm auto; margin: 4mm; }");
        sb.AppendLine("body { font-family: 'Courier New', monospace; width: 72mm; margin: 0 auto; font-size: 12px; color: #000; }");
        sb.AppendLine(".center { text-align: center; }");
        sb.AppendLine(".right { text-align: right; }");
        sb.AppendLine(".bold { font-weight: bold; }");
        sb.AppendLine(".line { border-top: 1px dashed #000; margin: 6px 0; }");
        sb.AppendLine("table { width: 100%; border-collapse: collapse; }");
        sb.AppendLine("td { padding: 2px 0; vertical-align: top; }");
        sb.AppendLine(".anulada { border: 1px solid #000; padding: 3px; margin: 6px 0; text-align: center; font-weight: bold; }");
        sb.AppendLine("@media print { .no-print { display: none; } }");
        sb.AppendLine("</style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");

        sb.AppendLine($"<div class=\"center bold\">{WebUtility.HtmlEncode(nombreComercio)}</div>");
        sb.AppendLine($"<div class=\"center\">Comprobante interno #{venta.Id}</div>");
        sb.AppendLine($"<div class=\"center\">{venta.CreadoEn.ToLocalTime():dd/MM/yyyy HH:mm:ss}</div>");
        sb.AppendLine($"<div class=\"center\">Caja #{venta.CajaId} | Usuario #{venta.UsuarioId}</div>");

        if (string.Equals(venta.Estado, "ANULADA", StringComparison.OrdinalIgnoreCase))
        {
            sb.AppendLine("<div class=\"anulada\">*** VENTA ANULADA ***</div>");
        }

        sb.AppendLine("<div class=\"line\"></div>");
        sb.AppendLine("<table>");
        foreach (var item in venta.Items)
        {
            var desc = WebUtility.HtmlEncode(item.Descripcion);
            sb.AppendLine("<tr>");
            sb.AppendLine($"<td colspan=\"2\">{desc}</td>");
            sb.AppendLine("</tr>");
            sb.AppendLine("<tr>");
            sb.AppendLine($"<td>{item.Cantidad:0.###} x {item.PrecioUnitario.ToString("C2", cultura)}</td>");
            sb.AppendLine($"<td class=\"right\">{item.Subtotal.ToString("C2", cultura)}</td>");
            sb.AppendLine("</tr>");
        }
        sb.AppendLine("</table>");

        sb.AppendLine("<div class=\"line\"></div>");
        sb.AppendLine("<table>");
        sb.AppendLine($"<tr><td>Subtotal</td><td class=\"right\">{venta.Subtotal.ToString("C2", cultura)}</td></tr>");
        if (venta.Descuento > 0)
        {
            sb.AppendLine($"<tr><td>Descuento</td><td class=\"right\">-{venta.Descuento.ToString("C2", cultura)}</td></tr>");
        }
        sb.AppendLine($"<tr class=\"bold\"><td>TOTAL</td><td class=\"right\">{venta.Total.ToString("C2", cultura)}</td></tr>");
        sb.AppendLine("</table>");

        sb.AppendLine("<div class=\"line\"></div>");
        sb.AppendLine("<div class=\"bold\">Pagos:</div>");
        sb.AppendLine("<table>");
        foreach (var pago in venta.Pagos)
        {
            var medio = WebUtility.HtmlEncode(pago.MedioPagoNombre);
            sb.AppendLine($"<tr><td>{medio}</td><td class=\"right\">{pago.Monto.ToString("C2", cultura)}</td></tr>");
        }
        sb.AppendLine("</table>");

        sb.AppendLine("<div class=\"line\"></div>");
        sb.AppendLine("<div class=\"center\">Gracias por su compra</div>");
        sb.AppendLine("<div class=\"center no-print\" style=\"margin-top:12px;\">");
        sb.AppendLine("<button onclick=\"window.print()\">Imprimir</button>");
        sb.AppendLine("</div>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");

        return sb.ToString();
    }
}
