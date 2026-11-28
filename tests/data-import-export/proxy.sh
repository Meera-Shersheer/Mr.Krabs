#!/usr/bin/env bash
# Linux disposable Compose proxy. Uses an existing local Nginx image with the nginx executable.
set -euo pipefail
root=$(cd "$(dirname "$0")/../.." && pwd)
fixture=$(mktemp -d)
project="module1proxy${RANDOM}"
compose() { docker-compose -p "$project" -f "$fixture/compose.yml" "$@"; }
trap 'compose down >/dev/null 2>&1 || true; rm -rf "$fixture"' EXIT
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj /CN=127.0.0.1 \
  -addext subjectAltName=IP:127.0.0.1 -out "$fixture/cert.pem" -keyout "$fixture/key.pem" 2>/dev/null
cat > "$fixture/nginx.conf" <<'NGINX'
events {}
http {
    include /etc/nginx/mime.types;
    server {
        listen 127.0.0.1:5443 ssl;
        ssl_certificate /module1/cert.pem;
        ssl_certificate_key /module1/key.pem;
        location = / { return 204; }
        location /api/ { proxy_pass http://127.0.0.1:51927; }
        location = /api/privacy/import {
            client_max_body_size 4m;
            proxy_pass http://127.0.0.1:51927;
        }
    }
    server {
        listen 127.0.0.1:5444 ssl;
        ssl_certificate /module1/cert.pem;
        ssl_certificate_key /module1/key.pem;
        location /api/ { proxy_pass http://127.0.0.1:51927; }
    }
}
NGINX
cat > "$fixture/compose.yml" <<YAML
version: "3.8"
services:
  proxy:
    image: ${MODULE1_NGINX_IMAGE:-srcs_nginx:latest}
    network_mode: host
    entrypoint: ["nginx", "-c", "/module1/nginx.conf", "-g", "daemon off;"]
    volumes:
      - "$fixture:/module1:ro"
YAML
compose up -d
curl --fail --silent --show-error --retry 8 --retry-connrefused --cacert "$fixture/cert.pem" \
  https://127.0.0.1:5443/ > /dev/null
export MODULE1_TEST_URL=http://127.0.0.1:51927
export MODULE1_TEST_PROXY=https://127.0.0.1:5443
export MODULE1_TEST_STOCK_PROXY=https://127.0.0.1:5444
cd "$root"
python3 tests/data-import-export/run.py
