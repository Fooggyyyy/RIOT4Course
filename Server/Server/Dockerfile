# Multi-stage build for Delivery Server (.NET 10)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Server/Entitys/Entitys.csproj Server/Entitys/
COPY Server/Infastructure/Infastructure.csproj Server/Infastructure/
COPY Server/Server/Server.csproj Server/Server/
RUN dotnet restore Server/Server/Server.csproj

COPY Server/Entitys/ Server/Entitys/
COPY Server/Infastructure/ Server/Infastructure/
COPY Server/Server/ Server/Server/
RUN dotnet publish Server/Server/Server.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Docker
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Server.dll"]
