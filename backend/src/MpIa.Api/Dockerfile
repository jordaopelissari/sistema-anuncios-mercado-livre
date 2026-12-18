# Build + runtime da API .NET 10 (DDD: Domain / Repository / Service / Api)
#
# Contexto de build: a RAIZ do repositório (ver docker-compose.app.yml) —
# o Dockerfile precisa dos SQL de database/ além do backend/.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY backend/ ./backend/
COPY database/ ./database/
WORKDIR /src/backend
# Defesa em profundidade contra o erro MSB4018 visto no Docker:
# se alguma pasta obj/ ou bin/ gerada no Windows (Visual Studio / F5)
# escapar para o contexto de build, ela traz um project.assets.json
# com a pasta de fallback C:\Program Files\Microsoft Visual
# Studio\Shared\NuGetPackages, que não existe no Linux. O
# .dockerignore já exclui essas pastas do contexto; aqui apagamos
# qualquer resto e o publish refaz o restore dentro do Linux.
RUN rm -rf src/*/obj src/*/bin && dotnet publish src/MpIa.Api/MpIa.Api.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
# Pasta das chaves de Data Protection: em produção um volume nomeado é
# montado aqui (docker-compose.prod.yml) e herda dono/permissão desta
# pasta da imagem — precisa nascer gravável pelo usuário app (1654),
# senão a API não consegue persistir o anel de chaves.
RUN mkdir -p /app/data-protection-keys \
 && chown 1654:1654 /app/data-protection-keys \
 && chmod 700 /app/data-protection-keys
# Os SQL do banco viajam na imagem: o bootstrap da subida executa
# schema.sql + procedures.sql e semeia o banco vazio com o seed.sql.
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "MpIa.Api.dll"]
