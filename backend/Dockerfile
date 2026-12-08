# The API image. Build it with this folder as context: docker build backend
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source

# Restore before copying the sources, so that the packages stay cached while only code changes.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/TaskManager.Api/TaskManager.Api.csproj src/TaskManager.Api/
COPY src/TaskManager.Application/TaskManager.Application.csproj src/TaskManager.Application/
COPY src/TaskManager.Domain/TaskManager.Domain.csproj src/TaskManager.Domain/
COPY src/TaskManager.Infrastructure/TaskManager.Infrastructure.csproj src/TaskManager.Infrastructure/
RUN dotnet restore src/TaskManager.Api

COPY src/ src/
RUN dotnet publish src/TaskManager.Api --configuration Release --no-restore --output /app

# Chiseled: no shell or package manager. "extra" adds the ICU libraries that SqlClient needs.
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "TaskManager.Api.dll"]
