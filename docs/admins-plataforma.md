# Admins da plataforma

Desde 2026-12-18 o admin genérico `admin` (realm MP-IA) foi aposentado.
Os dois admins principais da plataforma são contas **separadas** das
contas de loja:

| Usuário | E-mail | Papel |
|---|---|---|
| `otavio.admin` | otavioafc@gmail.com | admin da plataforma |
| `jordao.admin` | jorspaum@hotmail.com | admin da plataforma |

O `otavio` (super usuário da União) e o `jordao` (usuário comum da
União) continuam existindo do mesmo jeito — admin da plataforma é
outra conta, com outra senha, para não misturar o poder de administrar
todas as lojas com o uso diário dentro de uma loja. O login aceita o
usuário ou o e-mail.

O usuário master do console do Keycloak (realm `master`) é outra
coisa: é a conta de emergência do próprio Keycloak e também a conta
que a API/Worker usam para provisionar usuários. O nome vem de
`KEYCLOAK_ADMIN_USERNAME` no ambiente (padrão `administradorFarol`
quando a variável não existe; pode ser um GUID) e a senha de
`KEYCLOAK_ADMIN_PASSWORD`. Ele não é admin do FarolML e não entra no
painel. Atenção: em banco do Keycloak já existente, mudar
`KEYCLOAK_ADMIN_USERNAME` **não renomeia** o master já criado — ou a
variável continua igual ao usuário existente, ou o novo master é
criado antes no realm `master` com a mesma senha. Em banco zerado, o
master nasce com o nome da variável (ou `administradorFarol`).

## Senha: nada no git

Nenhuma senha dos dois admins existe no repositório. O import do
realm traz as contas sem credencial, com a ação obrigatória de
definir senha (`UPDATE_PASSWORD`); o job `keycloak-realm-theme`
reconcilia em toda subida da infra. No primeiro deploy, escolha um
caminho:

1. **Por ambiente (recomendado):** no `.env` da VPS, preencha
   `PLATFORM_ADMIN_OTAVIO_PASSWORD` e `PLATFORM_ADMIN_JORDAO_PASSWORD`
   com senhas temporárias fortes, diferentes entre si. Na subida da
   infra, o job `keycloak-realm-theme` garante as contas e aplica
   essas senhas como **temporárias** em quem ainda **não tem
   credencial de senha** — vale para conta recém-criada pelo job e
   para conta vinda do import do realm em banco zerado. Cada um troca
   a sua no primeiro login. Depois que os dois entrarem, **apague as
   duas linhas do `.env`** e reinicie a infra. Conta que já tem senha
   nunca tem a senha resetada por elas. Se uma conta estiver sem
   senha e a variável dela não estiver definida, o job loga `ERRO`
   nomeando a variável que falta e termina com código 1 — nada de
   admin nascer mudo sem login.
2. **Pelo console do Keycloak:** suba sem as variáveis, entre no
   console com o usuário master, realm **MP-IA** → **Users** →
   `otavio.admin` / `jordao.admin` → **Credentials** → **Set
   password**, marcando **Temporary**. Cada um troca no primeiro
   login.
3. **Por e-mail:** com o SMTP de produção ligado (Resend), o
   "Esqueci minha senha" da tela de login também define a primeira
   senha, já que os e-mails das contas são os reais.

Depois do primeiro acesso, cada admin pode ligar o duplo fator
(TOTP/passkey) nas configurações da conta — recomendado, já que são
as contas mais poderosas do sistema.

## Como a troca se aplica em cada lugar

- **Realm novo (banco do Keycloak vazio):** o import
  (`keycloak/realm-export/MP-IA-realm.json`) já traz os dois admins,
  sem o `admin` genérico.
- **Realm existente (volume antigo):** o import não roda de novo,
  então o job `keycloak-realm-theme` reconcilia em toda subida da
  infra, de forma idempotente: cria quem falta, garante e-mail e
  papel `admin`, aplica a senha temporária do ambiente em quem não
  tem credencial de senha, e apaga o usuário genérico `admin` do
  realm MP-IA. Senha de conta que já tem credencial nunca é tocada.
- **Banco do painel:** o `database/schema.sql` (que roda em toda
  subida da API e no initdb) garante as linhas `otavio.admin` e
  `jordao.admin` na tabela `credentials` com papel `admin` e apaga a
  linha do `admin` genérico. O hash dessas linhas é travado de
  propósito (`locked-keycloak-only`): o login legado por senha nunca
  autentica um admin — a senha deles vive só no Keycloak.
- **Front:** ser admin da plataforma é o papel (`role = admin` vindo
  do token), nunca um nome de usuário fixo no código.
