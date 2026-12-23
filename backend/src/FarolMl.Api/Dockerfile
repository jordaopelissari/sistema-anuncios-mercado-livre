FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY backend/ ./backend/
COPY database/ ./database/
WORKDIR /src/backend
RUN rm -rf src/*/obj src/*/bin \
 && dotnet publish src/FarolMl.Api/FarolMl.Api.csproj -c Release -o /app \
 && dotnet publish src/FarolMl.Worker/FarolMl.Worker.csproj -c Release -o /app/worker

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
RUN mkdir -p /app/data-protection-keys /app/logs \
 && chown 1654:1654 /app/data-protection-keys /app/logs \
 && chmod 700 /app/data-protection-keys
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "FarolMl.Api.dll"]
