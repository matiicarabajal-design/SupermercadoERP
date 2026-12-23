using SupermercadoERP.Application.Compras;
using SupermercadoERP.Application.Proveedores;
using SupermercadoERP.Application.Reportes;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using SupermercadoERP.Application.Auth;
using SupermercadoERP.Application.Cajas;
using SupermercadoERP.Application.Clientes;
using SupermercadoERP.Application.Categorias;
using SupermercadoERP.Application.Productos;
using SupermercadoERP.Application.Stock;
using SupermercadoERP.Application.Ventas;
using SupermercadoERP.Infrastructure.Repositories;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddHttpClient();
builder.Services.AddScoped<SupermercadoERP.Api.Services.AfipService>();
builder.Services.AddScoped<SupermercadoERP.Api.Services.AuditoriaService>();
builder.Services.AddSingleton<SupermercadoERP.Api.Services.BackupService>();
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                       ?? throw new InvalidOperationException("No se encontró DefaultConnection.");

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

var jwtKey = builder.Configuration["Jwt:Key"]!;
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

app.UseHttpsRedirection();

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

app.Run();
