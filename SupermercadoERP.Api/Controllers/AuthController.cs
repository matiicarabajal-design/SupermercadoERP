using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using SupermercadoERP.Application.Auth;

namespace SupermercadoERP.Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthRepository _repository;
    private readonly IConfiguration _config;

    public AuthController(IAuthRepository repository, IConfiguration config)
    {
        _repository = repository;
        _config = config;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.Password))
            return BadRequest("Usuario y contraseña son obligatorios.");

        var usuario = await _repository.ObtenerPorUsernameAsync(dto.Username.Trim());
        if (usuario is null || !usuario.Activo)
            return Unauthorized(new { mensaje = "Credenciales inválidas." });

        bool passwordValida;
        try
        {
            passwordValida = BCrypt.Net.BCrypt.Verify(dto.Password, usuario.PasswordHash);
        }
        catch
        {
            passwordValida = false;
        }

        if (!passwordValida)
            return Unauthorized(new { mensaje = "Credenciales inválidas." });

        var keyString = _config["Jwt:Key"]!;
        var issuer = _config["Jwt:Issuer"];
        var audience = _config["Jwt:Audience"];
        var expiraMinutos = int.TryParse(_config["Jwt:ExpiraMinutos"], out var min) ? min : 480;

        var expiraEn = DateTimeOffset.UtcNow.AddMinutes(expiraMinutos);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.UniqueName, usuario.Username),
            new Claim(ClaimTypes.Role, usuario.Rol)
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyString));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiraEn.UtcDateTime,
            signingCredentials: creds
        );

        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

        return Ok(new LoginResponseDto(tokenString, usuario.Id, usuario.Username, usuario.Rol, expiraEn));
    }

    [Authorize(Roles = "ADMIN")]
    [HttpGet("usuarios")]
    public async Task<IActionResult> ObtenerUsuarios()
    {
        var usuarios = await _repository.ObtenerUsuariosAsync();
        return Ok(usuarios);
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPost("usuarios")]
    public async Task<IActionResult> CrearUsuario([FromBody] CrearUsuarioDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < 4)
            return BadRequest("Username obligatorio y contraseña de al menos 4 caracteres.");

        var rol = dto.Rol.Trim().ToUpperInvariant();
        if (rol != "ADMIN" && rol != "CAJERO")
            return BadRequest("Rol inválido. Valores permitidos: ADMIN, CAJERO.");

        var existente = await _repository.ObtenerPorUsernameAsync(dto.Username.Trim());
        if (existente is not null)
            return Conflict(new { mensaje = $"El usuario '{dto.Username}' ya existe." });

        var hash = BCrypt.Net.BCrypt.HashPassword(dto.Password, workFactor: 11);
        var id = await _repository.CrearUsuarioAsync(dto.Username.Trim(), hash, rol);
        if (id is null)
            return BadRequest(new { mensaje = $"No existe el rol '{rol}' en la base de datos." });

        return StatusCode(StatusCodes.Status201Created, new { id });
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPut("usuarios/{id:long}")]
    public async Task<IActionResult> ActualizarUsuario(long id, [FromBody] ActualizarUsuarioDto dto)
    {
        var rol = dto.Rol.Trim().ToUpperInvariant();
        if (rol != "ADMIN" && rol != "CAJERO")
            return BadRequest("Rol inválido. Valores permitidos: ADMIN, CAJERO.");

        var actualizado = await _repository.ActualizarUsuarioAsync(id, rol, dto.Activo);
        if (!actualizado)
            return NotFound(new { mensaje = $"No existe usuario con ID {id} o rol inválido." });

        return NoContent();
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPut("usuarios/{id:long}/password")]
    public async Task<IActionResult> CambiarPassword(long id, [FromBody] string nuevaPassword)
    {
        if (string.IsNullOrWhiteSpace(nuevaPassword) || nuevaPassword.Length < 4)
            return BadRequest("La contraseña debe tener al menos 4 caracteres.");

        var hash = BCrypt.Net.BCrypt.HashPassword(nuevaPassword, workFactor: 11);
        var actualizado = await _repository.ActualizarPasswordHashAsync(id, hash);
        if (!actualizado)
            return NotFound(new { mensaje = $"No existe usuario con ID {id}." });

        return NoContent();
    }

    [AllowAnonymous]
    [HttpGet("requiere-setup")]
    public async Task<IActionResult> RequiereSetup()
    {
        var usuarios = await _repository.ObtenerUsuariosAsync();
        return Ok(new { requiereSetup = !usuarios.Any() });
    }

    [AllowAnonymous]
    [HttpPost("setup-inicial")]
    public async Task<IActionResult> SetupInicial([FromBody] LoginRequestDto dto)
    {
        var usuarios = await _repository.ObtenerUsuariosAsync();
        if (usuarios.Any())
            return Conflict(new { mensaje = "El sistema ya tiene usuarios configurados." });

        if (string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < 4)
            return BadRequest(new { mensaje = "Usuario obligatorio y contraseña de al menos 4 caracteres." });

        var hash = BCrypt.Net.BCrypt.HashPassword(dto.Password, workFactor: 11);
        var id = await _repository.CrearUsuarioAsync(dto.Username.Trim(), hash, "ADMIN");
        if (id is null)
            return BadRequest(new { mensaje = "No existe el rol ADMIN en la base de datos." });

        return StatusCode(StatusCodes.Status201Created, new { id, username = dto.Username.Trim() });
    }
}
