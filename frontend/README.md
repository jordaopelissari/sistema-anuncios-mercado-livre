# Front React — projeto apartado do backend

Este front é um projeto **apartado** da solução C# (`../backend/SistemaAnuncios.slnx`,
só backend). Ele vive no mesmo repositório, mas roda e é publicado sozinho.

## Como roda

```bash
npm install
npm run dev        # http://localhost:5173
npm run typecheck  # tsc --noEmit
npm run build      # build de produção em dist/
npm run preview    # serve o build em http://localhost:5173
```

O backend precisa estar no ar: API em http://localhost:5080, Keycloak em
http://localhost:8080 (ver o README da raiz para subir tudo com Docker).

## Base URL da API — sem rebuild

A base URL da API é resolvida em tempo de execução, nesta ordem:

1. a base URL trocada na tela **Integração** do admin (salva no navegador);
2. `public/config.json` (servido junto com o front — edite o arquivo e
   recarregue; no Docker, o compose monta ele por cima do `dist/`);
3. `VITE_API_BASE_URL` (padrão inicial da build, `.env`);
4. `http://localhost:5080`.

O mesmo vale para o Keycloak (`keycloakUrl` no `config.json` /
`VITE_KEYCLOAK_URL`). Para apontar para outra API, basta trocar a base URL
— não é preciso rebuildar o front nem mexer no código.

O `config.json` versionado não traz `apiBaseUrl`/`keycloakUrl` de propósito:
em produção (Cloudflare Pages) valem as variáveis de build
`VITE_API_BASE_URL=https://api.farolml.com.br` e
`VITE_KEYCLOAK_URL=https://auth.farolml.com.br`; no dev local valem o
`.env`/Docker ou o padrão localhost. Adicionar as chaves ao `config.json`
continua sendo o override em tempo de execução.

## Como fala com o backend

- **REST**: cada tela chama a sua rota (`/api/anuncios`, `/api/lojas`,
  `/api/configuracoes`, …) — não existe mais uma única chamada para tudo.
  O cliente está em `src/api/client.ts` e os tipos do protocolo em
  `src/api/types.ts`.
- **Login**: a página de login é a do Keycloak (realm MP-IA, client
  `mpia-front`, PKCE). O front guarda o access token (+ refresh token) na
  sessão do navegador e envia `Authorization: Bearer` em cada chamada.
  "Esqueci minha senha" abre a recuperação do Keycloak, que envia o
  e-mail (em dev, MailHog em http://localhost:8025).
- **Antiforgery**: `GET /antiforgery/token` na primeira escrita, token
  guardado só em memória e enviado no header `X-XSRF-TOKEN`, com
  `credentials: include`.
- **Sem mock**: não existe mais dado simulado no front — tudo vem do
  Postgres, semeado pelo `database/seed.sql` quando o compose sobe.
