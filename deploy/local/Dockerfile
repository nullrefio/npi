# Local Docker Desktop stack for Nullref.NpiData (see deploy/local/AGENTS.md). Build context = repo root.
#   api      RestApi (port 8080, reached through nginx at /api/); uses the Postgres already on the host
#   migrate  migration runner (opt-in, install.ps1 -Migrate): applies EF migrations + Scripts/Always SQL, then exits
#   web      nginx serving the built React site and proxying /api/ to the api service (deploy/nginx.conf)
# The Nullref.* packages come from https://nuget.nullref.io (see nuget.docker.config).
# One instruction per RUN on purpose: git checks files out as CRLF here.

ARG DOTNET_VERSION=10.0
# Release unless the caller asks otherwise; a Debug build does not throttle requests.
ARG BUILD_CONFIGURATION=Release

FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
ARG BUILD_CONFIGURATION
WORKDIR /src
COPY src/ ./
COPY deploy/local/nuget.docker.config /src/nuget.config
RUN dotnet publish Nullref.NpiData.RestApi/Nullref.NpiData.RestApi.csproj -c ${BUILD_CONFIGURATION} -o /out/api -p:UseAppHost=false
RUN dotnet publish Nullref.NpiData.DataStorage.Migrations/Nullref.NpiData.DataStorage.Migrations.csproj -c ${BUILD_CONFIGURATION} -o /out/migrate -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS migrate
WORKDIR /app
COPY --from=build /out/migrate ./
ENTRYPOINT ["dotnet", "Nullref.NpiData.DataStorage.Migrations.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS api
WORKDIR /app
COPY --from=build /out/api ./
EXPOSE 8080
ENTRYPOINT ["dotnet", "Nullref.NpiData.RestApi.dll"]

FROM node:22 AS website
WORKDIR /web
COPY src/Nullref.NpiData.Website/package*.json ./
RUN npm ci
COPY src/Nullref.NpiData.Website/ ./
RUN npm run build

FROM nginx:1.27 AS web
COPY deploy/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=website /web/dist /usr/share/nginx/html
