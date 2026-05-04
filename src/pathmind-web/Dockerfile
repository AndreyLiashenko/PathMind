FROM node:20-alpine AS build
WORKDIR /app

COPY src/pathmind-web/package.json src/pathmind-web/package-lock.json ./
RUN npm ci

COPY src/pathmind-web/ ./

RUN npm run build

FROM nginx:1.27-alpine AS final

COPY src/pathmind-web/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/pathmind-web/browser /usr/share/nginx/html

EXPOSE 80
