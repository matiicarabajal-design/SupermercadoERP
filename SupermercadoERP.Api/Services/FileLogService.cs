using System.Text;

namespace SupermercadoERP.Api.Services;

public static class FileLogService
{
    private static readonly object LockObj = new();

    public static string CarpetaLogs
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SupermercadoERP", "logs");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static void Escribir(string nivel, string requestId, string mensaje)
    {
        var ruta = Path.Combine(CarpetaLogs, $"api-{DateTime.Now:yyyyMMdd}.log");
        var linea = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{nivel}] [req:{requestId}] {mensaje}{Environment.NewLine}";
        lock (LockObj)
        {
            File.AppendAllText(ruta, linea, Encoding.UTF8);
        }
    }

    public static List<string> LeerUltimasLineas(int cantidad = 50)
    {
        var ruta = Path.Combine(CarpetaLogs, $"api-{DateTime.Now:yyyyMMdd}.log");
        if (!File.Exists(ruta)) return new();
        lock (LockObj)
        {
            return File.ReadLines(ruta).TakeLast(Math.Clamp(cantidad, 1, 300)).ToList();
        }
    }
}
