# Streamable HTTP server image. Mock mode by default; pass BusinessCentral__* env vars for Live.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props IntegrationHub.slnx ./
COPY src/ src/
RUN dotnet publish src/IntegrationHub.McpServer -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "integration-hub-mcp.dll"]
