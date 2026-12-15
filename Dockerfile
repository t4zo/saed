# https://hub.docker.com/_/microsoft-dotnet
FROM mcr.microsoft.com/dotnet/sdk:6.0 AS build
# 2.1.175 é a última versão do LibMan CLI que roda no SDK 6.0 (as 3.x exigem .NET 8)
RUN dotnet tool install -g Microsoft.Web.LibraryManager.Cli --version 2.1.175
WORKDIR /var/www/app

ENV ASPNETCORE_URLS=http://*:$PORT
ENV PATH="$PATH:/root/.dotnet/tools"

# copy csproj and restore as distinct layers
COPY "*.sln" .
COPY "./tests/UnitTests/*.csproj" "./tests/UnitTests/"
COPY "./src/SAED.Api/*.csproj" "./src/SAED.Api/"
COPY "./src/SAED.Core/*.csproj" "./src/SAED.Core/"
COPY "./src/SAED.Persistence/*.csproj" "./src/SAED.Persistence/"
COPY "./src/SAED.Web/*.csproj" "./src/SAED.Web/"
RUN dotnet restore

# copy everything else and build app
COPY . .
WORKDIR /var/www/app/src/SAED.Web
RUN libman restore
RUN sed -i -e 's/T.wrapper.querySelector(".dataTable-input")/document.querySelector(".dataTable-custom-input")/g' wwwroot/libs/vanilla-datatables/dist/vanilla-dataTables.min.js

FROM build AS publish
WORKDIR /var/www/app/src/SAED.Web
RUN dotnet build -c Release --no-restore
RUN dotnet publish -c Release --no-build -o /var/www/app/publish

# final stage/image
FROM mcr.microsoft.com/dotnet/aspnet:6.0
LABEL maintainer="Tacio de Souza Campos"
WORKDIR /var/www/app
COPY --from=publish /var/www/app/publish .
# Commit da imagem, servido em /version.txt (usado pelo CI/CD para confirmar o deploy)
ARG GIT_SHA=dev
RUN echo "$GIT_SHA" > wwwroot/version.txt
ENTRYPOINT ["dotnet", "SAED.Web.dll"]
