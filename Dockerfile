# Builds the API. Secrets are never put in here: give them to the container as environment variables.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source
# The packages are restored first, so that a change in the code does not download them again.
COPY global.json Directory.Build.props ./
COPY src/SchoolPortal.Api/SchoolPortal.Api.csproj src/SchoolPortal.Api/
RUN dotnet restore src/SchoolPortal.Api
COPY src/ src/
RUN dotnet publish src/SchoolPortal.Api --no-restore -c Release -o /app -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
# Not root, so that a break-in can do less.
USER $APP_UID
EXPOSE 8080
# Render says which port to use in PORT. Anything after the image name goes to the API, such as: migrate
ENTRYPOINT ["sh", "-c", "export ASPNETCORE_HTTP_PORTS=${PORT:-8080}; exec dotnet SchoolPortal.Api.dll \"$@\"", "--"]
