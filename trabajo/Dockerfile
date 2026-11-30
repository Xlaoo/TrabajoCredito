# ==============================================================================
# DOCKERFILE MULTI-STAGE — CREDIPLUS (ASP.NET CORE 8.0 / LINUX X64)
# Optimizado para despliegues en contenedores Northflank y ejecución sin privilegios de root (Non-root user).
# Incluye dependencias del sistema para procesamiento de audio/voz (ffmpeg).
# ==============================================================================

# ETAPA 1: Runtime base con dependencias del sistema operativo
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base

# Instalación de ffmpeg para normalización de formatos de audio en biometría vocal
RUN apt-get update \
    && apt-get install -y ffmpeg \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
# Exposición del puerto interno estándar de Northflank
EXPOSE 8080

# ETAPA 2: Compilación y publicación del código fuente .NET
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore "trabajo/trabajo.csproj"
RUN dotnet publish "trabajo/trabajo.csproj" -c Release -o /app/publish

# ETAPA 3: Imagen final de producción
FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .

# Creación de directorios para persistencia de adjuntos multimedia y asignación de permisos al usuario seguro 'app'
RUN mkdir -p /app/wwwroot/imagenesChat /app/wwwroot/audiosRegistro \
    && chown -R app:app /app

# Ejecución bajo cuenta sin privilegios de administrador para mitigar riesgos de escalada (Security Best Practice)
USER app

# Enlace de Kestrel en el puerto interno 8080
ENV ASPNETCORE_URLS=http://+:8080

ENTRYPOINT ["dotnet", "trabajo.dll"]