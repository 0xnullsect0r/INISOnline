# Build the shared engine + server, then run a trimmed runtime image.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy only what the server needs (server references Inis.Core).
COPY Inis.Core/ Inis.Core/
COPY INISServer/ INISServer/

RUN dotnet restore INISServer/INISServer.csproj
RUN dotnet publish INISServer/INISServer.csproj -c Release -o /app /p:UseAppHost=false \
    && chmod -R a+rX,go-w /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./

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
