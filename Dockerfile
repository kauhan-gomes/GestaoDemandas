# syntax=docker/dockerfile:1

# 1) Build do frontend Angular (produção, fontes e ícones locais, sem scripts pós-instalação)
FROM node:24-alpine AS frontend-build
WORKDIR /src/frontend
COPY packages/ /src/packages/
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci --ignore-scripts
COPY frontend/ ./
RUN npm run build

# 2) Build e publicação da API .NET 10 com o Angular embutido em wwwroot
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend-build
WORKDIR /src/backend
COPY .editorconfig /src/.editorconfig
COPY packages/ /src/packages/
COPY backend/nuget.config backend/Directory.Build.props backend/GestaoDemandas.slnx ./
COPY backend/src/GestaoDemandas.Domain/GestaoDemandas.Domain.csproj src/GestaoDemandas.Domain/
COPY backend/src/GestaoDemandas.Application/GestaoDemandas.Application.csproj src/GestaoDemandas.Application/
COPY backend/src/GestaoDemandas.Infrastructure/GestaoDemandas.Infrastructure.csproj src/GestaoDemandas.Infrastructure/
COPY backend/src/GestaoDemandas.Api/GestaoDemandas.Api.csproj src/GestaoDemandas.Api/
RUN dotnet restore src/GestaoDemandas.Api/GestaoDemandas.Api.csproj

COPY backend/src/ src/
COPY --from=frontend-build /src/frontend/dist/gestao-demandas-web/browser/ src/GestaoDemandas.Api/wwwroot/
RUN dotnet publish src/GestaoDemandas.Api/GestaoDemandas.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# 3) Runtime mínimo, não-root (chiseled-extra inclui ICU + tzdata para pt-BR e America/Sao_Paulo)
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS runtime
WORKDIR /app
COPY --from=backend-build /app/publish ./

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "GestaoDemandas.Api.dll"]
