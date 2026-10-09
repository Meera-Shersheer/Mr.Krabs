#!/bin/bash

# stops the script in case of error to help debugging
set -eu

# check required vars explicitly, so a missing var fails with a clear
# message instead of silently killing the script mid-heredoc via `set -u`
: "${MARIADB_DATABASE:?MARIADB_DATABASE is not set}"
: "${MARIADB_USER:?MARIADB_USER is not set}"

# we check if /var/lib/mysql/.configured exists to know whether OUR init
# (user/database creation) has fully completed before, not just whether
# mariadb-install-db has run. This is the fix: using the mysql system dir
# as the guard meant a script that died partway through (bad secret,
# SQL error, etc.) would leave that dir behind and silently skip init
# forever on every restart, even though the WP user/db were never created.
if [ ! -f "/var/lib/mysql/.configured" ]; then

	# mariadb-install-db creates MariaDB's system tables and necessary database files.
	# initialization is not creating your WordPress database yet.It is preparing MariaDB itself
	# Linux user: mysql, When you install MariaDB, the package normally creates a Linux system account
	# only run install-db if the system tables aren't there yet (avoids the
	# "mysql.user table already exists!" warning on a retry after a failed run)
	if [ ! -d "/var/lib/mysql/mysql" ]; then
		mariadb-install-db --user=mysql --datadir=/var/lib/mysql
	fi

	# starting mariadb-sever(mariadbd)
	# MariaDB does not allow the database server to run as Linux root, the user should be mysql
	# (&) means running in the background, and the script continues
	mariadbd --user=mysql --datadir=/var/lib/mysql &
	PID=$!

	# we wait for mariadb-server to start before proceeding with initialization
	# mysqladmin helps us to check if the mariadb server is alive and comes within mariadb-client package
	# bounded the loop (was infinite) so a crashed mariadbd fails loudly
	# instead of hanging the container forever
	tries=0
	while ! mysqladmin ping -h localhost --silent; do
		tries=$((tries + 1))
		if [ "$tries" -ge 30 ]; then
			echo "MariaDB did not start in time"
			exit 1
		fi
		echo "Waiting for MariaDB..."
		sleep 2
	done

	# run mariadb-client using root until EOF
	# mariadb-client uses SQL commands to communicate with mariadb-server
	mariadb -u root << EOF
ALTER USER 'root'@'localhost' 
IDENTIFIED BY '$(cat /run/secrets/db_root_password)';
CREATE DATABASE IF NOT EXISTS \`${MARIADB_DATABASE}\`;
CREATE USER IF NOT EXISTS '${MARIADB_USER}'@'%' 
IDENTIFIED BY '$(cat /run/secrets/db_password)';
GRANT ALL PRIVILEGES 
ON \`${MARIADB_DATABASE}\`.* 
TO '${MARIADB_USER}'@'%';
FLUSH PRIVILEGES;
EOF

	# only mark init as complete once the SQL above has actually succeeded
	# (set -e means we never reach this line if the heredoc failed)
	touch /var/lib/mysql/.configured

	# we kill the mariadb-server we ran in the background
	kill "$PID"
	# wait for it to actually exit before the final exec starts a new
	# instance on the same socket/port, avoiding a startup race
	wait "$PID" 2>/dev/null || true
fi


# we do this because we want mariadb-server to be PID 1 (the main process) of the container
exec mariadbd --user=mysql --datadir=/var/lib/mysql


# Linux root: the operating-system user vs MariaDB root: the database administrator account










# #!/bin/sh
# set -eu

# # fail fast with a clear message if required vars are missing
# : "${MARIADB_DATABASE:?MARIADB_DATABASE is not set}"
# : "${MARIADB_USER:?MARIADB_USER is not set}"

# ROOT_PASSWORD="$(cat /run/secrets/db_root_password)"
# DATABASE_PASSWORD="$(cat /run/secrets/db_password)"

# SOCKET=/run/mysqld/mysqld.sock
# PIDFILE=/run/mysqld/mysqld.pid

# # use a dedicated marker file, not the data dir itself, to track completion
# if [ ! -f "/var/lib/mysql/.configured" ]; then
#     echo "Initializing MariaDB..."

#     mariadb-install-db \
#         --user=mysql \
#         --datadir=/var/lib/mysql \
#         --auth-root-authentication-method=normal --skip-test-db

#     mkdir -p /run/mysqld
#     chown mysql:mysql /run/mysqld

#     mariadbd \
#         --user=mysql \
#         --datadir=/var/lib/mysql \
#         --socket="$SOCKET" \
#         --pid-file="$PIDFILE" \
#         --skip-networking=0 > /tmp/mariadb-setup.log 2>&1 &
#     setup_pid=$!

#     ready=0
#     for _ in $(seq 1 30); do
#         if mariadb --protocol=socket --socket="$SOCKET" -uroot -e "SELECT 1;" >/dev/null 2>&1; then
#             ready=1
#             break
#         fi
#         sleep 1
#     done

#     if [ "$ready" -ne 1 ]; then
#         echo "MariaDB failed to start. Log:"
#         cat /tmp/mariadb-setup.log
#         exit 1
#     fi

#     mariadb --protocol=socket --socket="$SOCKET" -uroot <<EOF
# ALTER USER 'root'@'localhost'
# IDENTIFIED BY '${ROOT_PASSWORD}';
# CREATE DATABASE IF NOT EXISTS \`${MARIADB_DATABASE}\`
# CHARACTER SET utf8mb4
# COLLATE utf8mb4_unicode_ci;
# CREATE USER IF NOT EXISTS '${MARIADB_USER}'@'%'
# IDENTIFIED BY '${DATABASE_PASSWORD}';
# GRANT ALL PRIVILEGES
# ON \`${MARIADB_DATABASE}\`.*
# TO '${MARIADB_USER}'@'%';
# FLUSH PRIVILEGES;
# EOF

#     kill "$setup_pid" 2>/dev/null || true
#     wait "$setup_pid" 2>/dev/null || true

#     touch /var/lib/mysql/.configured
#     echo "MariaDB initialization complete."
# fi

# unset ROOT_PASSWORD DATABASE_PASSWORD

# echo "Starting MariaDB"
# exec mariadbd --user=mysql --datadir=/var/lib/mysql