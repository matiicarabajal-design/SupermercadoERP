using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;

namespace SupermercadoERP.Desktop.Services;

public sealed class LocalServerManager
{
    public static LocalServerManager Instance { get; } = new();

    private Process? _apiProcess;
    private string? _pgBinDir;
    private string? _pgDataDir;
    private bool _startedPg;

    private LocalServerManager() { }

    public void EnsureStarted()
    {
        if (!OperatingSystem.IsWindows())
            return;

        if (!UsaApiLocal())
            return;

        var baseDir = AppContext.BaseDirectory;
        var pgBin = Path.Combine(baseDir, "pgsql", "bin");
        var apiExe = Path.Combine(baseDir, "api", "SupermercadoERP.Api.exe");
        var schemaSql = Path.Combine(baseDir, "schema.sql");

        if (!Directory.Exists(pgBin) || !File.Exists(apiExe))
            return;

        _pgBinDir = pgBin;

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SupermercadoERP");
        Directory.CreateDirectory(appData);

        _pgDataDir = Path.Combine(appData, "pgdata");
        var pgLog = Path.Combine(appData, "pg.log");

        // 1. Inicializar y levantar PostgreSQL portable en puerto 5433
        var esPrimeraVez = !File.Exists(Path.Combine(_pgDataDir, "PG_VERSION"));
        if (esPrimeraVez)
        {
            RunProcess(Path.Combine(pgBin, "initdb.exe"),
                $"-D \"{_pgDataDir}\" -U postgres -A trust -E UTF8 --locale=C");
        }

        if (!PostgresEstaCorriendo(pgBin, _pgDataDir))
        {
            RunProcess(Path.Combine(pgBin, "pg_ctl.exe"),
                $"-D \"{_pgDataDir}\" -l \"{pgLog}\" -o \"-p 5433\" start");
            _startedPg = true;
        }

        if (esPrimeraVez)
        {
            RunProcess(Path.Combine(pgBin, "createdb.exe"),
                "-h 127.0.0.1 -p 5433 -U postgres supermercado_erp");

            if (File.Exists(schemaSql))
            {
                RunProcess(Path.Combine(pgBin, "psql.exe"),
                    $"-h 127.0.0.1 -p 5433 -U postgres -d supermercado_erp -f \"{schemaSql}\"");
            }
        }

        // 2. Levantar API local apuntando al PostgreSQL portable
        if (!ApiEstaRespondiendo())
        {
            var jwtKey = ObtenerOGenerarJwtKey(appData);
            var psi = new ProcessStartInfo
            {
                FileName = apiExe,
                WorkingDirectory = Path.GetDirectoryName(apiExe)!,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            psi.Environment["ASPNETCORE_URLS"] = "http://localhost:5254";
            psi.Environment["ConnectionStrings__DefaultConnection"] =
                "Host=127.0.0.1;Port=5433;Database=supermercado_erp;Username=postgres;Password=postgres";
            psi.Environment["Jwt__Key"] = jwtKey;
            psi.Environment["Jwt__Issuer"] = "SupermercadoERP";
            psi.Environment["Jwt__Audience"] = "SupermercadoERP";
            psi.Environment["Jwt__ExpiraMinutos"] = "480";

            _apiProcess = Process.Start(psi);

            // Esperar hasta 15 segundos a que Kestrel responda
            for (int i = 0; i < 30; i++)
            {
                if (ApiEstaRespondiendo()) break;
                Thread.Sleep(500);
            }
        }
    }

    public void Stop()
    {
        try
        {
            if (_apiProcess is { HasExited: false })
            {
                _apiProcess.Kill(entireProcessTree: true);
                _apiProcess.Dispose();
                _apiProcess = null;
            }
        }
        catch { }

        try
        {
            if (_startedPg && _pgBinDir is not null && _pgDataDir is not null)
            {
                RunProcess(Path.Combine(_pgBinDir, "pg_ctl.exe"),
                    $"-D \"{_pgDataDir}\" -m fast stop");
                _startedPg = false;
            }
        }
        catch { }
    }

    private static bool UsaApiLocal()
    {
        try
        {
            var cfgPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "SupermercadoERP", "terminal.json");

            if (!File.Exists(cfgPath)) return true;

            using var doc = JsonDocument.Parse(File.ReadAllText(cfgPath));
            if (doc.RootElement.TryGetProperty("ApiUrl", out var prop))
            {
                var url = prop.GetString() ?? "";
                return url.Contains("localhost", StringComparison.OrdinalIgnoreCase)
                    || url.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase);
            }
        }
        catch { }
        return true;
    }

    private static string ObtenerOGenerarJwtKey(string appData)
    {
        var keyFile = Path.Combine(appData, "jwt.key");
        if (File.Exists(keyFile))
        {
            var existing = File.ReadAllText(keyFile).Trim();
            if (existing.Length >= 32) return existing;
        }

        var generated = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        File.WriteAllText(keyFile, generated);
        return generated;
    }

    private static bool PostgresEstaCorriendo(string pgBin, string pgData)
    {
        return RunProcess(Path.Combine(pgBin, "pg_ctl.exe"), $"-D \"{pgData}\" status") == 0;
    }

    private static bool ApiEstaRespondiendo()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(800) };
            var resp = http.GetAsync("http://localhost:5254/api/v1/auth/requiere-setup").GetAwaiter().GetResult();
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static int RunProcess(string fileName, string arguments)
    {
        using var proc = Process.Start(new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true
        });
        proc?.WaitForExit(15000);
        return proc?.ExitCode ?? -1;
    }
}
