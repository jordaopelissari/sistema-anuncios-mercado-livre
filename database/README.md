# Banco de dados — PostgreSQL (etapa 32: sem mock, só procedures)

## Arquivos

| Arquivo | O que é |
|---|---|
| `schema.sql` | O DDL completo (tabelas, chaves, índices). **Idempotente** (`IF NOT EXISTS`) — pode rodar de novo; também faz o upgrade de volumes antigos e remove as colunas do mock (`configuracoes.mock_ativo`, `api_endpoint`, `mock_endpoint`). |
| `procedures.sql` | **Todas as rotinas do banco.** Nenhum SQL de negócio vive no C#: o backend só chama estas rotinas por nome, via Dapper. `FUNCTION sp_*` para consultas e operações que devolvem linhas; `PROCEDURE sp_*` para comandos (com `INOUT` quando devolvem um valor, ex.: o id criado). `CREATE OR REPLACE` em tudo — rodar de novo só atualiza. |
| `seed.sql` | Os dados iniciais — **os mesmos da etapa 31, sem nada do mock**: configurações, 3 lojas, 5 liberações de usuário, 6 credenciais (só hash), **340 anúncios** (300 União + 40 Istranhu), 6 itens de catálogo e 18 arquivos base64 (logos + fotos de exemplo). Idempotente (`ON CONFLICT DO NOTHING`). |

## Como o banco nasce

- **Com Docker:** o `docker-compose.infra.yml` monta os três arquivos em
  `/docker-entrypoint-initdb.d/` (`01-schema.sql`, `02-procedures.sql`,
  `03-seed.sql`) — rodam sozinhos, em ordem, na primeira subida (volume
  vazio). O seed é inserido **após rodar o compose**, automaticamente.
- **Pela API:** na subida, o bootstrap (`MpIa.Api/DatabaseBootstrap.cs`)
  executa `schema.sql` + `procedures.sql` e, se o banco estiver vazio
  (sem lojas), executa o `seed.sql` — é o que atualiza volumes criados
  por versões antigas e o que semeia um banco vazio fora do Docker.
- **Sem Docker:** `psql -d mpia -f database/schema.sql`,
  `psql -d mpia -f database/procedures.sql` e
  `psql -d mpia -f database/seed.sql`.
- **Recomeçar do zero:** `docker compose -f docker-compose.infra.yml down -v`
  apaga o volume `pgdata`; no próximo `up` o seed roda de novo.

## Tabelas

| Tabela | Conteúdo |
|---|---|
| `lojas` | As empresas (multi-empresa). Banner, super usuário de controle, limites de fotos e índice da IA são POR LOJA. |
| `anuncios` | Produtos/anúncios de uma loja: funil (`fotos → cadastro → revisao → publicado/pausado/finalizado`), MLB, preço de mercado e retorno da publicação. |
| `liberacoes_usuario` | As 10 flags de liberação de cada usuário DENTRO de cada loja (único por loja+usuário). |
| `credenciais` | Base de usuários do painel: username, loja, papel (`admin`/`comum`) e **só o hash da senha** (SHA-256 de `painel-ml-mvp-v1:senha`). O login principal é o Keycloak (ver `docs/ARQUITETURA.md`); esta tabela segue para o cadastro de usuários do painel e para o fallback dev desligado por padrão (`Auth:LegacyLogin`). |
| `solicitacoes_credencial` | Pedidos de troca de senha/login aguardando aprovação do admin. |
| `configuracoes` | Linha única: campo inicial do cadastro, aparência, template HTML da identidade (+versão), taxa de vendas e os quatro tamanhos de paginação (cards 10/20/50, preços 5/10/15, relatórios 10/20/50, republicação 10/20/50). |
| `catalogo_consulta` | Base simples de consulta por SKU/código de barras. |
| `arquivos` | Arquivos que o backend envia ao front, **em base64**: o logo personalizado do banner (`logos/...`), os logos padrão (`logos-padrao/...`) e as **fotos de exemplo dos anúncios** (`fotos/<photo_key>`, com `mime_type`). O seed já traz as 18 imagens; a API serve cada uma em `GET /api/arquivos/<key>`. O front nunca grava arquivo. |

## Acessos semeados (Keycloak, realm MP-IA)

- `admin` / `admin` — admin da plataforma.
- `otavio`, `jordao`, `jose` (União), `douglas`, `joao` (Istranhu) — senha provisória `user`.
- O login é pela **página do Keycloak**; "Esqueci minha senha" envia o
  link de redefinição por e-mail (em dev, o e-mail cai no MailHog em
  http://localhost:8025 — ver o README principal).
- Senha nova de usuário do painel continua GERADA pelo backend (troca o
  hash na hora) e avisada uma única vez na resposta — e o usuário é
  criado também no Keycloak pelo provisionamento da API (ver
  `docs/ARQUITETURA.md`).
