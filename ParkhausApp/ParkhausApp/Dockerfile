# Base Runtime Image
FROM mcr.microsoft.com/dotnet/runtime:9.0 AS base
WORKDIR /app

# Build Stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Nur die Projektdatei kopieren und restore ausführen
COPY ["ParkhausApp.csproj", "./"]
RUN dotnet restore "./ParkhausApp.csproj"

# Restlichen Code kopieren und bauen
COPY . .
RUN dotnet build "./ParkhausApp.csproj" -c $BUILD_CONFIGURATION -o /app/build

# Publish Stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./ParkhausApp.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# Final Stage
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "ParkhausApp.dll"]
