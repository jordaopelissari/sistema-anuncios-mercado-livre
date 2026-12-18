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

O usuário master do console do Keycloak (`KEYCLOAK_ADMIN`, realm
`master`) é outra coisa: é a conta de emergência do próprio Keycloak,
com a senha vindo do ambiente (`KEYCLOAK_ADMIN_PASSWORD`). Ele não é
admin do FarolML e não entra no painel.

## Senha: nada no git

Nenhuma senha dos dois admins existe no repositório. As contas nascem
sem credencial, com a ação obrigatória de definir senha
(`UPDATE_PASSWORD`). No primeiro deploy, escolha um caminho:

1. **Por ambiente (recomendado):** no `.env` da VPS, preencha
   `PLATFORM_ADMIN_OTAVIO_PASSWORD` e `PLATFORM_ADMIN_JORDAO_PASSWORD`
   com senhas temporárias fortes, diferentes entre si. Na subida da
   infra, o job `keycloak-realm-theme` cria as contas aplicando essas
   senhas como **temporárias** — cada um troca a sua no primeiro
   login. Depois que os dois entrarem, **apague as duas linhas do
   `.env`** e reinicie a infra. As variáveis só valem na criação da
   conta: conta que já existe nunca tem a senha resetada por elas.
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
  papel `admin`, e apaga o usuário genérico `admin` do realm MP-IA.
  Senha de conta existente nunca é tocada.
- **Banco do painel:** o `database/schema.sql` (que roda em toda
  subida da API e no initdb) garante as linhas `otavio.admin` e
  `jordao.admin` na tabela `credentials` com papel `admin` e apaga a
  linha do `admin` genérico. O hash dessas linhas é travado de
  propósito (`locked-keycloak-only`): o login legado por senha nunca
  autentica um admin — a senha deles vive só no Keycloak.
- **Front:** ser admin da plataforma é o papel (`role = admin` vindo
  do token), nunca um nome de usuário fixo no código.
