# O SAED.Api não é publicado hoje (o deploy usa o Dockerfile da raiz, com o SAED.Web).
# Construir a partir da raiz do repositório: docker build -f src/SAED.Api/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/SAED.Api/SAED.Api.csproj src/SAED.Api/
COPY src/SAED.Core/SAED.Core.csproj src/SAED.Core/
COPY src/SAED.Persistence/SAED.Persistence.csproj src/SAED.Persistence/
RUN dotnet restore src/SAED.Api/SAED.Api.csproj
COPY . .
RUN dotnet publish src/SAED.Api/SAED.Api.csproj -c Release --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
LABEL maintainer="Tacio de Souza Campos"
WORKDIR /app
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "SAED.Api.dll"]
