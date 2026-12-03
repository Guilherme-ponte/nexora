# Imagem da API. Rode a partir da pasta backend:
#   docker build -t nexora-api .
# ---------- Etapa 1: compilar ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Nexora.sln ./
COPY src/Nexora.Domain/Nexora.Domain.csproj src/Nexora.Domain/
COPY src/Nexora.Application/Nexora.Application.csproj src/Nexora.Application/
COPY src/Nexora.Infrastructure/Nexora.Infrastructure.csproj src/Nexora.Infrastructure/
COPY src/Nexora.Api/Nexora.Api.csproj src/Nexora.Api/
RUN dotnet restore src/Nexora.Api/Nexora.Api.csproj
COPY src/ src/
RUN dotnet publish src/Nexora.Api/Nexora.Api.csproj -c Release -o /app --no-restore

# ---------- Etapa 2: imagem final, só com o runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER app
# A saúde é verificada pelo orquestrador (Azure Container Apps) na rota /health.
ENTRYPOINT ["dotnet", "Nexora.Api.dll"]
