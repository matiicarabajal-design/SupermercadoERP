INSERT INTO medios_pago (id, nombre)
VALUES (6, 'CUENTA CORRIENTE')
ON CONFLICT DO NOTHING;

DO $$
DECLARE
    seq_name TEXT := pg_get_serial_sequence('medios_pago', 'id');
BEGIN
    IF seq_name IS NOT NULL THEN
        PERFORM setval(seq_name, GREATEST((SELECT COALESCE(MAX(id), 1) FROM medios_pago), 6));
    END IF;
END $$;

CREATE TABLE IF NOT EXISTS clientes (
    id BIGSERIAL PRIMARY KEY,
    nombre VARCHAR(150) NOT NULL,
    dni_cuit VARCHAR(20) NULL,
    telefono VARCHAR(50) NULL,
    email VARCHAR(120) NULL,
    direccion VARCHAR(200) NULL,
    limite_credito NUMERIC(14,2) NOT NULL DEFAULT 0.00 CHECK (limite_credito >= 0),
    saldo_actual NUMERIC(14,2) NOT NULL DEFAULT 0.00 CHECK (saldo_actual >= 0),
    activo BOOLEAN NOT NULL DEFAULT true,
    creado_en TIMESTAMPTZ NOT NULL DEFAULT now(),
    actualizado_en TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS idx_clientes_nombre ON clientes(nombre);
CREATE INDEX IF NOT EXISTS idx_clientes_dni_cuit ON clientes(dni_cuit);

ALTER TABLE ventas
    ADD COLUMN IF NOT EXISTS cliente_id BIGINT NULL REFERENCES clientes(id);

CREATE INDEX IF NOT EXISTS idx_ventas_cliente ON ventas(cliente_id);

CREATE TABLE IF NOT EXISTS movimientos_cuenta_corriente (
    id BIGSERIAL PRIMARY KEY,
    cliente_id BIGINT NOT NULL REFERENCES clientes(id) ON DELETE RESTRICT,
    venta_id BIGINT NULL REFERENCES ventas(id) ON DELETE RESTRICT,
    caja_id BIGINT NULL REFERENCES cajas(id) ON DELETE RESTRICT,
    usuario_id BIGINT NOT NULL REFERENCES usuarios(id),
    medio_pago_id SMALLINT NULL REFERENCES medios_pago(id),
    tipo VARCHAR(20) NOT NULL CHECK (tipo IN ('CARGO', 'PAGO', 'AJUSTE_DEBITO', 'AJUSTE_CREDITO', 'REVERSION')),
    monto NUMERIC(14,2) NOT NULL CHECK (monto > 0),
    saldo_anterior NUMERIC(14,2) NOT NULL,
    saldo_posterior NUMERIC(14,2) NOT NULL,
    descripcion VARCHAR(250) NOT NULL,
    creado_en TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS idx_mov_cc_cliente ON movimientos_cuenta_corriente(cliente_id, creado_en DESC);
CREATE INDEX IF NOT EXISTS idx_mov_cc_caja ON movimientos_cuenta_corriente(caja_id);
