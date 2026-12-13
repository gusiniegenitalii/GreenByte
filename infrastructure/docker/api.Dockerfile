FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY apps/api ./apps/api
RUN dotnet publish apps/api/Greenbyte.Api/Greenbyte.Api.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
# Worker запускается API как отдельный процесс: проверяем, что он на месте.
# Worker — отдельный процесс; Sdk.xml — документация API для подсказок редактора (языковой сервер).
RUN test -f Greenbyte.Worker.dll && test -f Greenbyte.Worker.runtimeconfig.json && test -f Greenbyte.Sdk.xml
ENV ASPNETCORE_URLS=http://+:8080
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Greenbyte.Api.dll"]
