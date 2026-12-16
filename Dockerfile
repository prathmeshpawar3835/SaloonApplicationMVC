# Build:  docker build -t salonmitra .
# Not yet built or run by the author (no Docker on the build machine); treat as a starting point and test it first.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props SalonMitra.sln ./
COPY src ./src
RUN dotnet publish src/SalonMitra.Web/SalonMitra.Web.csproj -c Release -o /app --no-self-contained

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS run
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    Storage__Path=/data/uploads \
    Backup__Path=/data/backups \
    DataProtection__Path=/data/keys
VOLUME ["/data"]
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --retries=3 CMD ["dotnet", "SalonMitra.Web.dll", "--probe"]
ENTRYPOINT ["dotnet", "SalonMitra.Web.dll"]
