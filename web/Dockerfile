# Multi-stage build for the React/Vite frontend, served by nginx.
# Build from the web/ directory:
#   docker build -f web/Dockerfile -t messaging-web \
#     --build-arg VITE_SERVER_URL=https://api.example.com web
FROM node:20-alpine AS build
WORKDIR /app

COPY package.json package-lock.json ./
RUN npm ci

COPY . .
# Vite inlines VITE_* at build time; pass the API origin as a build arg.
ARG VITE_SERVER_URL
ENV VITE_SERVER_URL=$VITE_SERVER_URL
RUN npm run build

FROM nginx:1.27-alpine AS final
COPY --from=build /app/dist /usr/share/nginx/html
COPY nginx.conf /etc/nginx/conf.d/default.conf
EXPOSE 80
