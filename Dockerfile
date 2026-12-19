# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY src/CartApi/CartApi.csproj src/CartApi/
RUN dotnet restore src/CartApi/CartApi.csproj

COPY src/CartApi/ src/CartApi/
RUN dotnet publish src/CartApi/CartApi.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV ConnectionStrings__CartDb="Data Source=/data/cart.db"
EXPOSE 8080

RUN mkdir -p /data
COPY --from=build /app/publish ./

HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
  CMD curl -fsS http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "CartApi.dll"]
