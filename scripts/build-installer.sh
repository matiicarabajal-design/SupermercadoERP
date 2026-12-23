#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

# 1. Descargar y recortar PostgreSQL portable para Windows (solo si no existe)
if [ ! -f "installer/pgsql/bin/postgres.exe" ]; then
    echo "==> Descargando PostgreSQL 17 portable para Windows (x64)..."
    mkdir -p installer/tmp_pg
    curl -L -o installer/tmp_pg/pg.zip \
      "https://get.enterprisedb.com/postgresql/postgresql-17.2-1-windows-x64-binaries.zip"
    unzip -q installer/tmp_pg/pg.zip -d installer/tmp_pg
    rm -rf installer/pgsql
    mv installer/tmp_pg/pgsql installer/pgsql
    # Recortar carpetas innecesarias para el instalador
    rm -rf installer/pgsql/pgAdmin* installer/pgsql/doc installer/pgsql/include \
           installer/pgsql/symbols installer/pgsql/StackBuilder* installer/tmp_pg
    echo "==> PostgreSQL portable listo y recortado."
fi

# 2. Asegurar compatibilidad de schema.sql con PG 17
sed -i -E '/^(SET transaction_timeout|\\restrict |\\unrestrict )/d' installer/schema.sql

# 3. Publicar API y Desktop autocontenidos para Windows x64
echo "==> Publicando API (win-x64)..."
dotnet publish SupermercadoERP.Api -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -o publish/api-win-x64

echo "==> Publicando Desktop (win-x64)..."
dotnet publish SupermercadoERP.Desktop -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -o publish/desktop-win-x64

# 4. Compilar instalador con Inno Setup en Wine
echo "==> Compilando SupermercadoERP-Setup.exe..."
ISCC=$(find "$HOME/.wine/drive_c" -iname "ISCC.exe" 2>/dev/null | head -n 1)
wine "$ISCC" installer/SupermercadoERP.iss

# 5. Comprimir para distribución
ls -lh publish/installer/SupermercadoERP-Setup.exe
rm -f ~/Escritorio/SupermercadoERP-Setup.zip
zip -j ~/Escritorio/SupermercadoERP-Setup.zip publish/installer/SupermercadoERP-Setup.exe
echo "==> Listo: ~/Escritorio/SupermercadoERP-Setup.zip"
