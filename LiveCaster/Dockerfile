# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so this layer is cached until the project file changes
COPY LiveCaster.csproj ./
RUN dotnet restore LiveCaster.csproj

COPY . .
RUN dotnet publish LiveCaster.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# The .NET images listen on 8080 by default and include a non-root user
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "LiveCaster.dll"]
