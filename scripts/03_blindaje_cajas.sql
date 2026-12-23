CREATE UNIQUE INDEX IF NOT EXISTS ux_cajas_terminal_abierta
    ON cajas (sucursal_id, numero_caja)
    WHERE estado = 'ABIERTA';

CREATE UNIQUE INDEX IF NOT EXISTS ux_cajas_usuario_abierta
    ON cajas (usuario_id)
    WHERE estado = 'ABIERTA';
