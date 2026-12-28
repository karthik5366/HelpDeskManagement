# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props .editorconfig ./
COPY HelpDesk.Contracts/HelpDesk.Contracts.csproj HelpDesk.Contracts/
COPY HelpDesk.Mvc/HelpDesk.Mvc.csproj HelpDesk.Mvc/
RUN dotnet restore HelpDesk.Mvc/HelpDesk.Mvc.csproj

COPY HelpDesk.Contracts/ HelpDesk.Contracts/
COPY HelpDesk.Mvc/ HelpDesk.Mvc/
RUN dotnet publish HelpDesk.Mvc/HelpDesk.Mvc.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app/publish .

USER $APP_UID
EXPOSE 8080

ENTRYPOINT ["dotnet", "HelpDesk.Mvc.dll"]
