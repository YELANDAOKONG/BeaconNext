FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Beacon/Beacon.csproj", "Beacon/"]
COPY ["Beacon.Application/Beacon.Application.csproj", "Beacon.Application/"]
COPY ["Beacon.Domain/Beacon.Domain.csproj", "Beacon.Domain/"]
COPY ["Beacon.Infrastructure/Beacon.Infrastructure.csproj", "Beacon.Infrastructure/"]
COPY ["Beacon.Persistence/Beacon.Persistence.csproj", "Beacon.Persistence/"]
RUN dotnet restore "Beacon/Beacon.csproj"
COPY . .
WORKDIR "/src/Beacon"
RUN dotnet build "./Beacon.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Beacon.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Beacon.dll"]
