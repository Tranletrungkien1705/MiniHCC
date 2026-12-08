FROM node:22-alpine AS ui-build
WORKDIR /ui
COPY clientapp/package*.json ./
RUN npm ci
COPY clientapp/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY MiniHCC.csproj ./
COPY Platform/VinaCore.Core/VinaCore.Core.csproj ./Platform/VinaCore.Core/
RUN dotnet restore MiniHCC.csproj
COPY . .
COPY --from=ui-build /wwwroot ./wwwroot
RUN dotnet publish MiniHCC.csproj -c Release -o /app/publish -p:UseAppHost=false -p:LangVersion=12.0

FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update && apt-get install -y --no-install-recommends libfontconfig1 fonts-dejavu-core && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish ./
ENV DOTNET_PROCESSOR_COUNT=1 \
    DOTNET_GCServer=0 \
    DOTNET_GCHeapHardLimit=0x10000000 \
    DOTNET_TieredPGO=0 \
    DOTNET_hostBuilder__reloadConfigOnChange=false \
    ASPNETCORE_ENVIRONMENT=Production \
    PORT=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "MiniHCC.dll"]
