FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /work
# .dockerignore limits the context to the three projects and SDK settings.
COPY . .
# An optional corporate CA bundle is mounted only during restore.
RUN --mount=type=secret,id=ca-bundle \
    --mount=type=cache,target=/root/.nuget/packages \
    if [ -f /run/secrets/ca-bundle ]; then export SSL_CERT_FILE=/run/secrets/ca-bundle; fi && \
    dotnet restore src/CommonHours.Api --locked-mode && \
    dotnet publish src/CommonHours.Api -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build --chown=app:app /out/ .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "CommonHours.Api.dll"]
