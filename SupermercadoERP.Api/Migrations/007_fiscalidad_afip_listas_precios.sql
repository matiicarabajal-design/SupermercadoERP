-- ============================================================
-- 007: Fiscalidad ARCA/AFIP, IVA, Listas de Precios y Promos
-- ============================================================

CREATE TABLE IF NOT EXISTS public.configuracion_fiscal (
    id SMALLINT PRIMARY KEY DEFAULT 1 CHECK (id = 1),
    razon_social VARCHAR(150) NOT NULL DEFAULT 'Mi Supermercado',
    cuit VARCHAR(20) NOT NULL DEFAULT '20000000001',
    condicion_iva VARCHAR(30) NOT NULL DEFAULT 'RESPONSABLE_INSCRIPTO'
        CHECK (condicion_iva IN ('RESPONSABLE_INSCRIPTO', 'MONOTRIBUTO', 'EXENTO')),
    punto_venta INT NOT NULL DEFAULT 1,
    ingresos_brutos VARCHAR(40),
    inicio_actividades DATE,
    domicilio_comercial VARCHAR(200),
    modo_afip VARCHAR(20) NOT NULL DEFAULT 'SIMULADO'
        CHECK (modo_afip IN ('SIMULADO', 'HOMOLOGACION', 'PRODUCCION')),
    certificado_pfx_path VARCHAR(300),
    certificado_password VARCHAR(200),
    wsaa_token TEXT,
    wsaa_sign TEXT,
    wsaa_expira_en TIMESTAMPTZ,
    actualizado_en TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

INSERT INTO public.configuracion_fiscal (id) VALUES (1)
ON CONFLICT (id) DO NOTHING;

ALTER TABLE public.clientes
    ADD COLUMN IF NOT EXISTS condicion_iva VARCHAR(30) NOT NULL DEFAULT 'CONSUMIDOR_FINAL'
        CHECK (condicion_iva IN ('CONSUMIDOR_FINAL', 'RESPONSABLE_INSCRIPTO', 'MONOTRIBUTO', 'EXENTO')),
    ADD COLUMN IF NOT EXISTS tipo_documento_afip SMALLINT NOT NULL DEFAULT 99;

ALTER TABLE public.productos
    ADD COLUMN IF NOT EXISTS impuesto_interno_porcentaje NUMERIC(5,2) NOT NULL DEFAULT 0.00;

CREATE TABLE IF NOT EXISTS public.comprobantes_fiscales (
    id BIGSERIAL PRIMARY KEY,
    venta_id BIGINT REFERENCES public.ventas(id),
    devolucion_id BIGINT REFERENCES public.devoluciones(id),
    tipo_comprobante_afip SMALLINT NOT NULL,
    letra CHAR(1) NOT NULL CHECK (letra IN ('A', 'B', 'C')),
    punto_venta INT NOT NULL,
    numero_comprobante BIGINT NOT NULL,
    cae VARCHAR(20),
    cae_vencimiento DATE,
    fecha_emision DATE NOT NULL DEFAULT CURRENT_DATE,
    doc_tipo_receptor SMALLINT NOT NULL DEFAULT 99,
    doc_nro_receptor BIGINT NOT NULL DEFAULT 0,
    condicion_iva_receptor VARCHAR(30) NOT NULL DEFAULT 'CONSUMIDOR_FINAL',
    importe_neto NUMERIC(14,2) NOT NULL DEFAULT 0.00,
    importe_iva NUMERIC(14,2) NOT NULL DEFAULT 0.00,
    importe_exento NUMERIC(14,2) NOT NULL DEFAULT 0.00,
    importe_tributos NUMERIC(14,2) NOT NULL DEFAULT 0.00,
    importe_total NUMERIC(14,2) NOT NULL DEFAULT 0.00,
    qr_url TEXT,
    modo VARCHAR(20) NOT NULL DEFAULT 'SIMULADO',
    resultado VARCHAR(20) NOT NULL DEFAULT 'APROBADO',
    observaciones TEXT,
    creado_en TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT uq_comprobante_pv_tipo_nro UNIQUE (modo, punto_venta, tipo_comprobante_afip, numero_comprobante)
);

CREATE INDEX IF NOT EXISTS idx_comprobantes_venta ON public.comprobantes_fiscales(venta_id);

CREATE TABLE IF NOT EXISTS public.listas_precios (
    id BIGSERIAL PRIMARY KEY,
    nombre VARCHAR(80) NOT NULL UNIQUE,
    ajuste_porcentaje NUMERIC(6,2) NOT NULL DEFAULT 0.00,
    es_default BOOLEAN NOT NULL DEFAULT FALSE,
    activa BOOLEAN NOT NULL DEFAULT TRUE,
    creado_en TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

INSERT INTO public.listas_precios (nombre, ajuste_porcentaje, es_default, activa)
VALUES ('Lista General', 0.00, TRUE, TRUE)
ON CONFLICT (nombre) DO NOTHING;

CREATE TABLE IF NOT EXISTS public.lista_precio_items (
    lista_id BIGINT NOT NULL REFERENCES public.listas_precios(id) ON DELETE CASCADE,
    producto_id BIGINT NOT NULL REFERENCES public.productos(id) ON DELETE CASCADE,
    precio_especial NUMERIC(14,2) NOT NULL CHECK (precio_especial >= 0),
    PRIMARY KEY (lista_id, producto_id)
);

CREATE TABLE IF NOT EXISTS public.promociones (
    id BIGSERIAL PRIMARY KEY,
    nombre VARCHAR(120) NOT NULL,
    tipo VARCHAR(30) NOT NULL CHECK (tipo IN ('PORCENTAJE_VOLUMEN', 'NXM')),
    producto_id BIGINT REFERENCES public.productos(id) ON DELETE CASCADE,
    categoria_id BIGINT REFERENCES public.categorias(id) ON DELETE CASCADE,
    cantidad_minima NUMERIC(12,3) NOT NULL DEFAULT 2,
    lleva_n INT,
    paga_m INT,
    descuento_porcentaje NUMERIC(5,2) NOT NULL DEFAULT 0.00,
    vigente_desde DATE,
    vigente_hasta DATE,
    activa BOOLEAN NOT NULL DEFAULT TRUE,
    creado_en TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
