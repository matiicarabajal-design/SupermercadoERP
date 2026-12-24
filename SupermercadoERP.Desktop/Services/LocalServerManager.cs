using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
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
        var cfg = TerminalConfigService.CargarOCrear();
        if (!IpcTransport.EsIpc(cfg.ApiUrl))
            return;

        if (ApiEstaRespondiendo())
            return;

        var apiExe = BuscarEjecutableApi();
        if (apiExe is null)
            return;

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SupermercadoERP");
        Directory.CreateDirectory(appData);

        var psi = new ProcessStartInfo
        {
            FileName = apiExe,
            WorkingDirectory = Path.GetDirectoryName(apiExe)!,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        psi.Environment["SUPERMERCADO_IPC"] = "local";
        psi.Environment["SUPERMERCADO_IPC_PATH"] = IpcTransport.ObtenerRutaIpc();

        // En Windows con PostgreSQL portable empaquetado junto al binario
        if (OperatingSystem.IsWindows())
        {
            IniciarPostgresPortableSiExiste(appData, psi);
        }

        _apiProcess = Process.Start(psi);

        // Polling real sobre el socket IPC hasta 15 segundos (adiós sleep fijo)
        for (int i = 0; i < 60; i++)
        {
            if (_apiProcess is { HasExited: true })
                break;

            if (ApiEstaRespondiendo())
                break;

            Thread.Sleep(250);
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

    private static string? BuscarEjecutableApi()
    {
        var baseDir = AppContext.BaseDirectory;
        var exeName = OperatingSystem.IsWindows() ? "SupermercadoERP.Api.exe" : "SupermercadoERP.Api";

        string[] candidatos =
        [
            Path.Combine(baseDir, "api", exeName),
            Path.GetFullPath(Path.Combine(baseDir, "..", "api", exeName))
        ];

        foreach (var path in candidatos)
        {
            if (File.Exists(path))
                return path;
        }

        return null;
    }

    private void IniciarPostgresPortableSiExiste(string appData, ProcessStartInfo psi)
    {
        var baseDir = AppContext.BaseDirectory;
        var pgBin = Path.Combine(baseDir, "pgsql", "bin");
        var schemaSql = Path.Combine(baseDir, "schema.sql");

        if (!Directory.Exists(pgBin))
            return;

        _pgBinDir = pgBin;
        _pgDataDir = Path.Combine(appData, "pgdata");
        var pgLog = Path.Combine(appData, "pg.log");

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

        psi.Environment["ConnectionStrings__DefaultConnection"] =
            "Host=127.0.0.1;Port=5433;Database=supermercado_erp;Username=postgres;Password=postgres";
        psi.Environment["Jwt__Key"] = ObtenerOGenerarJwtKey(appData);
        psi.Environment["Jwt__Issuer"] = "SupermercadoERP";
        psi.Environment["Jwt__Audience"] = "SupermercadoERP";
        psi.Environment["Jwt__ExpiraMinutos"] = "480";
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
            using var http = IpcTransport.CrearHttpClient(IpcTransport.LocalUri, TimeSpan.FromMilliseconds(800));
            var resp = http.GetAsync("/api/v1/health").GetAwaiter().GetResult();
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
