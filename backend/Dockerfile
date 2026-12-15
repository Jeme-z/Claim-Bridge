FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY ClaimBridge.sln ./
COPY src/ClaimBridge.Domain/ClaimBridge.Domain.csproj src/ClaimBridge.Domain/
COPY src/ClaimBridge.Application/ClaimBridge.Application.csproj src/ClaimBridge.Application/
COPY src/ClaimBridge.Infrastructure/ClaimBridge.Infrastructure.csproj src/ClaimBridge.Infrastructure/
COPY src/ClaimBridge.Api/ClaimBridge.Api.csproj src/ClaimBridge.Api/
COPY tests/ClaimBridge.UnitTests/ClaimBridge.UnitTests.csproj tests/ClaimBridge.UnitTests/
COPY tests/ClaimBridge.IntegrationTests/ClaimBridge.IntegrationTests.csproj tests/ClaimBridge.IntegrationTests/

RUN dotnet restore ClaimBridge.sln

COPY src/ src/
RUN dotnet publish src/ClaimBridge.Api/ClaimBridge.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

RUN mkdir -p /app/storage/documents && chown -R $APP_UID:$APP_UID /app/storage
USER $APP_UID

COPY --from=build /app/publish ./

EXPOSE 8080

ENTRYPOINT ["dotnet", "ClaimBridge.Api.dll"]
