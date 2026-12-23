-- ============================================================
-- 008: Auditoría inmutable, idempotencia y concurrencia
-- ============================================================

-- 1. Garantizar unicidad de idempotency_key en ventas (evita doble cobro)
CREATE UNIQUE INDEX IF NOT EXISTS uq_ventas_idempotency_key
    ON public.ventas (idempotency_key);

-- 2. Control de versión optimista en productos (edición concurrente)
ALTER TABLE public.productos
    ADD COLUMN IF NOT EXISTS row_version BIGINT NOT NULL DEFAULT 1;

-- 3. Tabla de auditoría inmutable (append-only)
CREATE TABLE IF NOT EXISTS public.auditoria_eventos (
    id BIGSERIAL PRIMARY KEY,
    usuario_id BIGINT,
    usuario_nombre VARCHAR(80) NOT NULL DEFAULT 'SISTEMA',
    terminal_nombre VARCHAR(80),
    accion VARCHAR(60) NOT NULL,
    entidad VARCHAR(60) NOT NULL,
    entidad_id VARCHAR(60),
    detalle TEXT,
    ip_origen VARCHAR(60),
    creado_en TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_auditoria_fecha ON public.auditoria_eventos (creado_en DESC);
CREATE INDEX IF NOT EXISTS idx_auditoria_accion ON public.auditoria_eventos (accion);

-- 4. Trigger que impide modificar o borrar registros de auditoría
CREATE OR REPLACE FUNCTION public.fn_bloquear_modificacion_auditoria()
RETURNS TRIGGER AS $$
BEGIN
    RAISE EXCEPTION 'La tabla auditoria_eventos es inmutable (no se permite %)', TG_OP;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_auditoria_inmutable ON public.auditoria_eventos;
CREATE TRIGGER trg_auditoria_inmutable
    BEFORE UPDATE OR DELETE ON public.auditoria_eventos
    FOR EACH ROW EXECUTE FUNCTION public.fn_bloquear_modificacion_auditoria();
