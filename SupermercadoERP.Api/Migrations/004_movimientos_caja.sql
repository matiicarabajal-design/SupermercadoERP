CREATE TABLE IF NOT EXISTS movimientos_caja (
    id BIGSERIAL PRIMARY KEY,
    caja_id BIGINT NOT NULL REFERENCES cajas(id) ON DELETE RESTRICT,
    usuario_id BIGINT NOT NULL REFERENCES usuarios(id),
    tipo VARCHAR(20) NOT NULL CHECK (tipo IN ('INGRESO', 'EGRESO')),
    categoria VARCHAR(30) NOT NULL CHECK (categoria IN ('RETIRO', 'PROVEEDOR', 'GASTO', 'REFUERZO', 'OTRO')),
    monto NUMERIC(14,2) NOT NULL CHECK (monto > 0),
    descripcion VARCHAR(250) NOT NULL,
    creado_en TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS idx_movimientos_caja_caja ON movimientos_caja(caja_id);
