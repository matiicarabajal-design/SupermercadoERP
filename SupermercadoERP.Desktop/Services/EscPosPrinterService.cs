using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace SupermercadoERP.Desktop.Services;

public static class EscPosPrinterService
{
    // Comandos ESC/POS estándar
    private static readonly byte[] CmdInit = [0x1B, 0x40];
    private static readonly byte[] CmdAlignLeft = [0x1B, 0x61, 0x00];
    private static readonly byte[] CmdAlignCenter = [0x1B, 0x61, 0x01];
    private static readonly byte[] CmdBoldOn = [0x1B, 0x45, 0x01];
    private static readonly byte[] CmdBoldOff = [0x1B, 0x45, 0x00];
    private static readonly byte[] CmdCut = [0x1D, 0x56, 0x42, 0x00];
    private static readonly byte[] CmdAbrirCajon = [0x1B, 0x70, 0x00, 0x19, 0xFA];

    public static byte[] ConstruirTicketBytes(string textoTicket, bool abrirCajon)
    {
        var buf = new List<byte>();
        buf.AddRange(CmdInit);
        if (abrirCajon) buf.AddRange(CmdAbrirCajon);

        buf.AddRange(CmdAlignLeft);
        var enc = Encoding.Latin1;
        buf.AddRange(enc.GetBytes(textoTicket.Replace("\r\n", "\n")));
        buf.AddRange(enc.GetBytes("\n\n\n"));
        buf.AddRange(CmdCut);
        return buf.ToArray();
    }

    public static async Task<(bool Ok, string Mensaje)> ImprimirTicketAsync(
        TerminalConfig cfg, string textoTicket, bool abrirCajon)
    {
        var bytes = ConstruirTicketBytes(textoTicket, abrirCajon);
        return await EnviarRawAsync(cfg, bytes, textoTicket, "ticket");
    }

    public static async Task<(bool Ok, string Mensaje)> AbrirCajonAsync(TerminalConfig cfg)
    {
        var bytes = new List<byte>();
        bytes.AddRange(CmdInit);
        bytes.AddRange(CmdAbrirCajon);
        return await EnviarRawAsync(cfg, bytes.ToArray(), "[PULSO APERTURA CAJON ESC/POS]", "cajon");
    }

    private static async Task<(bool Ok, string Mensaje)> EnviarRawAsync(
        TerminalConfig cfg, byte[] payload, string previewTexto, string prefijoArchivo)
    {
        var modo = (cfg.ImpresoraModo ?? "ARCHIVO").Trim().ToUpperInvariant();
        var destino = (cfg.ImpresoraDestino ?? string.Empty).Trim();

        try
        {
            if (modo == "TCP")
            {
                if (string.IsNullOrWhiteSpace(destino))
                    return (false, "Configurá ImpresoraDestino (ej: 192.168.1.50:9100) en terminal.json.");

                var partes = destino.Split(':');
                var host = partes[0];
                var puerto = partes.Length > 1 && int.TryParse(partes[1], out var p) ? p : 9100;

                using var client = new TcpClient();
                await client.ConnectAsync(host, puerto);
                await using var stream = client.GetStream();
                await stream.WriteAsync(payload);
                await stream.FlushAsync();
                return (true, $"Enviado a impresora TCP {host}:{puerto}.");
            }

            if (modo == "DISPOSITIVO")
            {
                if (string.IsNullOrWhiteSpace(destino))
                    return (false, "Configurá ImpresoraDestino (ej: /dev/usb/lp0 o \\\\PC\\Termica) en terminal.json.");

                await File.WriteAllBytesAsync(destino, payload);
                return (true, $"Enviado a impresora {destino}.");
            }

            // Modo ARCHIVO (fallback seguro para pruebas sin impresora física)
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "SupermercadoERP", "tickets");
            Directory.CreateDirectory(dir);
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var rutaTxt = Path.Combine(dir, $"{prefijoArchivo}_{stamp}.txt");
            var rutaBin = Path.Combine(dir, $"{prefijoArchivo}_{stamp}.escpos");
            await File.WriteAllTextAsync(rutaTxt, previewTexto, Encoding.UTF8);
            await File.WriteAllBytesAsync(rutaBin, payload);
            return (true, $"Ticket guardado en {rutaTxt}");
        }
        catch (Exception ex)
        {
            return (false, $"Error impresora ({modo}): {ex.Message}");
        }
    }
}
