-- ============================================================
-- 009: Seguridad avanzada (Lockout + PIN supervisor),
--      Lotes/Vencimientos y Conciliación de medios de pago
-- ============================================================

-- 1. Lockout y PIN de supervisor en usuarios
ALTER TABLE public.usuarios
    ADD COLUMN IF NOT EXISTS intentos_fallidos INT NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS bloqueado_hasta TIMESTAMPTZ,
    ADD COLUMN IF NOT EXISTS pin_supervisor_hash VARCHAR(200);

-- 2. Lotes y vencimientos de mercadería
CREATE TABLE IF NOT EXISTS public.lotes_productos (
    id BIGSERIAL PRIMARY KEY,
    producto_id BIGINT NOT NULL REFERENCES public.productos(id) ON DELETE CASCADE,
    numero_lote VARCHAR(60) NOT NULL,
    fecha_vencimiento DATE NOT NULL,
    cantidad_actual NUMERIC(12,3) NOT NULL DEFAULT 0 CHECK (cantidad_actual >= 0),
    observaciones VARCHAR(200),
    activo BOOLEAN NOT NULL DEFAULT TRUE,
    creado_en TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_lotes_vencimiento
    ON public.lotes_productos (fecha_vencimiento)
    WHERE activo = TRUE AND cantidad_actual > 0;

-- 3. Conciliación de medios de pago (Posnet / QR / Transferencias vs Caja)
CREATE TABLE IF NOT EXISTS public.conciliaciones_pago (
    id BIGSERIAL PRIMARY KEY,
    fecha DATE NOT NULL DEFAULT CURRENT_DATE,
    medio_pago VARCHAR(50) NOT NULL,
    lote_terminal VARCHAR(60),
    monto_sistema NUMERIC(14,2) NOT NULL DEFAULT 0.00,
    monto_liquidado NUMERIC(14,2) NOT NULL DEFAULT 0.00,
    diferencia NUMERIC(14,2) GENERATED ALWAYS AS (monto_liquidado - monto_sistema) STORED,
    estado VARCHAR(20) NOT NULL DEFAULT 'CONCILIADO'
        CHECK (estado IN ('CONCILIADO', 'CON_DIFERENCIA', 'PENDIENTE')),
    observaciones TEXT,
    usuario_nombre VARCHAR(80) NOT NULL DEFAULT 'ADMIN',
    creado_en TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_conciliaciones_fecha ON public.conciliaciones_pago (fecha DESC);
