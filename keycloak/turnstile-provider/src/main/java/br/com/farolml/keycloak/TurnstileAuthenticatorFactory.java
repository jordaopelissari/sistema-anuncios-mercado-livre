package br.com.farolml.keycloak;

import java.util.List;
import org.keycloak.Config;
import org.keycloak.authentication.Authenticator;
import org.keycloak.authentication.AuthenticatorFactory;
import org.keycloak.models.AuthenticationExecutionModel;
import org.keycloak.models.KeycloakSession;
import org.keycloak.models.KeycloakSessionFactory;
import org.keycloak.provider.ProviderConfigProperty;

public class TurnstileAuthenticatorFactory implements AuthenticatorFactory {
    public static final String PROVIDER_ID = "farolml-turnstile";

    @Override
    public Authenticator create(KeycloakSession session) {
        return new TurnstileAuthenticator();
    }

    @Override
    public void init(Config.Scope config) {
    }

    @Override
    public void postInit(KeycloakSessionFactory factory) {
    }

    @Override
    public void close() {
    }

    @Override
    public String getId() {
        return PROVIDER_ID;
    }

    @Override
    public String getReferenceCategory() {
        return "turnstile";
    }

    @Override
    public boolean isConfigurable() {
        return true;
    }

    @Override
    public AuthenticationExecutionModel.Requirement[] getRequirementChoices() {
        return new AuthenticationExecutionModel.Requirement[] {
            AuthenticationExecutionModel.Requirement.REQUIRED,
            AuthenticationExecutionModel.Requirement.DISABLED
        };
    }

    @Override
    public boolean isUserSetupAllowed() {
        return false;
    }

    @Override
    public String getHelpText() {
        return "Valida o token do Cloudflare Turnstile no servidor (siteverify).";
    }

    @Override
    public List<ProviderConfigProperty> getConfigProperties() {
        ProviderConfigProperty secret = new ProviderConfigProperty();
        secret.setName("secret");
        secret.setLabel("Turnstile secret");
        secret.setType(ProviderConfigProperty.PASSWORD);
        secret.setHelpText("Vazio usa TURNSTILE_SECRET_KEY do ambiente.");
        return List.of(secret);
    }

    @Override
    public String getDisplayType() {
        return "FarolML Turnstile";
    }
}
