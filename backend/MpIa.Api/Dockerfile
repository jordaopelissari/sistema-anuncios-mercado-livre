# Build + runtime da API .NET 8
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY MpIa.Api.csproj ./
RUN dotnet restore
COPY . ./
RUN dotnet publish -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
# O documento do mock entra na imagem: na primeira subida (banco vazio)
# a API importa data/mock.json para o PostgreSQL.
COPY --from=build /src/mock.json ./mock.json
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "MpIa.Api.dll"]
