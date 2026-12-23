ALTER TABLE ventas
    ADD COLUMN IF NOT EXISTS anulada_por BIGINT NULL REFERENCES usuarios(id),
    ADD COLUMN IF NOT EXISTS anulada_en TIMESTAMPTZ NULL,
    ADD COLUMN IF NOT EXISTS motivo_anulacion VARCHAR(250) NULL;

CREATE TABLE IF NOT EXISTS devoluciones (
    id BIGSERIAL PRIMARY KEY,
    venta_id BIGINT NOT NULL REFERENCES ventas(id) ON DELETE RESTRICT,
    sucursal_id BIGINT NOT NULL REFERENCES sucursales(id),
    caja_id BIGINT NULL REFERENCES cajas(id),
    usuario_id BIGINT NOT NULL REFERENCES usuarios(id),
    medio_pago_id SMALLINT NOT NULL REFERENCES medios_pago(id),
    total_reintegrado NUMERIC(14,2) NOT NULL CHECK (total_reintegrado >= 0),
    motivo VARCHAR(250) NOT NULL,
    creado_en TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS idx_devoluciones_venta ON devoluciones(venta_id);
CREATE INDEX IF NOT EXISTS idx_devoluciones_caja ON devoluciones(caja_id);

CREATE TABLE IF NOT EXISTS devolucion_detalles (
    id BIGSERIAL PRIMARY KEY,
    devolucion_id BIGINT NOT NULL REFERENCES devoluciones(id) ON DELETE CASCADE,
    producto_id BIGINT NOT NULL REFERENCES productos(id),
    cantidad NUMERIC(12,3) NOT NULL CHECK (cantidad > 0),
    precio_unitario NUMERIC(14,2) NOT NULL,
    monto_reintegrado NUMERIC(14,2) NOT NULL CHECK (monto_reintegrado >= 0)
);
