using System;
using System.IO;
using System.IO.Pipes;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;

namespace SupermercadoERP.Desktop.Services;

public static class IpcTransport
{
    public const string LocalUri = "ipc://local";

    public static bool EsIpc(string? url) =>
        string.IsNullOrWhiteSpace(url)
        || url.Equals(LocalUri, StringComparison.OrdinalIgnoreCase)
        || url.Equals("local", StringComparison.OrdinalIgnoreCase);

    public static string ObtenerRutaIpc()
    {
        if (OperatingSystem.IsWindows())
            return "supermercado-erp-local";

        var runtimeDir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        return !string.IsNullOrWhiteSpace(runtimeDir) && Directory.Exists(runtimeDir)
            ? Path.Combine(runtimeDir, "supermercado-erp.sock")
            : Path.Combine(Path.GetTempPath(), $"supermercado-erp-{Environment.UserName}.sock");
    }

    public static HttpClient CrearHttpClient(string? apiUrl, TimeSpan? timeout = null)
    {
        if (!EsIpc(apiUrl))
        {
            var http = new HttpClient { BaseAddress = new Uri(apiUrl!) };
            if (timeout.HasValue) http.Timeout = timeout.Value;
            return http;
        }

        var ipcPath = ObtenerRutaIpc();
        var handler = new SocketsHttpHandler
        {
            ConnectCallback = async (_, ct) =>
            {
                if (OperatingSystem.IsWindows())
                {
                    var pipe = new NamedPipeClientStream(
                        ".",
                        ipcPath,
                        PipeDirection.InOut,
                        PipeOptions.Asynchronous);
                    await pipe.ConnectAsync(ct);
                    return pipe;
                }
                else
                {
                    var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                    try
                    {
                        await socket.ConnectAsync(new UnixDomainSocketEndPoint(ipcPath), ct);
                        return new NetworkStream(socket, ownsSocket: true);
                    }
                    catch
                    {
                        socket.Dispose();
                        throw;
                    }
                }
            }
        };

        var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost")
        };

        if (timeout.HasValue) client.Timeout = timeout.Value;
        return client;
    }
}
