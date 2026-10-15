FROM node:24.21.0 AS build

WORKDIR /app

COPY package*.json ./

# better that npm install 
RUN npm ci

COPY . .

RUN npm run build




FROM nginx:alpine

COPY nginx.conf /etc/nginx/conf.d/default.conf

COPY --from=build /app/dist /usr/share/nginx/html









# # first layer: base image
# FROM	debian:bookworm

# # second layer
# RUN apt-get update && apt-get install -y nginx openssl

# # RUN apt-get update && apt-get install -y netcat-openbsd

# # third layer
# COPY	./conf/nginx.conf	/etc/nginx/nginx.conf

# # fourth layer
# COPY	./tools/setup.sh    /setup.sh

# RUN	chmod +x /setup.sh

# # not a port configuration yet, just informing docker this will be the port used
# EXPOSE	443

# # these arguments can't be overridden like in CMD and is executed when running the container
# # ENTRYPOINT ["/setup.sh", "nginx", "-c", "/etc/nginx/nginx.conf", '-g' "daemon off;"]
# ENTRYPOINT ["/setup.sh"]