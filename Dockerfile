# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json ./
COPY apps/api/API/API.csproj apps/api/API/
COPY apps/api/Application/Application.csproj apps/api/Application/
COPY apps/api/Domain/Domain.csproj apps/api/Domain/
COPY apps/api/Persistence/Persistence.csproj apps/api/Persistence/

RUN dotnet restore apps/api/API/API.csproj

COPY apps/api/API/ apps/api/API/
COPY apps/api/Application/ apps/api/Application/
COPY apps/api/Domain/ apps/api/Domain/
COPY apps/api/Persistence/ apps/api/Persistence/

RUN dotnet publish apps/api/API/API.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN mkdir -p /data && chown "$APP_UID" /data

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

USER $APP_UID

ENTRYPOINT ["dotnet", "API.dll"]
