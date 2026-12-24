BEGIN;

-- 1. CATEGORÍAS
INSERT INTO categorias (nombre, activo) VALUES
    ('Almacén', true),
    ('Bebidas', true),
    ('Lácteos', true),
    ('Panadería', true),
    ('Limpieza', true),
    ('Perfumería', true),
    ('Carnicería', true),
    ('Verdulería', true)
ON CONFLICT (nombre) DO NOTHING;

-- 2. PROVEEDORES
INSERT INTO proveedores (razon_social, cuit, telefono, email, activo)
SELECT v.razon_social, v.cuit, v.telefono, v.email, true
FROM (VALUES
    ('Distribuidora Norte S.A.', '30-71234567-8', '3644-421000', 'ventas@distrinorte.com.ar'),
    ('Bebidas del Litoral S.R.L.', '30-70987654-3', '3624-455120', 'pedidos@bebidaslitoral.com.ar'),
    ('Lácteos La Pradera S.A.', '30-69881122-1', '3492-432100', 'comercial@lapradera.com.ar'),
    ('Mayorista Limpio Hogar S.R.L.', '30-71554433-9', '3644-439988', 'contacto@limpiohogar.com.ar'),
    ('Frigorífico Regional Chaco S.A.', '30-68443322-5', '3644-427711', 'despacho@frigorificochaco.com.ar')
) AS v(razon_social, cuit, telefono, email)
WHERE NOT EXISTS (
    SELECT 1 FROM proveedores p WHERE p.cuit = v.cuit
);

-- 3. PRODUCTOS (UN, LT y pesables KG)
WITH prod_data(cat_nombre, codigo_interno, codigo_barras, descripcion, unidad_medida, es_pesable, iva, costo, precio, stock_min) AS (
    VALUES
    -- Almacén
    ('Almacén', 'ALM-001', '7790040111011', 'Yerba Mate Playadito 1kg', 'UN', false, 21.00, 3200.00, 4450.00, 15.000),
    ('Almacén', 'ALM-002', '7790040111028', 'Yerba Mate Taragüi 500g', 'UN', false, 21.00, 1750.00, 2450.00, 10.000),
    ('Almacén', 'ALM-003', '7790070412010', 'Fideos Matarazzo Tirabuzón 500g', 'UN', false, 21.00, 950.00, 1390.00, 20.000),
    ('Almacén', 'ALM-004', '7790070412027', 'Arroz Gallo Oro 1kg', 'UN', false, 21.00, 1650.00, 2350.00, 15.000),
    ('Almacén', 'ALM-005', '7790272001012', 'Aceite Girasol Natura 1.5L', 'UN', false, 21.00, 2600.00, 3690.00, 12.000),
    ('Almacén', 'ALM-006', '7790580102011', 'Azúcar Ledesma 1kg', 'UN', false, 21.00, 920.00, 1290.00, 20.000),
    ('Almacén', 'ALM-007', '7790070311016', 'Harina Pureza 0000 1kg', 'UN', false, 10.50, 880.00, 1250.00, 15.000),
    ('Almacén', 'ALM-008', '7790895001018', 'Puré de Tomate Arcor 520g', 'UN', false, 21.00, 680.00, 990.00, 20.000),
    ('Almacén', 'ALM-009', '7790040991019', 'Galletitas Criollitas Pack x3', 'UN', false, 21.00, 1450.00, 2100.00, 12.000),
    ('Almacén', 'ALM-010', '7790387011012', 'Café Instantáneo La Virginia 170g', 'UN', false, 21.00, 4200.00, 5890.00, 6.000),

    -- Bebidas
    ('Bebidas', 'BEB-001', '7790895000998', 'Coca-Cola Original 2.25L', 'UN', false, 21.00, 2350.00, 3300.00, 24.000),
    ('Bebidas', 'BEB-002', '7790895001001', 'Sprite Lima Limón 2.25L', 'UN', false, 21.00, 2250.00, 3150.00, 18.000),
    ('Bebidas', 'BEB-003', '7791813420015', 'Agua Mineral Villavicencio 2L', 'UN', false, 21.00, 850.00, 1250.00, 24.000),
    ('Bebidas', 'BEB-004', '7792798001014', 'Cerveza Quilmes Clásica Lata 473ml', 'UN', false, 21.00, 1150.00, 1650.00, 24.000),
    ('Bebidas', 'BEB-005', '7790290001018', 'Fernet Branca 750ml', 'UN', false, 21.00, 8900.00, 11900.00, 6.000),
    ('Bebidas', 'BEB-006', '7790895060015', 'Jugo Cepita Naranja 1L', 'UN', false, 21.00, 1300.00, 1890.00, 12.000),

    -- Lácteos
    ('Lácteos', 'LAC-001', '7790742111012', 'Leche Entera La Serenísima 1L', 'LT', false, 21.00, 1250.00, 1750.00, 20.000),
    ('Lácteos', 'LAC-002', '7790742111029', 'Manteca La Serenísima 200g', 'UN', false, 21.00, 1950.00, 2750.00, 10.000),
    ('Lácteos', 'LAC-003', '7790742111036', 'Yogur Bebible Vainilla 1L', 'LT', false, 21.00, 1650.00, 2390.00, 10.000),
    ('Lácteos', 'LAC-004', '7791337001011', 'Queso Cremoso Horma (x Kg)', 'KG', true,  21.00, 6200.00, 8900.00, 5.000),

    -- Panadería
    ('Panadería', 'PAN-001', '2000001000011', 'Pan Francés Fresco (x Kg)', 'KG', true,  10.50, 1100.00, 2200.00, 5.000),
    ('Panadería', 'PAN-002', '7793890111015', 'Pan Lactal Bimbo Grande 550g', 'UN', false, 10.50, 2200.00, 3150.00, 8.000),
    ('Panadería', 'PAN-003', '2000001000028', 'Facturas Surtidas (x Docena)', 'UN', false, 21.00, 2500.00, 4800.00, 4.000),

    -- Limpieza
    ('Limpieza', 'LIM-001', '7791290001012', 'Lavandina Ayudín Clásica 2L', 'UN', false, 21.00, 1350.00, 1950.00, 12.000),
    ('Limpieza', 'LIM-002', '7791290001029', 'Detergente Magistral Limón 500ml', 'UN', false, 21.00, 1850.00, 2650.00, 10.000),
    ('Limpieza', 'LIM-003', '7791293001019', 'Jabón Líquido Skip 3L', 'UN', false, 21.00, 7400.00, 10200.00, 6.000),
    ('Limpieza', 'LIM-004', '7790250001010', 'Papel Higiénico Higienol x4 Rollos', 'UN', false, 21.00, 1900.00, 2750.00, 15.000),

    -- Perfumería
    ('Perfumería', 'PER-001', '7791293011018', 'Shampoo Sedal Ceramidas 340ml', 'UN', false, 21.00, 2600.00, 3750.00, 8.000),
    ('Perfumería', 'PER-002', '7791293011025', 'Jabón de Tocador Dove 90g', 'UN', false, 21.00, 950.00, 1450.00, 15.000),

    -- Carnicería (Pesables)
    ('Carnicería', 'CAR-001', '2000002000018', 'Asado de Novillo (x Kg)', 'KG', true,  10.50, 7200.00, 9800.00, 8.000),
    ('Carnicería', 'CAR-002', '2000002000025', 'Pechuga de Pollo (x Kg)', 'KG', true,  10.50, 4800.00, 6700.00, 10.000),

    -- Verdulería (Pesables)
    ('Verdulería', 'VER-001', '2000003000015', 'Papa Negra (x Kg)', 'KG', true,  10.50, 550.00, 950.00, 15.000),
    ('Verdulería', 'VER-002', '2000003000022', 'Tomate Redondo (x Kg)', 'KG', true,  10.50, 1100.00, 1850.00, 10.000)
)
INSERT INTO productos (
    categoria_id, codigo_interno, codigo_barras, descripcion,
    unidad_medida, es_pesable, iva_porcentaje, costo_actual, precio_costo,
    precio_venta, stock_minimo, activo
)
SELECT
    c.id, d.codigo_interno, d.codigo_barras, d.descripcion,
    d.unidad_medida, d.es_pesable, d.iva, d.costo, d.costo,
    d.precio, d.stock_min, true
FROM prod_data d
JOIN categorias c ON c.nombre = d.cat_nombre
ON CONFLICT (codigo_interno) DO NOTHING;

-- 4. STOCK INICIAL EN CASA CENTRAL (sucursal_id = 1)
-- Dejamos ALM-010 (Café) y BEB-005 (Fernet) por debajo del stock mínimo para probar alertas
INSERT INTO stock (sucursal_id, producto_id, cantidad)
SELECT
    1,
    p.id,
    CASE
        WHEN p.codigo_interno IN ('ALM-010', 'BEB-005') THEN 2.000
        WHEN p.es_pesable THEN 25.000
        ELSE 40.000
    END
FROM productos p
ON CONFLICT (sucursal_id, producto_id) DO NOTHING;

-- 5. CLIENTES (con y sin cuenta corriente)
INSERT INTO clientes (
    nombre, dni_cuit, telefono, email, direccion,
    limite_credito, saldo_actual, activo, condicion_iva, tipo_documento_afip
)
SELECT v.nombre, v.dni_cuit, v.telefono, v.email, v.direccion,
       v.limite_credito, 0.00, true, v.condicion_iva, v.tipo_doc
FROM (VALUES
    ('Consumidor Final',           '0',             NULL,          NULL,                       NULL,                      0.00,      'CONSUMIDOR_FINAL',      99),
    ('Juan Carlos Gómez',          '28456789',      '3644-551122', 'jcgomez@gmail.com',        'Av. San Martín 450',      150000.00, 'CONSUMIDOR_FINAL',      96),
    ('María Laura Fernández',      '31987654',      '3644-662233', 'mlfernandez@gmail.com',    'Calle 12 Nº 820',         200000.00, 'MONOTRIBUTO',           96),
    ('Kiosco El Paso (R. Díaz)',   '20-25443322-4', '3644-441199', 'kioscoelpaso@hotmail.com', 'Av. 33 Nº 1120',          500000.00, 'MONOTRIBUTO',           80),
    ('Comedor Don Pedro S.R.L.',   '30-71122334-6', '3644-428899', 'admin@donpedro.com.ar',    'Belgrano 215',            800000.00, 'RESPONSABLE_INSCRIPTO', 80),
    ('Cooperadora Escuela Nº 31',  '30-65544332-1', '3644-420500', 'coop31@chaco.edu.ar',      'Sarmiento 610',           300000.00, 'EXENTO',                80)
) AS v(nombre, dni_cuit, telefono, email, direccion, limite_credito, condicion_iva, tipo_doc)
WHERE NOT EXISTS (
    SELECT 1 FROM clientes c WHERE c.dni_cuit = v.dni_cuit
);

COMMIT;
