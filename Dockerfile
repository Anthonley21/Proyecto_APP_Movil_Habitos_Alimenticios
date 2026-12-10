# ACT-17 · Imagen de la API para Render (o cualquier servidor con Docker).
# Solo compila la API y sus dos bibliotecas: la app MAUI y las pruebas no entran (ver .dockerignore).
#   docker build -t nutriapp-api .
#   docker run -p 8080:8080 -e ConnectionStrings__NutriApp="..." -e Jwt__Clave="..." nutriapp-api

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS compilar
WORKDIR /src
COPY src/NutriApp.Domain/NutriApp.Domain.csproj src/NutriApp.Domain/
COPY src/NutriApp.Infrastructure/NutriApp.Infrastructure.csproj src/NutriApp.Infrastructure/
COPY src/NutriApp.Api/NutriApp.Api.csproj src/NutriApp.Api/
RUN dotnet restore src/NutriApp.Api/NutriApp.Api.csproj
COPY src/NutriApp.Domain/ src/NutriApp.Domain/
COPY src/NutriApp.Infrastructure/ src/NutriApp.Infrastructure/
COPY src/NutriApp.Api/ src/NutriApp.Api/
RUN dotnet publish src/NutriApp.Api/NutriApp.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=compilar /app .
# Render termina el HTTPS y reenvía por HTTP: con esto la API ve el esquema (https) y la IP reales del cliente
# (la redirección a HTTPS no entra en bucle y el límite de intentos de login sigue siendo por persona).
# ACT-19: «hoy» es el día de Ecuador. Sin esto el servidor usa UTC y desde las 19:00 lo registrado cae en «mañana».
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
    TZ=America/Guayaquil
USER $APP_UID
EXPOSE 8080
# Render indica el puerto en la variable PORT; sin ella, 8080.
ENTRYPOINT ["sh", "-c", "ASPNETCORE_HTTP_PORTS=${PORT:-8080} exec dotnet NutriApp.Api.dll"]
