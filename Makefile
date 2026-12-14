all: up 

up:
	docker compose -f ./srcs/docker-compose.yml up -d --build

down:
	docker compose -f ./srcs/docker-compose.yml down

clean: down

fclean:
	docker compose -f ./srcs/docker-compose.yml down -v --rmi all

re: fclean all

.PHONY: all clean fclean re up down
