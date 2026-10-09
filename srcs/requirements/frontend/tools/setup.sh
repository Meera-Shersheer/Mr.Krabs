#!/bin/bash

set -e

mkdir -p /etc/nginx/ssl

openssl req -x509 -nodes -days 365 \
    -newkey rsa:2048 \
    -keyout /etc/nginx/ssl/key.pem \
    -out /etc/nginx/ssl/cert.pem \
    -subj "/C=JO/ST=Amman/L=Amman/O=42/OU=Inception/CN=localhost"

# # Wait for WordPress (PHP-FPM) to be ready before starting nginx
# tries=0
# while ! nc -z wordpress 9000; do
# 	tries=$((tries + 1))
# 	if [ "$tries" -ge 150 ]; then
# 		echo "WordPress did not become ready in time"
# 		exit 1
# 	fi
# 	echo "Waiting for WordPress..."
# 	sleep 2
# done

# to make the following command in the entrypoint the main process PID 1 
# exec "$@"

exec nginx -c /etc/nginx/nginx.conf -g "daemon off;"