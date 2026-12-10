# syntax=docker/dockerfile:1

FROM node:22-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
# Vite bakes env vars in at build time (FR-CF-03).
ARG VITE_API_BASE_URL=http://localhost:8080
ENV VITE_API_BASE_URL=$VITE_API_BASE_URL
RUN npm run build

FROM nginx:1.27-alpine AS runtime
# The image renders /etc/nginx/templates/*.template into conf.d at start-up, filling ${API_ORIGIN}
# for the Content-Security-Policy connect-src.
ARG VITE_API_BASE_URL=http://localhost:8080
ENV API_ORIGIN=$VITE_API_BASE_URL
RUN rm /etc/nginx/conf.d/default.conf
COPY nginx/ /etc/nginx/templates/
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
