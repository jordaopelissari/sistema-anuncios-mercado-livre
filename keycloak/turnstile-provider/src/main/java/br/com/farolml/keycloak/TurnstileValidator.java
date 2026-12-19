package br.com.farolml.keycloak;

import java.net.URI;
import java.net.URLEncoder;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.nio.charset.StandardCharsets;
import java.time.Duration;

final class TurnstileValidator {
    private static final URI SITEVERIFY =
        URI.create("https://challenges.cloudflare.com/turnstile/v0/siteverify");

    private TurnstileValidator() {
    }

    static boolean isValid(String secret, String token, String remoteIp) {
        if (secret == null || secret.isBlank() || token == null || token.isBlank()) {
            return false;
        }
        String body = "secret=" + encode(secret) + "&response=" + encode(token);
        if (remoteIp != null && !remoteIp.isBlank()) {
            body += "&remoteip=" + encode(remoteIp);
        }
        try {
            HttpRequest request = HttpRequest.newBuilder(SITEVERIFY)
                .timeout(Duration.ofSeconds(10))
                .header("Content-Type", "application/x-www-form-urlencoded")
                .POST(HttpRequest.BodyPublishers.ofString(body))
                .build();
            HttpResponse<String> response = HttpClient.newHttpClient()
                .send(request, HttpResponse.BodyHandlers.ofString());
            return response.statusCode() == 200
                && response.body().contains("\"success\":true");
        } catch (Exception e) {
            return false;
        }
    }

    static String secretFrom(String configured) {
        if (configured != null && !configured.isBlank()) {
            return configured;
        }
        return System.getenv("TURNSTILE_SECRET_KEY");
    }

    private static String encode(String value) {
        return URLEncoder.encode(value, StandardCharsets.UTF_8);
    }
}
