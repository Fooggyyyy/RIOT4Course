# Multi-stage build for Delivery Client (.NET 10)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Client/Client/Client.csproj Client/Client/
RUN dotnet restore Client/Client/Client.csproj

COPY Client/Client/ Client/Client/
RUN dotnet publish Client/Client/Client.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
ENV DELIVERY_SERVER_URL=http://server:8080
ENV DELIVERY_CLIENT_ID=docker-client
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Client.dll"]
