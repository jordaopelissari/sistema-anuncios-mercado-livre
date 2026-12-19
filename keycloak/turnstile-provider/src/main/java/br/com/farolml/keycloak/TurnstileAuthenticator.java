package br.com.farolml.keycloak;

import jakarta.ws.rs.core.MultivaluedMap;
import jakarta.ws.rs.core.Response;
import org.keycloak.authentication.AuthenticationFlowContext;
import org.keycloak.authentication.AuthenticationFlowError;
import org.keycloak.authentication.Authenticator;
import org.keycloak.models.KeycloakSession;
import org.keycloak.models.RealmModel;
import org.keycloak.models.UserModel;

public class TurnstileAuthenticator implements Authenticator {
    @Override
    public void authenticate(AuthenticationFlowContext context) {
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
            .setError("Verificação de segurança inválida. Tente novamente.")
            .createLoginUsernamePassword();
        context.failureChallenge(AuthenticationFlowError.INVALID_CREDENTIALS, challenge);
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
