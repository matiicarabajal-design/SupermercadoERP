namespace SupermercadoERP.Application.Auth;

public record LoginRequestDto(string Username, string Password);

public record LoginResponseDto(
    string Token,
    long UsuarioId,
    string Username,
    string Rol,
    DateTimeOffset ExpiraEn
);

public record UsuarioAuthDto(
    long Id,
    string Username,
    string PasswordHash,
    string Rol,
    bool Activo
);

public record UsuarioResumenDto(
    long Id,
    string Username,
    string Rol,
    bool Activo
);

public record CrearUsuarioDto(
    string Username,
    string Password,
    string Rol
);

public record ActualizarUsuarioDto(
    string Rol,
    bool Activo
);
