# The API container (plan step 24). Build from the repository root:
#   docker build -t sugarbags-api .
# The image is published publicly: nothing secret may go into it. Settings and secrets come from
# the environment at runtime (infra/main.bicep).

# ---- the embedding model, downloaded and checksum-verified; cached until models/model.lock changes
FROM --platform=linux/amd64 mcr.microsoft.com/dotnet/sdk:10.0 AS model
WORKDIR /src
COPY tools/get-model.sh tools/
COPY models/model.lock models/
RUN bash tools/get-model.sh

# ---- build
FROM --platform=linux/amd64 mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Project files first, so that restored packages are cached while only code changes.
COPY Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/SugarBags.Api/SugarBags.Api.csproj src/SugarBags.Api/
COPY src/SugarBags.Application/SugarBags.Application.csproj src/SugarBags.Application/
COPY src/SugarBags.Countries/SugarBags.Countries.csproj src/SugarBags.Countries/
COPY src/SugarBags.Domain/SugarBags.Domain.csproj src/SugarBags.Domain/
COPY src/SugarBags.Infrastructure/SugarBags.Infrastructure.csproj src/SugarBags.Infrastructure/
COPY src/SugarBags.Vision/SugarBags.Vision.csproj src/SugarBags.Vision/
COPY src/SugarBags.Worker/SugarBags.Worker.csproj src/SugarBags.Worker/
RUN dotnet restore src/SugarBags.Api/SugarBags.Api.csproj --runtime linux-x64
COPY src/ src/
RUN dotnet publish src/SugarBags.Api/SugarBags.Api.csproj --configuration Release --runtime linux-x64 \
    --self-contained false --no-restore --output /app

# ---- run
FROM --platform=linux/amd64 mcr.microsoft.com/dotnet/aspnet:10.0 AS final
# The database driver looks for this library (Kerberos) when it connects, and complains without it.
RUN apt-get update \
    && apt-get install --yes --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
COPY --from=model /src/models/dinov2-small.onnx models/
# The user without root rights that .NET images provide.
USER $APP_UID
# The port of the .NET images, and of the Container App's ingress. Health probe: GET /health.
EXPOSE 8080
ENTRYPOINT ["dotnet", "SugarBags.Api.dll"]
