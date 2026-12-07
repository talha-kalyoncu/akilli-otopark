#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
umask 077
if [[ ! -f .env ]]; then
    printf 'SQL_SA_PASSWORD=Aa1_%s\nSQL_APP_PASSWORD=Aa1_%s\n' \
        "$(openssl rand -hex 16)" "$(openssl rand -hex 16)" > .env
fi

sudo docker compose up -d --build
sudo docker compose ps -a
for deneme in {1..30}; do
    if curl --fail --silent --max-time 4 http://127.0.0.1:8080/ >/dev/null; then
        printf 'Ana sayfa ve tarife veritabani hazir.\n'
        break
    fi
    if [[ "$deneme" == 30 ]]; then
        sudo docker compose logs --tail 30 web
        exit 1
    fi
    sleep 1
done
printf '\nGorevli girisi: gorevli / gorevli\n'
