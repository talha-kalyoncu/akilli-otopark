#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

mapfile -t konteynerler < <(sudo docker compose ps -q web sql)
if [[ "${#konteynerler[@]}" -ne 2 ]]; then
    echo "web ve sql konteynerleri calisiyor olmali"
    exit 1
fi

mkdir -p Deney/sonuclar
sudo docker build -t otopark-deney Deney

# kaynak ölçümlerini utc zamanıyla diğer dosyaya kaydet
(
    while true; do
        date -u '+%Y-%m-%dT%H:%M:%SZ'
        sudo -n docker stats --no-stream --format '{{.Name}} | {{.CPUPerc}} | {{.MemUsage}}' "${konteynerler[@]}"
        sleep 1
    done
) > Deney/sonuclar/konteyner-olcumleri.txt 2>&1 &
olcum_pid=$!
trap 'kill "$olcum_pid" 2>/dev/null || true' EXIT

sudo docker run --rm --network host --user "$(id -u):$(id -g)" \
    -v "$PWD/appsettings.json:/ayar/appsettings.json:ro" \
    -v "$PWD/Deney/sonuclar:/sonuclar" otopark-deney
printf '\nSonuclar: Deney/sonuclar/\n'
