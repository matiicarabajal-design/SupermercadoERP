namespace SupermercadoERP.Application.Proveedores;

public record ProveedorDto(
    long Id,
    string RazonSocial,
    string? Cuit,
    string? Telefono,
    string? Email,
    bool Activo
);

public record CrearProveedorDto(
    string RazonSocial,
    string? Cuit,
    string? Telefono,
    string? Email
);

public record ActualizarProveedorDto(
    string RazonSocial,
    string? Cuit,
    string? Telefono,
    string? Email,
    bool Activo
);
