FROM node:24-bookworm-slim AS frontend
WORKDIR /src/frontend
COPY frontend/package*.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend
WORKDIR /src
COPY backend/ ./backend/
RUN dotnet publish backend/Duo.Api/Duo.Api.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=backend /out/ ./
COPY --from=frontend /src/frontend/dist/duo-web/browser/ ./wwwroot/
# Railway volumes are mounted as root. Initialize only the dedicated key
# directory, then drop privileges before running the application.
USER root
RUN apt-get update && apt-get install -y --no-install-recommends gosu \
    && rm -rf /var/lib/apt/lists/*
COPY deploy/start-duo.sh /usr/local/bin/start-duo
RUN chmod 0755 /usr/local/bin/start-duo
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["/usr/local/bin/start-duo"]
