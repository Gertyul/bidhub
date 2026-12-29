FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /repo
COPY Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/BidHub.Api/BidHub.Api.csproj src/BidHub.Api/
COPY src/BidHub.Realtime/BidHub.Realtime.csproj src/BidHub.Realtime/
COPY src/BidHub.Worker/BidHub.Worker.csproj src/BidHub.Worker/
COPY src/Modules/Catalog/BidHub.Catalog.csproj src/Modules/Catalog/
COPY src/Modules/Identity/BidHub.Identity.csproj src/Modules/Identity/
COPY src/Shared/BidHub.Contracts/BidHub.Contracts.csproj src/Shared/BidHub.Contracts/
COPY src/Shared/BidHub.Messaging/BidHub.Messaging.csproj src/Shared/BidHub.Messaging/
COPY src/Shared/BidHub.Persistence/BidHub.Persistence.csproj src/Shared/BidHub.Persistence/
COPY src/Shared/BidHub.Web/BidHub.Web.csproj src/Shared/BidHub.Web/
RUN --mount=type=cache,target=/root/.nuget/packages dotnet restore src/BidHub.Api --use-current-runtime && dotnet restore src/BidHub.Realtime --use-current-runtime && dotnet restore src/BidHub.Worker --use-current-runtime
COPY src src
ARG PROJECT
RUN --mount=type=cache,target=/root/.nuget/packages dotnet publish "src/$PROJECT" --no-restore --use-current-runtime --self-contained false -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
ARG PROJECT
ENV APP_ASSEMBLY="$PROJECT.dll"
WORKDIR /app
COPY --from=build /app .
RUN mkdir /data && chown "$APP_UID" /data
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec dotnet \"$APP_ASSEMBLY\" \"$@\"", "--"]
