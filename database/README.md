# Banco de dados — PostgreSQL

## Arquivos

| Arquivo | O que é |
|---|---|
| `schema.sql` | O DDL completo (tabelas, chaves, índices). **Gerado do modelo EF Core** da API (`dotnet run -- --schema-sql` dentro de `backend/MpIa.Api`) — não edite na mão; mude a entidade e regenere. |
| `seed.sql` | Os dados iniciais, gerados do `data/mock.json` atual: configurações, 3 lojas, usuários com as liberações, credenciais (só hash), 80 anúncios e a base de consulta por código. |

## Como o banco nasce

- **Com Docker:** o `docker-compose.infra.yml` monta os dois arquivos em
  `/docker-entrypoint-initdb.d/` do Postgres — rodam sozinhos, em ordem,
  na primeira subida (volume vazio).
- **Sem Docker:** `psql -d mpia -f database/schema.sql` e depois
  `psql -d mpia -f database/seed.sql`.
- **Pela API:** se o banco estiver vazio na subida, a API cria as tabelas
  (EF `EnsureCreated`) e importa o `data/mock.json` — mesmo resultado.

## Tabelas

| Tabela | Conteúdo |
|---|---|
| `lojas` | As empresas (multi-empresa). Banner, super usuário de controle, limites de fotos e índice da IA são POR LOJA. |
| `anuncios` | Produtos/anúncios de uma loja: funil (`fotos → cadastro → revisao → publicado/pausado/finalizado`), MLB, preço de mercado e retorno da publicação. |
| `liberacoes_usuario` | As 10 flags de liberação de cada usuário DENTRO de cada loja (único por loja+usuário). |
| `credenciais` | Login de cada pessoa: username, loja, papel (`admin`/`comum`) e **só o hash da senha** (SHA-256 de `painel-ml-mvp-v1:senha` — mesma fórmula do mock, então as senhas atuais valem). |
| `solicitacoes_credencial` | Pedidos de troca de senha/login aguardando aprovação do admin. |
| `configuracoes` | Linha única: campo inicial do cadastro, aparência, template HTML da identidade (+versão), taxa de vendas, itens por página da lista de cards (10/20/50) e o interruptor do mock/endpoints. |
| `catalogo_consulta` | Base simples de consulta por SKU/código de barras. |
| `arquivos` | Arquivos que o backend envia ao front, **em base64**: o logo personalizado do banner (`logos/...`), os logos padrão (`logos-padrao/...`) e as **fotos de exemplo dos anúncios** (`fotos/<photo_key>`, com `mime_type`). O seed já traz as 18 imagens; a API serve cada uma em `GET /arquivos/<key>`. O front nunca grava arquivo. |

## Acessos semeados

- `admin` / `admin` — admin da plataforma.
- `otavio`, `jordao`, `jose` (União), `douglas`, `joao` (Istranhu) — senha provisória `user`.
- Senha nova é sempre GERADA pelo backend (troca o hash na hora) e avisada
  uma única vez na resposta da action — nunca enviada por e-mail.
