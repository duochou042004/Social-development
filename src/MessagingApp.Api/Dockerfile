# Multi-stage build for the ASP.NET Core API.
# Build from the repository root. ImageSharp 3.2+ needs the Six Labors license key for the
# Release publish; pass it as a build secret so it never lands in an image layer:
#   docker build --secret id=sixlabors_license_key,env=SIXLABORS_LICENSE_KEY -f src/MessagingApp.Api/Dockerfile -t messaging-api .
#   podman build --secret id=sixlabors_license_key,env=SIXLABORS_LICENSE_KEY -f src/MessagingApp.Api/Dockerfile -t messaging-api .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first (leverages layer caching on unchanged dependencies).
COPY src/MessagingApp.Api/MessagingApp.Api.csproj src/MessagingApp.Api/
RUN dotnet restore src/MessagingApp.Api/MessagingApp.Api.csproj

# Copy the rest of the sources and publish.
COPY src/ src/
RUN --mount=type=secret,id=sixlabors_license_key \
    SIXLABORS_LICENSE_KEY="$(cat /run/secrets/sixlabors_license_key 2>/dev/null)" \
    dotnet publish src/MessagingApp.Api/MessagingApp.Api.csproj \
    -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish ./
# Run as the image's non-root user. /app is root-owned, so give that user the folder the
# default FileSystem media provider writes to (Storage:FileSystemRoot, App_Data/media).
RUN mkdir -p /app/App_Data && chown "$APP_UID" /app/App_Data
USER $APP_UID
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "MessagingApp.Api.dll"]
