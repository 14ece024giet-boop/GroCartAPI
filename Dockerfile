# Build Stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["GroCartAPI.csproj", "./"]
RUN dotnet restore "GroCartAPI.csproj"

COPY . .
RUN dotnet build "GroCartAPI.csproj" -c Release -o /app/build
RUN dotnet publish "GroCartAPI.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime Stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 80
EXPOSE 443
EXPOSE 8080

ENV DOTNET_USE_POLLING_FILE_WATCHER=true

COPY --from=build /app/publish .
COPY wwwroot ./wwwroot
COPY seed_catalog.sql ./
ENTRYPOINT ["dotnet", "GroCartAPI.dll"]
