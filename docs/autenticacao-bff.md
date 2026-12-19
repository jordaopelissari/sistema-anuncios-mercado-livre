# Autenticação BFF

O navegador não recebe access token, refresh token nem id token. O login
acontece no Keycloak pelo client confidencial `mpia-bff`, com Authorization
Code e PKCE S256. A API guarda os tokens no servidor e entrega ao navegador
apenas um cookie de sessão opaco, `HttpOnly`, `SameSite=Lax`, `Path=/` e,
em produção, `Secure` com prefixo `__Host-`.

## Sessão no servidor

O cookie carrega só uma chave aleatória de 256 bits. O ticket completo fica
no cache distribuído: Redis em produção e memória apenas como fallback de
desenvolvimento. A chave gravada no cache é o hash da chave do cookie.
Índices por usuário e por `sid` do Keycloak permitem revogar uma sessão,
todas as sessões de um usuário e sessões encerradas por backchannel logout.

Access token dura 5 minutos. O refresh acontece no servidor, serializado por
sessão, com rotação a cada uso e `refreshTokenMaxReuse=0`: reusar refresh
antigo invalida a sessão no Keycloak. A sessão cai com 30 minutos de
inatividade e tem teto absoluto de 8 horas desde o login.

Logout revoga o refresh token, apaga o ticket local e redireciona para o
`end_session_endpoint` do Keycloak. Suspeita de comprometimento: admin da
plataforma chama `POST /api/v1/auth/sessions/revoke` com o username; isso
apaga os tickets BFF e encerra as sessões do usuário no Keycloak. Não há
revogação por `jti`: access token já emitido vence em no máximo 5 minutos.

## Sinal de risco de dispositivo

Sem fingerprint: nada de canvas, fontes, tela ou identificador persistente
de dispositivo. O sinal é grosso e efêmero, só durante a sessão: família do
navegador, família do sistema operacional, classe mobile/desktop e prefixo
de rede do IP (/24 IPv4, /48 IPv6), guardado apenas como hash no ticket.

Se o sinal muda no meio da sessão, ela continua válida, mas marcada como
risco elevado. Ações sensíveis (conectar/desconectar/importar Mercado Livre
e revogar sessões) respondem `403 step_up_required` e o front redireciona
para `GET /api/v1/auth/step-up`, que força reautenticação no Keycloak com
`max_age=0`. Passkey/WebAuthn e TOTP continuam como segundo fator opcional
do usuário, sem trava por dispositivo.

## Configuração

Produção exige `BFF_CLIENT_SECRET` no `.env` da VPS, o mesmo valor para a
API e para o job de reconciliação do realm. Sem ele o compose de produção
recusa subir. Em desenvolvimento o padrão é um segredo local conhecido,
válido só no ambiente local.

O job `keycloak-realm-theme` reconcilia a cada subida: tempos de token e
sessão, rotação de refresh, brute force explícito, `directAccessGrants`
desligado no `mpia-front` e o client `mpia-bff` completo com mappers de
`store_id`, `loja` e audience `mpia-api`. O realm export traz os mesmos
valores para banco novo.

Bearer do Keycloak continua aceito na API para clientes de API, com
audience validada. O esquema legado de token dev só existe em ambiente
Development, com login legado ligado e chave definida por ambiente; a chave
não fica versionada.

## Cookie clonado: detectar versus bloquear

O cookie de sessão é um bearer opaco: quem copia o valor e apresenta de
outro navegador tende a ser aceito até a sessão expirar, ser revogada ou
rotacionar. Isso é o limite real sem proof-of-possession no navegador, e
nenhum sinal de IP, User-Agent ou fingerprint muda esse fato: sinal não é
identidade.

O que limita o estrago: cookie `HttpOnly` dificulta a captura por XSS;
o ID de sessão é aleatório de 256 bits, validado no servidor e rotaciona
após login, step-up, mudança de privilégio e a cada 15 minutos de uso;
sessão revogada ou rotacionada vira tombstone no servidor, e reapresentar
esse cookie depois da janela de graça de 60 segundos é tratado como
reutilização suspeita: revoga todas as sessões do usuário e responde
`401 session_reuse_detected`. Sinal de dispositivo divergente marca risco
elevado e bloqueia ação sensível até reautenticação; ação sensível também
exige autenticação recente, de no máximo 10 minutos.

Proof-of-possession avaliado: DPoP e mTLS não se aplicam ao cookie de
navegador comum. Chave WebCrypto não exportável assinando requisições é
possível, mas XSS na origem usa a chave enquanto a sessão vive, então ela
prova posse do navegador, não identidade da pessoa, ao custo de
complexidade alta no front e na API. A prova de posse prática aqui é
passkey/WebAuthn no step-up: a chave privada fica no autenticador do
usuário e a reautenticação é exigida justamente nas operações sensíveis.

## Passkey opcional

Passkey/WebAuthn é opcional e nunca trava o acesso: e-mail/senha e Google
continuam valendo, e nenhum required action nasce como padrão. O usuário
cadastra de três jeitos: escolhendo Biometria no cadastro ou nas
configurações (a API grava o required action `webauthn-register` no
Keycloak para o próximo login) ou pelo botão "Cadastrar passkey agora",
que passa pelo BFF com `kc_action=webauthn-register`.

Política do realm: resident key obrigatória na credencial, verificação do
usuário obrigatória, attestation `none` e mesmo autenticador não cadastra
duas vezes, tanto para WebAuthn quanto para passwordless. TOTP segue como
alternativa opcional.

Operação sensível exige reautenticação recente; o step-up manda
`max_age=0` e `login_hint` para o Keycloak oferecer a passkey de quem tem
credencial cadastrada. Forçar somente passkey, sem alternativa de senha,
exigiria fluxo condicional de nível de autenticação (LoA) no Keycloak, que
não está configurado: a reautenticação aceita o método que o usuário tem,
com passkey disponível para quem cadastrou.
