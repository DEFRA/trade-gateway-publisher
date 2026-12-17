# Base dotnet image
FROM mcr.microsoft.com/dotnet/aspnet:11.0.1 AS base
WORKDIR /app

# Add curl to template.
# CDP PLATFORM HEALTHCHECK REQUIREMENT
# Remove Pebble (unused service manager in the Ubuntu base image) whose embedded
# Go stdlib is flagged as vulnerable. Not managed by dpkg, so apt can't patch it.
RUN apt update && \
    apt upgrade -y && \
    apt install curl -y && \
    apt-get clean && \
    rm -rf /var/lib/apt/lists/* && \
    rm -f /usr/bin/pebble && \
    rm -rf /var/lib/pebble

# Build stage image
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Restore tools
COPY .config/dotnet-tools.json .config/dotnet-tools.json
COPY .csharpierrc .csharpierrc
COPY .csharpierignore .csharpierignore

RUN dotnet tool restore

# Copy solution and project files for restore

COPY src/TradeGatewayPublisher/TradeGatewayPublisher.csproj src/TradeGatewayPublisher/TradeGatewayPublisher.csproj
COPY src/Infrastructure/Infrastructure.csproj src/Infrastructure/Infrastructure.csproj
COPY tests/Infrastructure.Tests/Infrastructure.Tests.csproj tests/Infrastructure.Tests/Infrastructure.Tests.csproj
COPY tests/TradeGatewayPublisher.Tests/TradeGatewayPublisher.Tests.csproj tests/TradeGatewayPublisher.Tests/TradeGatewayPublisher.Tests.csproj
COPY tests/TradeGatewayPublisher.IntegrationTests/*.csproj tests/TradeGatewayPublisher.IntegrationTests/
COPY tests/Testing/Testing.csproj tests/Testing/Testing.csproj

COPY TradeGatewayPublisher.sln TradeGatewayPublisher.sln
COPY Directory.Build.props Directory.Build.props

COPY NuGet.config NuGet.config
ARG DEFRA_NUGET_PAT

RUN dotnet restore

# Copy source code
COPY src/TradeGatewayPublisher src/TradeGatewayPublisher
COPY src/Infrastructure src/Infrastructure
COPY tests/Infrastructure.Tests tests/Infrastructure.Tests
COPY tests/TradeGatewayPublisher.Tests tests/TradeGatewayPublisher.Tests
COPY tests/TradeGatewayPublisher.IntegrationTests tests/TradeGatewayPublisher.IntegrationTests
COPY tests/Testing tests/Testing

# Check code formatting
RUN dotnet csharpier check .

# unit test and code coverage (exclude integration tests)
RUN dotnet test --no-restore --filter "Category!=IntegrationTest"

FROM build AS publish
RUN dotnet publish src/TradeGatewayPublisher -c Release -o /app/publish /p:UseAppHost=false


ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true

# Final production image
FROM base AS final
WORKDIR /app

COPY --from=publish /app/publish .

# The aspnet base image sets ASPNETCORE_HTTP_PORTS=8080. With ASPNETCORE_URLS also set, Kestrel
# ignores the ports and logs a warning, so bind via URLS only. A URLS value set at deploy time still wins.
ENV ASPNETCORE_HTTP_PORTS=
ENV ASPNETCORE_URLS=http://+:8085

EXPOSE 8085
USER app
ENTRYPOINT ["dotnet", "TradeGatewayPublisher.dll"]

