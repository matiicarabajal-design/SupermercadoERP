#!/usr/bin/env bash
set -euo pipefail

BACKUP_DIR="$HOME/backups/supermercado_erp"
mkdir -p "$BACKUP_DIR"

FECHA=$(date +"%Y%m%d_%H%M%S")
ARCHIVO="$BACKUP_DIR/supermercado_erp_${FECHA}.sql.gz"

pg_dump -U mati -h localhost -d supermercado_erp | gzip > "$ARCHIVO"

# Conservar solo los últimos 14 backups
ls -1t "$BACKUP_DIR"/supermercado_erp_*.sql.gz | tail -n +15 | xargs -r rm --

echo "Backup generado: $ARCHIVO"
