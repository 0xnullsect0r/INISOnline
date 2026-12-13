# Build the shared engine + server, then run a trimmed runtime image.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy only what the server needs (server references Inis.Core).
COPY Inis.Core/ Inis.Core/
COPY INISServer/ INISServer/

RUN dotnet restore INISServer/INISServer.csproj
RUN dotnet publish INISServer/INISServer.csproj -c Release -o /app /p:UseAppHost=false \
    && chmod -R a+rX,go-w /app

# The web client, served at /play (engine compiled to WebAssembly + the React app).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS web
RUN apt-get update && apt-get install -y --no-install-recommends unzip && rm -rf /var/lib/apt/lists/* \
    && curl -fsSL https://bun.sh/install | BUN_INSTALL=/usr/local bash
WORKDIR /src
COPY Inis.Core/ Inis.Core/
COPY Inis.Wasm/ Inis.Wasm/
COPY web/ web/
RUN cd web && bun install --frozen-lockfile && VITE_BASE=/play/ bun run build \
    && chmod -R a+rX,go-w dist

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
COPY --from=web /src/web/dist ./play

# Non-root on 8080; the reverse proxy terminates TLS upstream. Works with a read-only root
# filesystem (keys/temp go to /tmp, mount a tmpfs there).
ENV ASPNETCORE_URLS=http://+:8080 \
    INIS_HEALTH_PORT=8080 \
    DOTNET_gcServer=0
USER app
EXPOSE 8080
# The runtime image ships neither wget nor curl: the server binary probes itself.
HEALTHCHECK --interval=15s --timeout=5s --start-period=20s --retries=5 \
  CMD ["dotnet", "/app/INISServer.dll", "--healthcheck"]
ENTRYPOINT ["dotnet", "INISServer.dll"]
