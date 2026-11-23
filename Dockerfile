# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["RelayFox.API.csproj", "Directory.Build.props", "Directory.Packages.props", "global.json", "./"]
RUN dotnet restore "./RelayFox.API.csproj"
COPY . .
RUN dotnet publish "./RelayFox.API.csproj" -c $BUILD_CONFIGURATION -o /app/publish --no-restore /p:UseAppHost=false

# ---- runtime ----
# Imagem aspnet (sem SDK); roda como o usuário não-root "app" embutido na imagem.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
COPY --from=build --chown=$APP_UID /app/publish .
USER $APP_UID
# A imagem de runtime não tem curl/wget: o probe usa /dev/tcp do bash contra /health/live.
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /health/live HTTP/1.1\\r\\nHost: localhost\\r\\nConnection: close\\r\\n\\r\\n' >&3 && head -n1 <&3 | grep -q ' 200 '"]
ENTRYPOINT ["dotnet", "RelayFox.API.dll"]
