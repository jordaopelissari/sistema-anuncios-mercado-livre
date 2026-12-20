package br.com.farolml.keycloak;

import jakarta.ws.rs.core.MultivaluedMap;
import jakarta.ws.rs.core.Response;
import org.keycloak.authentication.AuthenticationFlowContext;
import org.keycloak.authentication.AuthenticationFlowError;
import org.keycloak.authentication.Authenticator;
import org.keycloak.models.KeycloakSession;
import org.keycloak.models.RealmModel;
import org.keycloak.models.UserLoginFailureModel;
import org.keycloak.models.UserModel;

public class TurnstileAuthenticator implements Authenticator {
    static final int CAPTCHA_AFTER_FAILURES = 4;

    @Override
    public void authenticate(AuthenticationFlowContext context) {
        if (loginFailures(context) < CAPTCHA_AFTER_FAILURES) {
            context.success();
            return;
        }
        MultivaluedMap<String, String> form =
            context.getHttpRequest().getDecodedFormParameters();
        String token = form.getFirst("cf-turnstile-response");
        String configured = context.getAuthenticatorConfig() == null
            ? null
            : context.getAuthenticatorConfig().getConfig().get("secret");
        String remoteIp = context.getConnection() == null
            ? null
            : context.getConnection().getRemoteAddr();
        if (TurnstileValidator.isValid(
                TurnstileValidator.secretFrom(configured), token, remoteIp)) {
            context.success();
            return;
        }
        Response challenge = context.form()
            .setError("Confirme a verificação de segurança para continuar.")
            .createLoginUsernamePassword();
        context.failureChallenge(AuthenticationFlowError.INVALID_CREDENTIALS, challenge);
    }

    private int loginFailures(AuthenticationFlowContext context) {
        UserModel user = context.getUser();
        if (user == null) {
            MultivaluedMap<String, String> form =
                context.getHttpRequest().getDecodedFormParameters();
            String username = form.getFirst("username");
            if (username == null || username.isBlank()) {
                return 0;
            }
            user = context.getSession().users()
                .getUserByUsername(context.getRealm(), username.trim());
            if (user == null) {
                user = context.getSession().users()
                    .getUserByEmail(context.getRealm(), username.trim());
            }
        }
        if (user == null) {
            return 0;
        }
        UserLoginFailureModel failure = context.getSession().loginFailures()
            .getUserLoginFailure(context.getRealm(), user.getId());
        return failure == null ? 0 : failure.getNumFailures();
    }

    @Override
    public void action(AuthenticationFlowContext context) {
        authenticate(context);
    }

    @Override
    public boolean requiresUser() {
        return false;
    }

    @Override
    public boolean configuredFor(KeycloakSession session, RealmModel realm, UserModel user) {
        return true;
    }

    @Override
    public void setRequiredActions(KeycloakSession session, RealmModel realm, UserModel user) {
    }

    @Override
    public void close() {
    }
}
