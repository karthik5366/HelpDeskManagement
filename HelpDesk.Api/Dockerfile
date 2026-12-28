# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props .editorconfig ./
COPY HelpDesk.Contracts/HelpDesk.Contracts.csproj HelpDesk.Contracts/
COPY HelpDesk.Api/HelpDesk.Api.csproj HelpDesk.Api/
RUN dotnet restore HelpDesk.Api/HelpDesk.Api.csproj

COPY HelpDesk.Contracts/ HelpDesk.Contracts/
COPY HelpDesk.Api/ HelpDesk.Api/
RUN dotnet publish HelpDesk.Api/HelpDesk.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app/publish .
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /data \
    && chown -R $APP_UID:$APP_UID /data

USER $APP_UID
EXPOSE 8080

ENTRYPOINT ["dotnet", "HelpDesk.Api.dll"]
