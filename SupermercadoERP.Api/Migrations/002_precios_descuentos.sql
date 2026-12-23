ALTER TABLE venta_detalles
    ADD COLUMN IF NOT EXISTS descuento NUMERIC(14,2) NOT NULL DEFAULT 0.00;

CREATE TABLE IF NOT EXISTS historial_ajustes_precios (
    id BIGSERIAL PRIMARY KEY,
    usuario_id BIGINT NOT NULL REFERENCES usuarios(id),
    alcance VARCHAR(20) NOT NULL CHECK (alcance IN ('TODOS', 'CATEGORIA', 'PROVEEDOR')),
    categoria_id BIGINT NULL REFERENCES categorias(id),
    proveedor_id BIGINT NULL REFERENCES proveedores(id),
    porcentaje NUMERIC(7,2) NOT NULL,
    redondeo NUMERIC(10,2) NOT NULL DEFAULT 0,
    productos_afectados INT NOT NULL,
    motivo VARCHAR(200) NULL,
    creado_en TIMESTAMPTZ NOT NULL DEFAULT now()
);
