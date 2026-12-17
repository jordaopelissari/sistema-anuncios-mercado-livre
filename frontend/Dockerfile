# Front React + Vite — imagem do serviço "front" do docker-compose.
#
# COMO RODA: build de produção servido pelo `vite preview`, NÃO mais o
# servidor de desenvolvimento do Vite.
#
# Por quê: no `vite dev` o esbuild roda como um serviço em segundo plano
# dentro do container e, no Docker, ele morria ("[plugin:vite:esbuild]
# The service is no longer running", overlay vermelho em localhost:5173)
# — o dev server ficava inutilizável e só voltava com rebuild/restart.
# No build de produção o esbuild roda uma única vez, na construção da
# imagem, e o `preview` só serve arquivos estáticos: não há serviço de
# esbuild em execução, não há watcher de arquivos e o consumo de memória
# é mínimo. O endereço continua o mesmo: http://localhost:5173.
#
# BASE URL EM TEMPO DE EXECUÇÃO (etapa 32): a base URL da API NÃO é mais
# congelada no build. O `public/config.json` vai para o `dist/` no build
# (padrão: http://localhost:5080 / Keycloak http://localhost:8080) e o
# compose monta um config.json por cima dele (volume em
# docker-compose.app.yml) — trocar a base URL é trocar o arquivo, sem
# rebuild. O ARG abaixo só define o padrão INICIAL embutido no build;
# a tela Integração do admin pode trocar a base URL no navegador, por
# cima de tudo isso.
#
# Imagem base `node:22-slim` (glibc) em vez de `node:22-alpine` (musl):
# o binário do esbuild é nativo e o Alpine já deu problema com ele;
# no slim o build usa o mesmo binário do ambiente de desenvolvimento.
#
# O fluxo do Visual Studio NÃO muda: lá o F5 continua com `npm run dev`.
FROM node:22-slim AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . ./
ARG VITE_API_BASE_URL=http://localhost:5080
ARG VITE_KEYCLOAK_URL=http://localhost:8080
ARG VITE_SENTRY_DSN=
ENV VITE_API_BASE_URL=${VITE_API_BASE_URL}
ENV VITE_KEYCLOAK_URL=${VITE_KEYCLOAK_URL}
ENV VITE_SENTRY_DSN=${VITE_SENTRY_DSN}
RUN npm run build
# Carimbo do build servido: conferir em /build-stamp.txt qual imagem
# está no ar quando a tela parecer antiga depois de um rebuild.
RUN date -u +%FT%TZ > dist/build-stamp.txt

FROM node:22-slim
WORKDIR /app
# O `vite preview` precisa do próprio Vite (devDependency), por isso o
# node_modules vem da etapa de build em vez de um install só de produção.
COPY --from=build /app/node_modules ./node_modules
COPY --from=build /app/dist ./dist
COPY --from=build /app/package.json ./package.json
# Sem o vite.config.ts na imagem final, o preview roda SEM a nossa
# configuração — inclusive o Cache-Control: no-store que impede o
# navegador de servir o index.html antigo (com título e assets da
# identidade anterior) depois de um rebuild. Era o elo que faltava:
# o header existia no repo, mas nunca chegava ao container.
COPY --from=build /app/vite.config.ts ./vite.config.ts
EXPOSE 5173
CMD ["npx", "vite", "preview", "--host", "0.0.0.0", "--port", "5173"]
