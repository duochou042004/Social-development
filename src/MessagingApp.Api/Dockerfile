# Multi-stage build for the ASP.NET Core API.
# Build from the repository root:
#   docker build -f src/MessagingApp.Api/Dockerfile -t messaging-api .
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Restore first (leverages layer caching on unchanged dependencies).
COPY src/MessagingApp.Api/MessagingApp.Api.csproj src/MessagingApp.Api/
RUN dotnet restore src/MessagingApp.Api/MessagingApp.Api.csproj

# Copy the rest of the sources and publish.
COPY src/ src/
RUN dotnet publish src/MessagingApp.Api/MessagingApp.Api.csproj \
    -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish ./
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "MessagingApp.Api.dll"]
