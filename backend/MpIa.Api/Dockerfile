# Build + runtime da API .NET 8
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY MpIa.Api.csproj ./
RUN dotnet restore
COPY . ./
# Defesa em profundidade contra o erro MSB4018 visto no Docker:
# se alguma pasta obj/ ou bin/ gerada no Windows (Visual Studio / F5)
# escapar para o contexto de build, ela traz um project.assets.json
# com a pasta de fallback C:\Program Files\Microsoft Visual
# Studio\Shared\NuGetPackages, que não existe no Linux. O
# .dockerignore já exclui essas pastas do contexto; aqui apagamos
# qualquer resto e o publish refaz o restore dentro do Linux — por
# isso NÃO usamos mais --no-restore.
RUN rm -rf obj bin && dotnet publish -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
# O documento do mock entra na imagem: na primeira subida (banco vazio)
# a API importa data/mock.json para o PostgreSQL.
COPY --from=build /src/mock.json ./mock.json
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "MpIa.Api.dll"]
