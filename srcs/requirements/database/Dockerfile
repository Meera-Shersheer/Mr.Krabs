# first layer: base image
FROM	debian:bookworm

# second layer
# mysql user is created when installing mariadb-server
RUN apt-get update && apt-get install -y mariadb-server mariadb-client

# /var/lib/mysql database dir connected to the volume
# /run/mysqld another dir used by mariadb at runtime
RUN mkdir -p /run/mysqld /var/lib/mysql && \
    chown -R mysql:mysql /run/mysqld /var/lib/mysql
# https://mariadb.com/docs/server/mariadb-quickstart-guides/mariadb-remote-connection-guide
# COPY	./conf/my.cnf	/etc/mysql/my.cnf
COPY    ./conf/50-server.cnf	/etc/mysql/mariadb.conf.d/50-server.cnf

COPY	./tools/setup.sh	/setup.sh

RUN	chmod +x /setup.sh


# not a port configuration yet, just informing docker this will be the port used
EXPOSE	3306

# these arguments can't be overridden like in CMD and is executed when running the container
ENTRYPOINT ["/setup.sh"]

# MariaDB container
# │
# ├── mariadbd          ← actual database server
# │
# ├── /var/lib/mysql    ← database files
# │
# └── /run/secrets/
#     ├── db_password
#     └── db_root_password