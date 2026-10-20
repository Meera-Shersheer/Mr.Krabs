all: up 

up:
	sudo mkdir -p /home/aalmadad/data/mssql_database
	docker compose -f ./srcs/docker-compose.yml up -d --build

down:
	docker compose -f ./srcs/docker-compose.yml down

clean: down

fclean:
	docker compose -f ./srcs/docker-compose.yml down -v --rmi all
	sudo rm -rf /home/aalmadad/data

re: fclean all

.PHONY: all clean fclean re up down
