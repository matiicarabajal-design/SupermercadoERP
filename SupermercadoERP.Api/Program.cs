using System.IO;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using SupermercadoERP.Application.Auth;
using SupermercadoERP.Application.Cajas;
using SupermercadoERP.Application.Categorias;
using SupermercadoERP.Application.Clientes;
using SupermercadoERP.Application.Compras;
using SupermercadoERP.Application.Productos;
using SupermercadoERP.Application.Proveedores;
using SupermercadoERP.Application.Reportes;
using SupermercadoERP.Application.Stock;
using SupermercadoERP.Application.Ventas;
using SupermercadoERP.Infrastructure.Repositories;

var builder = WebApplication.CreateBuilder(args);

// 1. Configuración persistente por usuario (~/.config/SupermercadoERP/server.json o %APPDATA%\SupermercadoERP\server.json)
var userConfigDir = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
    "SupermercadoERP");
var userServerConfig = Path.Combine(userConfigDir, "server.json");
builder.Configuration.AddJsonFile(userServerConfig, optional: true, reloadOnChange: false);

// 2. Transporte IPC (Unix Domain Socket en Linux / Named Pipe en Windows) cuando SUPERMERCADO_IPC=local
var ipcMode = Environment.GetEnvironmentVariable("SUPERMERCADO_IPC");
var useIpc = string.Equals(ipcMode, "local", StringComparison.OrdinalIgnoreCase);
string? unixSocketPath = null;

if (useIpc)
{
    builder.WebHost.ConfigureKestrel(options =>
    {
        if (OperatingSystem.IsWindows())
        {
            var pipeName = Environment.GetEnvironmentVariable("SUPERMERCADO_IPC_PATH")
                           ?? "supermercado-erp-local";
            options.ListenNamedPipe(pipeName);
        }
        else
        {
            var runtimeDir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            var defaultSock = !string.IsNullOrWhiteSpace(runtimeDir) && Directory.Exists(runtimeDir)
                ? Path.Combine(runtimeDir, "supermercado-erp.sock")
                : Path.Combine(Path.GetTempPath(), $"supermercado-erp-{Environment.UserName}.sock");

            unixSocketPath = Environment.GetEnvironmentVariable("SUPERMERCADO_IPC_PATH") ?? defaultSock;

            if (File.Exists(unixSocketPath))
                File.Delete(unixSocketPath);

            options.ListenUnixSocket(unixSocketPath);
        }
    });
}

builder.Services.AddControllers();
builder.Services.AddHttpClient();
builder.Services.AddScoped<SupermercadoERP.Api.Services.AfipService>();
builder.Services.AddScoped<SupermercadoERP.Api.Services.AuditoriaService>();
builder.Services.AddSingleton<SupermercadoERP.Api.Services.BackupService>();
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                       ?? throw new InvalidOperationException($"No se encontró DefaultConnection. Revisá {userServerConfig} o appsettings.json.");

builder.Services.AddScoped<IProductoRepository>(_ => new ProductoRepository(connectionString));
builder.Services.AddScoped<ICategoriaRepository>(_ => new CategoriaRepository(connectionString));
builder.Services.AddScoped<IStockRepository>(_ => new StockRepository(connectionString));
builder.Services.AddScoped<IVentaRepository>(_ => new VentaRepository(connectionString));
builder.Services.AddScoped<IReporteRepository>(_ => new ReporteRepository(connectionString));
builder.Services.AddScoped<IProveedorRepository>(_ => new ProveedorRepository(connectionString));
builder.Services.AddScoped<ICompraRepository>(_ => new CompraRepository(connectionString));
builder.Services.AddScoped<ICajaRepository>(_ => new CajaRepository(connectionString));
builder.Services.AddScoped<IClienteRepository>(_ => new ClienteRepository(connectionString));
builder.Services.AddScoped<IAuthRepository>(_ => new AuthRepository(connectionString));

var jwtKey = builder.Configuration["Jwt:Key"]
             ?? throw new InvalidOperationException("No se encontró Jwt:Key en la configuración.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (!useIpc)
{
    app.UseHttpsRedirection();
}

app.Use(async (ctx, next) =>
{
    var reqId = ctx.Request.Headers["X-Request-Id"].FirstOrDefault() ?? Guid.NewGuid().ToString("N")[..12];
    ctx.Response.Headers["X-Request-Id"] = reqId;
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        SupermercadoERP.Api.Services.FileLogService.Escribir("ERROR", reqId, $"{ctx.Request.Method} {ctx.Request.Path} -> {ex.Message}");
        throw;
    }
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

await SupermercadoERP.Api.Migrations.DatabaseMigrator.RunAsync(connectionString);

// Permisos 0600 en el socket Unix apenas arranque Kestrel y limpieza al cerrar
if (unixSocketPath is not null && !OperatingSystem.IsWindows())
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        try
        {
            if (!OperatingSystem.IsWindows() && File.Exists(unixSocketPath))
                File.SetUnixFileMode(unixSocketPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch { }
    });

    app.Lifetime.ApplicationStopped.Register(() =>
    {
        try
        {
            if (File.Exists(unixSocketPath))
                File.Delete(unixSocketPath);
        }
        catch { }
    });
}

app.Run();
