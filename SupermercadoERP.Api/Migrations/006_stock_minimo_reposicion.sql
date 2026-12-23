UPDATE productos SET stock_minimo = 0 WHERE stock_minimo < 0;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'chk_productos_stock_minimo_no_negativo'
    ) THEN
        ALTER TABLE productos
            ADD CONSTRAINT chk_productos_stock_minimo_no_negativo CHECK (stock_minimo >= 0);
    END IF;
END $$;

CREATE INDEX IF NOT EXISTS idx_productos_activo_minimo ON productos(activo, stock_minimo);
