# Front-end: bibliotecas do npm empacotadas com esbuild em wwwroot/dist
FROM node:22-alpine AS assets
WORKDIR /assets
COPY src/SAED.Web/package.json src/SAED.Web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY src/SAED.Web/build.mjs ./
COPY src/SAED.Web/Assets ./Assets
RUN npm run build

# https://hub.docker.com/_/microsoft-dotnet
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /var/www/app

# copy csproj and restore as distinct layers
COPY "*.sln" global.json Directory.Build.props Directory.Packages.props ./
COPY "./tests/UnitTests/*.csproj" "./tests/UnitTests/"
COPY "./tests/IntegrationTests/*.csproj" "./tests/IntegrationTests/"
COPY "./src/SAED.Core/*.csproj" "./src/SAED.Core/"
COPY "./src/SAED.Persistence/*.csproj" "./src/SAED.Persistence/"
COPY "./src/SAED.Web/*.csproj" "./src/SAED.Web/"
RUN dotnet restore

# copy everything else and build app
COPY . .
COPY --from=assets /assets/wwwroot/dist ./src/SAED.Web/wwwroot/dist

FROM build AS publish
WORKDIR /var/www/app/src/SAED.Web
RUN dotnet build -c Release --no-restore
RUN dotnet publish -c Release --no-build -o /var/www/app/publish

# final stage/image
FROM mcr.microsoft.com/dotnet/aspnet:10.0
LABEL maintainer="Tacio de Souza Campos"
WORKDIR /var/www/app
# Desde o .NET 8 a imagem escuta na 8080 por padrão. Mantém a porta 80 usada até agora pelo
# Dokploy/Traefik. Para rodar como usuário sem privilégios (USER app), troque para 8080 aqui
# e na porta do serviço no Dokploy.
ENV ASPNETCORE_HTTP_PORTS=80
COPY --from=publish /var/www/app/publish .
# Commit da imagem, servido em /version.txt (usado pelo CI/CD para confirmar o deploy)
ARG GIT_SHA=dev
RUN echo "$GIT_SHA" > wwwroot/version.txt
ENTRYPOINT ["dotnet", "SAED.Web.dll"]
