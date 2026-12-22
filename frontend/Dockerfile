# ERP web : construction Angular puis service statique par nginx (non root), avec proxy vers l'API.
FROM node:22-alpine AS build
WORKDIR /src
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM nginxinc/nginx-unprivileged:1.29-alpine AS web
ENV API_URL=http://api:8080
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /src/dist/erp/browser /usr/share/nginx/html
EXPOSE 8080
