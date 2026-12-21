# Build từ thư mục gốc repo: docker build -f src/LogHub.Api/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Build.targets ./
COPY src/LogHub.Shared/LogHub.Shared.csproj src/LogHub.Shared/
COPY src/Modules/LogHub.Ingestion/LogHub.Ingestion.csproj src/Modules/LogHub.Ingestion/
COPY src/Modules/LogHub.Query/LogHub.Query.csproj src/Modules/LogHub.Query/
COPY src/Modules/LogHub.Management/LogHub.Management.csproj src/Modules/LogHub.Management/
COPY src/Modules/LogHub.Alerting/LogHub.Alerting.csproj src/Modules/LogHub.Alerting/
COPY src/LogHub.Api/LogHub.Api.csproj src/LogHub.Api/
RUN dotnet restore src/LogHub.Api/LogHub.Api.csproj
COPY src/ src/
RUN dotnet publish src/LogHub.Api/LogHub.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
ENV Ingestion__FailedBatchDirectory=/data/failed-batches \
    Serilog__WriteTo__1__Args__path=/data/logs/loghub-.log
RUN mkdir -p /data && chown $APP_UID /data
VOLUME /data
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "LogHub.Api.dll"]
